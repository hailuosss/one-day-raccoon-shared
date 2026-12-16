using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class SlideLayoutManager : RaccoonScene
{
    private static readonly Color Ink = new Color32(43, 43, 41, 255);

    private const float TileWidth = 53f;
    private const float TileHeight = TileWidth * 79f / 108f;
    private Vector2 boardOrigin;
    private readonly Dictionary<Vector2Int, int> targetCells = new();

    private sealed class Piece
    {
        public RectTransform Art;
        public Vector2Int[] Cells;
        public RectTransform[] Tiles;
        public Vector2 Tray;
        public int Marker;
        public int Color;
        public int Turns;
        public int SavedTurns;
        public Vector2Int? Origin;
    }

    [SerializeField] private GameObject introPage;
    [SerializeField] private Text introDialogue;
    [SerializeField] private Button introPlay;
    [SerializeField] private GameObject dialoguePage;
    [SerializeField] private Text officeDialogue, debuffText;
    [SerializeField, TextArea(2, 4)] private string[] debuffLines;
    [SerializeField] private Button dialogueNext, macButton;
    private int officeLineIndex;
    [SerializeField] private RectTransform workspace;
    [SerializeField] private GameObject work, result, trip, evening;
    [SerializeField] private RectTransform[] puzzleLevels;
    [SerializeField] private Button puzzleOk;
    [SerializeField] private CanvasGroup workNotice;
    [SerializeField] private GameObject overtimeWarning;
    [SerializeField] private Text noticeText, noticeTime;
    private Coroutine noticeAnimation;
    private Piece[] pieces;
    [SerializeField] private Text[] labels;
    [SerializeField] private Text timeLabel, pageLabel, wagesLabel, pagesLabel;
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
    private const float ShiftSeconds = 240f;
    [SerializeField, Min(0)] private int payPerPage = 100;
    private readonly List<AudioClip> generatedAudio = new();
    private Piece dragged;
    private Vector2 grabOffset;
    private int page;
    private float remaining;
    private float puzzleElapsed;
    private bool wentOvertime;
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
        result.SetActive(false);
        work.SetActive(false);
        dialoguePage.SetActive(false);
        introPage.SetActive(true);
        introPlay.interactable = false;
        StartCoroutine(PlayIntro());
        StartConfiguredSounds();
    }

    private IEnumerator PlayIntro()
    {
        string[] sentences =
        {
            "等忙完这一阵，就可以忙下一阵了...",
            "从开始上班就已经开始盼着下班了...",
            "将已有的素材拼满整张PPT，记得素材标识要与目标标识位置重合哦。",
            "你可以鼠标左键拖动拼图块，右键旋转~"
        };
        var sentenceDelay = new WaitForSecondsRealtime(0.5f);
        for (int i = 0; i < sentences.Length; i++)
        {
            yield return TypeLine(introDialogue, sentences[i]);

            if (i < sentences.Length - 1)
                yield return sentenceDelay;
        }

        introPlay.interactable = true;
    }

    public void StartLayout()
    {
        if (!introPage.activeSelf || !introPlay.interactable)
            return;

        introPlay.interactable = false;
        introPage.SetActive(false);
        dialoguePage.SetActive(true);
        StartCoroutine(PlayOfficeLine(0));
    }

    private static readonly string[] OfficeLines =
    {
        "回到工位，昨天的文件还开着...",
        "同事：昨天老板就在催PPT了，今天最好能弄完。",
        "办公室的打字声令你焦躁不安。",
        "你撑着下巴，莫名想起上学时上课走神，望着窗外的日子。",
        "那段时光，好像离你越来越远了。"
    };

    public void NextOfficeLine()
    {
        if (dialoguePage.activeInHierarchy && dialogueNext.interactable)
            StartCoroutine(PlayOfficeLine(++officeLineIndex));
    }

    private IEnumerator PlayOfficeLine(int index)
    {
        dialogueNext.interactable = false;
        yield return TypeLine(officeDialogue, OfficeLines[index]);
        if (index < OfficeLines.Length - 1)
        {
            dialogueNext.interactable = true;
            yield break;
        }

        dialogueNext.gameObject.SetActive(false);
        Image mac = (Image)macButton.targetGraphic;
        Color color = mac.color;
        yield return Animate(0.4f, progress =>
            mac.color = new Color(color.r, color.g, color.b, progress));
        debuffText.text = "";
        debuffText.gameObject.SetActive(true);
        var hintPause = new WaitForSecondsRealtime(0.5f);
        for (int i = 0; i < debuffLines.Length; i++)
        {
            yield return TypeLine(debuffText, debuffLines[i]);
            if (i < debuffLines.Length - 1)
                yield return hintPause;
        }
        macButton.interactable = true;
    }

    private static IEnumerator TypeLine(Text label, string sentence)
    {
        var delay = new WaitForSecondsRealtime(0.045f);
        for (int length = 1; length <= sentence.Length; length++)
        {
            label.text = sentence.Substring(0, length);
            if (length < sentence.Length)
                yield return delay;
        }
    }

    public void OpenPresentationEditor()
    {
        if (!dialoguePage.activeInHierarchy || !macButton.interactable)
            return;

        macButton.interactable = false;
        dialoguePage.SetActive(false);
        work.SetActive(true);
        page = 0;
        pageLabel.text = "0";
        pickup = LoadTone(pickupSound, "Pick up", 310, 0.13f);
        place = LoadTone(placeSound, "Set down", 490, 0.17f);
        complete = LoadTone(completeSound, "Page complete", 760, 0.28f);
        musicSource.clip = backMusic != null ? backMusic : BuildMusic();
        musicSource.Play();
        EarnedWages = 0;
        remaining = ShiftSeconds;
        puzzleElapsed = 0f;
        wentOvertime = false;
        overtimeWarning.SetActive(false);
        UpdatePuzzleClock();
        LoadPuzzleLevel();
        noticeAnimation = StartCoroutine(ShowWorkNotices());
    }

    private IEnumerator ShowWorkNotices()
    {
        var notices = new (int? stars, string message)[]
        {
            (RaccoonGameState.AlarmStars, "疲惫：闹钟一再打断你的赖床时间"),
            (RaccoonGameState.BreakfastStars, "饥饿：你与吐司片相看两厌"),
            (RaccoonGameState.StreetRunStars, "筋疲力竭：你拖着许久未锻炼的身体百米冲刺"),
            (RaccoonGameState.SubwayPlatformStars, "窒息：你夹在人群里，艰难地呼吸着")
        };

        yield return new WaitForSecondsRealtime(0.7f);
        RectTransform rect = (RectTransform)workNotice.transform;
        Vector2 destination = rect.anchoredPosition;
        Vector2 origin = destination + Vector2.down * 60f;
        foreach (var notice in notices)
        {
            int penalty = (3 - Mathf.Clamp(notice.stars ?? 3, 0, 3)) * 5;
            if (penalty == 0)
                continue;

            noticeText.text = notice.message;
            noticeTime.text = $"-{penalty}s";
            rect.anchoredPosition = origin;
            workNotice.alpha = 0f;
            workNotice.gameObject.SetActive(true);
            remaining = Mathf.Max(0f, remaining - penalty);
            UpdatePuzzleClock();
            audioSource.PlayOneShot(LoadTone(null, "Message notification", 1250, 0.2f), 0.75f);

            yield return Animate(0.3f, progress =>
            {
                rect.anchoredPosition = Vector2.LerpUnclamped(origin, destination, progress);
                workNotice.alpha = progress;
            });
            yield return new WaitForSecondsRealtime(3f);
            workNotice.gameObject.SetActive(false);
        }
        rect.anchoredPosition = destination;
        noticeAnimation = null;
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
        if (!working || overtimeWarning.activeSelf)
            return;
        if (!wentOvertime)
        {
            if (!puzzleOk.interactable)
            {
                float delta = Time.unscaledDeltaTime;
                remaining = Mathf.Max(0f, remaining - delta);
                puzzleElapsed += delta;
            }
            UpdatePuzzleClock();
            if (remaining <= 0f)
            {
                wentOvertime = true;
                StartCoroutine(ShowOvertimeWarning());
                return;
            }
        }

        Vector2 pointer = PointerOnWorkspace();
        bool overOk = puzzleOk.interactable &&
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)puzzleOk.transform, Input.mousePosition);
        if (Input.GetMouseButtonDown(0) && !overOk && dragged == null)
        {
            dragged = PieceAt(pointer);
            if (dragged != null)
            {
                dragged.Origin = null;
                puzzleOk.interactable = false;
                grabOffset = dragged.Art.anchoredPosition - pointer;
                dragged.Art.SetAsLastSibling();
                audioSource.PlayOneShot(pickup);
            }
        }

        if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.R))
        {
            Piece piece = dragged ?? PieceAt(pointer);
            if (piece != null)
            {
                int turns = (piece.Turns + 1) % 4;
                if (piece == dragged || !piece.Origin.HasValue || CanPlace(piece, piece.Origin.Value, turns))
                {
                    piece.Turns = turns;
                    if (piece != dragged)
                        piece.SavedTurns = turns;
                    PosePiece(piece);
                }
            }
        }

        if (dragged == null)
            return;
        dragged.Art.anchoredPosition = pointer + grabOffset;
        if (!Input.GetMouseButton(0))
            DropPiece();
    }


    private Vector2 PointerOnWorkspace()
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(workspace, Input.mousePosition, null, out var point);
        return point;
    }

    private void LoadPuzzleLevel()
    {
        for (int i = 0; i < puzzleLevels.Length; i++)
            puzzleLevels[i].gameObject.SetActive(i == page);

        RectTransform level = puzzleLevels[page];
        Transform goals = level.Find("Goal");
        Transform materials = level.Find("Sucai");
        boardOrigin = workspace.InverseTransformPoint(goals.GetChild(0).position);
        targetCells.Clear();
        foreach (RectTransform goal in goals)
        {
            Vector2 position = workspace.InverseTransformPoint(goal.position);
            targetCells.Add(GridCell(position - boardOrigin), TileColor(goal));
        }

        pieces = new Piece[materials.childCount];
        for (int i = 0; i < pieces.Length; i++)
        {
            var root = (RectTransform)materials.GetChild(i);
            var piece = new Piece
            {
                Art = root,
                Cells = new Vector2Int[root.childCount],
                Tiles = new RectTransform[root.childCount],
                Marker = -1,
                Tray = root.anchoredPosition
            };
            for (int j = 0; j < root.childCount; j++)
            {
                var tile = (RectTransform)root.GetChild(j);
                piece.Tiles[j] = tile;
                piece.Cells[j] = GridCell(tile.anchoredPosition);
                int color = TileColor(tile);
                if (color != 0)
                {
                    piece.Marker = j;
                    piece.Color = color;
                }
            }
            pieces[i] = piece;
        }

        puzzleOk.interactable = false;
        working = true;
    }

    public void ContinuePuzzle()
    {
        if (!puzzleOk.interactable || !work.activeInHierarchy || overtimeWarning.activeSelf || (!wentOvertime && remaining <= 0f))
            return;

        puzzleOk.interactable = false;
        page++;
        pageLabel.text = page.ToString();
        if (!wentOvertime)
            EarnedWages = page * payPerPage;
        if (page == puzzleLevels.Length)
            Finish();
        else
            LoadPuzzleLevel();
    }

    private static Vector2Int Cell(int x, int y) => new Vector2Int(x, y);
    private static Vector2Int GridCell(Vector2 offset) =>
        Cell(Mathf.RoundToInt(offset.x / TileWidth), Mathf.RoundToInt(-offset.y / TileHeight));
    private static Vector2 CellOffset(Vector2Int cell) => new Vector2(cell.x * TileWidth, -cell.y * TileHeight);

    private static int TileColor(RectTransform tile)
    {
        switch (tile.GetComponent<Image>().sprite.name)
        {
            case "goal_red":
            case "sucai_red": return 1;
            case "goal_blue":
            case "sucai_blue": return 2;
            case "goal_yellow":
            case "sucai_yellow": return 3;
            default: return 0;
        }
    }

    private Piece PieceAt(Vector2 pointer)
    {
        Piece top = null;
        foreach (Piece piece in pieces)
        {
            Vector2 local = piece.Art.InverseTransformPoint(workspace.TransformPoint(pointer));
            foreach (Vector2Int cell in piece.Cells)
            {
                Vector2 offset = local - CellOffset(RotateCell(cell, piece.Turns));
                if (Mathf.Abs(offset.x) > TileWidth / 2f || Mathf.Abs(offset.y) > TileHeight / 2f)
                    continue;
                if (top == null || piece.Art.GetSiblingIndex() > top.Art.GetSiblingIndex())
                    top = piece;
                break;
            }
        }
        return top;
    }

    private void DropPiece()
    {
        Piece piece = dragged;
        dragged = null;
        Vector2 position = piece.Art.anchoredPosition - boardOrigin;
        Vector2 gridPosition = new Vector2(position.x / TileWidth, -position.y / TileHeight);
        var origin = Cell(Mathf.RoundToInt(gridPosition.x), Mathf.RoundToInt(gridPosition.y));
        bool near = Vector2.Distance(gridPosition, origin) <= 0.65f;
        if (!near || !CanPlace(piece, origin, piece.Turns))
        {
            piece.Art.anchoredPosition = piece.Tray;
            piece.Turns = 0;
            piece.SavedTurns = 0;
            PosePiece(piece);
            return;
        }

        piece.Origin = origin;
        piece.SavedTurns = piece.Turns;
        piece.Art.anchoredPosition = boardOrigin + CellOffset(origin);
        audioSource.PlayOneShot(place);

        int coveredCells = 0;
        foreach (Piece candidate in pieces)
        {
            if (!candidate.Origin.HasValue)
                return;
            coveredCells += candidate.Cells.Length;
        }
        if (coveredCells != targetCells.Count)
            return;

        audioSource.PlayOneShot(complete);
        puzzleOk.interactable = true;
    }

    private bool CanPlace(Piece piece, Vector2Int origin, int turns)
    {
        var occupiedByPiece = new HashSet<Vector2Int>();
        for (int i = 0; i < piece.Cells.Length; i++)
        {
            Vector2Int cell = origin + RotateCell(piece.Cells[i], turns);
            if (!occupiedByPiece.Add(cell))
                return false;
            if (!targetCells.TryGetValue(cell, out int targetColor) ||
                targetColor != (i == piece.Marker ? piece.Color : 0))
                return false;

            foreach (Piece other in pieces)
            {
                if (other == piece || !other.Origin.HasValue)
                    continue;
                foreach (Vector2Int occupied in other.Cells)
                    if (cell == other.Origin.Value + RotateCell(occupied, other.SavedTurns))
                        return false;
            }
        }
        return true;
    }

    private static Vector2Int RotateCell(Vector2Int cell, int turns)
    {
        for (int i = 0; i < turns; i++)
            cell = Cell(-cell.y, cell.x);
        return cell;
    }

    private static void PosePiece(Piece piece)
    {
        for (int i = 0; i < piece.Cells.Length; i++)
            piece.Tiles[i].anchoredPosition = CellOffset(RotateCell(piece.Cells[i], piece.Turns));
    }

    private void UpdatePuzzleClock()
    {
        int seconds = Mathf.Max(0, Mathf.CeilToInt(remaining));
        timeLabel.text = $"{seconds / 60:00} : {seconds % 60:00}";
    }

    private IEnumerator ShowOvertimeWarning()
    {
        overtimeWarning.transform.SetAsLastSibling();
        overtimeWarning.SetActive(true);
        yield return new WaitForSecondsRealtime(3f);
        overtimeWarning.SetActive(false);
    }

    private void Finish()
    {
        working = false;
        if (noticeAnimation != null)
        {
            StopCoroutine(noticeAnimation);
            noticeAnimation = null;
        }
        workNotice.gameObject.SetActive(false);
        musicSource.Stop();
        puzzleOk.interactable = false;
        int paidPages = payPerPage > 0 ? EarnedWages / payPerPage : 0;
        int stars = wentOvertime ? (paidPages == 2 ? 1 : 0) :
            puzzleElapsed <= 120f ? 3 : 2;
        Image resultImage = result.GetComponent<Image>();
        resultImage.sprite = Resources.Load<Sprite>($"office/ppt_end_{stars}star");
        resultImage.enabled = resultImage.sprite != null;
        if (pagesLabel != null)
            pagesLabel.text = $"合格 {page} / {puzzleLevels.Length} 页";
        if (wagesLabel != null)
            wagesLabel.text = $"￥{EarnedWages}";
        balance = EarnedWages;
        result.SetActive(true);
    }

    public void LeaveOffice()
    {
        result.SetActive(false);
        work.SetActive(false);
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
