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
    private const float SlideHoldPhase = 0.58f;
    [SerializeField] private Transform obstacleRoot;
    [SerializeField] private Text countdown;
    private const int RunSeconds = 60;
    [SerializeField] private Text instructions, collisionCount, resultStars, resultCount, resultComment;
    [SerializeField] private AudioSource audioSource, musicSource;
    [SerializeField] private AudioClip doorSound, jumpSound, slideSound, bumpSound, music;
    [SerializeField, Min(1f)] private float speed = 285f;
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
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        Vector2 origin = runner.anchoredPosition;
        Vector2 courseOrigin = course.anchoredPosition;
        Vector3 obstacleOrigin = obstacleRoot.localPosition;
        float entranceX = subwayEntrance.anchoredPosition.x + courseOrigin.x;
        Image[] obstacles = obstacleRoot.GetComponentsInChildren<Image>();
        PlaceObstacles(obstacles, origin.x, entranceX);
        collisionCount.text = "0";
        countdown.text = "01 : 00";
        float deadline = Time.unscaledTime + RunSeconds;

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
            bool running = Input.GetKey(KeyCode.RightArrow);
            if (running)
            {
                distance += speed * dt;
                runTime += dt;
            }
            else
            {
                runTime = 0f;
            }
            course.anchoredPosition = courseOrigin + Vector2.left * distance;
            obstacleRoot.localPosition = obstacleOrigin + Vector3.left * distance;
            jumpLeft = AdvancePose(jumpLeft, dt, jumpDuration * 0.5f, Input.GetKey(KeyCode.UpArrow));
            slideLeft = AdvancePose(slideLeft, dt, slideDuration * (1f - SlideHoldPhase), Input.GetKey(KeyCode.DownArrow));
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
                obstacle.GetWorldCorners(hazard);
                float left = Mathf.Lerp(hazard[0].x, hazard[2].x, 0.2f);
                float right = Mathf.Lerp(hazard[0].x, hazard[2].x, 0.8f);
                if (hitMin.x >= right || hitMax.x <= left)
                    continue;

                bool requiresSlide = obstacle.name == "langan" || obstacle.name == "stop" ||
                                     obstacle.name == "wurenji" || obstacle.name == "yi";
                float clearance = Mathf.Lerp(hazard[0].y, hazard[2].y, 0.75f);
                if (requiresSlide ? sliding : jumpLeft > 0f && hitMin.y >= clearance)
                    continue;

                touched[i] = true;
                collisions++;
                collisionCount.text = collisions.ToString();
                audioSource.PlayOneShot(bump, 0.65f);
                Color color = obstacleArt.color;
                color.a = 0.5f;
                obstacleArt.color = color;
            }
            subwayEntrance.GetWorldCorners(entrance);
            reachedEntrance = hitMax.x >= entrance[0].x && hitMin.x <= entrance[2].x &&
                              hitMax.y >= entrance[0].y && hitMin.y <= entrance[2].y;
            if (!reachedEntrance)
                yield return null;
        }

        musicSource.Stop();
        if (instructions != null)
            instructions.text = reachedEntrance ? "地铁入口" : "时间到";
        int stars = !reachedEntrance ? 0 : collisions == 0 ? 3 : collisions <= 2 ? 2 : collisions <= 4 ? 1 : 0;
        RaccoonGameState.StreetRunStars = stars;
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

    private void PlaceObstacles(Image[] order, float startX, float entranceX)
    {
        for (int i = order.Length - 1; i > 0; i--)
        {
            int other = UnityEngine.Random.Range(0, i + 1);
            (order[i], order[other]) = (order[other], order[i]);
        }

        const float startBuffer = 900f;
        const float endBuffer = 750f;
        float courseLength = entranceX - endBuffer - startX - startBuffer;
        for (int i = 0; i < order.Length; i++)
        {
            float progress = (i + UnityEngine.Random.Range(0.46f, 0.54f)) / order.Length;
            // Compress spacing toward the station while keeping each obstacle in its slot.
            float positionOnCourse = progress * (1.6f - 0.6f * progress);
            float x = startX + startBuffer + courseLength * positionOnCourse;
            RectTransform obstacle = order[i].rectTransform;
            Vector3 position = obstacle.localPosition;
            position.x = obstacleRoot.InverseTransformPoint(course.parent.TransformPoint(new Vector3(x, 0f))).x;
            obstacle.localPosition = position;
        }
    }

    private static float AdvancePose(float timeLeft, float delta, float holdAt, bool held)
    {
        float next = Mathf.Max(0f, timeLeft - delta);
        return held && timeLeft >= holdAt ? Mathf.Max(next, holdAt) : next;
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
            int frame = Mathf.FloorToInt(runTime * 13f) % runFrames.Length;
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

    public void GoToPlatform() => SceneManager.LoadScene("SubwayPlatform");
}
