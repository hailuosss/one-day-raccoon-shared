using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class StreetRunManager : RaccoonScene
{
    [SerializeField] private Text[] labels;
    [SerializeField] private GameObject street, result, introPage;
    [SerializeField] private Text introDialogue;
    [SerializeField] private Button introPlay;
    [SerializeField] private RectTransform runner, course, subwayEntrance;
    [SerializeField] private Image runnerArt;
    [SerializeField] private Sprite idleFrame;
    [SerializeField] private Sprite[] runFrames, jumpFrames, slideFrames;
    [SerializeField] private float[] runFrameHeights;
    [SerializeField] private Vector2[] runFrameOffsets;
    [SerializeField] private float[] jumpHeights, slideHeights;
    [SerializeField] private Transform obstacleRoot;
    [SerializeField] private Text countdown;
    private const int RunSeconds = 60;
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
    [Tooltip("障碍间隙的安全下限（赛道局部单位）；正常时间隙由赛道长度自动均分，此处仅作贴满时的保护")]
    [SerializeField, Min(0f)] private float obstacleMinGap = 60f;
    [Tooltip("每个障碍模板复用几次（1 = 不复用）。复用后短障碍成簇排在赛道前段、整体更密")]
    [SerializeField, Min(1)] private int obstacleRepeats = 1;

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

    private sealed class MovingObstacle
    {
        public RectTransform rect;
        public Image image;
        public float extraSpeed;
        public bool requiresSlide;
        public bool touched;
    }

    private readonly List<Image> clonedObstacles = new();
    private readonly List<MovingObstacle> liveMoving = new();
    private bool[][] movingFired;
    private readonly List<AudioClip> temporaryAudio = new();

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

    private void OnDestroy()
    {
        foreach (AudioClip clip in temporaryAudio)
            Destroy(clip);
    }

    // RightArrow starts the run from the intro page (the button still works too).
    // Once started, the runner keeps moving on its own — no need to hold the key.
    private void Update()
    {
        if (introPage != null && introPage.activeSelf && introPlay != null &&
            introPlay.interactable && Input.GetKeyDown(KeyCode.RightArrow))
            StartRun();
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
        string[] sentences =
        {
            "这个破班，真的要上吗？！每天地铁通勤单程两小时的日子，什么时候是个头啊！",
            "长按→开始向地铁冲刺，遇到路障需要及时起跳↑或滑铲↓"
        };
        var delay = new WaitForSecondsRealtime(0.045f);
        for (int i = 0; i < sentences.Length; i++)
        {
            string sentence = sentences[i];
            for (int length = 1; length <= sentence.Length; length++)
            {
                introDialogue.text = sentence.Substring(0, length);
                if (length < sentence.Length)
                    yield return delay;
            }

            if (i == 0)
                yield return new WaitForSecondsRealtime(0.5f);
        }

        introPlay.interactable = true;
    }

    public void StartRun()
    {
        if (!introPage.activeSelf || !introPlay.interactable)
            return;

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
        PlaceObstacles(obstacles, origin.x, entranceX);
        collisionCount.text = "0";
        countdown.text = "01 : 00";
        float deadline = Time.unscaledTime + RunSeconds;
        RectTransform viewport = course.parent as RectTransform;
        // anchoredPosition is measured from the viewport centre, so use half-width here
        // instead of rect.xMax / xMin (those are relative to the viewport pivot).
        float halfView = viewport != null ? viewport.rect.width * 0.5f : 1000f;
        float spawnRight = halfView;
        float killLeft = -halfView - 300f;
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
        const float jumpDuration = 0.84f;
        const float slideDuration = 0.76f;
        float jumpLeft = 0f;
        float slideLeft = 0f;
        float distance = 0f;
        float runTime = 0f;
        int collisions = 0;
        var touched = new bool[obstacles.Length];
        var hazard = new Vector3[4];
        var entrance = new Vector3[4];
        bool reachedEntrance = false;
        int shownSeconds = RunSeconds;
        while (!reachedEntrance)
        {
            int seconds = Mathf.Max(0, Mathf.CeilToInt(deadline - Time.unscaledTime));
            if (seconds != shownSeconds)
            {
                countdown.text = $"{seconds / 60:00} : {seconds % 60:00}";
                shownSeconds = seconds;
            }
            if (seconds == 0)
                break;

            float dt = Time.deltaTime;
            // Auto-run once started: the runner animates and the course scrolls left on its own.
            // Speed ramps linearly from speed to maxSpeed over the whole run.
            float runProgress = Mathf.Clamp01(1f - (deadline - Time.unscaledTime) / RunSeconds);
            float currentSpeed = Mathf.Lerp(speed, Mathf.Max(speed, maxSpeed), runProgress);
            distance += currentSpeed * dt;
            runTime += dt;
            bool running = true;
            course.anchoredPosition = courseOrigin + Vector2.left * distance;
            obstacleRoot.localPosition = obstacleOrigin + Vector3.left * distance;
            UpdateMovingObstacles(runProgress * RunSeconds, dt, currentSpeed, spawnRight, killLeft);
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
        if (instructions != null)
            instructions.text = reachedEntrance ? "地铁入口" : "时间到";
        int stars = !reachedEntrance ? 0 : collisions == 0 ? 3 : collisions <= 2 ? 2 : collisions <= 4 ? 1 : 0;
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
        resultsArt.sprite = Resources.Load<Sprite>($"subway1/run_end_{stars}star");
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
        int repeats = Mathf.Max(1, obstacleRepeats);
        var all = new List<Image>();
        foreach (Image template in templates)
        {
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

    private void ClearSpawnedObstacles()
    {
        foreach (Image clone in clonedObstacles)
            if (clone != null)
                Destroy(clone.gameObject);
        clonedObstacles.Clear();
        foreach (MovingObstacle mover in liveMoving)
            if (mover.rect != null)
                Destroy(mover.rect.gameObject);
        liveMoving.Clear();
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

    private void PlaceObstacles(Image[] order, float startX, float entranceX)
    {
        const float startBuffer = 900f;
        const float endBuffer = 750f;
        float courseStart = startX + startBuffer;
        float courseLength = entranceX - endBuffer - courseStart;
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
