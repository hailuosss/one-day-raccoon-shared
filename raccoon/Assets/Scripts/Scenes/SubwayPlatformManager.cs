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
    [SerializeField] private AnimationCurve passengerFlow;
    [SerializeField, Range(0f, 1f)] private float clearThreshold = 0.43f;
    [SerializeField, Min(2f)] private float boardingSeconds = 15f;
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
        StartCoroutine(PlayIntro());
        StartConfiguredSounds();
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

    private IEnumerator BoardTrain()
    {
        const int needed = 10;
        int progress = 0;
        float start = Time.unscaledTime;
        float lastPress = float.NegativeInfinity;
        var push = Cue(null, "Boarding step", 340, 0.16f);
        var blocked = Cue(null, "Crowd collision", 125, 0.20f);
        var clearColor = new Color32(99, 148, 120, 255);
        var busyColor = new Color32(176, 101, 81, 255);
        boardingSteps.text = "0";
        if (progressBar != null)
            progressBar.normalizedValue = 0f;
        ShowBoardingFeedback(2);
        while (progress < needed)
        {
            float elapsed = Time.unscaledTime - start;
            float remaining = Mathf.Max(0f, boardingSeconds - elapsed);
            boardingTime.text = $"00 : {Mathf.CeilToInt(remaining):00}";
            if (remaining <= 0f)
                break;

            float flow = Mathf.Clamp01(passengerFlow.Evaluate(elapsed / boardingSeconds));
            bool clear = flow <= clearThreshold;
            flowBar.normalizedValue = flow;
            flowFill.color = clear ? clearColor : busyColor;
            if (Input.GetKeyDown(KeyCode.Space) && elapsed - lastPress >= 0.32f)
            {
                lastPress = elapsed;
                progress = Mathf.Clamp(progress + (clear ? 1 : -1), 0, needed);
                if (progressBar != null)
                    progressBar.normalizedValue = (float)progress / needed;
                boardingSteps.text = progress.ToString();
                ShowBoardingFeedback(clear ? 0 : 1);
                audioSource.PlayOneShot(clear ? push : blocked, 0.55f);
            }
            else if (elapsed - lastPress >= 0.7f)
            {
                ShowBoardingFeedback(clear ? 3 : 2);
            }
            yield return null;
        }

        int stars = progress >= needed ? 3 : progress >= 7 ? 2 : progress >= 4 ? 1 : 0;
        RaccoonGameState.SubwayPlatformStars = stars;
        RaccoonGameState.BoardedTrain = progress >= needed;
        ShowBoardingFeedback(-1);

        Image resultImage = boardingResult.GetComponent<Image>();
        resultImage.sprite = Resources.Load<Sprite>($"subway2/subway_end_{stars}star");
        resultImage.enabled = resultImage.sprite != null;
        boardingResult.transform.SetAsLastSibling();
        boardingResult.SetActive(true);
    }

    public void GoToOffice()
    {
        RaccoonGameState.BoardedTrain = null;
        SceneManager.LoadScene("SlideLayout");
    }
}
