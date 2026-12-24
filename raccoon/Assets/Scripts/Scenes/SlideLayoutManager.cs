using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;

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
    [SerializeField, TextArea] private string introDialogueOverride;
    [SerializeField, TextArea] private string[] introDialogueLines;
    [Tooltip("黑屏开场每字间隔（秒）；越大越慢，默认 0.055 ≈ 18 字/秒，每句打完点击 play_button 才进入下一句")]
    [SerializeField, Min(0.01f)] private float introCharDelay = 0.055f;
    [SerializeField] private Button introPlay;
    [SerializeField] private GameObject dialoguePage;
    [SerializeField] private Text officeDialogue, debuffText;
    [SerializeField, TextArea(2, 4)] private string[] officeDialogueOverride;
    [SerializeField, TextArea(2, 4)] private string[] debuffLines;
    [SerializeField] private Button dialogueNext, macButton;
    private int officeLineIndex;
    [SerializeField] private RectTransform workspace;
    [SerializeField] private GameObject chooseCd;
    private Button cdPlay;
    private readonly Image[] cdChoices = new Image[3];
    private readonly Sprite[] cdIdleSprites = new Sprite[3];
    private readonly Sprite[] cdSelectedSprites = new Sprite[3];
    private int selectedCd = -1;
    private bool ChoosingCd => chooseCd != null && chooseCd.activeSelf;

    /// <summary>第二天：第一天买过唱片才开放；第三天：第一天或第二天买过唱片才开放。</summary>
    private bool CdMusicUnlocked =>
        (RaccoonGameState.IsDayTwoScene || RaccoonGameState.IsDayThreeScene) &&
        RaccoonGameState.WorkMusicUnlocked(RaccoonGameState.IsDayTwoScene);

    [SerializeField, Min(1f)] private float shiftSeconds = 240f;
    [SerializeField] private Transform editorMove;
    [SerializeField] private DayTwoCoffeeStation coffeeStation;
    private 第三天压力条与解压玩具 pressureSystem;
    [SerializeField] private RectTransform puzzlePanel, coffeePanel;
    private RectTransform puzzleCoordinates;
    private bool showingOrdersPanel;
    [SerializeField] private GameObject work, result, trip, evening;
    [SerializeField] private string eveningScene;

    [Header("第三天结局衔接")]
    [Tooltip("第三天夜晚门口剧情结束后加载的结局场景（留空则沿用旧流程）")]
    [SerializeField] private string dayThreeEndingScene = "End";
    [SerializeField] private CanvasGroup eveningDialogueBox;
    [SerializeField] private Text eveningDialogue;
    [SerializeField] private Button eveningNext;
    [SerializeField, TextArea(2, 4)] private string[] eveningLines;
    private int eveningLineIndex;
    [SerializeField] private RectTransform[] puzzleLevels;
    [SerializeField] private Button puzzleOk;
    [SerializeField] private CanvasGroup workNotice;
    [SerializeField] private GameObject overtimeWarning;
    [Header("倒计时归零处理（第二天/第三天勾选）")]
    [Tooltip("勾选后：倒计时归零立即按已完成的页数结算，不再进入加班补页；不勾选则保留原来的加班提示，可继续拼完再结算")]
    [SerializeField] private bool 到时立即结算 = false;
    [SerializeField] private Text noticeText, noticeTime;
    private Coroutine noticeAnimation;
    private Piece[] pieces;
    [Header("拼图初始摆放位置")]
    [Tooltip("所有素材块的初始摆放位置整体偏移（相对场景里 Sucai 下各块的原始位置）。X 正=右、Y 正=上；若素材遮挡了 Goal 主拼图区，整体挪开即可")]
    [SerializeField] private Vector2 trayOffset = Vector2.zero;
    private readonly Dictionary<RectTransform, Vector2> trayHome = new();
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
    [Header("上班选择音乐（顺序对应 Choose1 / Choose2 / Choose3，点播放按钮后切换）")]
    [SerializeField] private AudioClip[] cdTracks = new AudioClip[3];
    [Header("星级结算音效槽位 (分别对应 0/1/2/3 星，可手动区分)")]
    [SerializeField] private AudioClip star3Sound, star2Sound, star1Sound, star0Sound;
    [SerializeField, Range(0f, 1f)] private float starSoundVolume = 1f;
    [Header("上班环境音 (进入场景即循环播放，切到回家动画时渐隐)")]
    [Tooltip("上班环境音效（填【office noise】），进入场景即循环播放")]
    [SerializeField] private AudioClip officeNoise;
    [Tooltip("回家音乐（填【回家】），进入场景即循环播放，回家动画时与音效一起渐隐")]
    [SerializeField] private AudioClip homeMusic;
    [SerializeField, Range(0f, 1f)] private float officeNoiseVolume = 0.5f;
    [SerializeField, Range(0f, 1f)] private float homeMusicVolume = 0.6f;
    [Tooltip("切到回家动画时环境音的渐隐时长（秒）；0 = 立即停止")]
    [SerializeField, Min(0f)] private float ambientFadeSeconds = 1.5f;
    [SerializeField] private AudioSource officeNoiseSource, homeMusicSource;
    [SerializeField, Min(0)] private int payPerPage = 100;
    private readonly List<AudioClip> generatedAudio = new();
    private Piece dragged;
    private Vector2 grabOffset;
    private int page;
    private int pagesInTime;
    private float remaining;
    private bool wentOvertime;
    private bool working;
    private AudioClip pickup, place, complete;
    private bool introClickPending;
    private bool introAdvancePending;
    private int introLineIndex;
    private int introLineCount;

    public static int EarnedWages { get; private set; }

    private void Start()
    {
        pressureSystem = GetComponent<第三天压力条与解压玩具>();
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
        StartAmbientLoop();
    }

    /// <summary>
    /// Office noise starts as soon as the scene opens. Both sources are created here
    /// so the home music source is ready for when the puzzle begins.
    /// </summary>
    private void StartAmbientLoop()
    {
        EnsureAmbientSources();
        officeNoiseSource.loop = true;
        homeMusicSource.loop = true;
        officeNoiseSource.volume = officeNoiseVolume;
        homeMusicSource.volume = homeMusicVolume;
        if (officeNoise != null)
        {
            officeNoiseSource.clip = officeNoise;
            officeNoiseSource.Play();
        }
    }

    /// <summary>
    /// Home music starts only when the player opens the presentation editor (begins
    /// the puzzle). Its volume is independently adjustable in the Inspector.
    /// </summary>
    private void StartHomeMusic()
    {
        EnsureAmbientSources();
        homeMusicSource.loop = true;
        homeMusicSource.volume = homeMusicVolume;
        if (homeMusic != null)
        {
            homeMusicSource.clip = homeMusic;
            if (!homeMusicSource.isPlaying)
                homeMusicSource.Play();
        }
    }

    private void EnsureAmbientSources()
    {
        if (officeNoiseSource == null)
            officeNoiseSource = gameObject.AddComponent<AudioSource>();
        if (homeMusicSource == null)
            homeMusicSource = gameObject.AddComponent<AudioSource>();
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
        if (introDialogueLines is { Length: > 0 })
            sentences = introDialogueLines;
        else if (!string.IsNullOrEmpty(introDialogueOverride))
            sentences = new[] { introDialogueOverride };

        introClickPending = false;
        var delay = new WaitForSecondsRealtime(introCharDelay);
        introLineCount = sentences.Length;
        for (int i = 0; i < sentences.Length; i++)
        {
            introLineIndex = i;
            string sentence = sentences[i] ?? "";
            introDialogue.text = "";
            bool completedByClick = false;
            for (int length = 1; length <= sentence.Length; length++)
            {
                if (introClickPending)
                {
                    introDialogue.text = sentence;
                    completedByClick = true;
                    break;
                }
                introDialogue.text = sentence.Substring(0, length);
                yield return delay;
            }
            if (!completedByClick) introDialogue.text = sentence;

            if (i < sentences.Length - 1)
            {
                // 本句打完点亮 play_button，点击后才进入下一句
                introClickPending = false;
                introPlay.interactable = true;
                introAdvancePending = false;
                while (!introAdvancePending)
                    yield return null;
                introPlay.interactable = false;
            }
        }

        introClickPending = false;
        introPlay.interactable = true;
    }

    public void StartLayout()
    {
        if (!introPage.activeSelf || !introPlay.interactable)
            return;

        // 还有下一句：本次点击只推进对白，不进入游戏
        if (introLineIndex < introLineCount - 1)
        {
            introAdvancePending = true;
            return;
        }

        introPlay.interactable = false;
        introPage.SetActive(false);
        if (RaccoonGameState.IsDayTwoScene || RaccoonGameState.IsDayThreeScene)
            ShowPurchasedDecorations();
        dialoguePage.SetActive(true);
        StartCoroutine(PlayOfficeLine(0));
    }

    private void ShowPurchasedDecorations()
    {
        var decorations = RaccoonGameState.PurchasedDecorations;
        var items = new (string name, RaccoonGameState.OfficeDecorations item)[]
        {
            ("plant", RaccoonGameState.OfficeDecorations.Plant),
            ("xiong", RaccoonGameState.OfficeDecorations.Bear),
            ("xi", RaccoonGameState.OfficeDecorations.Xixi),
            ("book", RaccoonGameState.OfficeDecorations.Book)
        };
        foreach (var item in items)
            dialoguePage.transform.Find(item.name).gameObject.SetActive((decorations & item.item) != 0);
    }

    private void SetUpCdChoices()
    {
        Transform task = chooseCd.transform.parent;
        Transform cdIcon = task.Find("cd");
        Transform playButton = task.Find("play_button");

        if (!CdMusicUnlocked)
        {
            if (cdIcon != null)
                cdIcon.gameObject.SetActive(false);
            if (playButton != null)
                playButton.gameObject.SetActive(false);
            chooseCd.SetActive(false);
            return;
        }

        BindCdButton(cdIcon.GetComponent<Image>(), OpenCdChoices);
        cdPlay = BindCdButton(playButton.GetComponent<Image>(), CloseCdChoices);
        cdPlay.gameObject.SetActive(false);

        for (int i = 0; i < cdChoices.Length; i++)
        {
            int index = i;
            int number = i + 1;
            Transform tab = chooseCd.transform.Find($"tab{number}");
            Image choice = tab.Find($"tab{number}_choosed").GetComponent<Image>();
            BindCdButton(tab.Find($"tab{number}").GetComponent<Text>(), () => SelectCd(index));
            cdChoices[i] = choice;
            cdSelectedSprites[i] = choice.sprite;
            cdIdleSprites[i] = Resources.Load<Sprite>($"office/choose{number}");
            BindCdButton(choice, () => SelectCd(index));
            choice.sprite = cdIdleSprites[i];
        }
        chooseCd.SetActive(false);
    }

    private static Button BindCdButton(Graphic art, UnityEngine.Events.UnityAction action)
    {
        art.raycastTarget = true;
        if (!art.TryGetComponent(out Button button))
            button = art.gameObject.AddComponent<Button>();
        button.targetGraphic = art;
        button.transition = Selectable.Transition.None;
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(action);
        return button;
    }

    private void OpenCdChoices()
    {
        if (!CdMusicUnlocked)
            return;
        if (!working || showingOrdersPanel || overtimeWarning.activeSelf || ChoosingCd)
            return;
        if (dragged != null)
            DropPiece();

        chooseCd.transform.SetAsLastSibling();
        chooseCd.SetActive(true);
        if (coffeeStation != null)
            coffeeStation.ClockPaused = true;
        cdPlay.transform.SetAsLastSibling();
        cdPlay.gameObject.SetActive(true);
        cdPlay.interactable = selectedCd >= 0;
    }

    private void SelectCd(int index)
    {
        selectedCd = index;
        for (int i = 0; i < cdChoices.Length; i++)
            cdChoices[i].sprite = i == index ? cdSelectedSprites[i] : cdIdleSprites[i];
        cdPlay.interactable = true;
    }

    private void CloseCdChoices()
    {
        chooseCd.SetActive(false);
        if (coffeeStation != null)
            coffeeStation.ClockPaused = false;
        cdPlay.gameObject.SetActive(false);
        // 点播放按钮：切换背景音乐（homeMusicSource 默认播【回家】）；工作中再次打开换曲即时生效。
        if (selectedCd >= 0 && cdTracks != null && selectedCd < cdTracks.Length && cdTracks[selectedCd] != null)
        {
            EnsureAmbientSources();
            homeMusicSource.Stop();
            homeMusicSource.clip = cdTracks[selectedCd];
            homeMusicSource.volume = homeMusicVolume;
            homeMusicSource.Play();
        }
    }

    private static readonly string[] OfficeLines =
    {
        "回到工位，昨天的文件还开着...",
        "同事：昨天老板就在催PPT了，今天最好能弄完。",
        "办公室的打字声令你焦躁不安。",
        "你撑着下巴，莫名想起上学时上课走神，望着窗外的日子",
        "那段时光，好像离你越来越远了..."
    };

    public void NextOfficeLine()
    {
        if (dialoguePage.activeInHierarchy && dialogueNext.interactable)
            StartCoroutine(PlayOfficeLine(++officeLineIndex));
    }

    private IEnumerator PlayOfficeLine(int index)
    {
        dialogueNext.interactable = false;
        string[] lines = officeDialogueOverride is { Length: > 0 } ? officeDialogueOverride : OfficeLines;
        yield return TypeLine(officeDialogue, lines[index]);
        if (index < lines.Length - 1)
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
        // 回家音乐在开始拼图时才开始响（office noise 已在进场时启动）。
        StartHomeMusic();
        EarnedWages = 0;
        remaining = shiftSeconds;
        if (editorMove != null)
        {
            ShowPuzzlePanel();
            coffeeStation.BeginShift();
        }
        pagesInTime = 0;
        wentOvertime = false;
        overtimeWarning.SetActive(false);
        UpdatePuzzleClock();
        LoadPuzzleLevel();
        noticeAnimation = StartCoroutine(ShowWorkNotices());
        if (chooseCd != null)
            SetUpCdChoices();
    }

    public void ShowOrdersPanel()
    {
        if (!working || overtimeWarning.activeSelf || editorMove == null || ChoosingCd)
            return;

        if (dragged != null)
            DropPiece();
        MoveEditor(true);
    }

    public void ShowPuzzlePanel()
    {
        if (editorMove != null && !coffeeStation.GuideActive)
            MoveEditor(false);
    }

    private void MoveEditor(bool showOrders)
    {
        showingOrdersPanel = showOrders;
        Vector3 position = editorMove.localPosition;
        position.x = showOrders ? -657f : 0f;
        editorMove.localPosition = position;
        puzzlePanel.gameObject.SetActive(!showOrders);
        coffeePanel.gameObject.SetActive(showOrders);
        coffeeStation.SetPanelVisible(showOrders);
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
            while (ChoosingCd || (coffeeStation != null && coffeeStation.GuideActive))
                yield return null;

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
        if (introPage != null && introPage.activeSelf && introPlay != null && !introPlay.interactable)
        {
            bool pressed = Input.GetMouseButtonDown(0);
            if (!pressed && Input.touchCount > 0)
                pressed = Input.GetTouch(0).phase == TouchPhase.Began;
            if (pressed)
                introClickPending = true;
        }

        if (replying)
        {
            replyRemaining -= Time.unscaledDeltaTime;
            replyClock.text = Mathf.Max(0, Mathf.CeilToInt(replyRemaining)) + " 秒";
            if (replyRemaining <= 0f)
                FinishReplies();
        }
        if (!working || ChoosingCd || overtimeWarning.activeSelf || (coffeeStation != null && coffeeStation.GuideActive))
            return;
        if (!wentOvertime)
        {
            // 倒计时只在整个班次结束（提交完最后一张图调用 Finish）时停止；
            // 当前这张拼完、等待点击提交按钮期间仍继续走秒。
            float delta = Time.unscaledDeltaTime;
            // 第三天压力涨满后，倒计时按倍率加速流逝（倍率在压力组件里调）。
            if (pressureSystem != null && pressureSystem.PressureFull)
                delta *= pressureSystem.FullPressureTimeScale;
            remaining = Mathf.Max(0f, remaining - delta);
            UpdatePuzzleClock();

            if (remaining <= 0f)
            {
                wentOvertime = true;
                if (到时立即结算)
                {
                    // day2/day3：时间到即按当前 pagesInTime 结算，不再等玩家加班拼完。
                    Finish();
                }
                else
                {
                    StartCoroutine(ShowOvertimeWarning());
                }
                return;
            }
        }

        if (showingOrdersPanel)
            return;

        Vector2 pointer = PointerOnWorkspace();
        bool overOk = puzzleOk.interactable &&
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)puzzleOk.transform, Input.mousePosition);
        bool overDayTwoControl = coffeeStation != null && EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject();
        if (Input.GetMouseButtonDown(0) && !overOk && !overDayTwoControl && dragged == null)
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
        // 把整块（含旋转后的所有格子）限制在工作区屏幕范围内，不能拖出边界。
        ClampPieceToWorkspace(dragged);
        if (!Input.GetMouseButton(0))
            DropPiece();
    }

    /// <summary>
    /// Keeps the whole piece (all rotated tiles, not just its origin) inside the workspace
    /// screen rectangle. Art.anchoredPosition shares the workspace's local coordinate space,
    /// so the tile offsets can be compared directly with workspace.rect.
    /// </summary>
    private void ClampPieceToWorkspace(Piece piece)
    {
        if (workspace == null)
            return;

        // Bounding box of the rotated tiles relative to the Art origin.
        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;
        foreach (Vector2Int cell in piece.Cells)
        {
            Vector2 offset = CellOffset(RotateCell(cell, piece.Turns));
            minX = Mathf.Min(minX, offset.x);
            maxX = Mathf.Max(maxX, offset.x);
            minY = Mathf.Min(minY, offset.y);
            maxY = Mathf.Max(maxY, offset.y);
        }
        float halfW = TileWidth * 0.5f;
        float halfH = TileHeight * 0.5f;

        Rect bounds = workspace.rect;
        float loX = bounds.xMin - minX + halfW;
        float hiX = bounds.xMax - maxX - halfW;
        float loY = bounds.yMin - minY + halfH;
        float hiY = bounds.yMax - maxY - halfH;

        Vector2 pos = piece.Art.anchoredPosition;
        // If an oversized piece cannot fit, pin it to the centre rather than inverting Clamp.
        pos.x = loX <= hiX ? Mathf.Clamp(pos.x, loX, hiX) : (loX + hiX) * 0.5f;
        pos.y = loY <= hiY ? Mathf.Clamp(pos.y, loY, hiY) : (loY + hiY) * 0.5f;
        piece.Art.anchoredPosition = pos;
    }


    private Vector2 PointerOnWorkspace()
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(puzzleCoordinates, Input.mousePosition, null, out var point);
        return point;
    }

    private void LoadPuzzleLevel()
    {
        for (int i = 0; i < puzzleLevels.Length; i++)
            puzzleLevels[i].gameObject.SetActive(i == page);

        RectTransform level = puzzleLevels[page];
        puzzleCoordinates = editorMove != null ? level : workspace;
        Transform goals = level.Find("Goal");
        Transform materials = level.Find("Sucai");
        boardOrigin = puzzleCoordinates.InverseTransformPoint(goals.GetChild(0).position);
        targetCells.Clear();
        foreach (RectTransform goal in goals)
        {
            Vector2 position = puzzleCoordinates.InverseTransformPoint(goal.position);
            targetCells.Add(GridCell(position - boardOrigin), TileColor(goal));
        }

        pieces = new Piece[materials.childCount];
        for (int i = 0; i < pieces.Length; i++)
        {
            var root = (RectTransform)materials.GetChild(i);
            // Cache the scene-authored position once so trayOffset is applied exactly once
            // even if this level is reloaded (avoids stacking the offset on repeated loads).
            if (!trayHome.TryGetValue(root, out Vector2 home))
            {
                home = root.anchoredPosition + trayOffset;
                trayHome[root] = home;
            }
            root.anchoredPosition = home;
            var piece = new Piece
            {
                Art = root,
                Cells = new Vector2Int[root.childCount],
                Tiles = new RectTransform[root.childCount],
                Marker = -1,
                Tray = home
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
        if (!puzzleOk.interactable || !work.activeInHierarchy || showingOrdersPanel || ChoosingCd || overtimeWarning.activeSelf || (!wentOvertime && remaining <= 0f))
            return;

        puzzleOk.interactable = false;
        page++;
        pageLabel.text = page.ToString();
        if (!wentOvertime)
        {
            EarnedWages = page * payPerPage;
            pagesInTime++;
        }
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
            Vector2 local = piece.Art.InverseTransformPoint(puzzleCoordinates.TransformPoint(pointer));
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
            // 松手即落地：停在松开左键的位置，不弹回托盘，也不重置旋转。
            // 已吸附过的块在拾取时就把 Origin 清空了，因此这里不影响占位/完成判定。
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
        if (coffeeStation != null)
        {
            coffeeStation.EndShift();
            result.transform.SetAsLastSibling();
        }
        if (noticeAnimation != null)
        {
            StopCoroutine(noticeAnimation);
            noticeAnimation = null;
        }
        workNotice.gameObject.SetActive(false);
        musicSource.Stop();
        OfficeMusicSelector musicPicker = GetComponent<OfficeMusicSelector>();
        if (musicPicker != null)
            musicPicker.StopMusic();
        puzzleOk.interactable = false;
        // 星级 = 倒计时时间内完成的页数：1 张 = 1 星，2 张 = 2 星，3 张 = 3 星。
        // 加班后完成的页不计入（pagesInTime 只在未超时时累加）。
        int stars = Mathf.Clamp(pagesInTime, 0, 3);
        if (coffeeStation != null)
        {
            const float threeStarTimeLimit = 120f;
            if (stars == 3 && coffeeStation.ShiftElapsed > threeStarTimeLimit)
                stars = 2;

            stars = Mathf.Max(0, stars - coffeeStation.FuryCount / 3);
        }
        AudioClip starCue = StarClip(stars, star3Sound, star2Sound, star1Sound, star0Sound);
        if (starCue != null)
            audioSource.PlayOneShot(starCue, starSoundVolume);
        Image resultImage = result.GetComponent<Image>();
        resultImage.sprite = LoadDayResultSprite("office", "ppt_end", stars);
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
        // 切到回家动画：上班环境音与回家音乐一起渐隐。
        EnsureAmbientSources();
        StartCoroutine(FadeOutAmbient());
        StartCoroutine(TravelHome());
    }

    private IEnumerator FadeOutAmbient()
    {
        if (ambientFadeSeconds <= 0f)
        {
            officeNoiseSource.Stop();
            homeMusicSource.Stop();
            yield break;
        }
        float officeStart = officeNoise != null ? officeNoiseVolume : 0f;
        float musicStart = homeMusic != null ? homeMusicVolume : 0f;
        for (float t = 0f; t < ambientFadeSeconds; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / ambientFadeSeconds);
            if (officeNoise != null)
                officeNoiseSource.volume = Mathf.Lerp(officeStart, 0f, k);
            if (homeMusic != null)
                homeMusicSource.volume = Mathf.Lerp(musicStart, 0f, k);
            yield return null;
        }
        officeNoiseSource.Stop();
        homeMusicSource.Stop();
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
        travelProgress.value = 1f;
        runner.anchoredPosition = travelEnd.anchoredPosition;
        if (!string.IsNullOrEmpty(eveningScene))
        {
            // Keep the last frame visible until Unity activates the next scene.
            yield return SceneManager.LoadSceneAsync(eveningScene);
            yield break;
        }

        trip.SetActive(false);
        evening.SetActive(true);
        audioSource.PlayOneShot(pickup);

        if (eveningDialogueBox != null && eveningLines is { Length: > 0 })
        {
            eveningLineIndex = 0;
            eveningDialogueBox.alpha = 1f;
            eveningDialogueBox.gameObject.SetActive(true);
            StartCoroutine(PlayEveningLine());
        }
    }

    public void NextEveningLine()
    {
        if (!eveningDialogueBox.gameObject.activeInHierarchy || !eveningNext.interactable)
            return;

        eveningLineIndex++;
        if (eveningLineIndex < eveningLines.Length)
            StartCoroutine(PlayEveningLine());
        else
            StartCoroutine(FadeEveningDialogue());
    }

    private IEnumerator PlayEveningLine()
    {
        eveningNext.interactable = false;
        yield return TypeLine(eveningDialogue, eveningLines[eveningLineIndex]);
        eveningNext.interactable = true;
    }

    private IEnumerator FadeEveningDialogue()
    {
        eveningNext.interactable = false;
        yield return Animate(0.4f, progress => eveningDialogueBox.alpha = 1f - progress);
        eveningDialogueBox.gameObject.SetActive(false);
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

        if (doorwayLine < doorwayDialogue.Length)
        {
            ShowDoorwayLine();
            return;
        }

        knockNext.interactable = false;
        if (RaccoonGameState.IsDayThreeScene && !string.IsNullOrEmpty(dayThreeEndingScene))
            SceneManager.LoadScene(dayThreeEndingScene);
        else
            RaccoonGameState.ShowDay(RaccoonGameState.IsDayTwoScene ? 3 : 2);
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
