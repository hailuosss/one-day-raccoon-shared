using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class DayTwoCoffeeStation : MonoBehaviour
{
    [SerializeField] private RectTransform station, maker, flow, puzzlePanel, bin;
    [SerializeField] private Image cup, timerArt;
    [SerializeField] private Image[] ingredients, orderCards;
    [SerializeField] private GameObject orderPrompt, guide, hint1Alert;
    [SerializeField] private Button brewButton;

    [Header("咖啡音效")]
    [SerializeField] private AudioClip beanSound;      // 咖啡豆加入研磨机
    [SerializeField] private AudioClip grindSound;     // 点击开始研磨
    [SerializeField] private AudioClip milkSound;      // 倒牛奶
    [SerializeField] private AudioClip iceSound;       // 加冰块
    [SerializeField] private AudioClip squeezeSound;   // 橙子 (orange2)
    [SerializeField] private AudioClip cupSound;       // 拖动杯子
    [SerializeField] private AudioClip appleSound;     // 苹果 (orange1)
    [SerializeField] private AudioClip orderBellSound; // 咖啡订单弹出提示音
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 1f;

    [Header("订单节奏")]
    [Tooltip("整个班次出现的订单总数（3~4 个左右）；不超过场景里的订单卡数量")]
    [SerializeField, Min(1)] private int orderCount = 4;
    [Tooltip("首个订单出现的延迟秒数")]
    [SerializeField, Min(0f)] private float firstOrderDelay = 25f;
    [Tooltip("相邻订单的间隔范围（秒）；拉长可降低订单频率、避免扎堆")]
    [SerializeField] private Vector2 orderGap = new Vector2(45f, 60f);

    [Header("投诉卡拖拽（拼图场景）")]
    [Tooltip("投诉卡跟随鼠标的移动速度（像素/秒）。数值越小越慢")]
    [SerializeField, Min(1f)] private float complaintDragSpeed = 45f;

    [Header("发怒表情")]
    [Tooltip("点咖啡的人发怒后，发怒脸持续显示多少秒才消失（默认 30 秒）")]
    [SerializeField, Min(0.5f)] private float furyDisplaySeconds = 30f;
    [Tooltip("发怒后显示的语录气泡（默认 fury_end.png：等着吧，我会跟领导告状的）")]
    [SerializeField] private Sprite furyEndSprite;
    [Tooltip("开启后：发怒 30 秒内保留原催单气泡，倒计时结束才弹出场景预置的 blameN_end，停留数秒后清除订单（第二天启用）")]
    [SerializeField] private bool useDelayedEndBubble;
    [Tooltip("弹出 blameN_end 后停留多少秒再清除订单")]
    [SerializeField, Min(0.5f)] private float furyEndDisplaySeconds = 3f;

    private static readonly string[] RequestNames =
        { "want coffee", "want milk", "want ice", "want orange1", "want orange2" };
    private static readonly string[] FurySprites =
        { "order1_fury", "order2_fury", "order3_fury", "order3_fury-1" };

    private sealed class Order
    {
        public Image Card;
        public Sprite Normal, Fury;
        public readonly RectTransform[] Icons = new RectTransform[5];
        public Vector2 FirstIcon;
        public int Recipe;
        public RectTransform Blame, PuzzleCard, FuryObject, EndBlame;
        public Sprite NormalBlame;
        public Vector2 BlameSize, BlamePosition;
        public float ComplaintAt, ServeBy, FuryHideAt, EndBubbleHideAt;
        public bool EndBubbleShown;
        public int Slot = -1;
        public bool Accepting;
        public Vector2 ComplaintTarget;   // 拼图中投诉卡的拖拽目标位置
        public bool ComplaintDragging;    // 投诉卡是否正被拖拽（缓慢追向目标）
    }

    private const float ComplaintDelay = 20f;
    private const float OrderLifetime = 30f;
    private static readonly float[] SlotY = { 207f, -72f, -341f };
    private Order[] orders;
    private readonly List<Image> fadingIngredients = new();
    private Image brewProgress, dragArt;
    private Sprite progressSprite;
    private Texture2D progressTexture;
    private float shiftElapsed;
    private bool guideShown;
    public bool GuideActive => guide.activeSelf;
    public bool ShiftRunning => running;
    public int FuryCount { get; private set; }
    public float ShiftElapsed => shiftElapsed;
    /// <summary>当前是否有尚未处理的咖啡订单（第三天压力条据此加速）。</summary>
    public bool HasActiveOrder
    {
        get
        {
            if (orders == null)
                return false;
            foreach (Order order in orders)
                if (order.Slot >= 0 && order.Accepting)
                    return true;
            return false;
        }
    }
    public bool ClockPaused { get; set; }
    private int pendingRecipe, brewedRecipe, draggedIngredient;
    private bool running, panelVisible, brewing;
    private Vector2 dragOffset;
    private Image dragSource;       // 被拿起的配料原图：拖拽时隐藏，真正加入杯子后才补货
    private AudioSource sfxSource;

    /// <summary>研磨时长跟随「研磨咖啡」音效长度，未配置时退回 2 秒。</summary>
    private float BrewDuration => grindSound != null && grindSound.length > 0f ? grindSound.length : 2f;

    private AudioSource SfxSource
    {
        get
        {
            if (sfxSource == null)
            {
                sfxSource = GetComponent<AudioSource>();
                if (sfxSource == null)
                    sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
                sfxSource.loop = false;
            }
            return sfxSource;
        }
    }

    private void PlaySfx(AudioClip clip)
    {
        if (clip != null)
            SfxSource.PlayOneShot(clip, sfxVolume);
    }

    public void BeginShift()
    {
        if (orders == null)
            Initialize();

        running = true;
        guideShown = false;
        guide.SetActive(false);
        ResetHints();
        shiftElapsed = 0f;
        FuryCount = 0;
        pendingRecipe = brewedRecipe = 0;
        flow.gameObject.SetActive(false);
        timerArt.gameObject.SetActive(false);
        orderPrompt.SetActive(false);
        foreach (Order order in orders)
            ClearOrder(order);
        RefreshBrewButton();
        StartCoroutine(ShowOrders());
    }

    public void EndShift()
    {
        running = panelVisible = brewing = false;
        StopAllCoroutines();
        guide.SetActive(false);
        foreach (Image image in fadingIngredients)
            Destroy(image.gameObject);
        fadingIngredients.Clear();
        foreach (Order order in orders)
            ClearOrder(order);
        CancelDrag();
        orderPrompt.SetActive(false);
        flow.gameObject.SetActive(false);
        timerArt.gameObject.SetActive(false);
        RefreshBrewButton();
    }

    public void SetPanelVisible(bool visible)
    {
        panelVisible = visible;
        if (!visible)
        {
            CancelDrag();
            return;
        }

        if (!running || guideShown)
            return;

        guideShown = true;
        guide.transform.SetAsLastSibling();
        StartCoroutine(ShowGuide());
    }

    private IEnumerator ShowGuide()
    {
        guide.SetActive(true);
        // 首次进入显示，点击任意位置后消失（显示期间不处理其它交互）
        while (guide.activeSelf)
        {
            if (Input.GetMouseButtonDown(0))
                guide.SetActive(false);
            yield return null;
        }
    }

    /// <summary>研磨未完成时把佐料拖到杯子：弹出 hint1 提示，点击后消除。</summary>
    private void ShowBlockedHint()
    {
        if (hint1Alert == null)
            return;
        Transform h2 = hint1Alert.transform.parent.Find("hint2");
        if (h2 != null)
            h2.gameObject.SetActive(false);   // 只显示 hint1
        hint1Alert.SetActive(true);
        guide.SetActive(true);
        guide.transform.SetAsLastSibling();
        StartCoroutine(HideBlockedHint());
    }

    private IEnumerator HideBlockedHint()
    {
        yield return null; // 跳过触发拖拽的那一帧，避免残留点击立刻关闭提示
        while (guide.activeSelf)
        {
            if (Input.GetMouseButtonDown(0))
            {
                hint1Alert.SetActive(false);
                guide.SetActive(false);
                ResetHints();   // 恢复两张提示，供首次引导 / 下次提示使用
                yield break;
            }
            yield return null;
        }
    }

    /// <summary>把两张提示图恢复为默认显示状态。</summary>
    private void ResetHints()
    {
        if (hint1Alert == null)
            return;
        hint1Alert.SetActive(true);
        Transform h2 = hint1Alert.transform.parent.Find("hint2");
        if (h2 != null)
            h2.gameObject.SetActive(true);
    }

    private IEnumerator WaitForShiftSeconds(float seconds)
    {
        float until = shiftElapsed + seconds;
        while (shiftElapsed < until || GuideActive || ClockPaused)
            yield return null;
    }

    private void Initialize()
    {
        orders = new Order[orderCards.Length];
        for (int i = 0; i < orders.Length; i++)
        {
            Image card = orderCards[i];
            var order = new Order
            {
                Card = card,
                Normal = card.sprite,
                Fury = Resources.Load<Sprite>("office/" + FurySprites[i])
            };
            for (int j = 0; j < RequestNames.Length; j++)
                order.Icons[j] = (RectTransform)card.transform.Find(RequestNames[j]);
            order.FirstIcon = order.Icons[0].anchoredPosition;
            order.Blame = (RectTransform)card.transform.Find($"blame{i + 1}");
            Image blameImage = order.Blame.GetComponent<Image>();
            order.NormalBlame = blameImage != null ? blameImage.sprite : null;
            order.BlameSize = order.Blame.sizeDelta;
            order.BlamePosition = order.Blame.anchoredPosition;
            order.FuryObject = card.transform.parent.Find($"order{i + 1} fury") as RectTransform;
            if (order.FuryObject != null)
            {
                // 场景里 blameN_end 的名字可能带多余空格（如 "blame2 _end "），只按 _end 关键字匹配
                for (int j = 0; j < order.FuryObject.childCount; j++)
                {
                    Transform child = order.FuryObject.GetChild(j);
                    if (child.name.ToLowerInvariant().Contains("_end") &&
                        child.TryGetComponent(out RectTransform endRect))
                    {
                        order.EndBlame = endRect;
                        break;
                    }
                }
                // 发怒整卡下复制来的配料图标不参与玩法，避免切换时露出旧配方
                for (int j = 0; j < order.FuryObject.childCount; j++)
                {
                    Transform child = order.FuryObject.GetChild(j);
                    if (child.name.StartsWith("want "))
                        child.gameObject.SetActive(false);
                }
                order.FuryObject.gameObject.SetActive(false);
            }
            if (order.EndBlame != null)
                order.EndBlame.gameObject.SetActive(false);
            orders[i] = order;
        }

        var progressObject = new GameObject("Brew progress", typeof(RectTransform), typeof(Image));
        progressObject.transform.SetParent(timerArt.transform, false);
        brewProgress = progressObject.GetComponent<Image>();
        const int size = 64;
        const float radius = size / 2f;
        progressTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = new Vector2(x + 0.5f - radius, y + 0.5f - radius).magnitude;
                byte alpha = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(radius - distance));
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }
        progressTexture.SetPixels32(pixels);
        progressTexture.Apply(false, true);
        progressSprite = Sprite.Create(progressTexture, new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        brewProgress.sprite = progressSprite;
        brewProgress.color = new Color32(240, 205, 92, 255);
        brewProgress.type = Image.Type.Filled;
        brewProgress.fillMethod = Image.FillMethod.Radial360;
        brewProgress.fillOrigin = (int)Image.Origin360.Top;
        brewProgress.fillClockwise = true;
        brewProgress.raycastTarget = false;
        brewProgress.rectTransform.sizeDelta = new Vector2(26f, 26f);
        brewProgress.rectTransform.anchoredPosition = new Vector2(0f, -2f);
    }

    private void OnDestroy()
    {
        if (progressSprite != null)
            Destroy(progressSprite);
        if (progressTexture != null)
            Destroy(progressTexture);
    }

    private IEnumerator ShowOrders()
    {
        yield return WaitForShiftSeconds(firstOrderDelay);
        var sequence = (Order[])orders.Clone();
        for (int i = sequence.Length - 1; i > 0; i--)
        {
            int other = Random.Range(0, i + 1);
            (sequence[i], sequence[other]) = (sequence[other], sequence[i]);
        }
        float gapMin = Mathf.Min(orderGap.x, orderGap.y);
        float gapMax = Mathf.Max(orderGap.x, orderGap.y);
        int count = Mathf.Min(orderCount, sequence.Length);
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
                yield return WaitForShiftSeconds(Random.Range(gapMin, gapMax));

            int slot = FindFreeSlot();
            while (slot < 0)
            {
                yield return null;
                slot = FindFreeSlot();
            }

            ShowOrder(sequence[i], slot);
            orderPrompt.SetActive(true);
            PlaySfx(orderBellSound);   // 订单弹出提示时播放铃音
        }
    }

    private int FindFreeSlot()
    {
        for (int slot = 0; slot < SlotY.Length; slot++)
        {
            bool occupied = false;
            foreach (Order order in orders)
                occupied |= order.Slot == slot;
            if (!occupied)
                return slot;
        }
        return -1;
    }

    private void ShowOrder(Order order, int cardSlot)
    {
        order.Recipe = 1;
        int extras = Random.Range(0, 3);
        int available = 0b11110;
        for (int i = 0; i < extras; i++)
        {
            int ingredient;
            do
                ingredient = 1 << Random.Range(1, 5);
            while ((available & ingredient) == 0);

            order.Recipe |= ingredient;
            available &= (ingredient & 0b11000) != 0 ? ~0b11000 : ~ingredient;
        }

        int slot = 0;
        for (int i = 0; i < order.Icons.Length; i++)
        {
            bool wanted = (order.Recipe & (1 << i)) != 0;
            RectTransform icon = order.Icons[i];
            icon.gameObject.SetActive(wanted);
            if (wanted)
                icon.anchoredPosition = order.FirstIcon + Vector2.right * (65f * slot++);
        }

        order.Card.sprite = order.Normal;
        order.Accepting = true;
        order.Slot = cardSlot;
        order.Card.rectTransform.anchoredPosition = new Vector2(481f, SlotY[cardSlot]);
        order.ComplaintAt = shiftElapsed + ComplaintDelay;
        order.ServeBy = shiftElapsed + OrderLifetime;
        order.FuryHideAt = 0f;
        order.EndBubbleHideAt = 0f;
        order.EndBubbleShown = false;
        if (order.FuryObject != null)
            order.FuryObject.gameObject.SetActive(false);
        if (order.EndBlame != null)
            order.EndBlame.gameObject.SetActive(false);
        Image blameImage = order.Blame.GetComponent<Image>();
        if (blameImage != null)
            blameImage.sprite = order.NormalBlame;
        order.Blame.sizeDelta = order.BlameSize;
        order.Blame.anchoredPosition = order.BlamePosition;
        order.Blame.gameObject.SetActive(false);
        order.Card.gameObject.SetActive(true);
    }

    private void Update()
    {
        if (!running || GuideActive || ClockPaused)
            return;

        shiftElapsed += Time.unscaledDeltaTime;
        float now = shiftElapsed;

        foreach (Order order in orders)
        {
            if (order.Slot < 0)
                continue;

            // 拼图里的投诉卡：拖拽时以可调速度缓慢追向鼠标目标，而不是瞬间贴到鼠标
            if (order.ComplaintDragging && order.PuzzleCard != null)
            {
                RectTransform complaintCard = order.PuzzleCard;
                complaintCard.anchoredPosition = Vector2.MoveTowards(
                    complaintCard.anchoredPosition, order.ComplaintTarget,
                    complaintDragSpeed * Time.unscaledDeltaTime);
            }

            if (!order.Accepting)
            {
                if (!order.EndBubbleShown && now >= order.FuryHideAt)
                    ShowFuryEndBubble(order);
                if (order.EndBubbleShown && now >= order.EndBubbleHideAt)
                    ClearOrder(order);
                continue;
            }

            if (now >= order.ServeBy)
            {
                ShowFury(order);
                continue;
            }

            if (now < order.ComplaintAt)
                continue;

            order.Blame.gameObject.SetActive(true);
            if (!panelVisible && order.PuzzleCard == null)
                ShowPuzzleComplaint(order);
        }

        RefreshOrderPrompt();
        if (!panelVisible)
            return;

        Vector2 pointer = Input.mousePosition;
        if (dragArt == null && Input.GetMouseButtonDown(0))
        {
            if (brewedRecipe != 0 && Contains(cup.rectTransform, pointer))
                BeginDrag(cup, -1, pointer);
            else if (!brewing)
            {
                // 所有配料都可拖起；研磨前拖佐料到杯子会弹出 hint1 提示
                for (int i = 0; i < ingredients.Length; i++)
                {
                    if (!Contains(ingredients[i].rectTransform, pointer))
                        continue;

                    BeginDrag(ingredients[i], i, pointer);
                    break;
                }
            }
        }

        if (dragArt == null)
            return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(station, pointer, null, out Vector2 local);
        dragArt.rectTransform.anchoredPosition = local + dragOffset;
        // 咖啡豆(0)碰到咖啡机才加入；佐料(1-4)碰到咖啡杯才加入，未加豆时碰咖啡机弹提示
        bool overTarget = draggedIngredient == 0
            ? Contains(maker, pointer)
            : Contains(cup.rectTransform, pointer);
        // 未加咖啡豆时，佐料碰到咖啡机：弹出与碰杯子相同的 hint1 提示
        if (draggedIngredient > 0 && pendingRecipe == 0 && brewedRecipe == 0 &&
            !overTarget && Contains(maker, pointer))
        {
            CancelDrag();
            ShowBlockedHint();
            return;
        }
        if (draggedIngredient >= 0 && overTarget)
        {
            // 咖啡豆(0)研磨前进入 pendingRecipe；佐料(1-4)研磨完成后直接加入成品 brewedRecipe
            if (draggedIngredient == 0)
                pendingRecipe |= 1 << draggedIngredient;
            else if (brewedRecipe != 0)
                brewedRecipe |= 1 << draggedIngredient;
            else
            {
                // 咖啡尚未研磨，佐料不能加入：弹出 hint1 提示，点击后消除
                CancelDrag();
                ShowBlockedHint();
                return;
            }

            // 配料加入：按配料播放对应音效
            switch (draggedIngredient)
            {
                case 0: PlaySfx(beanSound); break;     // coffee bean
                case 1: PlaySfx(milkSound); break;     // milk
                case 2: PlaySfx(iceSound); break;      // ice
                case 3: PlaySfx(appleSound); break;    // orange1 (苹果)
                case 4: PlaySfx(squeezeSound); break;  // orange2 (橙子)
            }
            Image consumed = dragArt;
            dragArt = null;
            RestoreSource();   // 配料已加入杯子：此刻原位置才补货
            fadingIngredients.Add(consumed);
            StartCoroutine(FadeIngredient(consumed));
            RefreshBrewButton();
        }
        else if (draggedIngredient < 0 && Contains(bin, pointer))
        {
            brewedRecipe = 0;
            pendingRecipe = 0;
            CancelDrag();
            RefreshBrewButton();
        }
        else if (Input.GetMouseButtonUp(0))
        {
            if (draggedIngredient < 0)
                TryServe(pointer);
            CancelDrag();
        }
    }

    private void ShowPuzzleComplaint(Order order)
    {
        Image copy = Instantiate(order.Card, puzzlePanel);
        copy.name = order.Card.name + " complaint";
        copy.raycastTarget = true;
        RectTransform card = copy.rectTransform;
        card.anchorMin = card.anchorMax = puzzlePanel.pivot;
        card.anchoredPosition = new Vector2(Random.Range(-340f, 380f), Random.Range(-120f, 175f));
        RectTransform blame = (RectTransform)card.Find(order.Blame.name);
        blame.anchoredPosition = new Vector2(0f, 130f);
        blame.GetComponent<Image>().raycastTarget = true;
        order.PuzzleCard = card;
        order.ComplaintTarget = card.anchoredPosition;
        order.ComplaintDragging = false;

        Vector2 offset = Vector2.zero;
        var trigger = copy.gameObject.AddComponent<EventTrigger>();
        var start = new EventTrigger.Entry { eventID = EventTriggerType.BeginDrag };
        start.callback.AddListener(data =>
        {
            var pointer = (PointerEventData)data;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                puzzlePanel, pointer.position, pointer.pressEventCamera, out Vector2 local);
            offset = card.anchoredPosition - local;
            order.ComplaintTarget = card.anchoredPosition;
            order.ComplaintDragging = true;
            card.SetAsLastSibling();
        });
        trigger.triggers.Add(start);
        var drag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
        drag.callback.AddListener(data =>
        {
            var pointer = (PointerEventData)data;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                puzzlePanel, pointer.position, pointer.pressEventCamera, out Vector2 local);
            Rect bounds = puzzlePanel.rect;
            Vector2 position = local + offset;
            // 只更新目标，实际位置在 Update 里按 complaintDragSpeed 缓慢逼近
            order.ComplaintTarget = new Vector2(Mathf.Clamp(position.x, bounds.xMin + 80f, bounds.xMax - 80f),
                Mathf.Clamp(position.y, bounds.yMin + 80f, bounds.yMax - 80f));
        });
        trigger.triggers.Add(drag);
        var end = new EventTrigger.Entry { eventID = EventTriggerType.EndDrag };
        end.callback.AddListener(data => order.ComplaintDragging = false);
        trigger.triggers.Add(end);
    }

    private static void HidePuzzleComplaint(Order order)
    {
        if (order.PuzzleCard != null)
            Destroy(order.PuzzleCard.gameObject);
        order.PuzzleCard = null;
        order.ComplaintDragging = false;
    }

    private static void ClearOrder(Order order)
    {
        order.Accepting = false;
        order.Slot = -1;
        order.Card.gameObject.SetActive(false);
        if (order.FuryObject != null)
            order.FuryObject.gameObject.SetActive(false);
        if (order.EndBlame != null)
            order.EndBlame.gameObject.SetActive(false);
        HidePuzzleComplaint(order);
    }

    private void BeginDrag(Image source, int ingredient, Vector2 pointer)
    {
        if (ingredient < 0)
            PlaySfx(cupSound);   // 拖动咖啡杯
        dragArt = Instantiate(source, station);
        dragArt.raycastTarget = false;
        dragArt.transform.SetAsLastSibling();
        draggedIngredient = ingredient;
        RectTransform rect = dragArt.rectTransform;
        Vector2 sourcePosition = station.InverseTransformPoint(source.transform.position);
        rect.anchorMin = rect.anchorMax = station.pivot;
        rect.anchoredPosition = sourcePosition;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(station, pointer, null, out Vector2 local);
        dragOffset = sourcePosition - local;
        if (ingredient < 0)
        {
            cup.enabled = false;
        }
        else
        {
            // 配料被「拿起」：原位置暂时隐藏，只有真正加入杯子后才会补货
            dragSource = source;
            source.enabled = false;
        }
    }

    private void CancelDrag()
    {
        if (dragArt != null)
            Destroy(dragArt.gameObject);
        dragArt = null;
        cup.enabled = true;
        RestoreSource();   // 没加进杯子：把配料放回架子
    }

    /// <summary>把被拿起、但已消耗/放弃的配料原图恢复显示（补货）。</summary>
    private void RestoreSource()
    {
        if (dragSource == null)
            return;
        dragSource.enabled = true;
        dragSource = null;
    }

    private IEnumerator FadeIngredient(Image ingredient)
    {
        Color color = ingredient.color;
        for (float elapsed = 0f; elapsed < 0.25f; elapsed += Time.unscaledDeltaTime)
        {
            color.a = 1f - elapsed / 0.25f;
            ingredient.color = color;
            yield return null;
        }
        fadingIngredients.Remove(ingredient);
        Destroy(ingredient.gameObject);
    }

    public void Brew()
    {
        if (!running || GuideActive || !panelVisible || brewing || pendingRecipe == 0 || brewedRecipe != 0)
            return;

        brewing = true;
        RefreshBrewButton();
        PlaySfx(grindSound);   // 研磨咖啡（研磨时长跟随该音效）
        StartCoroutine(BrewCoffee());
    }

    private IEnumerator BrewCoffee()
    {
        timerArt.gameObject.SetActive(true);
        flow.gameObject.SetActive(true);
        SetFlow(-97f);
        brewProgress.fillAmount = 0f;
        for (float elapsed = 0f; elapsed < BrewDuration; elapsed += Time.unscaledDeltaTime)
        {
            float progress = elapsed / BrewDuration;
            brewProgress.fillAmount = progress;
            SetFlow(Mathf.Lerp(-97f, -182f, progress));
            yield return null;
        }

        brewProgress.fillAmount = 1f;
        SetFlow(-182f);
        brewedRecipe = pendingRecipe;
        pendingRecipe = 0;
        brewing = false;
        yield return new WaitForSecondsRealtime(0.2f);
        flow.gameObject.SetActive(false);
        timerArt.gameObject.SetActive(false);
    }

    private void SetFlow(float y)
    {
        Vector2 position = flow.anchoredPosition;
        position.y = y;
        flow.anchoredPosition = position;
    }

    private void TryServe(Vector2 pointer)
    {
        foreach (Order order in orders)
        {
            if (!order.Accepting || !Contains(order.Card.rectTransform, pointer))
                continue;
            if (brewedRecipe == order.Recipe)
                ClearOrder(order);
            else
                ShowFury(order);
            RefreshOrderPrompt();
            brewedRecipe = 0;
            RefreshBrewButton();
            return;
        }
    }

    private void ShowFury(Order order)
    {
        order.Accepting = false;
        FuryCount++;
        order.FuryHideAt = shiftElapsed + furyDisplaySeconds;
        order.EndBubbleHideAt = 0f;
        order.EndBubbleShown = false;
        order.Card.sprite = order.Fury;
        if (!useDelayedEndBubble)
        {
            ApplyFuryEndBubble(order.Blame, order.BlamePosition, order.BlameSize);
            if (order.PuzzleCard != null)
            {
                order.PuzzleCard.GetComponent<Image>().sprite = order.Fury;
                RectTransform puzzleBlame = order.PuzzleCard.Find(order.Blame.name) as RectTransform;
                if (puzzleBlame != null)
                    ApplyFuryEndBubble(puzzleBlame, new Vector2(0f, 130f), order.BlameSize);
            }
        }
    }

    /// <summary>
    /// 发怒 30 秒倒计时结束时调用：使用场景预置的 orderN fury / blameN_end 弹出语录气泡，
    /// 停留 furyEndDisplaySeconds 秒后再清除订单；未开启延迟模式时退回直接替换 blame 图。
    /// </summary>
    private void ShowFuryEndBubble(Order order)
    {
        order.EndBubbleShown = true;
        order.EndBubbleHideAt = shiftElapsed + furyEndDisplaySeconds;
        if (useDelayedEndBubble && order.FuryObject != null && order.EndBlame != null)
        {
            order.FuryObject.anchoredPosition = order.Card.rectTransform.anchoredPosition;
            order.Card.gameObject.SetActive(false);
            order.FuryObject.gameObject.SetActive(true);
            order.EndBlame.gameObject.SetActive(true);
        }
        else
        {
            ApplyFuryEndBubble(order.Blame, order.BlamePosition, order.BlameSize);
        }

        if (order.PuzzleCard != null)
        {
            order.PuzzleCard.GetComponent<Image>().sprite = order.Fury;
            RectTransform puzzleBlame = order.PuzzleCard.Find(order.Blame.name) as RectTransform;
            if (puzzleBlame != null)
                ApplyFuryEndBubble(puzzleBlame, new Vector2(0f, 130f), order.BlameSize);
        }
    }

    /// <summary>发怒后把催单气泡换成 fury_end 语录；按原图比例缩宽并保持尾巴一侧对齐。</summary>
    private void ApplyFuryEndBubble(RectTransform blame, Vector2 basePosition, Vector2 baseSize)
    {
        if (blame == null)
            return;
        if (furyEndSprite == null)
        {
            blame.gameObject.SetActive(false);
            return;
        }
        Image image = blame.GetComponent<Image>();
        if (image != null)
            image.sprite = furyEndSprite;
        float height = baseSize.y;
        float width = height * furyEndSprite.rect.width / Mathf.Max(1f, furyEndSprite.rect.height);
        blame.sizeDelta = new Vector2(width, height);
        blame.anchoredPosition = new Vector2(basePosition.x + (baseSize.x - width) * 0.5f, basePosition.y);
        blame.gameObject.SetActive(true);
    }

    private void RefreshOrderPrompt()
    {
        bool hasUnservedOrder = false;
        foreach (Order order in orders)
            hasUnservedOrder |= order.Accepting;
        if (orderPrompt.activeSelf != hasUnservedOrder)
            orderPrompt.SetActive(hasUnservedOrder);
    }

    private void RefreshBrewButton()
    {
        brewButton.interactable = running && !brewing && pendingRecipe != 0 && brewedRecipe == 0;
    }

    private static bool Contains(RectTransform rect, Vector2 pointer) =>
        rect.gameObject.activeInHierarchy &&
        RectTransformUtility.RectangleContainsScreenPoint(rect, pointer);
}
