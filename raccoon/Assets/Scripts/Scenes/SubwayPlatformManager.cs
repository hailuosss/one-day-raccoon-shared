using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class SubwayPlatformManager : RaccoonScene
{
    [SerializeField] private Text[] labels;
    [SerializeField] private GameObject introPage, stationBackdrop, progressOverlay;
    [SerializeField] private Text introDialogue;
    [SerializeField] private Button introPlay;
    [SerializeField] private GameObject passengerDialoguePage, passengerJia, passengerYi;
    [SerializeField] private Text passengerDialogue, passengerName;
    [SerializeField] private Button passengerNext;
    private int passengerLineIndex;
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
    [Tooltip("人流密度曲线：值越高越拥挤，值低于稀疏线时按空格才能挤上地铁")]
    [SerializeField] private AnimationCurve passengerFlow;
    [Tooltip("稀疏线占曲线振幅的比例（0=只有最低点算稀疏，1=全程算稀疏）。按曲线实际起伏自动换算，无论怎么调整曲线都能留出可挤窗口。仅在未勾选【手动指定稀疏线】时生效")]
    [SerializeField, Range(0f, 1f)] private float clearThreshold = 0.43f;
    [Tooltip("勾选后直接用下方的固定值作为稀疏线，不再跟随曲线自动换算；不勾选则保持自动模式")]
    [SerializeField] private bool manualClearLine = false;
    [Tooltip("手动稀疏线：人流曲线的值低于等于此值时算作稀疏（可以按空格挤上）。对应曲线编辑器纵轴 0~1，运行时修改立即生效")]
    [SerializeField, Range(0f, 1f)] private float manualClearLineValue = 0.43f;
    private float cachedFlowMin = 0f, cachedFlowMax = 1f;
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

    private void Start()
    {
        ApplyPixelFont(labels);
        stationBackdrop.SetActive(false);
        progressOverlay.SetActive(false);
        passengerDialoguePage.SetActive(false);
        boardingSteps.gameObject.SetActive(false);
        boardingTime.gameObject.SetActive(false);
        FindFeedbackLayers();
        ShowBoardingFeedback(-1);
        boardingResult.SetActive(false);
        introPage.SetActive(true);
        introPlay.interactable = false;
        // 进入场景即播放【地铁播报】与循环的人群嘈杂。
        if (announcementCue != null)
            audioSource.PlayOneShot(announcementCue, announcementVolume);
        StartCrowdNoise();
        StartCoroutine(PlayIntro());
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
        string[] lines =
        {
            "挤挤挤挤挤——别挤啦别挤啦——先下后上先下后上——",
            "刺耳的刹车声、人群的嘈杂声和车站的播报声，听上去就像回到家一样亲切。",
            "抓准时机，趁着人流稀疏，按下空格奋力挤上地铁"
        };
        var characterDelay = new WaitForSecondsRealtime(0.045f);
        var sentenceDelay = new WaitForSecondsRealtime(0.5f);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            for (int length = 1; length <= line.Length; length++)
            {
                introDialogue.text = line.Substring(0, length);
                if (length < line.Length)
                    yield return characterDelay;
            }

            if (i < lines.Length - 1)
                yield return sentenceDelay;
        }

        introPlay.interactable = true;
    }

    public void EnterStation()
    {
        if (!introPage.activeSelf || !introPlay.interactable)
            return;

        introPlay.interactable = false;
        introPage.SetActive(false);
        train.gameObject.SetActive(false);
        stationBackdrop.SetActive(true);
        passengerDialoguePage.transform.SetAsLastSibling();
        passengerDialoguePage.SetActive(true);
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

    public void NextPassengerLine()
    {
        if (!passengerDialoguePage.activeInHierarchy || !passengerNext.interactable)
            return;

        passengerNext.interactable = false;
        passengerLineIndex++;
        StartCoroutine(PlayPassengerLine());
    }

    private IEnumerator PlayPassengerLine()
    {
        passengerNext.interactable = false;
        bool isJia = passengerLineIndex % 2 == 0;
        passengerJia.SetActive(isJia);
        passengerYi.SetActive(!isJia);
        passengerName.text = isJia ? "路人甲：" : "路人乙：";

        string line = PassengerLines[passengerLineIndex];
        // 最后一句对话（呸呸呸乌鸦嘴）开始显示时播放【地铁】音效。
        if (passengerLineIndex == PassengerLines.Length - 1 && trainArrivalCue != null)
            audioSource.PlayOneShot(trainArrivalCue, trainArrivalVolume);
        var delay = new WaitForSecondsRealtime(0.045f);
        for (int length = 1; length <= line.Length; length++)
        {
            passengerDialogue.text = line.Substring(0, length);
            if (length < line.Length)
                yield return delay;
        }

        if (passengerLineIndex < PassengerLines.Length - 1)
        {
            passengerNext.interactable = true;
            yield break;
        }

        passengerDialoguePage.SetActive(false);
        progressOverlay.SetActive(true);
        Vector2 closedLeft = leftDoor.anchoredPosition;
        Vector2 closedRight = rightDoor.anchoredPosition;
        yield return ArriveAtPlatform(closedLeft, closedRight);

        boardingSteps.gameObject.SetActive(true);
        boardingTime.gameObject.SetActive(true);
        boardingInProgress = true;
        yield return BoardTrain();
        boardingInProgress = false;
        yield return MoveTrainDoors(closedLeft, closedRight, 100f, 0f);
    }

    private void Update()
    {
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

    private IEnumerator BoardTrain()
    {
        // 进度用归一化比例 0~1；每次挤动的增减量都可在 Inspector 手动调整。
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
                progress = Mathf.Clamp01(progress + (clear ? clearGain : -crowdPenalty));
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
