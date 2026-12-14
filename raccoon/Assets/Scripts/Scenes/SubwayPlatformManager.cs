using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class SubwayPlatformManager : RaccoonScene
{
    [SerializeField] private Text[] labels;
    [SerializeField] private GameObject introPage, stationBackdrop;
    [SerializeField] private Text introDialogue;
    [SerializeField] private Button introPlay;
    [SerializeField] private GameObject passengerDialoguePage, passengerJia, passengerYi;
    [SerializeField] private Text passengerDialogue, passengerName;
    [SerializeField] private Button passengerNext;
    private int passengerLineIndex;
    [SerializeField] private AudioSource audioSource, musicSource;
    [SerializeField] private AudioClip doorSound, jumpSound, slideSound, bumpSound, trainSound, music;
    [SerializeField] private RectTransform train, leftDoor, rightDoor;
    [SerializeField] private GameObject platform, stationCaption;
    [SerializeField] private Text stationLine;
    [SerializeField] private Button stationNext;
    [SerializeField] private GameObject boarding, boardingResult;
    [SerializeField] private RectTransform commuter, exitStream;
    [SerializeField] private Slider flowBar, progressBar;
    [SerializeField] private Text boardingStatus, boardingTime, boardingOutcome;
    [SerializeField] private Image flowFill;
    [SerializeField] private AnimationCurve passengerFlow;
    [SerializeField, Range(0f, 1f)] private float clearThreshold = 0.43f;
    [SerializeField, Min(2f)] private float boardingSeconds = 11f;
    private readonly List<AudioClip> temporaryAudio = new();
    private int dialogueIndex;

    private void Start()
    {
        ApplyPixelFont(labels);
        stationBackdrop.SetActive(false);
        if (platform != null)
            platform.SetActive(false);
        if (stationCaption != null)
            stationCaption.SetActive(false);
        passengerDialoguePage.SetActive(false);
        boarding.SetActive(false);
        boardingResult.SetActive(false);
        introPage.SetActive(true);
        introPlay.interactable = false;
        StartCoroutine(PlayIntro());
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
        if (passengerLineIndex < PassengerLines.Length)
        {
            StartCoroutine(PlayPassengerLine());
            return;
        }

        passengerDialoguePage.SetActive(false);
        StartCoroutine(ArriveAtPlatform());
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

        passengerNext.interactable = true;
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

    private IEnumerator ArriveAtPlatform()
    {
        Vector2 parked = train.anchoredPosition;
        train.anchoredPosition = parked + Vector2.right * 1120f;
        train.gameObject.SetActive(true);
        audioSource.PlayOneShot(Cue(trainSound, "Train arrival", 80, 1.8f), 0.65f);
        for (float time = 0; time < 1.9f; time += Time.unscaledDeltaTime)
        {
            float remaining = 1f - time / 1.9f;
            train.anchoredPosition = parked + Vector2.right * (1120f * remaining * remaining);
            yield return null;
        }
        train.anchoredPosition = parked;
        if (platform != null)
            platform.SetActive(true);
        if (stationCaption != null)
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
        RaccoonGameState.SubwayPlatformStars = success ? 3 : 0;
        RaccoonGameState.BoardedTrain = success;
        yield return new WaitForSecondsRealtime(0.3f);
        boarding.SetActive(false);
        boardingOutcome.text = success ? "她挤上了车，门贴着背包关上。"
            : "车门在她面前关上了。她等了下一班。";
    }

    public void GoToOffice()
    {
        RaccoonGameState.BoardedTrain = null;
        SceneManager.LoadScene("SlideLayout");
    }
}
