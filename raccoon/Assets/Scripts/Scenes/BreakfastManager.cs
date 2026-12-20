using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class BreakfastManager : RaccoonScene
{
    /// <summary>
    /// One rhythm segment. "pattern" is a beat grid read left-to-right, one char per beat:
    /// '*'/'拍' = toaster-beat prep cue, '#' = tick accent cue,
    /// 'C'/'吃' = EAT beat — the player presses Space here (perfect eat / miss timing),
    /// 'F'/'发' = a launch marker (the toast actually launches toastFlightBeats before the
    ///             following eat beat, so F is normally the beat right before C),
    /// anything else ('_' or space) = a silent rest.
    /// Example patterns: "**FC", "FC", "*_*_*_FC", "*#C".
    /// "speed" scales this segment's beat length; keep it at 1 for a single steady tempo.
    /// </summary>
    [System.Serializable]
    private sealed class RhythmPhrase
    {
        [Tooltip("-editor 备注名，仅方便识别，不影响玩法")]
        public string label = "阶段";
        [Tooltip("节拍网格，每字符一拍：* 或 拍 = 预备节拍音(toaster beat)，# = 打点音(tick)，C 或 吃 = 吃判定拍(玩家按空格)，F 或 发 = 发射标记(吐司在其后吃拍的前一拍开始移动)，_ 或空格 = 空拍。例：**FC、FC、*_*_*_FC、*#C")]
        public string pattern = "**FC";
        [Tooltip("本阶段重复几次这个节拍网格")]
        [Min(1)] public int repeats = 1;
        [Tooltip("速度倍率：全程保持 1 即可（1.5/2 太快已弃用）。想微调某段快慢时才改这里")]
        [Min(0.25f)] public float speed = 1f;
        [Tooltip("每轮结束后额外空几拍（0 = 紧接下一轮，让预备节拍贯穿全程）")]
        [Min(0)] public int restBeats = 0;
    }

    /// <summary>One toast flight: launch when it starts moving, eatTime when the player judges.</summary>
    private struct LaunchEvent
    {
        public double time;       // absolute seconds when the toast starts moving (launch beat)
        public double eatTime;    // absolute seconds when it reaches the mouth (eat beat, Space press)
        public float beatSeconds; // this segment's beat length (chartBeat / speed)
    }

    private enum CueType { Beat, Accent, Launch }

    /// <summary>A prep sound placed on a beat: '*' beat cue or '#' accent cue.</summary>
    private struct CueEvent
    {
        public double time;
        public CueType type;
    }

    /// <summary>One beat slot on the backing-music grid, carrying its segment tempo.</summary>
    private struct GridBeat
    {
        public double time;       // absolute seconds from the chart start
        public float beatSeconds; // beat length here — short in fast segments, long in slow ones
    }

    [SerializeField] private Text[] systemChineseLabels;
    [SerializeField] private GameObject blackout, kitchen, breakfastResult, invitation;
    [SerializeField] private RectTransform toast;
    [SerializeField] private Image character, feedback;
    [SerializeField] private Sprite mouthPose, missPose, perfectFeedback, earlyFeedback, lateFeedback;
    [SerializeField] private Sprite[] eatPoses;
    [SerializeField] private Text cue, introDialogue, hitCounter, countdown;
    [SerializeField] private Image resultImage;
    [SerializeField] private Sprite[] resultSprites;
    [SerializeField] private Button introPlay;
    [SerializeField] private GameObject phoneDesktop, phoneChat;
    [SerializeField] private Image newChat;
    [SerializeField] private Button newChatButton;
    [SerializeField] private Text replyText;
    [SerializeField] private Image sendImage;
    [SerializeField] private GameObject sentMessage;
    [SerializeField] private Button chatPlay;
    [SerializeField] private AudioClip messageSound;
    [Header("聊天消息音效 (收到=receive / 主角发出=send)")]
    [Tooltip("收到新消息时播放（通知冒出、友人发来的每条消息），填 messege recieve")]
    [SerializeField] private AudioClip messageReceiveSound;
    [Tooltip("主角回复发出时播放，填 message send")]
    [SerializeField] private AudioClip messageSendSound;
    [SerializeField] private GameObject[] incomingMessages;
    [SerializeField] private AudioSource transitionAudio, music, effects;
    [SerializeField] private AudioClip toasterSound;
    [Header("背景音乐 (这里填 Afterglow；音量在下方 Inspector 直接调)")]
    [SerializeField] private AudioClip breakfastMusic;
    [Tooltip("按空格判定完美时播放的音效（填 perfect eat）")]
    [SerializeField] private AudioClip biteSound;
    [Tooltip("按空格判定失误时播放的音效（填 lost timming）")]
    [SerializeField] private AudioClip missSound;

    [Header("音量 (0 = 静音, 1 = 最大；均可在 Inspector 直接调)")]
    [SerializeField, Range(0f, 1f)] private float toasterVolume = 0.65f;
    [SerializeField, Range(0f, 1f)] private float messageVolume = 0.75f;
    [Tooltip("收到新消息音效的音量")]
    [SerializeField, Range(0f, 1f)] private float messageReceiveVolume = 0.75f;
    [Tooltip("主角回复发出音效的音量")]
    [SerializeField, Range(0f, 1f)] private float messageSendVolume = 0.75f;
    [Tooltip("背景音乐音量。想让音乐小一点就调低这个值，例如 0.35")]
    [SerializeField, Range(0f, 1f)] private float musicVolume = 1f;
    [Tooltip("关卡结束进入评级画面时，背景音乐淡出到 0 所用时长（秒），默认 1.5 秒")]
    [SerializeField, Min(0f)] private float musicFadeSeconds = 1.5f;
    [SerializeField, Range(0f, 1f)] private float biteVolume = 0.65f;
    [SerializeField, Range(0f, 1f)] private float missVolume = 0.65f;

    [Header("节拍提示 / 按空格判定")]
    [Tooltip("吐司发射瞬间播放的音效（toaster）")]
    [SerializeField] private AudioClip launchSound;
    [SerializeField, Range(0f, 1f)] private float launchVolume = 0.9f;
    [Tooltip("预备拍 '*' 播放的节拍音（toaster beat），贯穿全程")]
    [SerializeField] private AudioClip beatCueSound;
    [SerializeField, Range(0f, 1f)] private float beatCueVolume = 0.8f;
    [Tooltip("重音拍 '#' 播放的打点音（这里填 tick）")]
    [SerializeField] private AudioClip accentCueSound;
    [SerializeField, Range(0f, 1f)] private float accentCueVolume = 0.7f;
    [Tooltip("发射前提前几拍开始播放节拍提示（旧版固定节奏用；默认 2 拍）")]
    [SerializeField, Min(0)] private int leadCueBeats = 2;
    [Tooltip("吐司从发射到抵达嘴边要飞几拍（默认 1 = 发射在按空格判定拍的前一拍）。越小飞得越快")]
    [SerializeField, Min(0.25f)] private float toastFlightBeats = 1f;
    [Tooltip("发射前提前几拍让吐司出现在发射起点待命（默认 1 拍；0 = 关闭预览）")]
    [SerializeField, Min(0)] private int readyLeadBeats = 1;

    [Header("节奏编排 (30 秒关卡)")]
    [Tooltip("是否使用下面的分阶段节奏编排；关闭则沿用旧版固定节奏")]
    [SerializeField] private bool useRhythmChart = true;
    [Tooltip("关卡倒计时时长（秒），默认 30 秒")]
    [SerializeField, Min(5f)] private float roundSeconds = 30f;
    [Tooltip("节拍长度（秒）。背景音乐 Afterglow 为 BPM 88，一拍 = 60/88 ≈ 0.6818 秒；阶段节奏与发射时刻都按它对齐")]
    [SerializeField, Min(0.1f)] private float chartBeat = 0.6818f;
    [Tooltip("从疏到密排列的节奏阶段；每个阶段=节拍串+发射+阶段间空拍")]
    [SerializeField] private RhythmPhrase[] rhythmChart;

    [Header("星级结算音效槽位 (分别对应 0/1/2/3 星，可手动区分)")]
    [SerializeField] private AudioClip star3Sound, star2Sound, star1Sound, star0Sound;
    [SerializeField, Range(0f, 1f)] private float starSoundVolume = 1f;

    [Header("星级标准 (按完美吃到的次数；从高到低填，达到即给对应星)")]
    [Tooltip("拿到 3 星所需的最少完美次数；0 = 关闭 3 星档。默认 8（全程约 14 次判定）")]
    [SerializeField, Min(0)] private int stars3Perfect = 8;
    [Tooltip("拿到 2 星所需的最少完美次数；0 = 关闭 2 星档；应小于 3 星阈值")]
    [SerializeField, Min(0)] private int stars2Perfect = 6;
    [Tooltip("拿到 1 星所需的最少完美次数；0 = 关闭 1 星档；应小于 2 星阈值")]
    [SerializeField, Min(0)] private int stars1Perfect = 4;

    private AudioSource messageAudio;
    private AudioClip generatedMessageSound;
    private Coroutine notificationAnimation;
    private bool replyStarted;

    private void Start()
    {
        ApplyPixelFont(systemChineseLabels);
        kitchen.SetActive(false);
        breakfastResult.SetActive(false);
        blackout.SetActive(true);
        invitation.SetActive(false);
        phoneDesktop.SetActive(true);
        phoneChat.SetActive(false);
        sentMessage.SetActive(false);
        chatPlay.interactable = false;
        introPlay.interactable = false;
        StartCoroutine(PlayIntro());
        StartConfiguredSounds();
    }

    public void ContinueAfterBreakfast()
    {
        breakfastResult.SetActive(false);
        feedback.enabled = false;
        kitchen.SetActive(false);
        if (cue != null)
            cue.gameObject.SetActive(false);
        invitation.SetActive(true);
        notificationAnimation = StartCoroutine(ShowInvitationNotification());
    }

    private IEnumerator ShowInvitationNotification()
    {
        newChat.gameObject.SetActive(false);
        yield return new WaitForSecondsRealtime(0.7f);

        RectTransform rect = newChat.rectTransform;
        Vector2 destination = rect.anchoredPosition;
        Vector2 origin = destination + Vector2.down * 60f;
        Color color = newChat.color;
        rect.anchoredPosition = origin;
        newChat.color = new Color(color.r, color.g, color.b, 0f);
        newChatButton.interactable = false;
        newChat.gameObject.SetActive(true);
        PlayMessageSound(false);

        yield return Animate(0.3f, progress =>
        {
            rect.anchoredPosition = Vector2.LerpUnclamped(origin, destination, progress);
            newChat.color = new Color(color.r, color.g, color.b, progress);
        });
        newChatButton.interactable = true;
    }

    public void OpenBreakfastChat()
    {
        if (!phoneDesktop.activeInHierarchy || phoneChat.activeSelf)
            return;

        if (notificationAnimation != null)
        {
            StopCoroutine(notificationAnimation);
            notificationAnimation = null;
        }
        phoneDesktop.SetActive(false);
        phoneChat.SetActive(true);
        StartCoroutine(ShowIncomingMessages());
    }

    public void TypeChatReply()
    {
        if (replyStarted || !phoneChat.activeInHierarchy)
            return;

        replyStarted = true;
        StartCoroutine(PlayChatReply());
    }

    private IEnumerator PlayChatReply()
    {
        const string reply = "好，等我有空就去";
        var delay = new WaitForSecondsRealtime(0.045f);
        replyText.color = Color.black;
        for (int length = 1; length <= reply.Length; length++)
        {
            replyText.text = reply.Substring(0, length);
            if (length == 1)
            {
                Color color = sendImage.color;
                color.a = 1f;
                sendImage.color = color;
            }
            if (length < reply.Length)
                yield return delay;
        }

        yield return new WaitForSecondsRealtime(0.7f);
        replyText.text = "";
        Color sendColor = sendImage.color;
        sendColor.a = 0.5f;
        sendImage.color = sendColor;
        yield return PopMessage(sentMessage, true);
        chatPlay.interactable = true;
    }

    private IEnumerator ShowIncomingMessages()
    {
        var delay = new WaitForSecondsRealtime(0.65f);
        foreach (GameObject message in incomingMessages)
        {
            yield return delay;
            yield return PopMessage(message, false);
        }
    }

    private IEnumerator PopMessage(GameObject message, bool send)
    {
        Transform bubble = message.transform;
        Vector3 fullScale = bubble.localScale;
        bubble.localScale = fullScale * 0.8f;
        message.SetActive(true);
        PlayMessageSound(send);
        yield return Animate(0.15f, progress =>
            bubble.localScale = fullScale * Mathf.LerpUnclamped(0.8f, 1f, progress));
    }

    public void ContinueToStreetRun()
    {
        if (!chatPlay.interactable || !phoneChat.activeInHierarchy)
            return;

        chatPlay.interactable = false;
        SceneManager.LoadScene(RaccoonGameState.IsDayTwoScene ? "StreetRun day2" : "StreetRun");
    }

    private void PlayMessageSound(bool send)
    {
        if (messageAudio == null)
        {
            messageAudio = gameObject.AddComponent<AudioSource>();
            messageAudio.playOnAwake = false;
        }
        // 收到消息(receive)与主角发出(send)用不同音效；新字段没填时回退到旧的 messageSound，
        // 旧字段也没有时再用生成的提示音，保证老场景仍有声音。
        AudioClip clip = send ? messageSendSound : messageReceiveSound;
        float volume = send ? messageSendVolume : messageReceiveVolume;
        if (clip == null)
            clip = messageSound;
        if (clip == null && generatedMessageSound == null)
            generatedMessageSound = BuildTone("Message notification", 1250, 0.2f, false);

        messageAudio.PlayOneShot(clip ?? generatedMessageSound, volume);
    }

    private void OnDestroy()
    {
        if (generatedMessageSound != null)
            Destroy(generatedMessageSound);
    }

    private IEnumerator PlayIntro()
    {
        var ding = toasterSound == null ? BuildTone("Temporary toaster ding", 1320, 0.43f, false) : null;
        transitionAudio.PlayOneShot(toasterSound ?? ding, toasterVolume);
        string[] sentences =
        {
            "因为起不来床，已经连续几天吃面包了，好绝望...",
            "在吐司正巧到达你的嘴里的瞬间，按下空格吃掉它吧！"
        };

        var characterDelay = new WaitForSecondsRealtime(0.045f);
        for (int i = 0; i < sentences.Length; i++)
        {
            string sentence = sentences[i];
            for (int length = 1; length <= sentence.Length; length++)
            {
                introDialogue.text = sentence.Substring(0, length);
                if (length < sentence.Length)
                    yield return characterDelay;
            }
            if (i == 0)
                yield return new WaitForSecondsRealtime(0.5f);
        }

        if (ding != null)
            Destroy(ding);
        introPlay.interactable = true;
    }

    public void StartRhythmGame()
    {
        if (!introPlay.interactable || !blackout.activeSelf)
            return;

        introPlay.interactable = false;
        introPlay.gameObject.SetActive(false);
        introDialogue.gameObject.SetActive(false);
        blackout.SetActive(false);
        kitchen.SetActive(true);
        StartCoroutine(PlayRhythmGame());
    }

    /// <summary>
    /// Expands the rhythm chart into absolute-time event lists: each toast launch (with the
    /// beat length of its segment), every prep cue ('*' = toaster beat, '#' = accent) and the
    /// backing-music grid. One pattern character = one beat. "speed" shortens the beat length
    /// of a whole segment, so later segments can speed up without doubling the tempo.
    /// When the chart is disabled, reproduces the old fixed pattern so old scenes still work.
    /// </summary>
    private void BuildChart(out List<LaunchEvent> launches, out List<CueEvent> cues, out List<GridBeat> grid)
    {
        launches = new List<LaunchEvent>();
        cues = new List<CueEvent>();
        grid = new List<GridBeat>();

        if (!useRhythmChart || rhythmChart == null || rhythmChart.Length == 0)
        {
            int[] legacy = { 1, 5, 9, 12, 15, 17, 19, 21, 23, 25 };
            foreach (int beatIndex in legacy)
            {
                for (int n = leadCueBeats; n >= 1; n--)
                    if (beatIndex - n >= 0)
                        cues.Add(new CueEvent { time = (beatIndex - n) * chartBeat, type = CueType.Beat });
                double legacyLaunch = beatIndex * chartBeat;
                cues.Add(new CueEvent { time = legacyLaunch, type = CueType.Launch });
                launches.Add(new LaunchEvent
                {
                    time = legacyLaunch,
                    eatTime = legacyLaunch + toastFlightBeats * chartBeat,
                    beatSeconds = chartBeat
                });
            }
            for (int i = 0; i <= legacy[legacy.Length - 1]; i++)
                grid.Add(new GridBeat { time = i * chartBeat, beatSeconds = chartBeat });
            return;
        }

        double cursor = 0; // absolute seconds from chart start
        foreach (RhythmPhrase phrase in rhythmChart)
        {
            if (phrase == null)
                continue;
            string pattern = phrase.pattern ?? string.Empty;
            int repeats = Mathf.Max(1, phrase.repeats);
            int rest = Mathf.Max(0, phrase.restBeats);
            float segSpeed = Mathf.Max(0.25f, phrase.speed);
            float segBeat = chartBeat / segSpeed; // faster segment => shorter beat

            for (int r = 0; r < repeats; r++)
            {
                for (int i = 0; i < pattern.Length; i++)
                {
                    char c = pattern[i];
                    // Every character is one slot on the music grid, so the backing pulse
                    // follows the real tempo: dense in fast segments, sparse in slow ones.
                    grid.Add(new GridBeat { time = cursor, beatSeconds = segBeat });
                    if (c == '*' || c == '拍')
                        cues.Add(new CueEvent { time = cursor, type = CueType.Beat });
                    else if (c == '#' || c == '井')
                        cues.Add(new CueEvent { time = cursor, type = CueType.Accent });
                    else if (c == 'C' || c == 'c' || c == '吃')
                    {
                        // The eat beat is the judged moment (Space press). The toast starts
                        // moving toastFlightBeats earlier (normally the preceding 'F' beat)
                        // and arrives exactly on this beat. Deriving launch from the eat beat
                        // keeps the flight in sync for every pattern, including *#C which has
                        // no explicit F. A single toaster cue is emitted at that launch beat.
                        double eat = cursor;
                        double launch = cursor - toastFlightBeats * segBeat;
                        cues.Add(new CueEvent { time = launch, type = CueType.Launch });
                        launches.Add(new LaunchEvent { time = launch, eatTime = eat, beatSeconds = segBeat });
                    }
                    cursor += segBeat;
                }
                for (int b = 0; b < rest; b++)
                {
                    grid.Add(new GridBeat { time = cursor, beatSeconds = segBeat });
                    cursor += segBeat;
                }
            }
        }

        // Sort so gameplay and cue playback walk launches in chronological order.
        launches.Sort((a, b) => a.time.CompareTo(b.time));
    }

    private IEnumerator PlayRhythmGame()
    {
        feedback.enabled = false;
        const float perfectWindow = 0.095f;

        List<LaunchEvent> launches;
        List<CueEvent> cues;
        List<GridBeat> grid;
        BuildChart(out launches, out cues, out grid);
        var track = breakfastMusic == null ? BreakfastTrack(grid) : null;
        var good = biteSound == null ? BuildTone("Bite", 1047, 0.18f, false) : null;
        var miss = missSound == null ? BuildTone("Miss", 240, 0.22f, false) : null;
        music.clip = breakfastMusic ?? track;
        music.volume = musicVolume;
        double dspStart = AudioSettings.dspTime;
        double start = dspStart + 0.6;
        double roundEnd = dspStart + roundSeconds;
        music.PlayScheduled(start);
        Coroutine cueRoutine = StartCoroutine(PlayToastCues(start, cues, roundEnd));
        int perfect = 0;
        hitCounter.text = "0";
        Sprite defaultPose = character.sprite;
        Vector2 launchPosition = toast.anchoredPosition;
        // The toast is positioned in the scaled toaster's local coordinates.
        const float mouthHeight = 110f;
        StartCoroutine(UpdateCountdown(roundEnd));

        foreach (LaunchEvent launch in launches)
        {
            double launchAt = start + launch.time;
            double catchAt = start + launch.eatTime; // the judged "eat" beat
            if (catchAt >= roundEnd)
                break;
            // Toast starts at launchAt and travels until catchAt (toastFlightBeats beats).
            float flight = (float)(catchAt - launchAt);
            double readyAt = launchAt - readyLeadBeats * launch.beatSeconds;
            float feedbackTime = launch.beatSeconds * 0.85f;

            // One beat before launch: the toast waits motionless at the launch origin.
            while (AudioSettings.dspTime < readyAt)
                yield return null;
            feedback.enabled = false;
            // The mouth stays closed until the player actually presses Space — opening it
            // here would tie it to the launch instead of to the player's timing.
            PositionToast(toast, launchPosition, mouthHeight, 0f, 0f);
            toast.gameObject.SetActive(true);
            if (cue != null)
                cue.text = "空格  ·  叼住吐司";

            // Hold the ready pose until the real launch moment.
            while (AudioSettings.dspTime < launchAt)
                yield return null;

            Sprite rating;
            bool pressedByPlayer = false;
            while (true)
            {
                float offset = (float)(AudioSettings.dspTime - catchAt);
                float height = mouthHeight + 8f * Mathf.Clamp01(offset / perfectWindow);
                PositionToast(toast, launchPosition, height, Mathf.Clamp01((offset + flight) / flight), 0f);
                if (offset > perfectWindow)
                {
                    rating = lateFeedback;
                    break;
                }
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    // The mouth opens only because of this press, never because of the launch.
                    pressedByPlayer = true;
                    character.sprite = mouthPose;
                    rating = offset < -perfectWindow ? earlyFeedback : perfectFeedback;
                    break;
                }
                yield return null;
            }

            bool caught = rating == perfectFeedback;
            if (caught)
                hitCounter.text = (++perfect).ToString();

            feedback.sprite = rating;
            feedback.enabled = true;
            // Perfect press -> perfect eat; any miss -> lost timming. The automatic launch
            // sound is gone, so this press is the only sound on the launch beat.
            effects.PlayOneShot(caught ? biteSound ?? good : missSound ?? miss,
                caught ? biteVolume : missVolume);
            toast.gameObject.SetActive(!caught);
            // Never overwrite the mouth-open sprite on the same frame as the press — that
            // made the open mouth last a single frame and look like it never happened.
            // A press (perfect or mistimed) keeps mouthPose; only a total no-press shows miss.
            if (!pressedByPlayer)
                character.sprite = missPose;

            if (!caught && AudioSettings.dspTime < catchAt)
            {
                yield return null;
                while (AudioSettings.dspTime < catchAt)
                {
                    float rise = Mathf.Clamp01((float)((AudioSettings.dspTime - catchAt + flight) / flight));
                    PositionToast(toast, launchPosition, mouthHeight, rise, 0f);
                    yield return null;
                }
            }

            float spillHeight = Mathf.Max(mouthHeight, toast.anchoredPosition.y);
            double reactionAt = AudioSettings.dspTime;
            // Hold the open-mouth pose long enough to be seen (~1/4 beat) before chewing.
            float mouthHold = feedbackTime * 0.25f;
            do
            {
                float elapsed = (float)(AudioSettings.dspTime - reactionAt);
                float progress = Mathf.Clamp01(elapsed / feedbackTime);
                if (caught)
                {
                    if (elapsed < mouthHold)
                        character.sprite = mouthPose; // visible open mouth on the press
                    else
                    {
                        float chew = Mathf.Clamp01((elapsed - mouthHold) / (feedbackTime - mouthHold));
                        int frame = Mathf.Min(Mathf.FloorToInt(chew * eatPoses.Length), eatPoses.Length - 1);
                        character.sprite = eatPoses[frame];
                    }
                }
                else
                    PositionToast(toast, launchPosition, spillHeight, 1f, 0.62f * progress);

                yield return null;
            } while (AudioSettings.dspTime < reactionAt + feedbackTime);

            character.sprite = defaultPose;
            toast.gameObject.SetActive(false);
        }
        while (AudioSettings.dspTime < roundEnd)
            yield return null;

        countdown.text = "00 : 00";
        // Hard-stop the parallel cue track so no late launch "ding" leaks into the results.
        if (cueRoutine != null)
            StopCoroutine(cueRoutine);
        // Fade the background music out instead of cutting it abruptly, then stop it.
        StartCoroutine(FadeOutMusic());
        Destroy(track);
        Destroy(good);
        Destroy(miss);
        ShowBreakfastResult(perfect);
    }

    /// <summary>Fades the music source from its current volume down to 0, then stops it.</summary>
    private IEnumerator FadeOutMusic()
    {
        if (music == null || !music.isPlaying || musicFadeSeconds <= 0f)
        {
            if (music != null)
                music.Stop();
            yield break;
        }

        float from = music.volume;
        float elapsed = 0f;
        while (elapsed < musicFadeSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            music.volume = Mathf.Lerp(from, 0f, Mathf.Clamp01(elapsed / musicFadeSeconds));
            yield return null;
        }
        music.volume = 0f;
        music.Stop();
    }

    /// <summary>
    /// Independent, dspTime-driven cue track. Runs in parallel with the gameplay loop so
    /// beat hints are never delayed by the previous toast's feedback animation.
    /// Automatic sounds: '*' = toaster beat, '#' = tick, launch beat = toaster.
    /// The perfect/miss judgment sound is produced by the Space press in the gameplay loop.
    /// </summary>
    private IEnumerator PlayToastCues(double start, List<CueEvent> cues, double roundEnd)
    {
        if (beatCueSound == null && accentCueSound == null && launchSound == null)
            yield break;

        double begin = AudioSettings.dspTime;
        cues.Sort((a, b) => a.time.CompareTo(b.time));
        foreach (CueEvent cue in cues)
        {
            double cueAt = start + cue.time;
            // Never schedule anything at or after the round end, so a late cue never
            // rings out over the results screen.
            if (cueAt >= roundEnd)
                break;
            if (cueAt < begin)
                continue;
            while (AudioSettings.dspTime < cueAt)
                yield return null;
            if (AudioSettings.dspTime < roundEnd)
                PlayCue(cue.type);
        }
    }

    /// <summary>Plays one prep cue through the shared effects source.</summary>
    private void PlayCue(CueType type)
    {
        if (type == CueType.Launch)
        {
            if (launchSound != null && launchVolume > 0f)
                effects.PlayOneShot(launchSound, launchVolume);
        }
        else if (type == CueType.Accent)
        {
            if (accentCueSound != null && accentCueVolume > 0f)
                effects.PlayOneShot(accentCueSound, accentCueVolume);
        }
        else if (beatCueSound != null && beatCueVolume > 0f)
        {
            effects.PlayOneShot(beatCueSound, beatCueVolume);
        }
    }

    private IEnumerator UpdateCountdown(double roundEnd)
    {
        int displayed = -1;
        while (displayed != 0)
        {
            int remaining = Mathf.Max(0, Mathf.CeilToInt((float)(roundEnd - AudioSettings.dspTime)));
            if (remaining != displayed)
            {
                countdown.text = $"00 : {remaining:00}";
                displayed = remaining;
            }
            yield return null;
        }
    }

    private static void PositionToast(RectTransform toast, Vector2 launchPosition, float mouthHeight, float rise, float offset)
    {
        float spill = Mathf.Max(0f, offset);
        toast.anchoredPosition = new Vector2(launchPosition.x + 840f * spill,
            Mathf.Lerp(launchPosition.y, mouthHeight, rise) + 130f * spill - 420f * spill * spill);
        toast.localRotation = Quaternion.Euler(0, 0, -160f * spill);
    }

    private static AudioClip BreakfastTrack(List<GridBeat> grid)
    {
        const int rate = 22050;
        int[] melody = { 392, 494, 587, 494, 440, 523, 659, 523 };

        // Lay the pulse on the rhythm chart's own grid, so the backing music follows the
        // same beat spacing as the cues instead of droning an unrelated fixed tempo.
        if (grid != null && grid.Count > 0)
        {
            float length = Mathf.Max(1f, (float)grid[grid.Count - 1].time + grid[grid.Count - 1].beatSeconds + 0.5f);
            var samples = new float[Mathf.CeilToInt(length * rate)];
            for (int index = 0; index < grid.Count; index++)
            {
                GridBeat slot = grid[index];
                float at = (float)slot.time;
                float beat = slot.beatSeconds;
                MixBreakfastNote(samples, rate, at, melody[index % melody.Length], beat * 0.36f, 0.14f);
                MixBreakfastNote(samples, rate, at, index % 4 == 0 ? 105 : 155, 0.09f, 0.20f);
                MixBreakfastNote(samples, rate, at + beat * 0.5f, 784, 0.08f, 0.045f);
            }
            var result = AudioClip.Create("Breakfast rhythm backing", samples.Length, 1, rate, false);
            result.SetData(samples, 0);
            return result;
        }

        // Fallback: an empty chart still gets a plain, steady grid.
        var plain = new float[Mathf.CeilToInt(30f * rate)];
        for (int i = 0; i < 50; i++)
            MixBreakfastNote(plain, rate, i * 0.6f, melody[i % melody.Length], 0.22f, 0.14f);
        var fallback = AudioClip.Create("Breakfast rhythm backing", plain.Length, 1, rate, false);
        fallback.SetData(plain, 0);
        return fallback;
    }

    private static void MixBreakfastNote(float[] samples, int rate, float at, int pitch, float duration, float volume)
    {
        int first = Mathf.RoundToInt(at * rate);
        int length = Mathf.Min(Mathf.RoundToInt(duration * rate), samples.Length - first);
        for (int i = 0; i < length; i++)
        {
            float time = i / (float)rate;
            float envelope = Mathf.Clamp01(time * 350f) * Mathf.Clamp01(1f - time / duration);
            samples[first + i] += volume * envelope * Mathf.Sin(time * pitch * 2f * Mathf.PI);
        }
    }

    private void ShowBreakfastResult(int perfect)
    {
        int stars = StarsFromCount(perfect, stars3Perfect, stars2Perfect, stars1Perfect);
        RaccoonGameState.BreakfastStars = stars;
        AudioClip starCue = StarClip(stars, star3Sound, star2Sound, star1Sound, star0Sound);
        if (starCue != null)
            effects.PlayOneShot(starCue, starSoundVolume);
        Sprite result = resultSprites[stars];
        if (result == null)
            result = Resources.Load<Sprite>($"breakfast/brekfast_end_{stars}star");

        resultImage.sprite = result;
        resultImage.enabled = result != null;
        breakfastResult.SetActive(true);
    }
}
