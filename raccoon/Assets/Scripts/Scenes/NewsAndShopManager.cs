using System.Collections;
using UnityEngine;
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

    private Button shopPlay;

    private readonly bool[] readArticles = new bool[3];
    private Coroutine guideRoutine, purchaseRoutine, fundsRoutine;
    private Text fundsNotice;
    private RectTransform openArticle;
    private Image buffCard;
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
        Bind(desktop.transform.Find("buy"), OpenShop);
        Bind(desktop.transform.Find("new"), ShowNews);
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
        shopPlay = Bind(shop.transform.Find("play_button"), StartSheep, true);
        shopPlay.gameObject.SetActive(true);
        shopPlay.interactable = true;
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
        if (++readCount == articles.Length)
            guideRoutine = StartCoroutine(ShowShoppingGuide());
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
    }

    private void OpenShop()
    {
        desktop.SetActive(false);
        shop.SetActive(true);
        shop.transform.SetAsLastSibling();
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
        bought.SetActive(false);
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
