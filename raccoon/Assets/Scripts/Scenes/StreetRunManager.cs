using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>跑酷结算规则：碰撞次数不超过 maxCollisions 时评 stars 星。</summary>
[Serializable]
public sealed class StreetRunStarRule
{
    [Tooltip("最多允许碰撞几次（含本数）")]
    [Min(0)] public int maxCollisions;

    [Tooltip("满足上面条件时评几星（0~3）")]
    [Range(0, 3)] public int stars;
}

public sealed class StreetRunManager : RaccoonScene
{
    [SerializeField] private Text[] labels;
    [SerializeField] private GameObject street, result, introPage;
    [SerializeField] private Text introDialogue;
    [SerializeField] private Button introPlay;

    [Header("开场打字机文案")]
    [Tooltip("黑屏提示每字间隔（秒）；越大越慢，默认 0.055 ≈ 18 字/秒，每句打完点击 play_button 才进入下一句")]
    [SerializeField, Min(0.01f)] private float introCharDelay = 0.055f;

    [Tooltip("开场依次打字显示的台词（每句打完需点击才进入下一句；第二天可在场景里单独覆盖）")]
    [SerializeField] private string[] introSentences =
    {
        "这个破班，真的要上吗？！每天地铁通勤单程两小时的日子，什么时候是个头啊！",
        "长按→开始向地铁冲刺，遇到路障需要及时起跳↑或滑铲↓"
    };
    [SerializeField] private RectTransform runner, course, subwayEntrance;
    [SerializeField] private Image runnerArt;
    [SerializeField] private Sprite idleFrame;
    [SerializeField] private Sprite[] runFrames, jumpFrames, slideFrames;
    [SerializeField] private float[] runFrameHeights;
    [SerializeField] private Vector2[] runFrameOffsets;
    [SerializeField] private float[] jumpHeights, slideHeights;
    [SerializeField] private Transform obstacleRoot;
    [SerializeField] private Text countdown;

    [Header("倒计时（按实际背景移动速度计算）")]
    [Tooltip("开启后按赛道总距离与背景滚动速度自动算出倒计时时长（倒计时与到达地铁入口同步）")]
    [SerializeField] private bool autoCountdownFromSpeed = true;
    [Tooltip("按速度自动计算时额外增加的倒计时余量（秒）")]
    [SerializeField, Min(0f)] private float countdownGraceSeconds = 0f;
    [Tooltip("手动倒计时时长（秒；仅在关闭上面的自动计算时生效）")]
    [SerializeField, Min(1f)] private float manualRunSeconds = 60f;
    [Tooltip("倒计时显示偏移（秒）：填 -1 让显示少 1 秒，不影响跑动速度与超时判定")]
    [SerializeField] private float countdownDisplayOffsetSeconds = 0f;
    [SerializeField] private Text instructions, collisionCount, resultStars, resultCount, resultComment;
    [SerializeField] private AudioSource audioSource, musicSource;
    [SerializeField] private AudioClip doorSound, jumpSound, slideSound, bumpSound, music;
    [Tooltip("关卡结束进入评级画面时，背景音乐淡出到 0 所用时长（秒），默认 1.5 秒")]
    [SerializeField, Min(0f)] private float musicFadeSeconds = 1.5f;

    [Header("星级结算音效槽位 (分别对应 0/1/2/3 星，可手动区分)")]
    [SerializeField] private AudioClip star3Sound, star2Sound, star1Sound, star0Sound;
    [SerializeField, Range(0f, 1f)] private float starSoundVolume = 1f;

    [Tooltip("起步滚动速度（像素/秒）")]
    [SerializeField, Min(1f)] private float speed = 285f;
    [Tooltip("结束时的滚动速度（像素/秒）；大于起步速度即逐渐加速，填相同值则匀速")]
    [SerializeField, Min(1f)] private float maxSpeed = 420f;
    [Tooltip("跑步动画播放速度（帧/秒）；数值越大，跑步动画越快")]
    [SerializeField, Min(1f)] private float runFps = 13f;
    [Tooltip("跳跃动作总时长（秒）；越短起跳与落地衔接越快")]
    [SerializeField, Min(0.1f)] private float jumpDuration = 0.84f;
    [Tooltip("滑铲动作总时长（秒）；越短滑铲与跑步衔接越快")]
    [SerializeField, Min(0.1f)] private float slideDuration = 0.76f;
    [Tooltip("障碍间隙的安全下限（赛道局部单位）；正常时间隙由赛道长度自动均分，此处仅作贴满时的保护")]
    [SerializeField, Min(0f)] private float obstacleMinGap = 60f;
    [Tooltip("每个障碍模板复用几次（1 = 不复用）。复用后短障碍成簇排在赛道前段、整体更密")]
    [SerializeField, Min(1)] private int obstacleRepeats = 1;
    [Tooltip("手动排布障碍物：开启后按 zhangai 下每个障碍物自己的 Pos X 摆放（关闭则由脚本自动均分铺满赛道）")]
    [SerializeField] private bool manualObstacleLayout;

    [Header("障碍物循环（BOSS 战期间也持续刷新）")]
    [Tooltip("障碍物在一个循环段内均匀铺开的长度（赛道局部单位）；跑出左侧后自动回收到右侧。0 = 不循环，按整条赛道一次铺满")]
    [SerializeField, Min(0f)] private float obstacleLoopSpan = 0f;
    [Tooltip("开跑时第一个障碍物距主角起点的距离（赛道局部单位；仅在开启循环时生效）")]
    [SerializeField, Min(100f)] private float obstacleStartBuffer = 900f;

    [Header("终点前无障碍区")]
    [Tooltip("距地铁入口左边缘多少赛道局部单位内不出现障碍物（静态与移动障碍都生效；0 = 不限制）")]
    [SerializeField, Min(0f)] private float obstacleFinishClearDistance = 0f;

    [Serializable]
    private sealed class MovingObstacleSlot
    {
        [Tooltip("移动障碍贴图（Sprite）；留空 = 该槽不启用")]
        public Sprite sprite;
        [Tooltip("比背景更快的额外向左速度（赛道单位/秒）；实际速度 = 当前背景速度 + 此值。0 = 自动用 220")]
        [Min(0f)] public float extraSpeed = 220f;
        [Tooltip("障碍显示高度（赛道单位），宽度按贴图宽高比自动算。0 = 自动用 100")]
        [Min(0f)] public float height = 100f;
        [Tooltip("相对主角中心的上下偏移（赛道单位）；0 = 与主角同高，负值更低、更贴地面")]
        public float y = 0f;
        [Tooltip("是否需要滑铲躲避（关 = 需要跳跃）")]
        public bool requiresSlide;
        [Tooltip("每次出现的时间点（秒，从开跑算起）；数组长度 = 出现次数，逐个手动填写")]
        public float[] spawnTimes;
    }

    [Header("移动障碍（从右侧比背景更快地向左飞过来）")]
    [SerializeField] private MovingObstacleSlot[] movingObstacles;

    [Header("第二天 BOSS：飞翔的电话")]
    [Tooltip("是否启用 BOSS 战（仅 StreetRun day2 打开）")]
    [SerializeField] private bool enableBoss;
    [Tooltip("飞翔电话（场景已有 fly phone）")]
    [SerializeField] private RectTransform bossPhone;
    [Tooltip("飞翔电话图片")]
    [SerializeField] private Image bossPhoneArt;
    [Tooltip("跟随鼠标的准星（场景已有 miaozhun）")]
    [SerializeField] private RectTransform crosshair;
    [Tooltip("电话发射的催促话语贴图（atk1/2/3 循环）")]
    [SerializeField] private Sprite[] bossProjectileSprites;
    [Tooltip("BOSS 血条（与挤地铁进度条同款 Slider）")]
    [SerializeField] private Slider bossHealthBar;
    [Tooltip("BOSS 血量文字")]
    [SerializeField] private Text bossHealthText;
    [Tooltip("BOSS 总血量")]
    [SerializeField, Min(1f)] private float bossMaxHealth = 100f;
    [Tooltip("玩家每次狙击的基础伤害")]
    [SerializeField, Min(1f)] private float bossDamage = 10f;
    [Tooltip("购买《如何当一个好员工》后的伤害倍率（1.5 = 15 伤害，7 次击破）")]
    [SerializeField, Min(1f)] private float bookDamageMultiplier = 1.5f;
    [Tooltip("开跑后多少秒 BOSS 出现")]
    [SerializeField, Min(0f)] private float bossStartDelay = 1.5f;
    [Tooltip("弹幕发射间隔（秒，越小弹幕越密；手动调整弹幕频率就改这里）")]
    [SerializeField, Min(0.2f)] private float projectileInterval = 2.2f;
    [Tooltip("弹幕间隔的随机浮动比例（0 = 严格按上面的固定间隔发射）")]
    [SerializeField, Range(0f, 0.8f)] private float projectileIntervalRandom = 0f;
    [Tooltip("催促话语向左飞行速度（像素/秒）")]
    [SerializeField, Min(1f)] private float projectileSpeed = 260f;
    [Tooltip("催促话语下坠速度（像素/秒，配合跳跃躲避）")]
    [SerializeField, Min(0f)] private float projectileFallSpeed = 90f;
    [Tooltip("催促话语显示高度（像素），宽度按贴图比例")]
    [SerializeField, Min(10f)] private float projectileHeight = 90f;
    [Tooltip("点击消除弹幕的额外容差（像素）")]
    [SerializeField, Min(0f)] private float projectileClickPadding = 16f;
    [Tooltip("弹幕撞到障碍物身体时的内缩容差（像素，避免擦边就消失）")]
    [SerializeField, Min(0f)] private float projectileObstacleInset = 8f;
    [Tooltip("弹幕与主角身体接触判定的内缩容差（像素，越大越宽松；必须真正重叠才算撞到）")]
    [SerializeField, Min(0f)] private float projectileHitInset = 10f;
    [Tooltip("电话自动左右来回游走速度（像素/秒）")]
    [SerializeField, Min(0f)] private float bossWanderSpeed = 240f;
    [Tooltip("电话自动来回游走的频率（越大左右摆动越快）")]
    [SerializeField, Min(0f)] private float bossWanderFrequency = 3.2f;
    [Tooltip("电话随机横移速度（像素/秒）")]
    [SerializeField, Min(0f)] private float bossRandomMoveSpeed = 180f;
    [Tooltip("电话每隔多少秒随机换一次左右移动目标（越小越频繁）")]
    [SerializeField, Min(0.05f)] private float bossRandomRetarget = 0.45f;
    [Tooltip("电话规避鼠标的移动速度（像素/秒）")]
    [SerializeField, Min(0f)] private float bossDodgeSpeed = 320f;
    [Tooltip("鼠标进入此距离时电话开始规避（像素）")]
    [SerializeField, Min(0f)] private float bossDodgeRadius = 210f;
    [Tooltip("电话活动范围 X（相对屏幕中心，左/右）")]
    [SerializeField] private Vector2 bossAreaX = new Vector2(-340f, 340f);
    [Tooltip("电话活动范围 Y（相对屏幕中心，下/上）")]
    [SerializeField] private Vector2 bossAreaY = new Vector2(15f, 155f);
    [Tooltip("狙击命中判定的额外容差（像素）")]
    [SerializeField, Min(0f)] private float bossHitPadding = 22f;
    [Tooltip("狙击命中音效（留空用合成提示音）")]
    [SerializeField] private AudioClip bossHitSound;
    [Tooltip("狙击命中音量")]
    [SerializeField, Range(0f, 1f)] private float bossHitVolume = 0.6f;

    [Header("碰撞次数与评星")]
    [Tooltip("从上到下逐条判断「碰撞次数 <= Max Collisions」，命中第一条即采用其 Stars。建议按上限从小到大排列，最后一条给足够大的上限兜底")]
    [SerializeField] private StreetRunStarRule[] starRules =
    {
        new StreetRunStarRule { maxCollisions = 0, stars = 3 },
        new StreetRunStarRule { maxCollisions = 2, stars = 2 },
        new StreetRunStarRule { maxCollisions = 4, stars = 1 },
        new StreetRunStarRule { maxCollisions = 999, stars = 0 }
    };

    private sealed class MovingObstacle
    {
        public RectTransform rect;
        public Image image;
        public float extraSpeed;
        public bool requiresSlide;
        public bool touched;
    }

    private sealed class BossProjectile
    {
        public RectTransform rect;
        public Image image;
    }

    private bool introClickPending;
    private bool introAdvancePending;
    private int introLineIndex;
    private int introLineCount;
    private readonly List<Image> clonedObstacles = new();
    private readonly List<MovingObstacle> liveMoving = new();
    private readonly List<BossProjectile> bossProjectiles = new();
    private float bossHealth;
    private float bossNextShot;
    private float bossWanderPhase;
    private float bossRandomTimer;
    private float bossTargetX;
    private float bossFlash;
    private int bossShotIndex;
    private bool bossActive;
    private bool aimVisible, savedCursorVisibility;
    private bool bossDefeated;
    private Vector2 bossPhoneBasePosition;
    private Color bossPhoneBaseColor = Color.white;
    private bool[][] movingFired;
    private readonly List<AudioClip> temporaryAudio = new();

    /// <summary>按 Inspector 的 starRules 顺序匹配碰撞次数，返回对应星数；未命中任何规则则 0 星。</summary>
    private int StarsFromCollisions(int collisions)
    {
        if (starRules != null)
        {
            for (int i = 0; i < starRules.Length; i++)
            {
                StreetRunStarRule rule = starRules[i];
                if (rule != null && collisions <= rule.maxCollisions)
                    return Mathf.Clamp(rule.stars, 0, 3);
            }
            return 0;
        }
        return collisions == 0 ? 3 : collisions <= 2 ? 2 : collisions <= 4 ? 1 : 0;
    }

    private void Start()
    {
        ApplyPixelFont(labels);
        street.SetActive(false);
        result.SetActive(false);
        introPage.SetActive(true);
        introPlay.interactable = false;
        StartCoroutine(PlayIntro());
        StartConfiguredSounds();
    }

    private void OnDisable()
    {
        SetBossAimVisible(false);
    }

    private void SetBossAimVisible(bool visible)
    {
        if (crosshair == null)
            return;

        if (visible && !aimVisible)
        {
            savedCursorVisibility = Cursor.visible;
            Cursor.visible = false;
            crosshair.SetAsLastSibling();
        }
        else if (!visible && aimVisible)
        {
            Cursor.visible = savedCursorVisibility;
        }
        aimVisible = visible;
        crosshair.gameObject.SetActive(visible);
    }

    private void MoveBossAim()
    {
        if (crosshair != null && crosshair.parent is RectTransform parent &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, Input.mousePosition, null, out Vector2 local))
        {
            crosshair.localPosition = new Vector3(local.x, local.y, crosshair.localPosition.z);
        }
    }

    private void OnDestroy()
    {
        foreach (AudioClip clip in temporaryAudio)
            Destroy(clip);
    }

    // RightArrow starts the run from the intro page (the button still works too).
    // Once started, the runner keeps moving on its own — no need to hold the key.
    private void Update()
    {
        if (introPage != null && introPage.activeSelf && introPlay != null && !introPlay.interactable)
        {
            bool pressed = Input.GetMouseButtonDown(0);
            if (!pressed && Input.touchCount > 0)
                pressed = Input.GetTouch(0).phase == TouchPhase.Began;
            if (pressed)
                introClickPending = true;
        }

        if (introPage != null && introPage.activeSelf && introPlay != null &&
            introPlay.interactable && Input.GetKeyDown(KeyCode.RightArrow))
            StartRun();

        if (!enableBoss || !bossActive || bossDefeated)
            return;

        Vector2 mouse = ScreenToPlayfield(Input.mousePosition);
        MoveBossAim();

        // 鼠标左键：优先点击消除弹幕，否则狙击飞翔电话，命中才扣血
        if (Input.GetMouseButtonDown(0))
        {
            if (TryClickProjectile(Input.mousePosition))
                return;
            if (bossPhone != null)
            {
                Vector2 center = bossPhone.anchoredPosition;
                RectTransform field = bossPhone.parent as RectTransform;
                float sx = field != null ? bossPhone.localScale.x / Mathf.Max(0.0001f, field.localScale.x) : bossPhone.localScale.x;
                float sy = field != null ? bossPhone.localScale.y / Mathf.Max(0.0001f, field.localScale.y) : bossPhone.localScale.y;
                float hw = bossPhone.rect.width * 0.5f * Mathf.Abs(sx) + bossHitPadding;
                float hh = bossPhone.rect.height * 0.5f * Mathf.Abs(sy) + bossHitPadding;
                if (Mathf.Abs(mouse.x - center.x) <= hw && Mathf.Abs(mouse.y - center.y) <= hh)
                    HitBoss();
            }
        }
    }

    /// <summary>
    /// Guard against missing Inspector references (e.g. after a script recompile or an
    /// edited scene): reuse the scene's own sources when possible, otherwise create them.
    /// The looping source is treated as the music source, matching the scene setup.
    /// </summary>
    private void EnsureAudioSources()
    {
        if (musicSource != null && audioSource != null)
            return;

        AudioSource[] sources = GetComponents<AudioSource>();
        if (musicSource == null)
        {
            foreach (AudioSource source in sources)
            {
                if (source != audioSource && source.loop)
                {
                    musicSource = source;
                    break;
                }
            }
            if (musicSource == null)
            {
                musicSource = gameObject.AddComponent<AudioSource>();
                musicSource.playOnAwake = false;
                musicSource.loop = true;
            }
        }
        if (audioSource == null)
        {
            foreach (AudioSource source in sources)
            {
                if (source != musicSource)
                {
                    audioSource = source;
                    break;
                }
            }
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
            }
        }
    }

    private AudioClip Cue(AudioClip clip, string name, int pitch, float duration)
    {
        if (clip != null)
            return clip;
        clip = RaccoonScene.BuildTone(name, pitch, duration, false);
        temporaryAudio.Add(clip);
        return clip;
    }

    private IEnumerator PlayIntro()
    {
        string[] sentences = introSentences != null && introSentences.Length > 0
            ? introSentences
            : new[]
            {
                "这个破班，真的要上吗？！每天地铁通勤单程两小时的日子，什么时候是个头啊！",
                "长按→开始向地铁冲刺，遇到路障需要及时起跳↑或滑铲↓"
            };
        introClickPending = false;
        var delay = new WaitForSecondsRealtime(introCharDelay);
        introLineCount = sentences.Length;
        for (int i = 0; i < sentences.Length; i++)
        {
            introLineIndex = i;
            string sentence = sentences[i] ?? "";
            introDialogue.text = "";
            bool completedByClick = false;
            for (int length = 1; length <= sentence.Length; length++)
            {
                if (introClickPending)
                {
                    introDialogue.text = sentence;
                    completedByClick = true;
                    break;
                }
                introDialogue.text = sentence.Substring(0, length);
                yield return delay;
            }
            if (!completedByClick) introDialogue.text = sentence;

            if (i < sentences.Length - 1)
            {
                // 本句打完点亮 play_button，点击后才进入下一句
                introClickPending = false;
                introPlay.interactable = true;
                introAdvancePending = false;
                while (!introAdvancePending)
                    yield return null;
                introPlay.interactable = false;
            }
        }

        introClickPending = false;
        introPlay.interactable = true;
    }

    public void StartRun()
    {
        if (!introPage.activeSelf || !introPlay.interactable)
            return;

        // 还有下一句：本次点击只推进对白，不进入游戏
        if (introLineIndex < introLineCount - 1)
        {
            introAdvancePending = true;
            return;
        }

        introPlay.interactable = false;
        introPage.SetActive(false);
        street.SetActive(true);
        SetRunnerFrame(idleFrame, 108f);
        // Start the three ambient configured sounds only once the run actually begins
        // (the intro dialogue should stay quiet). Stopped again when the run ends.
        for (int i = 0; i < 3; i++)
            PlayConfiguredSound(i);
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        EnsureAudioSources();
        Vector2 origin = runner.anchoredPosition;
        Vector2 courseOrigin = course.anchoredPosition;
        Vector3 obstacleOrigin = obstacleRoot.localPosition;
        float entranceX = subwayEntrance.anchoredPosition.x + courseOrigin.x;
        Image[] obstacles = BuildObstacles();
        InitBoss();
        collisionCount.text = "0";
        var entrance = new Vector3[4];
        subwayEntrance.GetWorldCorners(entrance);
        RectTransform viewport = course.parent as RectTransform;
        // anchoredPosition is measured from the viewport centre, so use half-width here
        // instead of rect.xMax / xMin (those are relative to the viewport pivot).
        float halfView = viewport != null ? viewport.rect.width * 0.5f : 1000f;
        // 终点前无障碍区：所有障碍物右边缘必须早于这个赛道坐标滑出左侧视口
        float finishClearCourseX = course.parent.InverseTransformPoint(entrance[0]).x
            - obstacleFinishClearDistance - halfView;
        PlaceObstacles(obstacles, origin.x, entranceX, finishClearCourseX);
        // 倒计时时长按「赛道实际距离 ÷ 背景实际滚动速度」计算，而不是写死秒数。
        // GetWorldCorners / TransformPoint 是世界坐标，需换算回 course.parent 局部单位
        // （与 distance、speed 同单位），否则在高分辨率下会被 Canvas 缩放放大。
        Vector3 startRightEdge = runner.TransformPoint(new Vector3(17f, 83f));
        float canvasScale = Mathf.Max(0.0001f, course.parent.lossyScale.x);
        float totalDistance = Mathf.Max(1f, (entrance[0].x - startRightEdge.x) / canvasScale);
        float maxRunSpeed = Mathf.Max(speed, maxSpeed);
        float runSeconds = autoCountdownFromSpeed
            ? 2f * totalDistance / Mathf.Max(1f, speed + maxRunSpeed) + countdownGraceSeconds
            : Mathf.Max(1f, manualRunSeconds);
        int initialDisplaySeconds = Mathf.Max(0, Mathf.CeilToInt(runSeconds + countdownDisplayOffsetSeconds));
        countdown.text = $"{initialDisplaySeconds / 60:00} : {initialDisplaySeconds % 60:00}";
        float clearStartDistance = obstacleFinishClearDistance > 0f
            ? totalDistance - obstacleFinishClearDistance : float.PositiveInfinity;
        float spawnRight = halfView;
        float killLeft = -halfView - 300f;
        float parentScale = Mathf.Max(0.0001f, course.parent.lossyScale.x);
        movingFired = new bool[movingObstacles == null ? 0 : movingObstacles.Length][];
        for (int s = 0; s < movingFired.Length; s++)
        {
            float[] times = movingObstacles[s] != null ? movingObstacles[s].spawnTimes : null;
            movingFired[s] = new bool[times != null ? times.Length : 0];
        }

        audioSource.PlayOneShot(Cue(doorSound, "Door latch", 145, 0.26f));
        yield return new WaitForSecondsRealtime(0.34f);
        var jump = Cue(jumpSound, "Jump", 440, 0.13f);
        var slide = Cue(slideSound, "Slide", 230, 0.15f);
        var bump = Cue(bumpSound, "Collision", 110, 0.25f);
        musicSource.clip = music != null ? music : BuildRunBeat();
        musicSource.Play();
        float jumpLeft = 0f;
        float slideLeft = 0f;
        float distance = 0f;
        float runTime = 0f;
        int collisions = 0;
        var touched = new bool[obstacles.Length];
        var hazard = new Vector3[4];
        bool reachedEntrance = false;
        bool clearZoneEntered = false;
        float runClock = 0f;
        int shownSeconds = Mathf.Max(0, Mathf.CeilToInt(runSeconds + countdownDisplayOffsetSeconds));
        while (!reachedEntrance)
        {
            int seconds = Mathf.Max(0, Mathf.CeilToInt(runSeconds - runClock + countdownDisplayOffsetSeconds));
            if (seconds != shownSeconds)
            {
                countdown.text = $"{seconds / 60:00} : {seconds % 60:00}";
                shownSeconds = seconds;
            }
            if (runClock >= runSeconds)
                break;

            float dt = Time.deltaTime;
            runClock += dt;
            // 速度按已跑时间线性从 speed 提到 maxSpeed；总时长由实际距离与速度算出
            float runProgress = Mathf.Clamp01(runClock / Mathf.Max(0.001f, runSeconds));
            float currentSpeed = Mathf.Lerp(speed, maxRunSpeed, runProgress);
            distance += currentSpeed * dt;
            runTime += dt;
            bool running = true;
            course.anchoredPosition = courseOrigin + Vector2.left * distance;
            obstacleRoot.localPosition = obstacleOrigin + Vector3.left * distance;
            if (obstacleLoopSpan > 0f && !manualObstacleLayout)
                RecycleObstacles(obstacles, touched, killLeft, parentScale,
                    halfView, distance, clearStartDistance);
            if (!clearZoneEntered && distance >= clearStartDistance)
            {
                clearZoneEntered = true;
                // 兜底：进入无障碍区后隐藏所有静态障碍并清掉移动障碍
                foreach (Image art in obstacles)
                    if (art != null)
                        art.gameObject.SetActive(false);
                ClearLiveMoving();
            }
            if (!clearZoneEntered)
                UpdateMovingObstacles(runClock, dt, currentSpeed, spawnRight, killLeft);
            // Jump / slide are one-shot: press once, then decay back to running automatically.
            jumpLeft = Mathf.Max(0f, jumpLeft - dt);
            slideLeft = Mathf.Max(0f, slideLeft - dt);
            if (jumpLeft == 0f && slideLeft == 0f)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.UpArrow))
                {
                    jumpLeft = jumpDuration;
                    audioSource.PlayOneShot(jump, 0.45f);
                }
                else if (Input.GetKeyDown(KeyCode.DownArrow))
                {
                    slideLeft = slideDuration;
                    audioSource.PlayOneShot(slide, 0.45f);
                }
            }
            bool sliding = slideLeft > 0;
            float height = Mathf.Sin(jumpLeft / jumpDuration * Mathf.PI) * 125f;
            runner.anchoredPosition = origin + Vector2.up * height;
            AnimateRunner(running, runTime, jumpLeft, jumpDuration, slideLeft, slideDuration);
            Vector3 hitMin = runner.TransformPoint(new Vector3(sliding ? -27f : -17f, 0f));
            Vector3 hitMax = runner.TransformPoint(new Vector3(sliding ? 27f : 17f, sliding ? 34f : 83f));
            for (int i = 0; i < obstacles.Length; i++)
            {
                if (touched[i])
                    continue;
                Image obstacleArt = obstacles[i];
                if (!obstacleArt.gameObject.activeSelf)
                    continue;
                RectTransform obstacle = obstacleArt.rectTransform;
                if (Dodged(obstacle, hitMin, hitMax, sliding, jumpLeft,
                    IsSlideObstacle(obstacle.name), hazard))
                    continue;

                touched[i] = true;
                collisions = RegisterHit(obstacleArt, bump, collisions);
            }
            foreach (MovingObstacle mover in liveMoving)
            {
                if (mover.touched || Dodged(mover.rect, hitMin, hitMax, sliding,
                    jumpLeft, mover.requiresSlide, hazard))
                    continue;
                mover.touched = true;
                collisions = RegisterHit(mover.image, bump, collisions);
            }
            collisions = UpdateBoss(dt, runClock, hitMin, hitMax, bump, obstacles, collisions);
            subwayEntrance.GetWorldCorners(entrance);
            reachedEntrance = hitMax.x >= entrance[0].x && hitMin.x <= entrance[2].x &&
                              hitMax.y >= entrance[0].y && hitMin.y <= entrance[2].y;
            if (!reachedEntrance)
                yield return null;
        }

        // Fade the background music out over 1.5s instead of cutting it abruptly.
        StartCoroutine(FadeOutMusic());
        StopAllConfiguredSounds();
        ClearSpawnedObstacles();
        ClearBoss();
        if (instructions != null)
            instructions.text = reachedEntrance ? "地铁入口" : "时间到";
        int stars = !reachedEntrance ? 0 : StarsFromCollisions(collisions);
        RaccoonGameState.StreetRunStars = stars;
        AudioClip starCue = StarClip(stars, star3Sound, star2Sound, star1Sound, star0Sound);
        if (starCue != null)
            audioSource.PlayOneShot(starCue, starSoundVolume);
        if (resultStars != null)
            resultStars.text = new string('★', stars) + new string('☆', 3 - stars);
        if (resultCount != null)
            resultCount.text = "碰撞 " + collisions;
        if (resultComment != null)
            resultComment.text = collisions <= 2 ? "她赶在关门前跑进了站。" : "她扶着栏杆缓了一口气。";
        Image resultsArt = result.GetComponent<Image>();
        resultsArt.sprite = LoadDayResultSprite("subway1", "run_end", stars);
        resultsArt.enabled = resultsArt.sprite != null;
        result.transform.SetAsLastSibling();
        result.SetActive(true);
    }

    /// <summary>Fades the background music from its current volume to 0, then stops it.</summary>
    private IEnumerator FadeOutMusic()
    {
        if (musicSource == null || !musicSource.isPlaying || musicFadeSeconds <= 0f)
        {
            if (musicSource != null)
                musicSource.Stop();
            yield break;
        }

        float from = musicSource.volume;
        float elapsed = 0f;
        while (elapsed < musicFadeSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            musicSource.volume = Mathf.Lerp(from, 0f, Mathf.Clamp01(elapsed / musicFadeSeconds));
            yield return null;
        }
        musicSource.volume = 0f;
        musicSource.Stop();
    }

    private Image[] BuildObstacles()
    {
        Image[] templates = obstacleRoot.GetComponentsInChildren<Image>();
        int repeats = manualObstacleLayout ? 1 : Mathf.Max(1, obstacleRepeats);
        var all = new List<Image>();
        foreach (Image template in templates)
        {
            template.gameObject.SetActive(true);
            all.Add(template);
            for (int r = 1; r < repeats; r++)
            {
                Image clone = Instantiate(template, template.transform.parent);
                clone.name = template.name;   // keep the jump / slide rule working
                clonedObstacles.Add(clone);
                all.Add(clone);
            }
        }
        return all.ToArray();
    }

    private void UpdateMovingObstacles(float elapsed, float dt, float currentSpeed,
        float spawnRight, float killLeft)
    {
        if (movingObstacles != null)
        {
            for (int s = 0; s < movingObstacles.Length; s++)
            {
                MovingObstacleSlot slot = movingObstacles[s];
                if (slot == null || slot.sprite == null || slot.spawnTimes == null ||
                    s >= movingFired.Length)
                    continue;
                for (int i = 0; i < slot.spawnTimes.Length && i < movingFired[s].Length; i++)
                {
                    if (movingFired[s][i] || elapsed < slot.spawnTimes[i])
                        continue;
                    movingFired[s][i] = true;
                    SpawnMover(slot, spawnRight, s);
                }
            }
        }

        for (int k = liveMoving.Count - 1; k >= 0; k--)
        {
            MovingObstacle mover = liveMoving[k];
            mover.rect.anchoredPosition += Vector2.left * (currentSpeed + mover.extraSpeed) * dt;
            if (mover.rect.anchoredPosition.x < killLeft)
            {
                Destroy(mover.rect.gameObject);
                liveMoving.RemoveAt(k);
            }
        }
    }

    private void SpawnMover(MovingObstacleSlot slot, float spawnRight, int slotIndex)
    {
        var go = new GameObject("Moving obstacle " + slotIndex, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(course.parent, false);
        // Draw right after the runner, ahead of the background but behind the HUD.
        go.transform.SetSiblingIndex(runner.GetSiblingIndex() + 1);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        Image image = go.GetComponent<Image>();
        image.sprite = slot.sprite;
        image.color = Color.white;
        image.enabled = true;
        image.raycastTarget = false;   // pure visual / gameplay object, never block UI clicks

        // Inspector-created array elements can arrive with zeroed fields, so fall back
        // to sensible defaults instead of making a 0-sized or stationary object.
        float h = slot.height > 0f ? slot.height : 100f;
        float aspect = slot.sprite.rect.height > 0f
            ? slot.sprite.rect.width / slot.sprite.rect.height : 1f;
        float width = h * aspect;
        rect.sizeDelta = new Vector2(width, h);
        // y is an offset from the runner centre, so 0 lands right on the player.
        rect.anchoredPosition = new Vector2(spawnRight + width, runner.anchoredPosition.y + slot.y);
        liveMoving.Add(new MovingObstacle
        {
            rect = rect,
            image = image,
            extraSpeed = slot.extraSpeed > 0f ? slot.extraSpeed : 220f,
            requiresSlide = slot.requiresSlide
        });
    }

    private void ClearLiveMoving()
    {
        foreach (MovingObstacle mover in liveMoving)
            if (mover.rect != null)
                Destroy(mover.rect.gameObject);
        liveMoving.Clear();
    }

    private void ClearSpawnedObstacles()
    {
        foreach (Image clone in clonedObstacles)
            if (clone != null)
                Destroy(clone.gameObject);
        clonedObstacles.Clear();
        ClearLiveMoving();
    }

    private Vector2 ScreenToPlayfield(Vector2 screenPoint)
    {
        RectTransform parent = bossPhone != null ? bossPhone.parent as RectTransform
            : (course != null ? course.parent as RectTransform : null);
        if (parent == null)
            return Vector2.zero;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPoint, null, out Vector2 local);
        return local;
    }

    private void InitBoss()
    {
        bossHealth = bossMaxHealth;
        bossActive = false;
        bossDefeated = false;
        bossNextShot = 0f;
        bossWanderPhase = 0f;
        bossRandomTimer = 0f;
        bossTargetX = 0f;
        bossFlash = 0f;
        bossShotIndex = 0;
        ClearBossProjectiles();

        if (!enableBoss)
        {
            if (bossHealthBar != null) bossHealthBar.gameObject.SetActive(false);
            if (bossHealthText != null) bossHealthText.gameObject.SetActive(false);
            SetBossAimVisible(false);
            return;
        }

        if (bossPhone != null)
        {
            bossPhoneBasePosition = bossPhone.anchoredPosition;
            bossPhone.anchoredPosition = new Vector2(0f, (bossAreaY.x + bossAreaY.y) * 0.5f);
            bossPhone.gameObject.SetActive(false);
        }
        if (bossPhoneArt != null)
            bossPhoneBaseColor = bossPhoneArt.color;
        SetBossAimVisible(false);
        if (bossHealthBar != null) bossHealthBar.gameObject.SetActive(false);
        if (bossHealthText != null) bossHealthText.gameObject.SetActive(false);
        UpdateBossBar();
    }

    private void ClearBoss()
    {
        bossActive = false;
        ClearBossProjectiles();
        if (bossPhone != null)
        {
            bossPhone.anchoredPosition = bossPhoneBasePosition;
            bossPhone.gameObject.SetActive(!enableBoss);
        }
        if (bossPhoneArt != null)
            bossPhoneArt.color = bossPhoneBaseColor;
        SetBossAimVisible(false);
        if (bossHealthBar != null) bossHealthBar.gameObject.SetActive(false);
        if (bossHealthText != null) bossHealthText.gameObject.SetActive(false);
    }

    private void ClearBossProjectiles()
    {
        foreach (BossProjectile p in bossProjectiles)
            if (p.rect != null)
                Destroy(p.rect.gameObject);
        bossProjectiles.Clear();
    }

    private bool TryClickProjectile(Vector2 screenPoint)
    {
        Vector2 mouse = ScreenToPlayfield(screenPoint);
        for (int k = bossProjectiles.Count - 1; k >= 0; k--)
        {
            BossProjectile p = bossProjectiles[k];
            if (p.rect == null)
                continue;
            float hw = p.rect.rect.width * 0.5f + projectileClickPadding;
            float hh = p.rect.rect.height * 0.5f + projectileClickPadding;
            if (Mathf.Abs(mouse.x - p.rect.anchoredPosition.x) <= hw &&
                Mathf.Abs(mouse.y - p.rect.anchoredPosition.y) <= hh)
            {
                Destroy(p.rect.gameObject);
                bossProjectiles.RemoveAt(k);
                return true;
            }
        }
        return false;
    }

    private bool HitObstacleBody(RectTransform projectile, Image[] obstacles,
        Vector3[] projCorners, Vector3[] obsCorners)
    {
        if (obstacles != null)
        {
            for (int i = 0; i < obstacles.Length; i++)
            {
                Image art = obstacles[i];
                if (art != null && art.enabled && art.gameObject.activeSelf &&
                    OverlapsBody(projectile, art.rectTransform, projCorners, obsCorners))
                    return true;
            }
        }
        for (int i = 0; i < liveMoving.Count; i++)
        {
            MovingObstacle mover = liveMoving[i];
            if (mover.rect != null && !mover.touched &&
                OverlapsBody(projectile, mover.rect, projCorners, obsCorners))
                return true;
        }
        return false;
    }

    private bool OverlapsBody(RectTransform a, RectTransform b, Vector3[] ca, Vector3[] cb)
    {
        a.GetWorldCorners(ca);
        b.GetWorldCorners(cb);
        float inset = projectileObstacleInset;
        return !(ca[2].x - inset < cb[0].x || ca[0].x + inset > cb[2].x ||
                 ca[2].y - inset < cb[0].y || ca[0].y + inset > cb[2].y);
    }

    /// <summary>弹幕与主角身体框的四边真实重叠判定（含水平/竖直边界，不因没跳就误判）。</summary>
    private static bool OverlapsRunnerBody(RectTransform projectile, Vector3 hitMin, Vector3 hitMax,
        Vector3[] corners, float inset)
    {
        projectile.GetWorldCorners(corners);
        float left = corners[0].x + inset;
        float right = corners[2].x - inset;
        float bottom = corners[0].y + inset;
        float top = corners[2].y - inset;
        return !(hitMin.x >= right || hitMax.x <= left ||
                 hitMin.y >= top || hitMax.y <= bottom);
    }

    private int UpdateBoss(float dt, float elapsed, Vector3 hitMin, Vector3 hitMax,
        AudioClip bump, Image[] obstacles, int collisions)
    {
        if (!enableBoss || bossDefeated)
            return collisions;
        if (elapsed < bossStartDelay)
            return collisions;

        if (!bossActive)
        {
            bossActive = true;
            if (bossPhone != null) bossPhone.gameObject.SetActive(true);
            SetBossAimVisible(true);
            MoveBossAim();
            if (bossHealthBar != null) bossHealthBar.gameObject.SetActive(true);
            if (bossHealthText != null) bossHealthText.gameObject.SetActive(true);
            bossNextShot = 0.6f;
        }

        // 电话在上方频繁左右随机游走，鼠标靠近时朝反方向规避
        if (bossPhone != null)
        {
            Vector2 pos = bossPhone.anchoredPosition;
            float minX = Mathf.Min(bossAreaX.x, bossAreaX.y);
            float maxX = Mathf.Max(bossAreaX.x, bossAreaX.y);
            bossRandomTimer -= dt;
            if (bossRandomTimer <= 0f)
            {
                bossRandomTimer = Mathf.Max(0.05f, bossRandomRetarget);
                float target = UnityEngine.Random.Range(minX, maxX);
                if (Mathf.Abs(target - pos.x) < (maxX - minX) * 0.25f)
                    target = pos.x < (minX + maxX) * 0.5f ? maxX : minX;
                bossTargetX = target;
            }
            Vector2 mouse = ScreenToPlayfield(Input.mousePosition);
            Vector2 away = pos - mouse;
            float dist = away.magnitude;
            Vector2 desired = Vector2.zero;
            if (dist < bossDodgeRadius && dist > 0.001f)
                desired += (away / dist) * bossDodgeSpeed *
                    Mathf.Clamp01((bossDodgeRadius - dist) / Mathf.Max(0.001f, bossDodgeRadius));
            float toTarget = bossTargetX - pos.x;
            desired.x += Mathf.Sign(toTarget) *
                Mathf.Min(bossRandomMoveSpeed, Mathf.Abs(toTarget) / Mathf.Max(0.001f, dt));
            bossWanderPhase += dt * bossWanderFrequency;
            desired.x += Mathf.Sin(bossWanderPhase) * bossWanderSpeed;
            desired.y += Mathf.Cos(bossWanderPhase * 1.3f) * bossWanderSpeed * 0.25f;
            pos += desired * dt;
            pos.x = Mathf.Clamp(pos.x, minX, maxX);
            pos.y = Mathf.Clamp(pos.y, Mathf.Min(bossAreaY.x, bossAreaY.y), Mathf.Max(bossAreaY.x, bossAreaY.y));
            bossPhone.anchoredPosition = pos;

            if (bossFlash > 0f)
            {
                bossFlash = Mathf.Max(0f, bossFlash - dt);
                if (bossPhoneArt != null)
                    bossPhoneArt.color = Color.Lerp(bossPhoneBaseColor, Color.red, bossFlash / 0.18f);
            }
        }

        bossNextShot -= dt;
        if (bossNextShot <= 0f)
        {
            SpawnBossProjectile();
            float jitter = 1f + UnityEngine.Random.Range(-projectileIntervalRandom, projectileIntervalRandom);
            bossNextShot = Mathf.Max(0.2f, projectileInterval * jitter);
        }

        RectTransform field = course.parent as RectTransform;
        float halfView = field != null ? field.rect.width * 0.5f : 480f;
        float killLeft = -halfView - 300f;
        var projCorners = new Vector3[4];
        var obsCorners = new Vector3[4];
        for (int k = bossProjectiles.Count - 1; k >= 0; k--)
        {
            BossProjectile p = bossProjectiles[k];
            p.rect.anchoredPosition += new Vector2(-projectileSpeed, -projectileFallSpeed) * dt;
            if (p.rect.anchoredPosition.x < killLeft || p.rect.anchoredPosition.y < -halfView)
            {
                Destroy(p.rect.gameObject);
                bossProjectiles.RemoveAt(k);
                continue;
            }
            // 弹幕只有真正与主角身体框重叠才算命中（不套用路障「没跳就算撞」的规则）
            if (!OverlapsRunnerBody(p.rect, hitMin, hitMax, projCorners, projectileHitInset))
            {
                // 没撞到角色时，撞到障碍物身体直接结算消失（不计碰撞）
                if (HitObstacleBody(p.rect, obstacles, projCorners, obsCorners))
                {
                    Destroy(p.rect.gameObject);
                    bossProjectiles.RemoveAt(k);
                }
                continue;
            }
            collisions = RegisterHit(p.image, bump, collisions);
            Destroy(p.rect.gameObject);
            bossProjectiles.RemoveAt(k);
        }
        return collisions;
    }

    private void SpawnBossProjectile()
    {
        if (bossProjectileSprites == null || bossProjectileSprites.Length == 0)
            return;
        RectTransform field = bossPhone != null ? bossPhone.parent as RectTransform
            : (course != null ? course.parent as RectTransform : null);
        if (field == null)
            return;

        Sprite sprite = bossProjectileSprites[bossShotIndex % bossProjectileSprites.Length];
        bossShotIndex++;
        if (sprite == null)
            return;

        var go = new GameObject("Boss urge " + bossShotIndex, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(field, false);
        go.transform.SetSiblingIndex(runner.GetSiblingIndex() + 1);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = Color.white;
        image.enabled = true;
        image.raycastTarget = false;

        float aspect = sprite.rect.height > 0f ? sprite.rect.width / sprite.rect.height : 1f;
        rect.sizeDelta = new Vector2(projectileHeight * aspect, projectileHeight);
        Vector2 origin = bossPhone != null
            ? bossPhone.anchoredPosition + new Vector2(-40f, -30f)
            : new Vector2(field.rect.width * 0.35f, 100f);
        rect.anchoredPosition = origin;
        bossProjectiles.Add(new BossProjectile { rect = rect, image = image });
    }

    private void HitBoss()
    {
        if (!enableBoss || !bossActive || bossDefeated)
            return;
        float multiplier = (RaccoonGameState.PurchasedDecorations &
            RaccoonGameState.OfficeDecorations.Book) != 0 ? bookDamageMultiplier : 1f;
        bossHealth = Mathf.Max(0f, bossHealth - bossDamage * multiplier);
        bossFlash = 0.18f;
        EnsureAudioSources();
        if (audioSource != null)
            audioSource.PlayOneShot(Cue(bossHitSound, "Boss hit", 660, 0.12f), bossHitVolume);
        UpdateBossBar();
        if (bossHealth <= 0f)
            DefeatBoss();
    }

    private void UpdateBossBar()
    {
        if (bossHealthBar != null)
            bossHealthBar.normalizedValue = bossMaxHealth > 0f
                ? Mathf.Clamp01(bossHealth / bossMaxHealth) : 0f;
        if (bossHealthText != null)
            bossHealthText.text = "BOSS 血量 " + Mathf.CeilToInt(bossHealth) + " / " + Mathf.CeilToInt(bossMaxHealth);
    }

    private void DefeatBoss()
    {
        bossDefeated = true;
        bossActive = false;
        ClearBossProjectiles();
        if (bossPhone != null) bossPhone.gameObject.SetActive(false);
        SetBossAimVisible(false);
        if (bossHealthBar != null) bossHealthBar.gameObject.SetActive(false);
        if (bossHealthText != null)
        {
            bossHealthText.text = "BOSS 击落！冲进地铁站！";
            bossHealthText.gameObject.SetActive(true);
            StartCoroutine(HideDefeatNotice());
        }
        if (instructions != null) instructions.text = "击落电话，冲进地铁站！";
    }

    private IEnumerator HideDefeatNotice()
    {
        yield return new WaitForSecondsRealtime(1.2f);
        if (bossHealthText != null) bossHealthText.gameObject.SetActive(false);
    }

    private static bool IsSlideObstacle(string name)
    {
        return name == "langan" || name == "stop" || name == "wurenji" || name == "yi";
    }

    /// <summary>True when the obstacle is either missed entirely or correctly dodged.</summary>
    private static bool Dodged(RectTransform obstacle, Vector3 hitMin, Vector3 hitMax,
        bool sliding, float jumpLeft, bool requiresSlide, Vector3[] corners)
    {
        obstacle.GetWorldCorners(corners);
        float left = Mathf.Lerp(corners[0].x, corners[2].x, 0.2f);
        float right = Mathf.Lerp(corners[0].x, corners[2].x, 0.8f);
        if (hitMin.x >= right || hitMax.x <= left)
            return true;
        float clearance = Mathf.Lerp(corners[0].y, corners[2].y, 0.75f);
        return requiresSlide ? sliding : jumpLeft > 0f && hitMin.y >= clearance;
    }

    private int RegisterHit(Image art, AudioClip bump, int collisions)
    {
        collisions++;
        collisionCount.text = collisions.ToString();
        audioSource.PlayOneShot(bump, 0.65f);
        Color color = art.color;
        color.a = 0.5f;
        art.color = color;
        return collisions;
    }

    private float CourseSpaceX(Image art)
    {
        Vector3 world = obstacleRoot.TransformPoint(art.rectTransform.localPosition);
        return course.parent.InverseTransformPoint(world).x;
    }

    private void ShiftObstacleCourseX(Image art, float delta)
    {
        Vector3 world = course.parent.TransformPoint(new Vector3(CourseSpaceX(art) + delta, 0f));
        Vector3 local = obstacleRoot.InverseTransformPoint(world);
        Vector3 position = art.rectTransform.localPosition;
        position.x = local.x;
        art.rectTransform.localPosition = position;
    }

    /// <summary>
    /// 把跑出左侧视口的障碍物整体右移一个循环段，保证 BOSS 战与全程跑动中障碍物不断档。
    /// 同时恢复碰撞标记与透明度，回收后可再次正常判定。
    /// </summary>
    private void RecycleObstacles(Image[] obstacles, bool[] touched, float killLeft,
        float parentScale, float halfView, float distance, float clearStartDistance)
    {
        float span = Mathf.Max(600f, obstacleLoopSpan);
        for (int i = 0; i < obstacles.Length; i++)
        {
            Image art = obstacles[i];
            if (art == null || !art.gameObject.activeSelf)
                continue;
            float halfWidth = HorizontalWidth(art, parentScale) * 0.5f;
            if (CourseSpaceX(art) + halfWidth >= killLeft)
                continue;
            // 回收发生时障碍已滑到左侧视口外，不能直接拿当前 CourseSpaceX 和终点坐标比。
            // 右移 span 后，它的左边缘完全滑出左侧视口时对应的绝对赛程为：
            if (obstacleFinishClearDistance > 0f)
            {
                float lastVisibleDistance = distance + CourseSpaceX(art) + span
                    - halfWidth + halfView;
                if (lastVisibleDistance >= clearStartDistance)
                {
                    art.gameObject.SetActive(false);
                    touched[i] = true;
                    continue;
                }
            }
            ShiftObstacleCourseX(art, span);
            touched[i] = false;
            Color color = art.color;
            if (color.a < 1f)
            {
                color.a = 1f;
                art.color = color;
            }
        }
    }

    private void PlaceObstacles(Image[] order, float startX, float entranceX, float finishClearCourseX)
    {
        // 手动模式：保留 zhangai 下每个障碍物在场景里填的 Pos X / Pos Y，只做一次缩放换算省略
        if (manualObstacleLayout)
            return;

        bool looping = obstacleLoopSpan > 0f;
        const float endBuffer = 750f;
        float courseStart = startX + (looping ? obstacleStartBuffer : 900f);
        float courseLength = looping ? obstacleLoopSpan : entranceX - endBuffer - courseStart;
        if (obstacleFinishClearDistance > 0f)
            courseLength = Mathf.Min(courseLength, finishClearCourseX - courseStart);
        int n = order.Length;

        // Widths and gaps are all measured in course.parent local units — the same
        // space the x positions are computed in — so the no-overlap math is exact.
        float parentScale = Mathf.Max(0.0001f, Mathf.Abs(course.parent.lossyScale.x));
        float[] widths = new float[n];
        for (int i = 0; i < n; i++)
            widths[i] = HorizontalWidth(order[i], parentScale);
        // Shortest first, longest last; Array.Sort keeps the Image[] in sync.
        System.Array.Sort(widths, order);

        float totalWidth = 0f;
        foreach (float w in widths)
            totalWidth += w;

        // Uniform spacing: every neighbouring gap is identical, so the front of the
        // course is no longer sparse. The pack still fills the course exactly — no
        // overlap, and the last obstacle ends right at courseEnd.
        float availableGap = Mathf.Max(0f, courseLength - totalWidth);
        float evenGap = n > 1 ? availableGap / (n - 1) : 0f;
        // obstacleMinGap stays as a safety floor for when obstacles barely fit.
        float minGap = n > 1 ? Mathf.Min(obstacleMinGap, evenGap) : 0f;
        evenGap = Mathf.Max(evenGap, minGap);

        // Pack left to right: cursor is the left edge of the next obstacle.
        float cursor = courseStart;
        for (int i = 0; i < n; i++)
        {
            if (i > 0)
                cursor += evenGap;
            RectTransform obstacle = order[i].rectTransform;
            // localPosition is the pivot position, so offset by pivot.x to pin the left edge.
            float x = cursor + widths[i] * obstacle.pivot.x;
            Vector3 position = obstacle.localPosition;
            position.x = obstacleRoot.InverseTransformPoint(course.parent.TransformPoint(new Vector3(x, 0f))).x;
            obstacle.localPosition = position;
            cursor += widths[i];
        }
    }

    private static float HorizontalWidth(Image image, float parentScale)
    {
        if (image == null)
            return 0f;
        RectTransform rect = image.rectTransform;
        float scale = Mathf.Abs(rect.lossyScale.x) / parentScale;
        float width = rect.rect.width * scale;
        return width > 0f ? width : (image.sprite != null ? image.sprite.rect.width * scale : 0f);
    }

    private void SetRunnerFrame(Sprite sprite, float height, Vector2 offset = default)
    {
        runnerArt.sprite = sprite;
        runnerArt.rectTransform.anchoredPosition = offset;
        runnerArt.rectTransform.sizeDelta = new Vector2(height * sprite.rect.width / sprite.rect.height, height);
    }

    private void AnimateRunner(bool running, float runTime, float jumpLeft, float jumpDuration,
        float slideLeft, float slideDuration)
    {
        if (jumpLeft > 0f)
        {
            float phase = 1f - jumpLeft / jumpDuration;
            int frame = phase < 0.12f ? 0 : phase < 0.27f ? 1 : phase < 0.57f ? 2 : phase < 0.84f ? 3 : 4;
            SetRunnerFrame(jumpFrames[frame], jumpHeights[frame]);
        }
        else if (slideLeft > 0f)
        {
            float phase = 1f - slideLeft / slideDuration;
            int frame = phase < 0.24f ? 0 : phase < 0.82f ? 1 : 2;
            SetRunnerFrame(slideFrames[frame], slideHeights[frame]);
        }
        else if (running)
        {
            int frame = Mathf.FloorToInt(runTime * runFps) % runFrames.Length;
            SetRunnerFrame(runFrames[frame], runFrameHeights[frame], runFrameOffsets[frame]);
        }
        else
        {
            SetRunnerFrame(idleFrame, 108f);
        }
    }

    private AudioClip BuildRunBeat()
    {
        const int rate = 16000;
        const int beatSamples = 6400;
        var samples = new float[beatSamples * 8];
        for (int beat = 0; beat < 8; beat++)
        {
            float pitch = beat % 4 == 0 ? 95f : 156f;
            for (int i = 0; i < 1700; i++)
            {
                float t = i / (float)rate;
                samples[beat * beatSamples + i] = 0.16f * Mathf.Sin(2f * Mathf.PI * pitch * t) *
                    Mathf.Sin(Mathf.PI * i / 1700f);
            }
        }
        var clip = AudioClip.Create("Temporary commute beat", samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        temporaryAudio.Add(clip);
        return clip;
    }

    public void GoToPlatform() => SceneManager.LoadScene(RaccoonGameState.IsDayTwoScene ? "SubwayPlatform day2" : "SubwayPlatform");
}
