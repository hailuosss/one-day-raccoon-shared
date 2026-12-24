using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Day-two/day-three alarm scene: a "find the alarm in the dark" whack-a-mole variant.
/// The bedroom is covered by a black spotlight mask with a glowing circular hole that
/// follows the mouse at a limited speed. day2 shows a bottom-right arrow pointing along
/// the light-to-alarm line (growing/blinking as it nears); day3 hides the arrow and instead
/// encodes that distance in the primary alarm's ring volume (near = loud, far = quiet).
/// Alarms appear on a timer, keep ringing whether or not they are found, and are clicked
/// to switch off.
/// </summary>
public sealed class AlarmDay2Manager : RaccoonScene
{
    [System.Serializable]
    private sealed class AlarmSpawn
    {
        public RectTransform point;
        public Vector2 size = new Vector2(62f, 52f);
    }

    // --- Fields kept identical to AlarmManager so the existing scene serialization and
    // Button (UnityEvent) bindings keep working when this script replaces it. ---
    [SerializeField] private Text[] systemChineseLabels;
    [SerializeField] private GameObject morning, alarmRoom, alarmResult;
    [SerializeField] private Text line, hits, timer, hint;
    [SerializeField] private Button next, alarm;
    [SerializeField] private Image resultImage;
    [SerializeField] private Sprite[] resultSprites;
    [SerializeField, HideInInspector] private RectTransform[] alarmPositions;
    [SerializeField] private AlarmSpawn[] alarmSpawns;
    [SerializeField] private AudioSource speaker;
    [SerializeField] private AudioClip alarmSound;
    [Tooltip("点击闹钟关闭时的反馈音（留空则只有响铃停止）")]
    [SerializeField] private AudioClip alarmClickSound;
    [SerializeField, Min(0.1f)] private float alarmSpawnInterval = 0.7f;
    [SerializeField, Min(0.1f)] private float alarmSpawnIntervalMin = 0.45f;
    [SerializeField, Min(1f)] private float alarmRoundSeconds = 30f;

    [Header("星级结算音效槽位 (分别对应 0/1/2/3 星，可手动区分)")]
    [SerializeField] private AudioClip star3Sound, star2Sound, star1Sound, star0Sound;
    [SerializeField, Range(0f, 1f)] private float starSoundVolume = 1f;

    [Header("星级标准 (按点击次数；从高到低填，达到即给对应星)")]
    [SerializeField, Min(0)] private int stars3Clicks = 31;
    [SerializeField, Min(0)] private int stars2Clicks = 27;
    [SerializeField, Min(0)] private int stars1Clicks = 22;

    [Header("开场提示文字 (可在 Inspector 直接修改)")]
    [Tooltip("第一句：显示 Morning 场景里 line 组件自带的文字。若要改，请选中场景中的 line Text 组件修改其 Text 属性。")]
    [TextArea(2, 6)]
    [SerializeField] private string morningInstruction = "闹钟在黑暗里不停响铃却看不见！用光圈照住它几秒，它就会显形，点击关闭！右下角箭头给你指路。";
    [Tooltip("开场每字间隔（秒）；越大越慢，默认 0.055 ≈ 18 字/秒。每句打完点击 play_button 才进入下一句，打字中点一下可补全当前句")]
    [SerializeField, Min(0.01f)] private float morningCharDelay = 0.055f;

    private bool morningClickPending;
    private bool morningAdvancePending;
    private int morningLineIndex;
    private string[] morningDialogue;

    // --- Spotlight / darkness settings ---
    [Header("黑暗光圈 (全黑遮罩 + 跟随鼠标的光圈)")]
    [Tooltip("直接指定光圈遮罩 Shader（Assets/Shaders/SpotlightMask.shader）。留空则运行时用 Shader.Find 查找；打包导出时务必保证该 Shader 已进入包（见 GraphicsSettings Always Included Shaders），否则光圈会消失、只剩纯黑遮罩。")]
    [SerializeField] private Shader spotlightMaskShader;
    [Tooltip("遮罩颜色；默认纯黑。Alpha 可小于 1 做半透明遮罩")]
    [SerializeField] private Color maskColor = new Color(0f, 0f, 0f, 1f);
    [Tooltip("光圈边缘白色光环颜色")]
    [SerializeField] private Color ringColor = new Color(1f, 1f, 1f, 1f);
    [Tooltip("光圈半径（像素，基于 960x540 画布）")]
    [SerializeField, Min(10f)] private float lightRadius = 90f;
    [Tooltip("光圈边缘柔和宽度（像素）")]
    [SerializeField, Min(0f)] private float lightSoftness = 8f;
    [Tooltip("白色光圈光环宽度（像素）")]
    [SerializeField, Min(0f)] private float ringWidth = 3f;
    [Tooltip("光圈跟随鼠标的最高速度（像素/秒）；越小越跟不上快速移动的鼠标")]
    [SerializeField, Min(0f)] private float lightMaxSpeed = 420f;

    [Header("光圈光晕")]
    [Tooltip("光圈边缘向外扩散的光晕宽度（像素）；0 = 无光晕")]
    [SerializeField, Min(0f)] private float glowWidth = 24f;
    [Tooltip("光晕强度 0-1；越大越亮")]
    [SerializeField, Range(0f, 1f)] private float glowStrength = 0.8f;

    [Header("右下角指示箭头")]
    [Tooltip("箭头图片（透明底白线条，默认朝上）；留空则自动读取 Resources/alarm/箭头")]
    [SerializeField] private Sprite arrowSprite;
    [Tooltip("箭头颜色（对图片染色；白色图样保持白色即可）")]
    [SerializeField] private Color arrowColor = new Color(1f, 1f, 1f, 1f);
    [Tooltip("箭头基准高度（像素，缩放前）；宽度按图片比例自动计算")]
    [SerializeField, Min(4f)] private float arrowBaseHeight = 60f;
    [Tooltip("箭头固定在右下角，距离画布右/下边缘的像素距离")]
    [SerializeField, Min(0f)] private float arrowCornerMargin = 70f;
    [Tooltip("离闹钟很近时箭头缩放（越大越醒目）")]
    [SerializeField, Min(0.1f)] private float arrowMaxScale = 2.2f;
    [Tooltip("离闹钟很远时箭头缩放")]
    [SerializeField, Min(0.1f)] private float arrowMinScale = 0.45f;
    [Tooltip("距离小于等于该值时箭头为最大缩放（像素）")]
    [SerializeField, Min(0f)] private float arrowNearDistance = 60f;
    [Tooltip("距离大于等于该值时箭头为最小缩放（像素）")]
    [SerializeField, Min(1f)] private float arrowFarDistance = 720f;
    [Tooltip("离目标很近时箭头闪烁频率（次/秒）；越大越急促")]
    [SerializeField, Min(0f)] private float arrowBlinkNearHz = 6f;
    [Tooltip("离目标很远时箭头闪烁频率（次/秒）")]
    [SerializeField, Min(0f)] private float arrowBlinkFarHz = 1f;
    [Tooltip("闪烁时最暗的不透明度（0-1）")]
    [SerializeField, Range(0f, 1f)] private float arrowBlinkMinAlpha = 0.25f;

    [Header("第三天变体 (day2/day3 共用本脚本，仅在 day3 场景打开)")]
    [Tooltip("是否显示右下角箭头；day3 关闭后改用响铃音量提示距离")]
    [SerializeField] private bool showArrow = true;
    [Tooltip("是否用主闹钟(存在最久)的响铃音量表示光圈距离：越近越响、越远越轻；day3 打开")]
    [SerializeField] private bool useDistanceVolume = false;
    [Tooltip("距离小于等于该值时响铃为最大音量（像素）")]
    [SerializeField, Min(0f)] private float ringNearDistance = 60f;
    [Tooltip("距离大于等于该值时响铃为最小音量（像素）")]
    [SerializeField, Min(1f)] private float ringFarDistance = 720f;
    [Tooltip("很近时的响铃音量 (0-1)")]
    [SerializeField, Range(0f, 1f)] private float ringMaxVolume = 1f;
    [Tooltip("很远时的响铃音量 (0-1)")]
    [SerializeField, Range(0f, 1f)] private float ringMinVolume = 0.05f;

    [Header("揭示（闹钟在光圈范围内累计时长）")]
    [Tooltip("闹钟中心位于光圈范围内累计多少秒后显形并可点击（不再要求光圈完全盖住或静止）")]
    [SerializeField, Min(0.1f)] private float revealSeconds = 2f;
    [Tooltip("判定余量：闹钟中心进入 (光圈半径 - 本值) 的范围即开始累计；0 = 进入光圈半径即可。调大则要求更靠近光圈中心")]
    [SerializeField, Min(0f)] private float revealInset = 0f;
    [Tooltip("显形淡入秒数；0 = 立即显示")]
    [SerializeField, Min(0f)] private float revealFadeSeconds = 0.25f;

    // 以下字段保留仅为兼容旧场景序列化；现在改用「完全覆盖 + 停留」揭示。
    // 这些值不再参与逻辑，仅用于让旧场景的序列化数据正常加载，故抑制"已赋值但未使用"警告。
#pragma warning disable 0414
    [SerializeField, Min(0.05f)] private float dwellSeconds = 0.5f;
    [SerializeField, Min(0f)] private float dwellRadius = 40f;
    [SerializeField, Min(0f)] private float alarmVisibleSeconds = 0f;
#pragma warning restore 0414

    private const float CanvasWidth = 960f;
    private const float CanvasHeight = 540f;

    private AlarmSpawn[] alarmSpawnCache;
    private Vector2 alarmBaseSize = new Vector2(62f, 52f);

    private Material maskMaterial;
    private RawImage maskImage;
    private RectTransform arrowRoot;
    private Image arrowImage;

    private void Start()
    {
        RaccoonGameState.ResetStageRatings();
        ApplyPixelFont(systemChineseLabels);
        alarmRoom.SetActive(false);
        alarmResult.SetActive(false);
        morning.SetActive(true);
        next.interactable = false;
        StartCoroutine(PlayMorningDialogue());
        StartConfiguredSounds();
    }

    private void OnValidate()
    {
        if (alarmSpawns != null && alarmSpawns.Length > 0)
            return;
        if (alarmPositions == null || alarmPositions.Length == 0)
            return;
        Vector2 baseSize = alarm != null ? ((RectTransform)alarm.transform).sizeDelta : alarmBaseSize;
        alarmSpawns = new AlarmSpawn[alarmPositions.Length];
        for (int i = 0; i < alarmPositions.Length; i++)
            alarmSpawns[i] = new AlarmSpawn { point = alarmPositions[i], size = baseSize };
    }

    private AlarmSpawn[] GetAlarmSpawns()
    {
        if (alarmSpawnCache != null)
            return alarmSpawnCache;
        var result = new List<AlarmSpawn>();
        if (alarmSpawns != null)
            foreach (var spawn in alarmSpawns)
                if (spawn != null && spawn.point != null)
                    result.Add(spawn);
        if (result.Count == 0 && alarmPositions != null)
            foreach (var point in alarmPositions)
                if (point != null)
                    result.Add(new AlarmSpawn { point = point, size = alarmBaseSize });
        alarmSpawnCache = result.ToArray();
        return alarmSpawnCache;
    }

    private void PlaceAlarm(AlarmSpawn spawn, RectTransform target)
    {
        RectTransform parent = target.parent as RectTransform;
        target.anchoredPosition = parent != null
            ? (Vector2)parent.InverseTransformPoint(spawn.point.position)
            : spawn.point.anchoredPosition;
        target.sizeDelta = spawn.size;
    }

    private void Update()
    {
        if (morning == null || !morning.activeSelf || next == null || next.interactable)
            return;
        bool pressed = Input.GetMouseButtonDown(0);
        if (!pressed && Input.touchCount > 0)
            pressed = Input.GetTouch(0).phase == TouchPhase.Began;
        if (pressed)
            morningClickPending = true;
    }

    private IEnumerator PlayMorningDialogue()
    {
        // 第一句用场景里 line 组件自带的文字；第二句用可在 Inspector 修改的字段。
        string first = line.text;
        string instruction = morningInstruction ?? string.Empty;
        morningDialogue = new[] { first, instruction };
        morningClickPending = false;
        morningAdvancePending = false;
        var characterDelay = new WaitForSecondsRealtime(morningCharDelay);
        for (int i = 0; i < morningDialogue.Length; i++)
        {
            morningLineIndex = i;
            string sentence = morningDialogue[i] ?? string.Empty;
            line.text = "";
            bool completedByClick = false;
            for (int length = 1; length <= sentence.Length; length++)
            {
                if (morningClickPending)
                {
                    line.text = sentence;
                    completedByClick = true;
                    break;
                }
                line.text = sentence.Substring(0, length);
                yield return characterDelay;
            }
            if (!completedByClick)
                line.text = sentence;
            morningClickPending = false;

            if (i < morningDialogue.Length - 1)
            {
                // 第一句打完：点亮 play_button，点击后才进入下一句
                next.interactable = true;
                morningAdvancePending = false;
                while (!morningAdvancePending)
                    yield return null;
                next.interactable = false;
            }
        }
        morningAdvancePending = false;
        morningClickPending = false;
        next.interactable = true;
    }

    public void MorningNext()
    {
        if (!next.interactable || !morning.activeSelf)
            return;

        // 还有下一句时只推进对白，不进入游戏；最后一句才切到闹钟玩法
        if (morningDialogue != null && morningLineIndex < morningDialogue.Length - 1)
        {
            morningAdvancePending = true;
            return;
        }

        morning.SetActive(false);
        alarmRoom.SetActive(true);
        StartCoroutine(AlarmGame());
    }

    private sealed class LiveAlarm
    {
        public GameObject gameObject;
        public AudioSource source;
        public Vector2 spot;       // local position of the spawn this alarm occupies
        public int spawnIndex;
        public float appearedAt;
        public Quaternion restRotation;
        public float halfDiagonal; // half of the alarm's bounding diagonal (px)
        public bool revealed;      // center stayed inside the light circle for revealSeconds
        public float coveredFor;   // accumulated time inside the circle (resets when it leaves)
        public float fade;         // reveal fade-in alpha 0..1
    }

    private IEnumerator AlarmGame()
    {
        var template = (RectTransform)alarm.transform;
        alarmBaseSize = template.sizeDelta;
        Transform parent = template.parent;
        var spawns = GetAlarmSpawns();
        if (spawns.Length == 0)
            Debug.LogWarning("Alarm Day2：没有配置出现位置，光圈将没有目标。");

        var ringClip = alarmSound == null ? BuildTone("Temporary alarm", 880, 0.7f, true) : null;
        if (ringClip != null) temporaryAudio.Add(ringClip);
        AudioClip ring = alarmSound ?? ringClip;
        var clickClip = alarmClickSound ?? BuildTone("Alarm click", 660, 0.12f, false);
        if (clickClip != null) temporaryAudio.Add(clickClip);
        if (hint != null)
            hint.gameObject.SetActive(false);

        // Build the darkness overlay + arrow on top of the bedroom.
        BuildOverlay(parent as RectTransform);

        int score = 0;
        float roundStart = Time.unscaledTime;
        float roundEnd = roundStart + Mathf.Max(1f, alarmRoundSeconds);
        hits.text = "0";
        timer.text = $"00 : {Mathf.CeilToInt(alarmRoundSeconds):00}";

        // The light starts at the canvas center; smoothed position is capped by lightMaxSpeed.
        Vector2 lightPos = Vector2.zero;
        var live = new List<LiveAlarm>();
        var occupied = new bool[spawns.Length];
        int spawnCount = 0;
        float nextSpawnAt = roundStart;   // first alarm appears immediately

        void RemoveAlarm(LiveAlarm entry)
        {
            if (entry == null)
                return;
            if (entry.spawnIndex >= 0 && entry.spawnIndex < occupied.Length)
                occupied[entry.spawnIndex] = false;
            if (entry.source != null)
                entry.source.Stop();
            if (entry.gameObject != null)
                Object.Destroy(entry.gameObject);
            live.Remove(entry);
        }

        // Spawn a new alarm at a random free spot. If every spot is taken, recycle the
        // oldest NON-primary alarm so new alarms keep appearing. The primary (earliest)
        // alarm is protected: the arrow and sound stay locked on it until the player
        // clicks it. Only when it is the sole alarm do we recycle it to avoid a stall.
        bool TrySpawnAlarm(LiveAlarm primary)
        {
            var free = new List<int>();
            for (int i = 0; i < spawns.Length; i++)
                if (!occupied[i])
                    free.Add(i);
            if (free.Count == 0 && live.Count > 0)
            {
                LiveAlarm oldest = null;
                foreach (var a in live)
                    if (a != primary && (oldest == null || a.appearedAt < oldest.appearedAt))
                        oldest = a;
                if (oldest == null)
                    oldest = primary;   // sole alarm on stage: recycle it to keep spawning
                RemoveAlarm(oldest);
                for (int i = 0; i < spawns.Length; i++)
                    if (!occupied[i])
                    {
                        free.Add(i);
                        break;
                    }
            }
            if (free.Count == 0)
                return false;

            int idx = free[UnityEngine.Random.Range(0, free.Count)];
            occupied[idx] = true;
            AlarmSpawn spawn = spawns[idx];
            GameObject go = Instantiate(alarm.gameObject, parent);
            go.name = "Alarm clock (ringing)";
            RectTransform rt = (RectTransform)go.transform;
            PlaceAlarm(spawn, rt);
            go.SetActive(true);

            // The alarm stays hidden inside the darkness until the light fully covers it.
            // CanvasGroup alpha = 0 keeps it invisible; blocksRaycasts = false prevents
            // clicking it before it is revealed. Audio still plays because the object is active.
            CanvasGroup group = go.GetComponent<CanvasGroup>();
            if (group == null)
                group = go.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            // Ringing is managed centrally: only the earliest alarm plays its sound.
            AudioSource source = go.AddComponent<AudioSource>();
            source.clip = ring;
            source.loop = true;
            source.playOnAwake = false;

            live.Add(new LiveAlarm
            {
                gameObject = go,
                source = source,
                spot = (Vector2)parent.InverseTransformPoint(spawn.point.position),
                spawnIndex = idx,
                appearedAt = Time.unscaledTime,
                restRotation = rt.localRotation,
                halfDiagonal = rt.sizeDelta.magnitude * 0.5f,
                revealed = false,
                coveredFor = 0f,
                fade = 0f
            });
            go.GetComponent<Button>().onClick.AddListener(() => HitAlarm(go));
            return true;
        }

        void HitAlarm(GameObject target)
        {
            int index = live.FindIndex(a => a.gameObject == target);
            if (index < 0)
                return;
            hits.text = (++score).ToString();
            if (clickClip != null)
                speaker.PlayOneShot(clickClip, 1f);
            RemoveAlarm(live[index]);
        }

        // The "primary" alarm is the earliest one still on stage (by spawn order/time).
        // Both the arrow and the sound follow it; when it is clicked, the next takes over.
        LiveAlarm FindPrimaryAlarm()
        {
            LiveAlarm best = null;
            foreach (var a in live)
                if (best == null || a.appearedAt < best.appearedAt)
                    best = a;
            return best;
        }

        // Only the primary alarm rings; stop all others so the stage has a single sound.
        // In day3 the source volume encodes the distance from the light to that alarm:
        // closer => louder, farther => quieter (a "hot/cold" audio guide replacing the arrow).
        LiveAlarm ringingAlarm = null;
        void UpdateRinging(LiveAlarm primary, Vector2 lightPosLocal)
        {
            if (primary != ringingAlarm)
            {
                if (ringingAlarm != null && ringingAlarm.source != null)
                    ringingAlarm.source.Stop();
                ringingAlarm = primary;
                if (ringingAlarm != null && ringingAlarm.source != null && !ringingAlarm.source.isPlaying)
                    ringingAlarm.source.Play();
            }
            if (ringingAlarm == null || ringingAlarm.source == null)
                return;

            if (useDistanceVolume)
            {
                float distance = Vector2.Distance(lightPosLocal, ringingAlarm.spot);
                float t = Mathf.InverseLerp(ringNearDistance, ringFarDistance, distance);
                ringingAlarm.source.volume = Mathf.Lerp(ringMaxVolume, ringMinVolume, t);
            }
            else
            {
                ringingAlarm.source.volume = 1f;
            }
        }

        while (Time.unscaledTime < roundEnd)
        {
            float now = Time.unscaledTime;
            int remaining = Mathf.CeilToInt(Mathf.Max(0f, roundEnd - now));
            timer.text = $"00 : {remaining:00}";

            // Move the light toward the mouse, capped at lightMaxSpeed.
            Vector2 mouse = MouseLocal(parent as RectTransform);
            lightPos = Vector2.MoveTowards(lightPos, mouse, lightMaxSpeed * Time.unscaledDeltaTime);
            UpdateMask(lightPos);

            // Determine the primary (earliest) alarm BEFORE spawning, so recycling can
            // protect it and the arrow/sound stay locked on the same target this frame.
            LiveAlarm primary = FindPrimaryAlarm();

            // New alarms appear on a timer, independent of whether earlier ones were found.
            if (now >= nextSpawnAt)
            {
                if (TrySpawnAlarm(primary))
                    spawnCount++;
                // If the primary was the sole alarm and got recycled, re-pick a target.
                if (primary != null && !live.Contains(primary))
                    primary = FindPrimaryAlarm();
                float progress = Mathf.Clamp01((now - roundStart) / Mathf.Max(0.1f, alarmRoundSeconds));
                float interval = Mathf.Lerp(alarmSpawnInterval, alarmSpawnIntervalMin, progress);
                nextSpawnAt = now + Mathf.Max(0.1f, interval);
            }

            // Reveal logic: an alarm becomes visible/clickable after its center has been
            // inside the light circle for a cumulative revealSeconds. The light may keep
            // moving — only whether the alarm stays inside the circle matters, not whether
            // the circle is stationary or fully covers the alarm's bounding box.
            for (int i = live.Count - 1; i >= 0; i--)
            {
                LiveAlarm a = live[i];
                if (!a.revealed)
                {
                    float dist = Vector2.Distance(lightPos, a.spot);
                    bool insideCircle = dist <= Mathf.Max(1f, lightRadius - revealInset);
                    a.coveredFor = insideCircle ? a.coveredFor + Time.unscaledDeltaTime : 0f;
                    if (a.coveredFor >= revealSeconds)
                    {
                        a.revealed = true;
                        // Draw above the darkness mask so it stays visible after the light moves on.
                        a.gameObject.transform.SetAsLastSibling();
                        var group = a.gameObject.GetComponent<CanvasGroup>();
                        if (group != null)
                        {
                            group.interactable = true;
                            group.blocksRaycasts = true;
                        }
                        a.fade = 0f;
                    }
                }

                // Fade the alarm in after it is revealed.
                if (a.revealed)
                {
                    a.fade = revealFadeSeconds <= 0f
                        ? 1f
                        : Mathf.MoveTowards(a.fade, 1f, Time.unscaledDeltaTime / revealFadeSeconds);
                    var group = a.gameObject.GetComponent<CanvasGroup>();
                    if (group != null)
                        group.alpha = a.fade;
                }

                // Gentle shake while ringing.
                float shakeProgress = (now - a.appearedAt) / 0.42f;
                if (shakeProgress < 1f)
                {
                    float angle = Mathf.Sin(shakeProgress * 4f * Mathf.PI) * 12f;
                    ((RectTransform)a.gameObject.transform).localRotation =
                        a.restRotation * Quaternion.Euler(0f, 0f, angle);
                }
                else
                {
                    ((RectTransform)a.gameObject.transform).localRotation = a.restRotation;
                }
            }

            // The same primary alarm drives both the sound and (in day2) the corner arrow.
            UpdateRinging(primary, lightPos);
            if (showArrow)
            {
                if (primary != null)
                    UpdateArrow(lightPos, primary.spot, true);
                else
                    UpdateArrow(lightPos, lightPos, false);
            }

            yield return null;
        }

        timer.text = "00 : 00";
        for (int i = live.Count - 1; i >= 0; i--)
            RemoveAlarm(live[i]);
        live.Clear();
        speaker.Stop();
        DestroyOverlay();

        int stars = StarsFromCount(score, stars3Clicks, stars2Clicks, stars1Clicks);
        RaccoonGameState.AlarmStars = stars;
        AudioClip starCue = StarClip(stars, star3Sound, star2Sound, star1Sound, star0Sound);
        if (starCue != null)
            speaker.PlayOneShot(starCue, starSoundVolume);
        Sprite result = resultSprites != null && stars < resultSprites.Length ? resultSprites[stars] : null;
        if (result == null)
            result = LoadDayResultSprite("alarm", "alarm_end", stars);
        if (result == null)
            Debug.LogWarning($"Alarm Day2: missing result sprite for {stars} stars.", this);

        resultImage.sprite = result;
        resultImage.enabled = result != null;
        alarmResult.SetActive(true);
    }

    private Vector2 MouseLocal(RectTransform parent)
    {
        Vector2 local = Vector2.zero;
        if (parent == null)
            return local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, Input.mousePosition, null, out local);
        return local;
    }

    // ---------- Overlay (mask + arrow) ----------

    private void BuildOverlay(RectTransform parent)
    {
        if (parent == null)
            return;

        // Mask: RawImage with the spotlight shader, filling the whole bedroom.
        var maskGo = new GameObject("Darkness mask", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        maskGo.transform.SetParent(parent, false);
        maskImage = maskGo.GetComponent<RawImage>();
        maskImage.color = Color.white;
        maskImage.raycastTarget = false;
        Stretch((RectTransform)maskGo.transform);
        maskGo.transform.SetAsLastSibling();

        // 优先使用 Inspector 直接引用的 Shader（会被打进包），否则回退到 Shader.Find。
        // Shader.Find 只能找到已包含在 Build 中的 Shader；若被 stripping 掉会返回 null，
        // 此时遮罩会退化为纯黑矩形、看不到光圈。
        Shader shader = spotlightMaskShader != null
            ? spotlightMaskShader
            : Shader.Find("Raccoon/SpotlightMask");
        if (shader != null)
        {
            maskMaterial = new Material(shader);
            maskImage.material = maskMaterial;
        }
        else
        {
            Debug.LogError("Alarm Day2: shader Raccoon/SpotlightMask not found in build! " +
                "请在 Project Settings > Graphics > Always Included Shaders 加入该 Shader，" +
                "或在 Inspector 的 spotlightMaskShader 字段直接拖入 Assets/Shaders/SpotlightMask.shader；" +
                "当前遮罩将退化为纯黑矩形、光圈不可见。", this);
            maskImage.color = maskColor;
        }

        // Arrow (day2 only): a single sprite fixed in the bottom-right corner.
        // day3 turns showArrow off and uses the alarm's ring volume instead.
        if (showArrow)
        {
            arrowRoot = new GameObject("Guide arrow", typeof(RectTransform)).GetComponent<RectTransform>();
            arrowRoot.SetParent(parent, false);
            arrowRoot.anchorMin = arrowRoot.anchorMax = new Vector2(1f, 0f);
            arrowRoot.pivot = new Vector2(0.5f, 0.5f);
            arrowRoot.anchoredPosition = new Vector2(-arrowCornerMargin, arrowCornerMargin);
            arrowRoot.sizeDelta = Vector2.zero;
            arrowRoot.gameObject.SetActive(false);
            arrowRoot.SetAsLastSibling();

            Sprite sprite = arrowSprite;
            if (sprite == null)
                sprite = Resources.Load<Sprite>("alarm/箭头");
            if (sprite == null)
                Debug.LogWarning("Alarm Day2: 箭头图片未找到（Resources/alarm/箭头），右下角箭头将不可见。", this);

            arrowImage = MakeImage("Arrow", arrowRoot, arrowColor);
            arrowImage.sprite = sprite;
            arrowImage.type = Image.Type.Simple;
            arrowImage.preserveAspect = true;
            float aspect = sprite != null && sprite.rect.height > 0f
                ? sprite.rect.width / sprite.rect.height
                : 1f;
            ((RectTransform)arrowImage.transform).sizeDelta = new Vector2(arrowBaseHeight * aspect, arrowBaseHeight);
        }
    }

    private static Image MakeImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
    }

    private void UpdateMask(Vector2 lightPos)
    {
        if (maskMaterial == null)
            return;
        // Local canvas coords (-480..480, -270..270) -> UV (0..1).
        Vector2 uv = new Vector2(lightPos.x / CanvasWidth + 0.5f, lightPos.y / CanvasHeight + 0.5f);
        maskMaterial.SetVector("_Center", new Vector4(uv.x, uv.y, 0f, 0f));
        maskMaterial.SetVector("_Resolution", new Vector4(CanvasWidth, CanvasHeight, 0f, 0f));
        maskMaterial.SetColor("_DarkColor", maskColor);
        maskMaterial.SetColor("_RingColor", ringColor);
        maskMaterial.SetFloat("_Radius", lightRadius);
        maskMaterial.SetFloat("_Softness", lightSoftness);
        maskMaterial.SetFloat("_RingWidth", ringWidth);
        maskMaterial.SetFloat("_GlowWidth", glowWidth);
        maskMaterial.SetFloat("_GlowStrength", glowStrength);
    }

    private void UpdateArrow(Vector2 from, Vector2 to, bool show)
    {
        if (!showArrow || arrowRoot == null)
            return;
        arrowRoot.gameObject.SetActive(show);
        if (!show)
            return;

        Vector2 dir = to - from;
        if (dir.sqrMagnitude < 0.0001f)
            return;   // keep the previous direction; alarm is right under the light

        // Point along the light -> alarm line. The arrow geometry points up at rotation 0.
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        arrowRoot.localRotation = Quaternion.Euler(0f, 0f, angle - 90f);

        // Closer alarm => bigger arrow, so the corner indicator grows as you approach.
        float distance = dir.magnitude;
        float t = Mathf.InverseLerp(arrowNearDistance, arrowFarDistance, distance);
        float scale = Mathf.Lerp(arrowMaxScale, arrowMinScale, t);
        arrowRoot.localScale = Vector3.one * scale;

        // Closer alarm => faster blinking. Modulate the sprite alpha with a sine wave;
        // frequency jumps between arrowBlinkNearHz (close) and arrowBlinkFarHz (far).
        if (arrowImage != null)
        {
            float hz = Mathf.Lerp(arrowBlinkNearHz, arrowBlinkFarHz, t);
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * hz * Mathf.PI * 2f);
            float alpha = Mathf.Lerp(arrowBlinkMinAlpha, 1f, wave);
            arrowImage.color = new Color(arrowColor.r, arrowColor.g, arrowColor.b, alpha);
        }
    }

    private void DestroyOverlay()
    {
        if (maskImage != null)
            Destroy(maskImage.gameObject);
        if (maskMaterial != null)
            Destroy(maskMaterial);
        if (arrowRoot != null)
            Destroy(arrowRoot.gameObject);
        maskImage = null;
        maskMaterial = null;
        arrowRoot = null;
        arrowImage = null;
    }

    private void OnDestroy()
    {
        if (maskMaterial != null)
            Destroy(maskMaterial);
        foreach (AudioClip clip in temporaryAudio)
            Destroy(clip);
    }

    private readonly List<AudioClip> temporaryAudio = new();

    public void ContinueAfterAlarm() => SceneManager.LoadScene(
        RaccoonGameState.IsDayThreeScene ? "Breakfast day3" :
        RaccoonGameState.IsDayTwoScene ? "Breakfast day2" : "Breakfast");
}
