using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class NewsAndShopManager : RaccoonScene
{
    [SerializeField] private CanvasGroup dialogueBox;
    [SerializeField] private Text dialogue, money;
    [SerializeField] private Button next;
    [SerializeField, TextArea(2, 4)] private string[] eveningLines;
    [SerializeField] private GameObject phone, newsList, back, desktop, shop;
    [SerializeField] private GameObject firstGuide, secondGuide, purchasePopup;
    [SerializeField] private RectTransform[] articles;
    [SerializeField] private GameObject sheep;
    [SerializeField] private int nextDay = 2;
    [Tooltip("这是第几天的商店（1/2/3），决定唱片购买记录到哪一天")]
    [SerializeField, Range(1, 3)] private int shopDay = 1;
    [SerializeField] private Image[] sheepFadeLayers;
    [Header("第三天：取消商店 / 结束购物")]
    [Tooltip("关闭后桌面上的商店图标不可点击，也不会进入商店页")]
    [SerializeField] private bool shopEnabled = true;
    [Tooltip("看完新闻后是否显示原本的购物引导；第三天关闭")]
    [SerializeField] private bool showShoppingGuide = true;
    [Tooltip("看完新闻后显示的「结束购物」按钮（场景预置，可拖动位置、改文字）")]
    [SerializeField] private Button finishShoppingButton;
    [Tooltip("点击结束购物按钮后加载的场景")]
    [SerializeField] private string endingScene = "End";

    [Header("商店商品按天上架与下滑")]
    [Tooltip("第一天上架的卡片顺序（填 shop 下的子对象名）")]
    [SerializeField] private string[] dayOneCardOrder = { "card cd", "card_plant", "card book" };
    [Tooltip("第二天上架的卡片顺序；第一天已购买的会自动隐藏，新商品放前面")]
    [SerializeField] private string[] dayTwoCardOrder = { "card bear", "card_xixi", "card cd", "card_plant", "card book" };
    [Tooltip("商品卡片列数")]
    [SerializeField, Min(1)] private int shopCardColumns = 2;
    [Tooltip("卡片缩放倍率（1 = 保持场景中的原始大小）")]
    [SerializeField, Min(0.3f)] private float shopCardScale = 1f;
    [Tooltip("两列卡片中心间距（屏幕像素）")]
    [SerializeField, Min(20f)] private float shopCardColumnSpacing = 101f;
    [Tooltip("上下两行卡片中心间距（屏幕像素）；保持不变即可维持现有卡片间距")]
    [SerializeField, Min(20f)] private float shopCardRowSpacing = 150f;
    [Tooltip("第一行卡片顶部距滚动区顶部的距离（屏幕像素，0 = 直接贴到手机屏幕顶端）")]
    [SerializeField, Min(0f)] private float shopCardTopPadding = 0f;
    [Tooltip("最后一行卡片底部留白（屏幕像素）；调大可增加下滑距离，不改变卡片间距")]
    [SerializeField, Min(0f)] private float shopCardBottomPadding = 60f;
    [Tooltip("手机屏幕可视区参照框（把场景里画的 Image 框拖进来；运行时自动变透明，不会挡画面）。留空则按下面的边距推算")]
    [SerializeField] private RectTransform shopScreenFrame;
    [Tooltip("无参照框时：滚动区顶部相对手机背景顶部的内边距（屏幕像素，约等于标题栏高度）")]
    [SerializeField, Min(0f)] private float shopViewportTopInset = 50f;
    [Tooltip("无参照框时：滚动区左右/底部相对手机背景的内边距（屏幕像素：X 左右，Y 底部）")]
    [SerializeField] private Vector2 shopViewportPadding = new Vector2(6f, 6f);
    [Tooltip("鼠标下滑滚动灵敏度")]
    [SerializeField, Min(1f)] private float shopScrollSensitivity = 120f;

    private Button shopPlay;
    private ScrollRect shopScrollRect;

    private readonly bool[] readArticles = new bool[3];
    private Coroutine guideRoutine, purchaseRoutine, fundsRoutine;
    private Text fundsNotice;
    private RectTransform openArticle;
    private Image buffCard;
    private bool leftNewsList;
    private int readCount, lineIndex, balance;

    private void Start()
    {
        balance = SlideLayoutManager.EarnedWages;
        phone.SetActive(false);
        newsList.SetActive(false);
        back.SetActive(false);
        desktop.SetActive(false);
        shop.SetActive(false);
        sheep.SetActive(false);
        firstGuide.SetActive(false);
        secondGuide.SetActive(false);
        purchasePopup.SetActive(false);
        firstGuide.GetComponent<Image>().raycastTarget = false;
        secondGuide.GetComponent<Image>().raycastTarget = false;

        Bind(next.transform, NextLine, true);
        Bind(back.transform, ReturnToDesktop);
        Transform shopIcon = desktop.transform.Find("buy");
        if (shopIcon != null)
        {
            if (shopEnabled)
            {
                Bind(shopIcon, OpenShop);
            }
            else
            {
                if (shopIcon.TryGetComponent(out Button shopIconButton))
                    shopIconButton.interactable = false;
                Graphic shopIconGraphic = shopIcon.GetComponent<Graphic>();
                if (shopIconGraphic != null)
                    shopIconGraphic.raycastTarget = false;
            }
        }
        Bind(desktop.transform.Find("new"), ShowNews);
        if (finishShoppingButton != null)
        {
            Bind(finishShoppingButton.transform, FinishShopping, true);
            finishShoppingButton.gameObject.SetActive(false);
            finishShoppingButton.transform.SetAsLastSibling();
        }
        for (int i = 0; i < articles.Length; i++)
        {
            int index = i;
            Transform article = articles[i];
            Transform thumb1 = article.Find("thumb1");
            Transform thumb2 = article.Find("thumb2");
            thumb1.gameObject.SetActive(true);
            thumb2.gameObject.SetActive(false);
            thumb2.GetComponent<Image>().raycastTarget = false;
            Bind(thumb1, () =>
            {
                thumb1.gameObject.SetActive(false);
                thumb2.gameObject.SetActive(true);
            });
            Bind(article.GetChild(0), CloseArticle);
            article.gameObject.SetActive(false);
            Bind(newsList.transform.Find($"new{i + 1}"), () => OpenArticle(index));
        }

        foreach (Graphic graphic in shop.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;

        Transform shopBack = shop.transform.Find("back ");
        Bind(shopBack, ReturnToDesktop);
        if (shopEnabled)
        {
            Transform play = shop.transform.Find("play_button");
            if (play != null)
            {
                shopPlay = Bind(play, StartSheep, true);
                shopPlay.gameObject.SetActive(true);
                shopPlay.interactable = true;
            }
        }
        shopBack.SetAsLastSibling();

        fundsNotice = Instantiate(money, shop.transform.Find("buy di"), false);
        fundsNotice.name = "Insufficient funds";
        fundsNotice.raycastTarget = false;
        fundsNotice.alignment = TextAnchor.MiddleCenter;
        fundsNotice.rectTransform.anchoredPosition = new Vector2(0f, -315f);
        fundsNotice.rectTransform.sizeDelta = new Vector2(390f, 48f);
        fundsNotice.gameObject.SetActive(false);

        SetupPurchase("card_plant", 50, "zhuyi_lvluo", RaccoonGameState.OfficeDecorations.Plant);
        SetupPurchase("card_xixi", 100, null, RaccoonGameState.OfficeDecorations.Xixi);
        SetupPurchase("card bear", 50, null, RaccoonGameState.OfficeDecorations.Bear);
        SetupPurchase("card book", 100, "zhuyi_book", RaccoonGameState.OfficeDecorations.Book);
        if (shop.transform.Find("card cd") != null)
            SetupPurchase("card cd", 100, null, RaccoonGameState.OfficeDecorations.None, OnCdPurchased);
        ConfigureShopCards();
        Bind(purchasePopup.transform, HidePurchasePopup);
        money.raycastTarget = false;
        var art = new GameObject("Purchase buff description", typeof(RectTransform), typeof(Image));
        art.transform.SetParent(purchasePopup.transform, false);
        buffCard = art.GetComponent<Image>();
        buffCard.raycastTarget = false;
        buffCard.preserveAspect = true;
        buffCard.rectTransform.anchoredPosition = new Vector2(0f, -85f);

        dialogueBox.gameObject.SetActive(true);
        dialogueBox.transform.SetAsLastSibling();
        StartCoroutine(TypeLine());
    }

    private static Button Bind(Transform target, UnityEngine.Events.UnityAction action, bool tint = false)
    {
        Graphic graphic = target.GetComponent<Graphic>();
        graphic.raycastTarget = true;
        if (!target.TryGetComponent(out Button button))
            button = target.gameObject.AddComponent<Button>();
        button.targetGraphic = graphic;
        button.transition = tint ? Selectable.Transition.ColorTint : Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(action);
        return button;
    }

    private IEnumerator TypeLine()
    {
        next.interactable = false;
        string line = eveningLines[lineIndex];
        dialogue.text = "";
        var delay = new WaitForSecondsRealtime(0.045f);
        for (int length = 1; length <= line.Length; length++)
        {
            dialogue.text = line.Substring(0, length);
            if (length < line.Length)
                yield return delay;
        }
        next.interactable = true;
    }

    private void NextLine()
    {
        if (!next.interactable)
            return;
        lineIndex++;
        if (lineIndex < eveningLines.Length)
            StartCoroutine(TypeLine());
        else
            StartCoroutine(FinishDialogue());
    }

    private IEnumerator FinishDialogue()
    {
        next.interactable = false;
        yield return Animate(0.4f, progress => dialogueBox.alpha = 1f - progress);
        dialogueBox.gameObject.SetActive(false);
        phone.SetActive(true);
        ShowNews();
    }

    private void ShowNews()
    {
        desktop.SetActive(false);
        newsList.SetActive(true);
        back.SetActive(true);
        back.transform.SetAsLastSibling();
        leftNewsList = false;
        SyncFinishShoppingButton();
    }

    private void OpenArticle(int index)
    {
        CloseArticle();
        openArticle = articles[index];
        openArticle.SetAsLastSibling();
        back.transform.SetAsLastSibling();
        openArticle.gameObject.SetActive(true);

        if (readArticles[index])
            return;
        readArticles[index] = true;
        if (++readCount == articles.Length && showShoppingGuide)
            guideRoutine = StartCoroutine(ShowShoppingGuide());
    }

    private void SyncFinishShoppingButton()
    {
        if (finishShoppingButton == null)
            return;
        finishShoppingButton.gameObject.SetActive(leftNewsList);
        if (leftNewsList)
        {
            finishShoppingButton.interactable = true;
            finishShoppingButton.transform.SetAsLastSibling();
        }
    }

    private void FinishShopping()
    {
        if (finishShoppingButton != null)
            finishShoppingButton.interactable = false;
        if (!string.IsNullOrEmpty(endingScene))
            SceneManager.LoadScene(endingScene);
    }

    private void CloseArticle()
    {
        if (openArticle == null)
            return;
        openArticle.gameObject.SetActive(false);
        openArticle = null;
    }

    private IEnumerator ShowShoppingGuide()
    {
        firstGuide.transform.SetAsLastSibling();
        firstGuide.SetActive(true);
        yield return new WaitForSecondsRealtime(2f);
        firstGuide.SetActive(false);
        secondGuide.transform.SetAsLastSibling();
        secondGuide.SetActive(true);
        guideRoutine = null;
    }

    private void ReturnToDesktop()
    {
        if (guideRoutine != null)
        {
            StopCoroutine(guideRoutine);
            guideRoutine = null;
        }
        CloseArticle();
        HidePurchasePopup();
        HideFundsNotice();
        shop.SetActive(false);
        firstGuide.SetActive(false);
        secondGuide.SetActive(false);
        newsList.SetActive(false);
        back.SetActive(false);
        desktop.gameObject.SetActive(true);
        desktop.transform.SetAsLastSibling();
        leftNewsList = true;
        SyncFinishShoppingButton();
    }

    private void OpenShop()
    {
        desktop.SetActive(false);
        shop.SetActive(true);
        shop.transform.SetAsLastSibling();
        // 每次进入商店都从顶部开始显示
        if (shopScrollRect != null)
            shopScrollRect.verticalNormalizedPosition = 1f;
    }

    private void OnCdPurchased()
    {
        if (shopDay <= 1)
            RaccoonGameState.CdPurchasedDayOne = true;
        else if (shopDay == 2)
            RaccoonGameState.CdPurchasedDayTwo = true;
    }

    private void SetupPurchase(string cardName, int price, string buff,
        RaccoonGameState.OfficeDecorations item, System.Action onPurchased = null)
    {
        Transform card = shop.transform.Find(cardName);
        Transform buy = card.Find("buy button");
        GameObject bought = card.Find("bought button").gameObject;
        bool alreadyBought = shopDay == 2 && WasPurchasedOnDayOne(cardName);
        bought.SetActive(alreadyBought);
        buy.gameObject.SetActive(!alreadyBought);
        Bind(buy, () =>
        {
            if (bought.activeSelf)
                return;
            if (balance < price)
            {
                ShowFundsNotice();
                return;
            }

            HideFundsNotice();
            balance -= price;
            RaccoonGameState.PurchasedDecorations |= item;
            if (onPurchased != null)
                onPurchased();
            buy.gameObject.SetActive(false);
            bought.SetActive(true);
            ShowPurchase(buff);
        });
    }

    private void ConfigureShopCards()
    {
        Transform shopRoot = shop.transform;
        RectTransform phoneBg = shopRoot.Find("buy di") as RectTransform;
        if (phoneBg == null)
            return;

        string[] order = shopDay <= 1 ? dayOneCardOrder : dayTwoCardOrder;
        var visible = new List<RectTransform>();
        if (order != null)
        {
            foreach (string cardName in order)
            {
                if (string.IsNullOrEmpty(cardName))
                    continue;
                Transform card = shopRoot.Find(cardName);
                if (card == null || !card.TryGetComponent(out RectTransform cardRect))
                    continue;
                visible.Add(cardRect);
            }
        }

        for (int i = 0; i < shopRoot.childCount; i++)
        {
            Transform child = shopRoot.GetChild(i);
            if (child.name.StartsWith("card") && !visible.Contains(child as RectTransform))
                child.gameObject.SetActive(false);
        }
        if (visible.Count == 0)
            return;

        float unit = Mathf.Max(0.01f, shopRoot.localScale.x);
        Vector2 viewCenter, viewSize;
        if (shopScreenFrame != null)
        {
            // 直接按场景里画的 Image 参照框确定手机可视区，换算到 shop 局部坐标
            Vector3[] corners = new Vector3[4];
            shopScreenFrame.GetWorldCorners(corners);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                Vector3 local = shopRoot.InverseTransformPoint(corners[i]);
                min.x = Mathf.Min(min.x, local.x);
                min.y = Mathf.Min(min.y, local.y);
                max.x = Mathf.Max(max.x, local.x);
                max.y = Mathf.Max(max.y, local.y);
            }
            viewCenter = (min + max) * 0.5f;
            viewSize = max - min;
            Image frameImage = shopScreenFrame.GetComponent<Image>();
            if (frameImage != null)
            {
                frameImage.color = Color.clear;
                frameImage.raycastTarget = false;
            }
        }
        else
        {
            float bgWidth = phoneBg.sizeDelta.x * phoneBg.localScale.x;
            float bgHeight = phoneBg.sizeDelta.y * phoneBg.localScale.y;
            Vector2 pad = new Vector2(shopViewportPadding.x / unit, shopViewportPadding.y / unit);
            float topInset = shopViewportTopInset / unit;
            viewSize = new Vector2(Mathf.Max(1f, bgWidth - pad.x * 2f),
                Mathf.Max(1f, bgHeight - topInset - pad.y));
            viewCenter = phoneBg.anchoredPosition + new Vector2(0f, (pad.y - topInset) * 0.5f);
        }
        float viewWidth = viewSize.x;
        float viewHeight = viewSize.y;

        var viewport = new GameObject("Shop card viewport", typeof(RectTransform), typeof(Image),
            typeof(RectMask2D), typeof(ScrollRect));
        RectTransform viewRect = (RectTransform)viewport.transform;
        viewRect.SetParent(shopRoot, false);
        viewRect.anchorMin = viewRect.anchorMax = new Vector2(0.5f, 0.5f);
        viewRect.pivot = new Vector2(0.5f, 0.5f);
        viewRect.anchoredPosition = viewCenter;
        viewRect.sizeDelta = viewSize;
        Image viewImage = viewport.GetComponent<Image>();
        viewImage.color = Color.clear;
        viewImage.raycastTarget = true;
        viewRect.SetSiblingIndex(phoneBg.GetSiblingIndex() + 1);

        int columns = Mathf.Max(1, shopCardColumns);
        int rows = Mathf.CeilToInt((float)visible.Count / columns);
        float topPadding = shopCardTopPadding / unit;
        float bottomPadding = shopCardBottomPadding / unit;
        float colSpacing = shopCardColumnSpacing / unit;
        float rowSpacing = shopCardRowSpacing / unit;
        Vector2 cardSize = Vector2.Scale(visible[0].sizeDelta, visible[0].localScale) * shopCardScale;
        float contentHeight = topPadding + cardSize.y + (rows - 1) * rowSpacing + bottomPadding;

        var content = new GameObject("Shop card content", typeof(RectTransform));
        RectTransform contentRect = (RectTransform)content.transform;
        contentRect.SetParent(viewRect, false);
        contentRect.anchorMin = contentRect.anchorMax = new Vector2(0.5f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = new Vector2(viewWidth, contentHeight);

        float lowestCardEdge = viewRect.rect.yMax;
        var cardCorners = new Vector3[4];
        for (int i = 0; i < visible.Count; i++)
        {
            RectTransform card = visible[i];
            if (shopDay <= 2)
            {
                card.GetWorldCorners(cardCorners);
                foreach (Vector3 corner in cardCorners)
                    lowestCardEdge = Mathf.Min(lowestCardEdge, viewRect.InverseTransformPoint(corner).y);
                card.SetParent(contentRect, true);
                card.gameObject.SetActive(true);
                continue;
            }
            int row = i / columns;
            int col = i % columns;
            card.SetParent(contentRect, false);
            card.localScale *= shopCardScale;
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            float x = (col - (columns - 1) * 0.5f) * colSpacing;
            float y = -(topPadding + cardSize.y * 0.5f + row * rowSpacing);
            card.anchoredPosition = new Vector2(x, y);
            card.gameObject.SetActive(true);
        }

        if (shopDay <= 2)
        {
            float height = Mathf.Max(viewHeight, viewRect.rect.yMax - lowestCardEdge + bottomPadding);
            var positions = new Vector3[visible.Count];
            for (int i = 0; i < positions.Length; i++)
                positions[i] = visible[i].position;
            contentRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            for (int i = 0; i < positions.Length; i++)
                visible[i].position = positions[i];
        }

        ScrollRect scroll = viewport.GetComponent<ScrollRect>();
        scroll.viewport = viewRect;
        scroll.content = contentRect;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = shopScrollSensitivity;
        scroll.inertia = true;
        // 运行时 new 出来的 ScrollRect 默认停在列表底部，这里强制回到第一行顶部
        shopScrollRect = scroll;
        scroll.verticalNormalizedPosition = 1f;
    }

    private static bool WasPurchasedOnDayOne(string cardName)
    {
        switch (cardName)
        {
            case "card cd":
                return RaccoonGameState.CdPurchasedDayOne;
            case "card_plant":
                return RaccoonGameState.PurchasedDecorations.HasFlag(RaccoonGameState.OfficeDecorations.Plant);
            case "card bear":
                return RaccoonGameState.PurchasedDecorations.HasFlag(RaccoonGameState.OfficeDecorations.Bear);
            case "card_xixi":
                return RaccoonGameState.PurchasedDecorations.HasFlag(RaccoonGameState.OfficeDecorations.Xixi);
            case "card book":
                return RaccoonGameState.PurchasedDecorations.HasFlag(RaccoonGameState.OfficeDecorations.Book);
            default:
                return false;
        }
    }

    private void ShowFundsNotice()
    {
        HideFundsNotice();
        fundsNotice.text = $"\u4f59\u989d\u4e0d\u8db3\uff0c\u5269\u4f59 \u00a5{balance}";
        fundsNotice.gameObject.SetActive(true);
        fundsRoutine = StartCoroutine(DismissFundsNotice());
    }

    private IEnumerator DismissFundsNotice()
    {
        yield return new WaitForSecondsRealtime(2f);
        fundsNotice.gameObject.SetActive(false);
        fundsRoutine = null;
    }

    private void HideFundsNotice()
    {
        if (fundsRoutine != null)
        {
            StopCoroutine(fundsRoutine);
            fundsRoutine = null;
        }
        fundsNotice.gameObject.SetActive(false);
    }

    private void ShowPurchase(string buff)
    {
        if (purchaseRoutine != null)
            StopCoroutine(purchaseRoutine);

        money.text = balance.ToString();
        buffCard.sprite = buff == null ? null : Resources.Load<Sprite>("new and buy/" + buff);
        if (buffCard.sprite != null)
        {
            Rect art = buffCard.sprite.rect;
            buffCard.gameObject.name = buff == "zhuyi_lvluo" ? "buff_plant" : "buff_book";
            buffCard.rectTransform.sizeDelta = new Vector2(art.width, art.height);
        }
        buffCard.gameObject.SetActive(buffCard.sprite != null);
        purchasePopup.transform.SetAsLastSibling();
        shop.transform.Find("back ").SetAsLastSibling();
        purchasePopup.SetActive(true);
        purchaseRoutine = StartCoroutine(DismissPurchase());
    }

    private void StartSheep()
    {
        if (!shopPlay.interactable)
            return;

        shopPlay.interactable = false;
        HidePurchasePopup();
        HideFundsNotice();
        foreach (Image layer in sheepFadeLayers)
        {
            SetAlpha(layer, 0f);
            layer.gameObject.SetActive(false);
        }
        sheep.transform.SetAsLastSibling();
        sheep.SetActive(true);
        shop.SetActive(false);
        phone.SetActive(false);
        StartCoroutine(PlaySheep());
    }

    private IEnumerator PlaySheep()
    {
        const float fadeSeconds = 0.6f;
        yield return new WaitForSecondsRealtime(0.5f);
        foreach (Image layer in sheepFadeLayers)
        {
            layer.gameObject.SetActive(true);
            yield return Animate(fadeSeconds, progress => SetAlpha(layer, progress));
        }

        yield return new WaitForSecondsRealtime(1f);
        Image firstSheep = sheep.transform.Find("sheep1").GetComponent<Image>();
        yield return Animate(fadeSeconds, progress =>
        {
            float alpha = 1f - progress;
            SetAlpha(firstSheep, alpha);
            foreach (Image layer in sheepFadeLayers)
                SetAlpha(layer, alpha);
        });
        RaccoonGameState.ShowDay(nextDay);
    }

    private static void SetAlpha(Image layer, float alpha)
    {
        Color color = layer.color;
        color.a = alpha;
        layer.color = color;
    }

    private IEnumerator DismissPurchase()
    {
        yield return new WaitForSecondsRealtime(3f);
        purchasePopup.SetActive(false);
        purchaseRoutine = null;
    }

    private void HidePurchasePopup()
    {
        if (purchaseRoutine != null)
        {
            StopCoroutine(purchaseRoutine);
            purchaseRoutine = null;
        }
        purchasePopup.SetActive(false);
    }
}
