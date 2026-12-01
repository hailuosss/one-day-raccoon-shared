using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class CommuteSequence : MonoBehaviour
{
    private static readonly Vector2 Frame = new Vector2(960, 540);
    private static readonly Color Ink = new Color32(43, 43, 41, 255);
    [SerializeField] private bool stationScene;
    [SerializeField] private bool officeScene;
    [SerializeField] private Text[] labels;
    [SerializeField] private GameObject street, result, openingBlackout;
    [SerializeField] private RectTransform runner, standingArt, slidingArt, course, subwayEntrance;
    [SerializeField] private RectTransform[] obstacles;
    [SerializeField] private Text instructions, collisionCount, resultStars, resultCount, resultComment;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip doorSound, jumpSound, slideSound, bumpSound, trainSound, music;
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private RectTransform train, leftDoor, rightDoor;
    [SerializeField] private GameObject platform, stationCaption;
    [SerializeField] private Text stationLine;
    [SerializeField] private Button stationNext;
    [Header("Subway boarding")]
    [SerializeField] private GameObject boarding, boardingResult;
    [SerializeField] private RectTransform commuter, exitStream;
    [SerializeField] private Slider flowBar, progressBar;
    [SerializeField] private Text boardingStatus, boardingTime, boardingOutcome;
    [SerializeField] private Image flowFill;
    [SerializeField] private AnimationCurve passengerFlow;
    [SerializeField, Range(0f, 1f)] private float clearThreshold = 0.43f;
    [SerializeField, Min(2f)] private float boardingSeconds = 11f;
    [Header("Office dialogue")]
    [SerializeField] private GameObject memo;
    [SerializeField] private Text officeLine;
    [SerializeField] private Button officeNext;
    private static bool? boardedTrain;
    [SerializeField, Min(1f)] private float speed = 310f;
    private readonly System.Collections.Generic.List<AudioClip> temporaryAudio = new();
    private int dialogueIndex;

    private void Start()
    {
        var pixelFont = Resources.Load<Font>("点点像素体-方形");
        var defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        foreach (Text label in labels)
            if (label != null && pixelFont != null && (label.font == null || label.font == defaultFont))
                label.font = pixelFont;
        if (officeScene)
        {
            if (boardedTrain == false)
                officeLine.text = "同事发来消息：你到哪了？";
            boardedTrain = null;
        }
        else if (stationScene)
            StartCoroutine(ArriveAtPlatform());
        else
            StartCoroutine(Run());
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
        clip = RaccoonOpening.BuildTone(name, pitch, duration, false);
        temporaryAudio.Add(clip);
        return clip;
    }

    private IEnumerator Run()
    {
        openingBlackout.SetActive(true);
        audioSource.PlayOneShot(Cue(doorSound, "Door latch", 145, 0.26f));
        yield return new WaitForSecondsRealtime(0.34f);
        openingBlackout.SetActive(false);
        var jump = Cue(jumpSound, "Jump", 440, 0.13f);
        var slide = Cue(slideSound, "Slide", 230, 0.15f);
        var bump = Cue(bumpSound, "Collision", 110, 0.25f);
        musicSource.clip = music != null ? music : BuildRunBeat();
        musicSource.Play();
        Vector2 origin = runner.anchoredPosition;
        Vector2 courseOrigin = course.anchoredPosition;
        const float jumpDuration = 0.72f;
        const float slideDuration = 0.64f;
        float jumpLeft = 0f;
        float slideLeft = 0f;
        float distance = 0f;
        float elapsed = 0f;
        int collisions = 0;
        var touched = new bool[obstacles.Length];
        var feet = new Vector3[4];
        var hazard = new Vector3[4];
        while (subwayEntrance.anchoredPosition.x + courseOrigin.x - distance > origin.x)
        {
            float dt = Time.deltaTime;
            distance += speed * dt;
            elapsed += dt;
            course.anchoredPosition = courseOrigin + Vector2.left * distance;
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
            standingArt.gameObject.SetActive(!sliding);
            slidingArt.gameObject.SetActive(sliding);
            standingArt.localRotation = Quaternion.Euler(0, 0, jumpLeft > 0f ? -8f : Mathf.Sin(elapsed * 23f) * 3f);
            (sliding ? slidingArt : standingArt).GetWorldCorners(feet);
            for (int i = 0; i < obstacles.Length; i++)
            {
                if (touched[i])
                    continue;
                obstacles[i].GetWorldCorners(hazard);
                if (feet[0].x >= hazard[2].x || feet[2].x <= hazard[0].x ||
                    feet[0].y >= hazard[2].y || feet[2].y <= hazard[0].y)
                    continue;
                touched[i] = true;
                collisionCount.text = "碰撞 " + ++collisions;
                audioSource.PlayOneShot(bump, 0.65f);
                obstacles[i].GetComponent<CanvasGroup>().alpha = 0.44f;
            }
            yield return null;
        }

        musicSource.Stop();
        runner.gameObject.SetActive(false);
        instructions.text = "地铁入口";
        yield return new WaitForSecondsRealtime(0.35f);
        street.SetActive(false);
        int stars = collisions == 0 ? 3 : collisions <= 2 ? 2 : collisions <= 4 ? 1 : 0;
        resultStars.text = new string('★', stars) + new string('☆', 3 - stars);
        resultCount.text = "碰撞 " + collisions;
        resultComment.text = collisions <= 2 ? "她赶在关门前跑进了站。" : "她扶着栏杆缓了一口气。";
        result.SetActive(true);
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

    private IEnumerator ArriveAtPlatform()
    {
        Vector2 parked = train.anchoredPosition;
        train.anchoredPosition = parked + Vector2.right * 1120f;
        audioSource.PlayOneShot(Cue(trainSound, "Train arrival", 80, 1.8f), 0.65f);
        for (float time = 0; time < 1.9f; time += Time.unscaledDeltaTime)
        {
            float remaining = 1f - time / 1.9f;
            train.anchoredPosition = parked + Vector2.right * (1120f * remaining * remaining);
            yield return null;
        }
        train.anchoredPosition = parked;
        platform.SetActive(true);
        stationCaption.SetActive(true);
    }

    public void AdvancePlatform()
    {
        if (dialogueIndex++ == 0)
        {
            stationLine.text = "乘客：又是凌晨，谁起得来。";
            return;
        }
        stationLine.text = "车门开了。";
        stationNext.gameObject.SetActive(false);
        StartCoroutine(OpenTrainDoors());
    }

    private IEnumerator OpenTrainDoors()
    {
        Vector2 left = leftDoor.anchoredPosition;
        Vector2 right = rightDoor.anchoredPosition;
        yield return MoveTrainDoors(left, right, 0f, 65f);
        yield return new WaitForSecondsRealtime(0.45f);
        stationCaption.SetActive(false);
        boarding.SetActive(true);
        yield return BoardTrain();
        yield return MoveTrainDoors(left, right, 65f, 0f);
        boardingResult.SetActive(true);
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

    private IEnumerator BoardTrain()
    {
        const int needed = 5;
        int progress = 0;
        float elapsed = 0f;
        float lastPress = -1f;
        Vector2 origin = commuter.anchoredPosition;
        Vector2 flowOrigin = exitStream.anchoredPosition;
        var push = Cue(null, "Boarding step", 340, 0.16f);
        var blocked = Cue(null, "Crowd collision", 125, 0.20f);
        var clearColor = new Color32(99, 148, 120, 255);
        var busyColor = new Color32(176, 101, 81, 255);
        while (elapsed < boardingSeconds && progress < needed)
        {
            float flow = Mathf.Clamp01(passengerFlow.Evaluate(elapsed / boardingSeconds));
            bool clear = flow <= clearThreshold;
            flowBar.value = flow;
            flowFill.color = clear ? clearColor : busyColor;
            boardingTime.text = Mathf.CeilToInt(boardingSeconds - elapsed) + " 秒";
            exitStream.anchoredPosition = flowOrigin + Vector2.right * Mathf.Repeat(elapsed * 76f, 90f);
            exitStream.GetComponent<CanvasGroup>().alpha = Mathf.Lerp(0.10f, 0.88f, flow);
            if (Input.GetKeyDown(KeyCode.Space) && elapsed - lastPress >= 0.32f)
            {
                lastPress = elapsed;
                progress = Mathf.Clamp(progress + (clear ? 1 : -1), 0, needed);
                progressBar.value = progress / (float)needed;
                boardingStatus.text = clear ? "挤进了一步" : "被下车的人挤了回来";
                audioSource.PlayOneShot(clear ? push : blocked, 0.55f);
            }
            else if (elapsed - lastPress > 0.7f)
                boardingStatus.text = clear ? "有空档，按空格" : "人还在下车，先等等";
            commuter.anchoredPosition = origin + new Vector2(27f, 14f) * progress;
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        bool success = progress >= needed;
        boardedTrain = success;
        yield return new WaitForSecondsRealtime(0.3f);
        boarding.SetActive(false);
        boardingOutcome.text = success ? "她挤上了车，门贴着背包关上。"
            : "车门在她面前关上了。她等了下一班。";
    }

    public void GoToOffice() => SceneManager.LoadScene("Office");

    public void AdvanceOffice()
    {
        if (dialogueIndex++ == 0)
        {
            memo.SetActive(true);
            officeLine.text = "同事：昨天那版挺好的。今天照着改回第一版就行。";
            return;
        }
        if (dialogueIndex == 2)
        {
            officeLine.text = "她把便签压在石头下，抬头看了一眼窗外的树。";
            return;
        }
        SceneManager.LoadScene("SlideLayout");
    }
}
