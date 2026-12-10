using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class SlideLayoutManager : RaccoonScene
{
    private static readonly Color Ink = new Color32(43, 43, 41, 255);

    [System.Serializable]
    private sealed class Piece
    {
        public RectTransform art;
        public RectTransform[] destinations;
        public int initialTurns;
        public int[] targetTurns;
        [System.NonSerialized] public Vector2 tray;
        [System.NonSerialized] public int turns;
        [System.NonSerialized] public bool placed;
    }

    [SerializeField] private RectTransform workspace;
    [SerializeField] private GameObject work, result, trip, evening;
    [SerializeField] private GameObject[] layoutGuides;
    [SerializeField] private Piece[] pieces;
    [SerializeField] private Text[] labels;
    [SerializeField] private Text timeLabel, pageLabel, feedback, wagesLabel, pagesLabel;
    [Header("Evening phone")]
    [SerializeField] private GameObject inbox, friendChat, familyChat, friendUnread, familyUnread;
    [Header("Reply rules")]
    [SerializeField] private GameObject replyRules, replyPlay, replyResult, replyPicker, replyChoices;
    [SerializeField] private Button[] contacts;
    [SerializeField] private Text[] choices;
    [SerializeField] private Text replyClock, replyFrom, replyPrompt, replyFeedback, replyScore;
    [SerializeField, Min(1f)] private float replySeconds = 30f;
    [SerializeField] private ReplyTask[] replyTasks;
    [Header("Phone home")]
    [SerializeField] private GameObject phoneHome, shop, news, article, nightRoom, knockDialogue;
    [SerializeField] private Text wallet, shopStatus, articleTitle, articleBody, knockLine;
    [SerializeField] private Button knockNext;
    [SerializeField] private ShopItem[] shopItems;
    [SerializeField] private Article[] articles;
    private int balance;
    [Header("05-01 — Doorway")]
    [SerializeField] private RectTransform nightDoorLeaf, raccoonPaw;
    [SerializeField] private GameObject doorwayOutside;
    [SerializeField, TextArea(1, 3)] private string[] doorwayDialogue;
    private int doorwayLine;
    private bool doorOpened;

    [System.Serializable]
    private sealed class ShopItem
    {
        public string name;
        public int price;
        public Button buyButton;
        public Text buyLabel;
        public GameObject roomDecoration;
        [System.NonSerialized] public bool bought;
    }

    [System.Serializable]
    private sealed class Article
    {
        public string title;
        [TextArea(3, 6)] public string body;
    }

    [System.Serializable]
    private sealed class ReplyTask
    {
        public string contact;
        public string prompt;
        public string[] options;
        public int correctOption;
        public int priority;
    }

    private float replyRemaining;
    private bool replying;
    private bool[] answered;
    private int selectedContact = -1;
    private int correctReplies;
    [SerializeField] private Slider travelProgress;
    [SerializeField] private RectTransform runner, travelStart, travelEnd;
    [SerializeField] private AudioSource audioSource, musicSource;
    [SerializeField] private AudioClip pickupSound, placeSound, completeSound, backMusic;
    [SerializeField, Min(1f)] private float shiftSeconds = 40f;
    [SerializeField, Min(0)] private int payPerPage = 30;
    private readonly List<AudioClip> generatedAudio = new();
    private Piece dragged;
    private Vector2 grabOffset;
    private Vector2 pressPosition;
    private bool carryingAfterClick;
    private int page;
    private float remaining;
    private bool working;
    private AudioClip pickup, place, complete;

    public static int EarnedWages { get; private set; }

    private void Start()
    {
        var pixelFont = Resources.Load<Font>("点点像素体-方形");
        var defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        foreach (Text label in labels)
            if (label != null && pixelFont != null && (label.font == null || label.font == defaultFont))
                label.font = pixelFont;
        foreach (Piece piece in pieces)
            piece.tray = piece.art.anchoredPosition;
        pickup = LoadTone(pickupSound, "Pick up", 310, 0.13f);
        place = LoadTone(placeSound, "Set down", 490, 0.17f);
        complete = LoadTone(completeSound, "Page complete", 760, 0.28f);
        musicSource.clip = backMusic != null ? backMusic : BuildMusic();
        musicSource.Play();
        EarnedWages = 0;
        remaining = shiftSeconds;
        working = true;
        SetPage();
    }

    private void OnDestroy()
    {
        foreach (AudioClip clip in generatedAudio)
            Destroy(clip);
    }

    private void Update()
    {
        if (replying)
        {
            replyRemaining -= Time.unscaledDeltaTime;
            replyClock.text = Mathf.Max(0, Mathf.CeilToInt(replyRemaining)) + " 秒";
            if (replyRemaining <= 0f)
                FinishReplies();
        }
        if (!working)
            return;
        remaining -= Time.unscaledDeltaTime;
        timeLabel.text = Mathf.Max(0, Mathf.CeilToInt(remaining)) + " 秒";
        if (remaining <= 0f)
        {
            Finish();
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            if (carryingAfterClick)
            {
                dragged.art.anchoredPosition = PointerOnWorkspace();
                DropPiece();
                return;
            }
            for (int i = pieces.Length - 1; i >= 0; i--)
            {
                Piece piece = pieces[i];
                if (!RectTransformUtility.RectangleContainsScreenPoint(piece.art, Input.mousePosition))
                    continue;
                dragged = piece;
                piece.placed = false;
                pressPosition = PointerOnWorkspace();
                grabOffset = piece.art.anchoredPosition - pressPosition;
                feedback.text = "已拿起，拖放或点击对应轮廓";
                audioSource.PlayOneShot(pickup);
                break;
            }
        }

        bool rotate = Input.GetKeyDown(KeyCode.R) || Input.GetMouseButtonDown(1);
        if (dragged == null)
        {
            if (rotate)
            {
                for (int i = pieces.Length - 1; i >= 0; i--)
                {
                    Piece piece = pieces[i];
                    if (piece.placed || !RectTransformUtility.RectangleContainsScreenPoint(piece.art, Input.mousePosition))
                        continue;
                    Rotate(piece);
                    break;
                }
            }
            return;
        }
        Vector2 pointer = PointerOnWorkspace();
        dragged.art.anchoredPosition = pointer + grabOffset;
        if (rotate)
            Rotate(dragged);
        if (Input.GetMouseButtonUp(0) && !carryingAfterClick)
        {
            if ((pointer - pressPosition).sqrMagnitude < 64f)
            {
                carryingAfterClick = true;
                grabOffset = Vector2.zero;
            }
            else
                DropPiece();
        }
    }

    private Vector2 PointerOnWorkspace()
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(workspace, Input.mousePosition, null, out var point);
        return point;
    }

    private void DropPiece()
    {
        Piece piece = dragged;
        dragged = null;
        carryingAfterClick = false;
        Vector2 target = workspace.InverseTransformPoint(piece.destinations[page].position);
        const float snapDistance = 24f;
        bool near = (piece.art.anchoredPosition - target).sqrMagnitude <= snapDistance * snapDistance;
        bool rightOrientation = piece.turns == piece.targetTurns[page];
        piece.placed = near && rightOrientation;
        piece.art.anchoredPosition = piece.placed ? target : piece.tray;
        feedback.text = piece.placed ? "已对齐" : near ? "方向不对，拖动时按 R 旋转" : "拖到幻灯片上对应的轮廓";
        if (!piece.placed)
            return;
        audioSource.PlayOneShot(place);
        foreach (Piece candidate in pieces)
            if (!candidate.placed)
                return;

        audioSource.PlayOneShot(complete);
        page++;
        EarnedWages = page * payPerPage;
        if (page == layoutGuides.Length)
            Finish();
        else
        {
            SetPage();
            feedback.text = "本页合格，继续排下一页。";
        }
    }

    private void SetPage()
    {
        for (int i = 0; i < layoutGuides.Length; i++)
            layoutGuides[i].SetActive(i == page);
        foreach (Piece piece in pieces)
        {
            piece.placed = false;
            piece.turns = piece.initialTurns;
            piece.art.anchoredPosition = piece.tray;
            Pose(piece);
        }
        pageLabel.text = $"第 {page + 1} / {layoutGuides.Length} 页";
    }

    private static void Pose(Piece piece) =>
        piece.art.localRotation = Quaternion.Euler(0, 0, -90 * piece.turns);

    private static void Rotate(Piece piece)
    {
        piece.turns = (piece.turns + 1) % 4;
        Pose(piece);
    }

    private void Finish()
    {
        working = false;
        musicSource.Stop();
        work.SetActive(false);
        pagesLabel.text = $"合格 {page} / {layoutGuides.Length} 页";
        wagesLabel.text = $"今日工资 ¥{EarnedWages}";
        balance = EarnedWages;
        result.SetActive(true);
    }

    public void LeaveOffice()
    {
        result.SetActive(false);
        trip.SetActive(true);
        StartCoroutine(TravelHome());
    }

    private IEnumerator TravelHome()
    {
        const float duration = 1.8f;
        for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
        {
            float progress = time / duration;
            travelProgress.value = progress;
            runner.anchoredPosition = Vector2.Lerp(travelStart.anchoredPosition, travelEnd.anchoredPosition, progress);
            yield return null;
        }
        trip.SetActive(false);
        evening.SetActive(true);
        audioSource.PlayOneShot(pickup);
    }

    public void ShowInbox()
    {
        friendChat.SetActive(false);
        familyChat.SetActive(false);
        inbox.SetActive(true);
    }

    public void OpenFriendChat()
    {
        inbox.SetActive(false);
        friendUnread.SetActive(false);
        friendChat.SetActive(true);
    }

    public void OpenFamilyChat()
    {
        inbox.SetActive(false);
        familyUnread.SetActive(false);
        familyChat.SetActive(true);
    }

    public void ShowReplyRules()
    {
        inbox.SetActive(false);
        replyRules.SetActive(true);
    }

    public void StartReplies()
    {
        replyRules.SetActive(false);
        replyPlay.SetActive(true);
        replyChoices.SetActive(false);
        replyPicker.SetActive(true);
        answered = new bool[replyTasks.Length];
        correctReplies = 0;
        selectedContact = -1;
        replyFeedback.text = "";
        foreach (Button contact in contacts)
            contact.interactable = true;
        replyRemaining = replySeconds;
        replyClock.text = Mathf.CeilToInt(replyRemaining) + " 秒";
        replying = true;
    }

    public void SelectReplyContact(int index)
    {
        if (!replying || answered[index])
            return;
        selectedContact = index;
        ReplyTask task = replyTasks[index];
        replyFrom.text = task.contact;
        replyPrompt.text = task.prompt;
        for (int i = 0; i < choices.Length; i++)
            choices[i].text = task.options[i];
        replyPicker.SetActive(false);
        replyChoices.SetActive(true);
    }

    public void ReturnToReplyPicker()
    {
        selectedContact = -1;
        replyChoices.SetActive(false);
        replyPicker.SetActive(true);
    }

    public void ChooseReply(int option)
    {
        if (!replying || selectedContact < 0)
            return;
        int index = selectedContact;
        ReplyTask task = replyTasks[index];
        bool inOrder = true;
        for (int i = 0; i < replyTasks.Length; i++)
            if (!answered[i] && replyTasks[i].priority < task.priority)
                inOrder = false;
        bool rightContent = option == task.correctOption;
        if (inOrder && rightContent)
            correctReplies++;
        replyFeedback.text = !inOrder ? "顺序不符" : rightContent ? "符合规则" : "内容不符";
        audioSource.PlayOneShot(inOrder && rightContent ? complete : pickup);
        answered[index] = true;
        contacts[index].interactable = false;
        ReturnToReplyPicker();
        foreach (bool done in answered)
            if (!done)
                return;
        FinishReplies();
    }

    private void FinishReplies()
    {
        replying = false;
        replyPlay.SetActive(false);
        replyScore.text = $"正确 {correctReplies} / {replyTasks.Length}";
        replyResult.SetActive(true);
    }

    public void CloseReplyResult()
    {
        replyResult.SetActive(false);
        ShowPhoneHome();
    }

    public void ShowPhoneHome()
    {
        inbox.SetActive(false);
        shop.SetActive(false);
        news.SetActive(false);
        article.SetActive(false);
        phoneHome.SetActive(true);
    }

    public void OpenWeChatFromHome()
    {
        phoneHome.SetActive(false);
        ShowInbox();
    }

    public void OpenShop()
    {
        phoneHome.SetActive(false);
        shop.SetActive(true);
        shopStatus.text = "";
        wallet.text = $"余额 ¥{balance}";
    }

    public void PurchaseItem(int index)
    {
        ShopItem item = shopItems[index];
        if (item.bought)
            return;
        if (balance < item.price)
        {
            shopStatus.text = "余额不足";
            return;
        }
        item.bought = true;
        balance -= item.price;
        wallet.text = $"余额 ¥{balance}";
        item.buyLabel.text = "已购";
        item.buyButton.interactable = false;
        item.roomDecoration.SetActive(true);
        shopStatus.text = $"已购入{item.name}";
        audioSource.PlayOneShot(place);
    }

    public void OpenNews()
    {
        phoneHome.SetActive(false);
        article.SetActive(false);
        news.SetActive(true);
    }

    public void ReadArticle(int index)
    {
        articleTitle.text = articles[index].title;
        articleBody.text = articles[index].body;
        news.SetActive(false);
        article.SetActive(true);
    }

    public void LockPhone()
    {
        evening.SetActive(false);
        nightRoom.SetActive(true);
        StartCoroutine(KnockAtNight());
    }

    private IEnumerator KnockAtNight()
    {
        yield return new WaitForSecondsRealtime(1.1f);
        AudioClip knock = LoadTone(null, "Knock", 92, 0.14f);
        for (int i = 0; i < 3; i++)
        {
            audioSource.PlayOneShot(knock, 0.75f);
            yield return new WaitForSecondsRealtime(0.26f);
        }
        knockDialogue.SetActive(true);
    }

    public void AdvanceKnock()
    {
        if (!doorOpened)
        {
            knockNext.interactable = false;
            StartCoroutine(OpenNightDoor());
            return;
        }

        ShowDoorwayLine();
    }

    private IEnumerator OpenNightDoor()
    {
        knockDialogue.SetActive(false);
        doorwayOutside.SetActive(true);
        Vector2 closed = nightDoorLeaf.anchoredPosition;
        float travel = nightDoorLeaf.rect.width * 0.465f;
        const float duration = 0.62f;
        for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            PoseDoor(Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
        }
        PoseDoor(1f);
        yield return new WaitForSecondsRealtime(0.42f);
        doorOpened = true;
        ShowDoorwayLine();
        knockDialogue.SetActive(true);
        knockNext.interactable = true;

        void PoseDoor(float progress)
        {
            nightDoorLeaf.localScale = new Vector3(Mathf.Lerp(1f, 0.07f, progress), 1f, 1f);
            nightDoorLeaf.anchoredPosition = closed + Vector2.right * (travel * progress);
        }
    }

    private void ShowDoorwayLine()
    {
        knockLine.text = doorwayDialogue[doorwayLine++];
        if (doorwayLine == 2)
            raccoonPaw.localRotation *= Quaternion.Euler(0, 0, -38f);
        knockNext.gameObject.SetActive(doorwayLine < doorwayDialogue.Length);
    }

    private AudioClip LoadTone(AudioClip clip, string name, int pitch, float seconds)
    {
        if (clip != null)
            return clip;
        clip = RaccoonScene.BuildTone(name, pitch, seconds, false);
        generatedAudio.Add(clip);
        return clip;
    }

    private AudioClip BuildMusic()
    {
        const int rate = 16000;
        var samples = new float[rate * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            float time = i / (float)rate;
            float beat = time % 0.5f;
            samples[i] = 0.10f * Mathf.Sin(2 * Mathf.PI * 165 * beat) *
                Mathf.Clamp01(beat * 200f) * Mathf.Exp(-24f * beat);
        }
        var clip = AudioClip.Create("Office pulse placeholder", samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        generatedAudio.Add(clip);
        return clip;
    }
}
