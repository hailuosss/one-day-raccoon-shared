using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class SubwayPlatformManager : RaccoonScene
{
    [SerializeField] private Text[] labels;
    [SerializeField] private GameObject introPage, stationBackdrop, progressOverlay;
    [SerializeField] private Text introDialogue;
    [Header("开场文案（早餐后进入地铁时逐字显示）")]
    [Tooltip("按顺序逐句显示；可随意增删。清空数组则回退到脚本内置默认文案")]
    [SerializeField, TextArea(1, 4)] private string[] 开场文案 =
    {
        "挤挤挤挤挤——别挤啦别挤啦——先下后上先下后上——",
        "刺耳的刹车声、人群的嘈杂声和车站的播报声，听上去就像回到家一样亲切。",
        "抓准时机，趁着人流稀疏，按下空格奋力挤上地铁"
    };
    [Tooltip("黑幕每字间隔（秒）；越大越慢，默认 0.055 ≈ 18 字/秒，每句打完点击 play_button 才进入下一句")]
    [SerializeField, Min(0.01f)] private float introCharDelay = 0.055f;
    [SerializeField] private Button introPlay;
    [SerializeField] private GameObject passengerDialoguePage, passengerJia, passengerYi;
    [SerializeField] private Text passengerDialogue, passengerName;
    [SerializeField] private Button passengerNext;
    [Header("对话衔接（day2 / day3 勾选后跳过路人甲乙对话）")]
    [Tooltip("勾选后：开场文案结束点按钮，直接进入挤地铁；不勾选则保留原来的路人甲乙对话")]
    [SerializeField] private bool 跳过乘客对话 = false;
    [Tooltip("勾选后：进入场景直接跳到对话页，不播放黑幕开场文案与按钮（第三天音像店后使用）")]
    [SerializeField] private bool 跳过开场黑幕 = false;
    [Header("对话台词与立绘（第三天单人独白使用）")]
    [Tooltip("逐句显示，点按钮进入下一句；留空则沿用内置路人甲乙 6 句台词")]
    [SerializeField] private string[] 乘客对话台词 = Array.Empty<string>();
    [Tooltip("单人对话立绘：填了就隐藏路人甲乙，固定显示这张立绘（第三天填音像店主角 me.png）")]
    [SerializeField] private Image dialoguePortrait;
    [Tooltip("是否显示「路人甲：/路人乙：」名字标签；主角独白时取消勾选")]
    [SerializeField] private bool showPassengerName = true;
    [Tooltip("隐藏名字标签时，对话正文相对原位的偏移（可手动微调）")]
    [SerializeField] private Vector2 noNameTextOffset = new Vector2(0f, 35f);
    [Tooltip("勾选后：最后一句也要点击按钮才进入挤地铁，即全部台词都需点击推进")]
    [SerializeField] private bool 最后一句也需点击 = false;
    private int passengerLineIndex;
    private Vector2 dialogueBasePos;
    private bool introClickPending;
    private bool introAdvancePending;
    private int introLineIndex;
    private int introLineCount;
    [SerializeField] private AudioSource audioSource, musicSource;
    [SerializeField] private AudioClip doorSound, jumpSound, slideSound, bumpSound, trainSound, music;
    [Header("地铁音效槽位 (均可在 Inspector 手动更换与调音量)")]
    [Tooltip("进入场景、开场游戏提示出现时播放的音效（填【地铁播报】）")]
    [SerializeField] private AudioClip announcementCue;
    [Tooltip("【地铁播报】播放音量")]
    [SerializeField, Range(0f, 1f)] private float announcementVolume = 1f;
    [Tooltip("最后一句对话（呸呸呸乌鸦嘴）显示出来时播放的音效（填【地铁】）")]
    [SerializeField] private AudioClip trainArrivalCue;
    [Tooltip("【地铁】播放音量")]
    [SerializeField, Range(0f, 1f)] private float trainArrivalVolume = 1f;
    [Tooltip("挤地铁阶段按空格挤动时播放的音效（填【挤】）")]
    [SerializeField] private AudioClip squeezeCue;
    [Tooltip("【挤】播放音量")]
    [SerializeField, Range(0f, 1f)] private float squeezeVolume = 0.8f;
    [Tooltip("进入场景即循环播放的人群嘈杂环境音（填【人群嘈杂】），全程持续")]
    [SerializeField] private AudioClip crowdNoise;
    [Tooltip("【人群嘈杂】播放音量")]
    [SerializeField, Range(0f, 1f)] private float crowdNoiseVolume = 0.5f;
    private AudioSource crowdSource;
    [Tooltip("玩家开始操作（挤地铁）时才播放的音效组；每条可单独设延迟/遍数/间隔/随机/音量")]
    [SerializeField] private ConfiguredSound[] boardingSounds = System.Array.Empty<ConfiguredSound>();
    private Coroutine[] boardingSoundRoutines;
    [Header("星级结算音效槽位 (分别对应 0/1/2/3 星，可手动区分)")]
    [SerializeField] private AudioClip star3Sound, star2Sound, star1Sound, star0Sound;
    [Tooltip("星级音效播放音量")]
    [SerializeField, Range(0f, 1f)] private float starSoundVolume = 1f;
    [SerializeField] private RectTransform train, leftDoor, rightDoor, walk2;
    [SerializeField, Min(0f)] private float walkSpeed = 110f;
    private bool boardingInProgress;
    [SerializeField] private GameObject boardingResult;
    [SerializeField] private Slider flowBar, progressBar;
    [SerializeField] private Text boardingSteps, boardingTime;
    [SerializeField] private Image timingFeedback;
    [SerializeField] private Sprite[] boardingFeedback;
    private readonly Image[] feedbackLayers = new Image[4];
    [SerializeField] private Image flowFill;
    [Header("=== 人流拥挤曲线（本场景单独可调，改这里只影响当前这一天）===")]
    [Tooltip("人流密度曲线：值越高越拥挤，值低于稀疏线时按空格才能挤上地铁。每个场景各存一份，改 day2 不会影响 day3")]
    [SerializeField] private AnimationCurve passengerFlow;
    [Tooltip("稀疏线 = 能挤上车的拥挤程度上限：曲线值 ≤ 稀疏线时按空格能挤，> 稀疏线时按空格反而掉进度。0=只有最低点算稀疏，1=全程算稀疏；按比例随曲线起伏自动换算，不勾选【手动指定稀疏线】时生效")]
    [SerializeField, Range(0f, 1f)] private float clearThreshold = 0.43f;
    [Tooltip("勾选后直接用下方的固定值作为稀疏线，不再跟随曲线自动换算；不勾选则保持自动模式")]
    [SerializeField] private bool manualClearLine = false;
    [Tooltip("手动稀疏线：直接把『能挤上车的上限』固定成这个值。曲线值 ≤ 此值时按空格能挤，> 此值时按空格掉进度；对应曲线纵轴 0~1，运行时改立即生效")]
    [SerializeField, Range(0f, 1f)] private float manualClearLineValue = 0.43f;
    private float cachedFlowMin = 0f, cachedFlowMax = 1f;

    [Header("=== 第二天：随机人群遮挡（仅 day2 场景开启）===")]
    [Tooltip("勾选后，倒计时内会随机弹出人群图片；出现时挤动上限临时降低，必须鼠标拖走才恢复。仅第二天开启")]
    [SerializeField] private bool useCrowdBlock = false;
    [Tooltip("人群图片（直接用挤地铁场景里现成的人群剪影，如 wait1/wait2/walk1/walk2）。多张会随机挑一张")]
    [SerializeField] private Sprite[] crowdBlockSprites;
    [Tooltip("倒计时内出现的次数范围（最少～最多次，随机取一个整数）")]
    [SerializeField] private Vector2Int crowdBlockCount = new Vector2Int(5, 6);
    [Tooltip("首次出现的大致时间点（秒，占倒计时比例 0~1）。0.1 = 倒计时进行 10% 时可能首次出现")]
    [SerializeField, Range(0f, 1f)] private float crowdBlockFirstRatio = 0.12f;
    [Tooltip("相邻两次出现的最小间隔（秒），避免扎堆")]
    [SerializeField, Min(0f)] private float crowdBlockMinGap = 1.5f;
    [Tooltip("人群出现时，挤动条能被空格顶到的上限（0.9 = 只能挤到 90%）。拖走后恢复 100%")]
    [SerializeField, Range(0f, 1f)] private float crowdBlockProgressCap = 0.9f;
    [Tooltip("人群图片相对进度面板的位置偏移（可手动挪到不挡进度条的地方）")]
    [SerializeField] private Vector2 crowdBlockPosition = new Vector2(0f, 0f);
    [Tooltip("人群图片大小")]
    [SerializeField] private Vector2 crowdBlockSize = new Vector2(424f, 407f);
    [Tooltip("同时出现多个人群时，相邻两张之间的水平间隙（像素）；会左右对称排开，不重叠")]
    [SerializeField, Min(0f)] private float 人群并排间隙 = 12f;
    [Tooltip("人群剪影描边颜色（默认白色）")]
    [SerializeField] private Color crowdBlockOutlineColor = Color.white;
    [Tooltip("人群剪影描边粗细（像素）")]
    [SerializeField] private Vector2 crowdBlockOutlineDistance = new Vector2(3f, -3f);
    [Tooltip("进度条右端被锁区间的灰色（表示上限以下按空格也到不了）")]
    [SerializeField] private Color crowdBlockLockColor = new Color(0.55f, 0.55f, 0.55f, 0.9f);
    [Tooltip("人群出现时播放的音效（可留空）")]
    [SerializeField] private AudioClip crowdBlockSound;
    [SerializeField, Range(0f, 1f)] private float crowdBlockSoundVolume = 0.8f;

    [Header("=== 挤地铁手感（一般不用改）===")]
    [Tooltip("稀疏时按一次空格，挤动条增加的比例（占整条 0~1）；0.1 = 每次加 10%")]
    [SerializeField, Range(0f, 1f)] private float clearGain = 0.1f;
    [Tooltip("人流密集时按一次空格，挤动条减少的比例（占整条 0~1）；0.1 = 每次掉 10%")]
    [SerializeField, Range(0f, 1f)] private float crowdPenalty = 0.1f;
    [Tooltip("两次有效挤动之间的最小间隔（秒）；想按得更快就调小，填 0 = 取消限制（每帧最多一次）")]
    [SerializeField, Min(0f)] private float minPressInterval = 0.32f;
    [SerializeField, Min(2f)] private float boardingSeconds = 15f;
    [Header("挤上车星级时间点 (占时限 boardingSeconds 的比例，越早星级越高)")]
    [Tooltip("在时限的 60% 时间点前挤上车 = 3 星")]
    [SerializeField, Range(0f, 1f)] private float star3TimeRatio = 0.6f;
    [Tooltip("在时限的 80% 时间点前挤上车 = 2 星")]
    [SerializeField, Range(0f, 1f)] private float star2TimeRatio = 0.8f;
    [Tooltip("在时限的 90% 时间点前挤上车 = 1 星；超过则 0 星")]
    [SerializeField, Range(0f, 1f)] private float star1TimeRatio = 0.9f;
    private readonly List<AudioClip> temporaryAudio = new();

    // 第二天人群遮挡运行时状态
    private readonly List<Image> crowdBlockers = new();
#pragma warning disable 0414
    private int crowdBlockSpawned;
#pragma warning restore 0414
    private float crowdBlockNextAt;
    private float crowdBlockCap = 1f;   // 当前挤动上限，正常 100%，被遮挡时降到 crowdBlockProgressCap
    private Image capLockOverlay;       // 进度条右端灰色锁区（cap~1 段）

    /// <summary>当前挤动条上限（0~1）。人群遮挡时降低，拖走后恢复。</summary>
    private float CurrentProgressCap => crowdBlockers.Count > 0 ? crowdBlockCap : 1f;

    /// <summary>场景引用意外丢失时，按对象名找回关键 HUD 文本，避免 Start 空引用报错。</summary>
    private void EnsureSceneReferences()
    {
        if (boardingSteps == null || boardingTime == null)
        {
            Text[] allTexts = FindObjectsOfType<Text>(true);
            for (int i = 0; i < allTexts.Length; i++)
            {
                Text t = allTexts[i];
                if (t == null) continue;
                if (boardingSteps == null && t.gameObject.name == "Boarding steps")
                    boardingSteps = t;
                if (boardingTime == null && t.gameObject.name == "Countdown")
                    boardingTime = t;
            }
        }
    }

    private void Start()
    {
        EnsureSceneReferences();
        ApplyPixelFont(labels);
        if (stationBackdrop != null) stationBackdrop.SetActive(false);
        if (progressOverlay != null) progressOverlay.SetActive(false);
        if (passengerDialoguePage != null) passengerDialoguePage.SetActive(false);
        if (passengerDialogue != null)
            dialogueBasePos = passengerDialogue.rectTransform.anchoredPosition;
        if (boardingSteps != null) boardingSteps.gameObject.SetActive(false);
        if (boardingTime != null) boardingTime.gameObject.SetActive(false);
        FindFeedbackLayers();
        ShowBoardingFeedback(-1);
        if (boardingResult != null) boardingResult.SetActive(false);
        // 进入场景即播放【地铁播报】与循环的人群嘈杂。
        if (announcementCue != null && audioSource != null)
            audioSource.PlayOneShot(announcementCue, announcementVolume);
        StartCrowdNoise();
        if (跳过开场黑幕)
        {
            if (introPage != null) introPage.SetActive(false);
            EnterPassengerDialogue();
        }
        else
        {
            if (introPage != null) introPage.SetActive(true);
            if (introPlay != null) introPlay.interactable = false;
            StartCoroutine(PlayIntro());
        }
        StartConfiguredSounds();
    }

    private void StartCrowdNoise()
    {
        if (crowdNoise == null)
            return;
        // 用独立音源循环播放环境音，避免与一次性音效抢占同一音源。
        crowdSource = gameObject.AddComponent<AudioSource>();
        crowdSource.playOnAwake = false;
        crowdSource.loop = true;
        crowdSource.clip = crowdNoise;
        crowdSource.volume = crowdNoiseVolume;
        crowdSource.Play();
    }

    private void OnDestroy()
    {
        if (crowdSource != null)
            Destroy(crowdSource);
        foreach (AudioClip clip in temporaryAudio)
            Destroy(clip);
    }

    private IEnumerator PlayIntro()
    {
        string[] lines = 开场文案 != null && 开场文案.Length > 0
            ? 开场文案
            : new[]
            {
                "挤挤挤挤挤——别挤啦别挤啦——先下后上先下后上——",
                "刺耳的刹车声、人群的嘈杂声和车站的播报声，听上去就像回到家一样亲切。",
                "抓准时机，趁着人流稀疏，按下空格奋力挤上地铁"
            };
        introClickPending = false;
        var characterDelay = new WaitForSecondsRealtime(introCharDelay);
        introLineCount = lines.Length;
        for (int i = 0; i < lines.Length; i++)
        {
            introLineIndex = i;
            string line = lines[i] ?? "";
            introDialogue.text = "";
            bool completedByClick = false;
            for (int length = 1; length <= line.Length; length++)
            {
                if (introClickPending)
                {
                    introDialogue.text = line;
                    completedByClick = true;
                    break;
                }
                introDialogue.text = line.Substring(0, length);
                yield return characterDelay;
            }
            if (!completedByClick) introDialogue.text = line;

            if (i < lines.Length - 1)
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

    public void EnterStation()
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
        EnterPassengerDialogue();
    }

    /// <summary>进入站台后：按配置决定直接进游戏，还是开始路人甲乙对话。</summary>
    private void EnterPassengerDialogue()
    {
        if (train != null) train.gameObject.SetActive(false);
        if (stationBackdrop != null) stationBackdrop.SetActive(true);

        if (跳过乘客对话)
        {
            // day2/day3：不要路人甲乙对话，地铁到站音效照常播，然后直接进游戏。
            if (trainArrivalCue != null && audioSource != null)
                audioSource.PlayOneShot(trainArrivalCue, trainArrivalVolume);
            StartCoroutine(EnterBoardingPhase());
            return;
        }

        if (passengerDialoguePage != null)
        {
            passengerDialoguePage.transform.SetAsLastSibling();
            passengerDialoguePage.SetActive(true);
        }
        StartCoroutine(PlayPassengerLine());
    }

    private static readonly string[] PassengerLines =
    {
        "哎，你看新闻没？说是今晚预计有颗陨石砸到咱们旁边的这片海里欸。",
        "我倒是没注意，不过能看到流星吗？",
        "说是天晴就能看见。要不要一起去看看？",
        "那要看是具体几点了，太晚的话明天上班就更起不来了...",
        "也不一定。要是今晚又加班，说不定咱俩到那会儿还没睡呢。",
        "你个乌鸦嘴快呸呸呸！算了车来了，后面再说，今天可不能再迟到了。"
    };

    private string[] ActivePassengerLines =>
        乘客对话台词 != null && 乘客对话台词.Length > 0 ? 乘客对话台词 : PassengerLines;

    public void NextPassengerLine()
    {
        if (!passengerDialoguePage.activeInHierarchy || !passengerNext.interactable)
            return;

        passengerNext.interactable = false;
        string[] lines = ActivePassengerLines;
        if (最后一句也需点击 && passengerLineIndex >= lines.Length - 1)
        {
            StartCoroutine(EnterBoardingPhase());
            return;
        }

        passengerLineIndex++;
        StartCoroutine(PlayPassengerLine());
    }

    private IEnumerator PlayPassengerLine()
    {
        if (passengerNext != null) passengerNext.interactable = false;
        string[] lines = ActivePassengerLines;
        passengerLineIndex = Mathf.Clamp(passengerLineIndex, 0, lines.Length - 1);
        bool isJia = passengerLineIndex % 2 == 0;

        if (dialoguePortrait != null)
        {
            if (dialoguePortrait.transform.parent != null)
                dialoguePortrait.transform.parent.gameObject.SetActive(true);
            dialoguePortrait.gameObject.SetActive(true);
            if (passengerJia != null && passengerJia != dialoguePortrait.gameObject)
                passengerJia.SetActive(false);
            if (passengerYi != null && passengerYi != dialoguePortrait.gameObject)
                passengerYi.SetActive(false);
        }
        else
        {
            if (passengerJia != null) passengerJia.SetActive(isJia);
            if (passengerYi != null) passengerYi.SetActive(!isJia);
        }

        if (passengerName != null)
        {
            passengerName.gameObject.SetActive(showPassengerName);
            if (showPassengerName)
                passengerName.text = isJia ? "路人甲：" : "路人乙：";
        }
        if (passengerDialogue != null)
            passengerDialogue.rectTransform.anchoredPosition =
                dialogueBasePos + (showPassengerName ? Vector2.zero : noNameTextOffset);

        string line = lines[passengerLineIndex];
        // 最后一句对话开始显示时播放【地铁】音效。
        if (passengerLineIndex == lines.Length - 1 && trainArrivalCue != null)
            audioSource.PlayOneShot(trainArrivalCue, trainArrivalVolume);
        var delay = new WaitForSecondsRealtime(0.045f);
        for (int length = 1; length <= line.Length; length++)
        {
            if (passengerDialogue != null)
                passengerDialogue.text = line.Substring(0, length);
            if (length < line.Length)
                yield return delay;
        }

        if (passengerLineIndex < lines.Length - 1 || 最后一句也需点击)
        {
            if (passengerNext != null) passengerNext.interactable = true;
            yield break;
        }

        yield return EnterBoardingPhase();
    }

    /// <summary>
    /// 不论是否经过路人对话，最后都走这里：关对话页 → 开进度面板 → 到站 → 挤地铁 → 开关车门。
    /// </summary>
    private IEnumerator EnterBoardingPhase()
    {
        EnsureSceneReferences();
        if (passengerDialoguePage != null) passengerDialoguePage.SetActive(false);
        if (progressOverlay != null) progressOverlay.SetActive(true);
        Vector2 closedLeft = leftDoor.anchoredPosition;
        Vector2 closedRight = rightDoor.anchoredPosition;
        yield return ArriveAtPlatform(closedLeft, closedRight);

        if (boardingSteps != null) boardingSteps.gameObject.SetActive(true);
        if (boardingTime != null) boardingTime.gameObject.SetActive(true);
        boardingInProgress = true;
        yield return BoardTrain();
        boardingInProgress = false;
        yield return MoveTrainDoors(closedLeft, closedRight, 100f, 0f);
    }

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

        if (!passengerDialoguePage.activeInHierarchy && !boardingInProgress)
            return;

        RectTransform backdrop = (RectTransform)walk2.parent;
        Vector2 position = walk2.anchoredPosition;
        float halfWidth = walk2.rect.width * Mathf.Abs(walk2.localScale.x) * 0.5f;
        float start = backdrop.rect.xMin - halfWidth;
        float end = backdrop.rect.xMax + halfWidth;
        position.x = start + Mathf.Repeat(position.x - start + walkSpeed * Time.unscaledDeltaTime, end - start);
        walk2.anchoredPosition = position;
    }

    private AudioClip Cue(AudioClip clip, string name, int pitch, float duration)
    {
        if (clip != null)
            return clip;
        clip = RaccoonScene.BuildTone(name, pitch, duration, false);
        temporaryAudio.Add(clip);
        return clip;
    }

    private IEnumerator ArriveAtPlatform(Vector2 closedLeft, Vector2 closedRight)
    {
        float y = train.anchoredPosition.y;
        Vector2 start = new Vector2(1162f, y);
        Vector2 parked = new Vector2(-144f, y);
        train.anchoredPosition = start;
        train.gameObject.SetActive(true);
        audioSource.PlayOneShot(Cue(trainSound, "Train arrival", 80, 1.8f), 0.65f);
        yield return Animate(1.9f, progress =>
            train.anchoredPosition = Vector2.LerpUnclamped(start, parked, progress));

        yield return new WaitForSecondsRealtime(2f);
        yield return MoveTrainDoors(closedLeft, closedRight, 0f, 100f);
    }

    private IEnumerator MoveTrainDoors(Vector2 left, Vector2 right, float from, float to)
    {
        const float duration = 0.58f;
        for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
        {
            float offset = Mathf.SmoothStep(from, to, time / duration);
            leftDoor.anchoredPosition = left + Vector2.left * offset;
            rightDoor.anchoredPosition = right + Vector2.right * offset;
            yield return null;
        }
        leftDoor.anchoredPosition = left + Vector2.left * to;
        rightDoor.anchoredPosition = right + Vector2.right * to;
    }

    private void FindFeedbackLayers()
    {
        foreach (Image image in stationBackdrop.transform.parent.GetComponentsInChildren<Image>(true))
        {
            string layerName = image.gameObject.name.Replace(" ", "");
            for (int i = 0; i < feedbackLayers.Length; i++)
                if (string.Equals(layerName, $"Timingfeedback{i + 1}", StringComparison.OrdinalIgnoreCase))
                    feedbackLayers[i] = image;
        }
    }

    private void ShowBoardingFeedback(int index)
    {
        Image selected = index >= 0 ? feedbackLayers[index] : null;
        foreach (Image layer in feedbackLayers)
            if (layer != null && layer != timingFeedback)
                layer.gameObject.SetActive(layer == selected);

        if (timingFeedback == null)
            return;

        bool useFallback = index >= 0 && selected == null;
        timingFeedback.enabled = selected == timingFeedback || useFallback;
        if (useFallback)
            timingFeedback.sprite = boardingFeedback[index];
    }

    /// <summary>
    /// Current sparse-line value. Manual mode takes the editable absolute value;
    /// automatic mode maps clearThreshold onto the curve's sampled range.
    /// Resolved every frame so Inspector edits apply while the game is running.
    /// </summary>
    private float ResolveClearLine()
    {
        return manualClearLine
            ? manualClearLineValue
            : Mathf.Lerp(cachedFlowMin, cachedFlowMax, clearThreshold);
    }

    /// <summary>在挤地铁开始时安排本局人群遮挡的出现计划。</summary>
    private void PrepareCrowdBlocks()
    {
        crowdBlockSpawned = 0;
        crowdBlockCap = 1f;
        foreach (Image image in crowdBlockers)
            if (image != null)
                Destroy(image.gameObject);
        crowdBlockers.Clear();
        if (!useCrowdBlock)
            return;
        int min = Mathf.Min(crowdBlockCount.x, crowdBlockCount.y);
        int max = Mathf.Max(crowdBlockCount.x, crowdBlockCount.y);
        // 记录本局要出现的次数和大致时间点，实际出现后再删除对应计划。
        crowdBlockPlan.Clear();
        int count = UnityEngine.Random.Range(min, max + 1);
        float cursor = boardingSeconds * crowdBlockFirstRatio;
        for (int i = 0; i < count; i++)
        {
            crowdBlockPlan.Add(Mathf.Clamp(cursor, 0f, boardingSeconds * 0.95f));
            cursor += UnityEngine.Random.Range(crowdBlockMinGap, crowdBlockMinGap + boardingSeconds / Mathf.Max(1f, count));
        }
    }

    private readonly List<float> crowdBlockPlan = new();

    /// <summary>倒计时推进到计划时间点时，弹出一张可拖拽的人群图片。</summary>
    private void UpdateCrowdBlocks(float elapsed)
    {
        if (!useCrowdBlock || crowdBlockPlan.Count == 0)
            return;
        // 到点且场上遮挡较少时生成一个，避免同一时间堆太多张。
        if (elapsed >= crowdBlockPlan[0] && crowdBlockers.Count < 2)
        {
            crowdBlockPlan.RemoveAt(0);
            SpawnCrowdBlock();
        }
        // 超过时间点很久仍未触发（例如场上遮挡已满）则丢弃该计划，避免结束后集中爆发。
        while (crowdBlockPlan.Count > 0 && elapsed > crowdBlockPlan[0] + 3f)
            crowdBlockPlan.RemoveAt(0);
    }

    private void SpawnCrowdBlock()
    {
        Sprite sprite = null;
        if (crowdBlockSprites != null && crowdBlockSprites.Length > 0)
            sprite = crowdBlockSprites[UnityEngine.Random.Range(0, crowdBlockSprites.Length)];

        RectTransform parent = progressOverlay != null ? progressOverlay.transform as RectTransform : null;
        if (parent == null)
            return;

        GameObject go = new GameObject("Crowd block", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = crowdBlockPosition;
        rect.sizeDelta = crowdBlockSize;
        // 插队人群置顶：盖住进度条、反馈图、wait1 等所有画面元素。
        rect.SetAsLastSibling();

        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = Color.white;
        image.raycastTarget = true;
        // 白色描边，让剪影从背景里凸显。
        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = crowdBlockOutlineColor;
        outline.effectDistance = crowdBlockOutlineDistance;
        outline.useGraphicAlpha = true;
        crowdBlockers.Add(image);
        LayoutCrowdBlocks();   // 两张及以上左右排开，避免重叠

        // 出现时降低挤动上限；场上最后一张被拖走后恢复 100%。
        crowdBlockCap = crowdBlockProgressCap;
        UpdateCapLock();
        if (crowdBlockSound != null)
            audioSource.PlayOneShot(crowdBlockSound, crowdBlockSoundVolume);

        MakeDraggable(image);
    }

    /// <summary>
    /// 把场上所有插队人群左右对称排开：中心是 crowdBlockPosition，
    /// 相邻两张间距 = 图片宽度 + 人群并排间隙，保证不重叠。
    /// </summary>
    private void LayoutCrowdBlocks()
    {
        int count = crowdBlockers.Count;
        if (count == 0)
            return;

        float step = crowdBlockSize.x + 人群并排间隙;
        float startX = crowdBlockPosition.x - step * (count - 1) * 0.5f;
        for (int i = 0; i < count; i++)
        {
            if (crowdBlockers[i] == null)
                continue;
            RectTransform rect = crowdBlockers[i].rectTransform;
            Vector2 pos = rect.anchoredPosition;
            pos.x = startX + step * i;
            pos.y = crowdBlockPosition.y;
            rect.anchoredPosition = pos;
        }
    }

    /// <summary>给人群图片挂拖拽：鼠标拖动它，拖走足够远即移除并恢复上限。</summary>
    private void MakeDraggable(Image image)
    {
        EventTrigger trigger = image.gameObject.AddComponent<EventTrigger>();
        Vector2 offset = Vector2.zero;
        RectTransform rect = image.rectTransform;

        var begin = new EventTrigger.Entry { eventID = EventTriggerType.BeginDrag };
        begin.callback.AddListener(data =>
        {
            var pointer = (PointerEventData)data;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rect.parent as RectTransform, pointer.position, pointer.pressEventCamera, out Vector2 local);
            offset = rect.anchoredPosition - local;
            rect.SetAsLastSibling();   // 拖哪张哪张在最上层
        });
        trigger.triggers.Add(begin);

        var drag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
        drag.callback.AddListener(data =>
        {
            var pointer = (PointerEventData)data;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rect.parent as RectTransform, pointer.position, pointer.pressEventCamera, out Vector2 local);
            rect.anchoredPosition = local + offset;
        });
        trigger.triggers.Add(drag);

        var end = new EventTrigger.Entry { eventID = EventTriggerType.EndDrag };
        end.callback.AddListener(_ =>
        {
            // 拖离原位一定距离才算"拖走"；轻点不移除。
            if (Vector2.Distance(rect.anchoredPosition, crowdBlockPosition) < crowdBlockSize.x * 0.35f)
                return;
            crowdBlockers.Remove(image);
            Destroy(image.gameObject);
            if (crowdBlockers.Count == 0)
            {
                crowdBlockCap = 1f;   // 恢复原先上限
                UpdateCapLock();      // 灰色锁区随之隐藏
            }
            else
            {
                LayoutCrowdBlocks();  // 剩下的人重新左右排开
            }
        });
        trigger.triggers.Add(end);
    }

    /// <summary>
    /// 在进度条右端盖一层灰色，标出"上限以下按空格也到不了"的区间。
    /// 灰色从 cap 覆盖到 1：cap=0.9 时占最右 10%，玩家进度最多停在灰色左端。
    /// 上限恢复 100% 时隐藏。
    /// </summary>
    private void UpdateCapLock()
    {
        if (!useCrowdBlock || progressBar == null)
            return;
        if (capLockOverlay == null)
        {
            GameObject go = new GameObject("Cap lock", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(progressBar.transform, false);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            capLockOverlay = go.GetComponent<Image>();
            capLockOverlay.color = crowdBlockLockColor;
            capLockOverlay.raycastTarget = false;
            capLockOverlay.transform.SetAsLastSibling();  // 盖在填充条之上
        }
        float cap = CurrentProgressCap;
        RectTransform lockRect = capLockOverlay.rectTransform;
        lockRect.anchorMin = new Vector2(cap, 0f);
        lockRect.anchorMax = new Vector2(1f, 1f);
        capLockOverlay.enabled = cap < 0.999f;
    }

    private void ClearCrowdBlocks()
    {
        foreach (Image image in crowdBlockers)
            if (image != null)
                Destroy(image.gameObject);
        crowdBlockers.Clear();
        crowdBlockPlan.Clear();
        crowdBlockCap = 1f;
        UpdateCapLock();
        if (capLockOverlay != null)
            Destroy(capLockOverlay.gameObject);
        capLockOverlay = null;
    }

    private IEnumerator BoardTrain()
    {
        // 进度用归一化比例 0~1；每次挤动的增减量都可在 Inspector 手动调整。
        PrepareCrowdBlocks();
        float progress = 0f;
        float boardedAt = -1f;   // 挤上车（进度满）时的用时比例，<0 表示没挤上车
        float start = Time.unscaledTime;
        float lastPress = float.NegativeInfinity;
        var push = Cue(null, "Boarding step", 340, 0.16f);
        var blocked = Cue(null, "Crowd collision", 125, 0.20f);
        // 采样人流曲线，按实际起伏换算出"稀疏线"：无论曲线整体高低或被怎么调整，
        // 都按比例留出可按空格的窗口，避免绝对阈值导致永远拥挤、进度卡在 0。
        cachedFlowMin = 0f;
        cachedFlowMax = 1f;
        if (passengerFlow != null)
        {
            cachedFlowMin = float.MaxValue;
            cachedFlowMax = float.MinValue;
            const int samples = 128;
            for (int i = 0; i <= samples; i++)
            {
                float sample = Mathf.Clamp01(passengerFlow.Evaluate((float)i / samples));
                cachedFlowMin = Mathf.Min(cachedFlowMin, sample);
                cachedFlowMax = Mathf.Max(cachedFlowMax, sample);
            }
        }
        // 玩家一进入可操作阶段，启动手动配置的场景音效组。
        boardingSoundRoutines = StartSoundGroup(boardingSounds);
        var clearColor = new Color32(99, 148, 120, 255);
        var busyColor = new Color32(176, 101, 81, 255);
        boardingSteps.text = "0";
        if (progressBar != null)
            progressBar.normalizedValue = 0f;
        ShowBoardingFeedback(2);
        while (progress < 1f)
        {
            float elapsed = Time.unscaledTime - start;
            float remaining = Mathf.Max(0f, boardingSeconds - elapsed);
            boardingTime.text = $"00 : {Mathf.CeilToInt(remaining):00}";
            if (remaining <= 0f)
                break;

            // 第二天：按倒计时随机弹出人群，出现时压低挤动上限。
            UpdateCrowdBlocks(elapsed);

            float flow = passengerFlow != null
                ? Mathf.Clamp01(passengerFlow.Evaluate(elapsed / boardingSeconds))
                : 0f;
            bool clear = flow <= ResolveClearLine();
            flowBar.normalizedValue = flow;
            flowFill.color = clear ? clearColor : busyColor;
            if (Input.GetKeyDown(KeyCode.Space) && elapsed - lastPress >= minPressInterval)
            {
                lastPress = elapsed;
                // 稀疏时按 clearGain 增加；人流密集时按 crowdPenalty 倒扣挤动条。
                // 上限受人群遮挡影响：有人群挡着时最多顶到 crowdBlockProgressCap（如 90%）。
                progress = Mathf.Clamp(progress + (clear ? clearGain : -crowdPenalty), 0f, CurrentProgressCap);
                if (progress >= 1f && boardedAt < 0f)
                    boardedAt = elapsed / boardingSeconds;
                if (progressBar != null)
                    progressBar.normalizedValue = progress;
                boardingSteps.text = Mathf.RoundToInt(progress * 100f).ToString();
                ShowBoardingFeedback(clear ? 0 : 1);
                // 只要按空格就播放【挤】音效，不再只在 clear 时播放。
                if (squeezeCue != null)
                    audioSource.PlayOneShot(squeezeCue, squeezeVolume);
                else
                    audioSource.PlayOneShot(clear ? push : blocked, 0.55f);
            }
            else if (elapsed - lastPress >= 0.7f)
            {
                ShowBoardingFeedback(clear ? 3 : 2);
            }
            yield return null;
        }

        // 倒计时结束：清掉残留的人群遮挡，避免盖在结算图上。
        ClearCrowdBlocks();

        // 按挤上车的时间点评星：越早挤上星级越高，没挤上车 = 0 星。
        int stars = boardedAt < 0f ? 0
            : boardedAt <= star3TimeRatio ? 3
            : boardedAt <= star2TimeRatio ? 2
            : boardedAt <= star1TimeRatio ? 1 : 0;
        RaccoonGameState.SubwayPlatformStars = stars;
        RaccoonGameState.BoardedTrain = boardedAt >= 0f;
        ShowBoardingFeedback(-1);
        // 结束可操作阶段的环境音效，并按星级播放对应结算音效。
        StopSoundGroup(boardingSoundRoutines);
        boardingSoundRoutines = null;
        AudioClip starCue = StarClip(stars, star3Sound, star2Sound, star1Sound, star0Sound);
        if (starCue != null)
            audioSource.PlayOneShot(starCue, starSoundVolume);

        Image resultImage = boardingResult.GetComponent<Image>();
        resultImage.sprite = LoadDayResultSprite("subway2", "subway_end", stars);
        resultImage.enabled = resultImage.sprite != null;
        boardingResult.transform.SetAsLastSibling();
        boardingResult.SetActive(true);
    }

    public void GoToOffice()
    {
        RaccoonGameState.BoardedTrain = null;
        string officeScene = RaccoonGameState.IsDayThreeScene ? "SlideLayout day3"
            : RaccoonGameState.IsDayTwoScene ? "SlideLayout day2" : "SlideLayout";
        SceneManager.LoadScene(officeScene);
    }
}
