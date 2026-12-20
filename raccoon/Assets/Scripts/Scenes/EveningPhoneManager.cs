using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public sealed class EveningPhoneManager : RaccoonScene
{
    [SerializeField] private RectTransform evening;
    [SerializeField, TextArea(2, 4)] private string[] eveningLines;

    private CanvasGroup intro;
    private Text dialogue, activeHint, draft, sentText;
    private Button next, send;
    private GameObject phone, rules, list, guide, rulePopup, composer, sentReply;
    private readonly GameObject[] chats = new GameObject[5];
    private readonly GameObject[] unreadBadges = new GameObject[5];
    private readonly ReplyTarget[] messages = new ReplyTarget[7];
    private GameObject fatherRow, nextPage;
    private Image results;
    private ReplyTarget activeReply;
    private int handledCount, sentCount, errorCount, activeChat = -1;

    private enum Message
    {
        Leader, WeeklyReport, Lunch, Mother, Father, Friend, RecordStore
    }

    private sealed class ReplyTarget
    {
        public RectTransform Message;
        public GameObject Composer, SentReply;
        public Text Draft, SentText;
        public Image Bubble;
        public Button Send;
        public string Placeholder;
        public Color PlaceholderColor;
        public Message Kind;
        public bool Handled, Available;
    }
    private RectTransform replyAnchorMessage;
    private Image bubble;
    private Sprite roundedSprite;
    private Texture2D roundedTexture;
    private string selectedReply;
    private int lineIndex, selectedTab;
    private Coroutine guideRoutine, hintRoutine, draftRoutine;
    private bool chatGuideShown, chatsReady;

    private void Start()
    {
        intro = evening.Find("duihuakuang").GetComponent<CanvasGroup>();
        dialogue = intro.transform.Find("Dialogue").GetComponent<Text>();
        next = intro.transform.Find("next_button").GetComponent<Button>();
        next.enabled = true;
        next.targetGraphic.raycastTarget = true;
        next.transform.SetAsLastSibling();
        intro.transform.SetAsLastSibling();
        StartCoroutine(TypeLine());
        phone = evening.Find("phone_di").gameObject;
        rules = evening.Find("guize").gameObject;
        list = evening.Find("liebiao").gameObject;
        guide = evening.Find("guize_yindao").gameObject;
        rulePopup = evening.Find("guize_tanchuang").gameObject;

        phone.SetActive(false);
        rules.SetActive(false);
        list.SetActive(false);
        guide.SetActive(false);
        rulePopup.SetActive(false);
        results = evening.Find("message results").GetComponent<Image>();
        results.gameObject.SetActive(false);
        results.raycastTarget = true;
        nextPage = evening.parent.Find("new").gameObject;
        nextPage.SetActive(false);
        Bind(results.transform.Find("play_button (1)"), OpenNextPage).interactable = true;
        guide.GetComponent<Image>().raycastTarget = false;
        rulePopup.GetComponent<Image>().raycastTarget = false;
    }

    private void SetupChats()
    {
        Transform friend = evening.Find("chat_friend1");
        AddRecordStoreMessage(friend);
        SetupChat(0, friend, "friend_message_1", Message.Friend, "friend_message_2", Message.RecordStore);
        SetupChat(1, evening.Find("chat_mom1"), "mom_message_1", Message.Mother);
        SetupChat(2, evening.Find("chat_zuzhang1"), "zuzhang_message_1", Message.Leader);
        SetupChat(3, evening.Find("chat_work group1"), "workgroup_message_1", Message.WeeklyReport,
            "workgroup_message_2", Message.Lunch);
        SetupChat(4, evening.Find("chat_baba"), "baba_message_1", Message.Father);

        foreach (GameObject chat in chats)
            chat.SetActive(false);
        chatsReady = true;
    }

    private void SetupListButtons()
    {
        string[] rows = { "friend", "mom", "zuzhang", "work group", "baba" };
        string[] badges = { "new_friend", "new_mom", "new_zuzhang", "new_workgroup", "new_baba" };
        fatherRow = list.transform.Find("baba").gameObject;
        for (int i = 0; i < rows.Length; i++)
        {
            int chat = i;
            Transform badge = list.transform.Find(badges[i]);
            unreadBadges[i] = badge.gameObject;
            foreach (Graphic graphic in badge.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            Bind(list.transform.Find(rows[i]), () => OpenChat(chat));
        }
        Bind(list.transform.Find("guze_button"), ToggleRules);
        fatherRow.SetActive(false);
        unreadBadges[4].SetActive(false);
    }

    private static void AddRecordStoreMessage(Transform chat)
    {
        if (chat.Find("friend_message_2") != null)
            return;

        Image first = chat.Find("friend_message_1").GetComponent<Image>();
        Image second = Instantiate(first, chat, false);
        second.name = "friend_message_2";
        second.sprite = Resources.Load<Sprite>("message/friend_message_2");
    }

    private void SetupChat(int index, Transform chat, string messageName, Message kind,
        string secondMessageName = null, Message secondKind = default)
    {
        chats[index] = chat.gameObject;
        Bind(chat.Find("back_button"), OpenList);
        Bind(chat.Find("guize_button"), ToggleRules);
        Text hint = chat.Find("huifu").GetComponent<Text>();
        Bind(hint.transform, () => EmphasizeHint(hint));

        GameObject reply = chat.Find("my reply").gameObject;
        Transform panel = chat.Find(secondMessageName != null && index == 3 ? "huifu back_up_1" : "huifu back_up");
        SetupReplyTarget((RectTransform)chat.Find(messageName), panel, reply, kind);
        if (secondMessageName == null)
            return;

        Transform secondPanel = chat.Find("huifu back_up_2");
        if (secondPanel == null)
        {
            secondPanel = Instantiate(panel, chat, false);
            secondPanel.name = "huifu back_up_2";
            string[] storeReplies = { "\u597d\u554a\uff0c\u53bb\u770b\u770b", "\u4e0a\u4e86\u4ec0\u4e48\u65b0\u8d27\uff1f", "\u6211\u6682\u65f6\u4e0d\u4e70", "\u54c8\u54c8" };
            for (int i = 0; i < storeReplies.Length; i++)
                secondPanel.Find($"tab{i + 1}").GetComponentInChildren<Text>(true).text = storeReplies[i];
        }
        SetupReplyTarget((RectTransform)chat.Find(secondMessageName), secondPanel, Instantiate(reply, chat, false), secondKind);
    }

    private void SetupReplyTarget(RectTransform message, Transform panel, GameObject reply, Message kind)
    {
        Text preview = panel.Find("huifu_up").GetComponent<Text>();
        Text replyText = reply.transform.Find("my huifu").GetComponent<Text>();
        var target = new ReplyTarget
        {
            Kind = kind,
            Available = kind != Message.Lunch && kind != Message.Father && kind != Message.RecordStore,
            Message = message,
            Composer = panel.gameObject,
            SentReply = reply,
            Draft = preview,
            SentText = replyText,
            Bubble = reply.transform.Find("dikuang").GetComponent<Image>(),
            Send = Bind(panel.Find("send_up"), SendReply),
            Placeholder = preview.text,
            PlaceholderColor = preview.color
        };

        messages[(int)kind] = target;
        message.gameObject.SetActive(target.Available);
        Bind(message, () => OpenComposer(target));
        DisableCopiedButton(preview);
        DisableCopiedButton(replyText);
        panel.GetComponent<Image>().raycastTarget = false;
        foreach (Graphic graphic in reply.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;
        for (int i = 1; i <= 4; i++)
        {
            Transform tab = panel.Find($"tab{i}");
            Text label = tab.GetComponentInChildren<Text>(true);
            DisableCopiedButton(label);
            int option = i;
            Bind(tab, () => SelectReply(label.text, option));
        }
        if (kind == Message.Lunch || kind == Message.RecordStore)
            AddSkipOption(panel, target);
        panel.gameObject.SetActive(false);
        reply.SetActive(false);
    }

    private void AddSkipOption(Transform panel, ReplyTarget target)
    {
        var skip = (RectTransform)Instantiate(panel.Find("tab4"), panel, false);
        skip.name = "skip reply";
        Text label = skip.GetComponentInChildren<Text>(true);
        label.text = "\u4e0d\u56de\u590d";
        DisableCopiedButton(label);
        Bind(skip, () =>
        {
            StopDraftTyping();
            target.Composer.SetActive(false);
            Resolve(target, 0);
        });
        for (int i = 0; i < 5; i++)
        {
            RectTransform tab = i == 4 ? skip : (RectTransform)panel.Find($"tab{i + 1}");
            tab.anchoredPosition = new Vector2(tab.anchoredPosition.x, 46f - i * 44f);
            tab.sizeDelta = new Vector2(tab.sizeDelta.x, 39f);
        }
    }

    private static Button Bind(Transform control, UnityEngine.Events.UnityAction action)
    {
        Graphic graphic = control.GetComponent<Graphic>();
        graphic.raycastTarget = true;
        if (!control.TryGetComponent(out Button button))
            button = control.gameObject.AddComponent<Button>();
        button.targetGraphic = graphic;
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(action);
        return button;
    }

    private static void DisableCopiedButton(Text label)
    {
        label.raycastTarget = false;
        if (label.TryGetComponent(out Button button))
            button.enabled = false;
    }

    private IEnumerator TypeLine()
    {
        next.interactable = false;
        yield return TypeText(dialogue, eveningLines[lineIndex]);
        next.interactable = true;
    }

    private static IEnumerator TypeText(Text label, string line)
    {
        label.text = "";
        var letterDelay = new WaitForSecondsRealtime(0.045f);
        for (int length = 1; length <= line.Length; length++)
        {
            label.text = line.Substring(0, length);
            if (length < line.Length)
                yield return letterDelay;
        }
    }

    public void NextLine()
    {
        if (!next.interactable)
            return;
        lineIndex++;
        if (lineIndex < eveningLines.Length)
            StartCoroutine(TypeLine());
        else
            StartCoroutine(ShowRules());
    }

    private IEnumerator ShowRules()
    {
        next.interactable = false;
        yield return Animate(0.4f, progress => intro.alpha = 1f - progress);
        intro.gameObject.SetActive(false);
        phone.SetActive(true);
        rules.SetActive(true);
    }

    public void StartReply()
    {
        if (!rules.activeInHierarchy)
            return;

        rules.SetActive(false);
        list.SetActive(true);
        SetupListButtons();
    }

    private void OpenList()
    {
        rules.SetActive(false);
        activeChat = -1;
        fatherRow.SetActive(sentCount >= 2);
        foreach (GameObject chat in chats)
            chat.SetActive(false);
        StopDraftTyping();
        if (composer != null)
            composer.SetActive(false);
        rulePopup.SetActive(false);
        if (guideRoutine != null)
        {
            StopCoroutine(guideRoutine);
            guideRoutine = null;
        }
        guide.SetActive(false);
        list.SetActive(true);
    }

    private void OpenChat(int index)
    {
        if (!chatsReady)
            SetupChats();

        list.SetActive(false);
        rulePopup.SetActive(false);
        activeChat = index;
        chats[index].SetActive(true);
        unreadBadges[index].SetActive(false);
        if (!chatGuideShown)
        {
            chatGuideShown = true;
            guideRoutine = StartCoroutine(ShowGuide());
        }
    }

    private IEnumerator ShowGuide()
    {
        guide.transform.SetAsLastSibling();
        guide.SetActive(true);
        yield return new WaitForSecondsRealtime(3f);
        guide.SetActive(false);
        guideRoutine = null;
    }

    private void ToggleRules()
    {
        rulePopup.transform.SetAsLastSibling();
        rulePopup.SetActive(!rulePopup.activeSelf);
    }

    private void EmphasizeHint(Text hint)
    {
        if (hintRoutine != null)
        {
            StopCoroutine(hintRoutine);
            activeHint.fontStyle = FontStyle.Normal;
        }
        activeHint = hint;
        hintRoutine = StartCoroutine(ShowBoldHint(hint));
    }

    private IEnumerator ShowBoldHint(Text hint)
    {
        hint.fontStyle = FontStyle.Bold;
        yield return new WaitForSecondsRealtime(2f);
        hint.fontStyle = FontStyle.Normal;
        hintRoutine = null;
    }

    private void OpenComposer(ReplyTarget target)
    {
        if (!target.Available || target.Handled)
            return;
        StopDraftTyping();
        if (composer != null)
            composer.SetActive(false);

        activeReply = target;
        composer = target.Composer;
        sentReply = target.SentReply;
        replyAnchorMessage = target.Message;
        draft = target.Draft;
        sentText = target.SentText;
        bubble = target.Bubble;
        send = target.Send;
        selectedReply = null;
        draft.text = target.Placeholder;
        draft.color = target.PlaceholderColor;
        composer.SetActive(true);
        SetSendEnabled(false);
    }

    private void SelectReply(string reply, int option)
    {
        const int previewLimit = 11;
        StopDraftTyping();
        selectedReply = reply;
        selectedTab = option;
        draft.color = Color.black;
        string preview = reply.Length > previewLimit ? reply.Substring(0, previewLimit) + "..." : reply;
        draftRoutine = StartCoroutine(TypeText(draft, preview));
        SetSendEnabled(true);
    }

    private void StopDraftTyping()
    {
        if (draftRoutine == null)
            return;
        StopCoroutine(draftRoutine);
        draftRoutine = null;
    }

    private void SetSendEnabled(bool enabled)
    {
        send.interactable = enabled;
        Color color = send.targetGraphic.color;
        color.a = enabled ? 1f : 0.5f;
        send.targetGraphic.color = color;
    }

    private void SendReply()
    {
        if (!send.interactable || selectedReply == null)
            return;
        StopDraftTyping();
        composer.SetActive(false);
        sentText.text = selectedReply;
        sentReply.SetActive(true);
        FitReplyBubble();
        Resolve(activeReply, selectedTab);
    }

    private void Resolve(ReplyTarget target, int option)
    {
        if (target.Handled)
            return;

        ReplyTarget priority = null;
        foreach (ReplyTarget candidate in messages)
        {
            if (candidate.Available && !candidate.Handled)
            {
                priority = candidate;
                break;
            }
        }

        bool correctContent = target.Kind switch
        {
            Message.Leader or Message.WeeklyReport => option == 1,
            Message.Lunch or Message.RecordStore => option == 0,
            Message.Mother or Message.Friend => option >= 1 && option <= 3,
            Message.Father => option == 1 || option == 2,
            _ => false
        };
        if (!correctContent || target != priority)
            errorCount++;

        target.Handled = true;
        handledCount++;
        if (option != 0)
            sentCount++;

        if (sentCount >= 2 && !messages[(int)Message.Father].Available)
            RevealMessage(Message.Father, 4);
        if (handledCount == 3)
            RevealMessage(Message.Lunch, 3, Message.WeeklyReport);
        if (target.Kind == Message.Friend)
            RevealMessage(Message.RecordStore, 0, Message.Friend);
        if (target.Kind == Message.WeeklyReport && option != 0 && messages[(int)Message.Lunch].Available)
            PlaceFollowup(messages[(int)Message.Lunch], target);

        if (handledCount == messages.Length)
            ShowResults();
    }

    private void RevealMessage(Message kind, int chatIndex, Message? previous = null)
    {
        ReplyTarget message = messages[(int)kind];
        message.Available = true;
        if (previous.HasValue)
            PlaceFollowup(message, messages[(int)previous.Value]);
        message.Message.gameObject.SetActive(true);
        unreadBadges[chatIndex].SetActive(activeChat != chatIndex);
    }

    private static void PlaceFollowup(ReplyTarget followup, ReplyTarget previous)
    {
        Transform chat = followup.Message.parent;
        var corners = new Vector3[4];
        RectTransform above = previous.SentReply.activeSelf ? previous.Bubble.rectTransform : previous.Message;
        above.GetWorldCorners(corners);
        float bottom = chat.InverseTransformPoint(corners[0]).y;
        followup.Message.GetWorldCorners(corners);
        float top = chat.InverseTransformPoint(corners[1]).y;
        Vector2 shift = Vector2.down * Mathf.Max(0f, top - bottom + 6f);
        followup.Message.anchoredPosition += shift;
        if (followup.SentReply.activeSelf)
            followup.SentReply.transform.localPosition += (Vector3)shift;
    }

    private void ShowResults()
    {
        int stars = errorCount == messages.Length ? 0 : errorCount <= 1 ? 3 : errorCount == 2 ? 2 : 1;
        results.sprite = Resources.Load<Sprite>($"message/message_end_{stars}star");
        rulePopup.SetActive(false);
        if (guideRoutine != null)
        {
            StopCoroutine(guideRoutine);
            guideRoutine = null;
        }
        guide.SetActive(false);
        results.transform.SetAsLastSibling();
        results.gameObject.SetActive(true);
    }

    private void OpenNextPage()
    {
        results.gameObject.SetActive(false);
        evening.gameObject.SetActive(false);
        nextPage.SetActive(true);
    }

    private void FitReplyBubble()
    {
        const float horizontalPadding = 5f;
        const float messageGap = 6f;
        const float radius = 18f;
        if (roundedSprite == null)
            CreateRoundedSprite((int)radius);
        bubble.sprite = roundedSprite;
        bubble.type = Image.Type.Sliced;
        bubble.color = new Color32(90, 90, 90, 255);

        Transform chat = sentReply.transform.parent;
        var corners = new Vector3[4];
        replyAnchorMessage.GetWorldCorners(corners);
        float top = chat.InverseTransformPoint(corners[0]).y - messageGap;

        RectTransform avatar = (RectTransform)sentReply.transform.Find("Image");
        avatar.GetWorldCorners(corners);
        float right = chat.InverseTransformPoint(corners[0]).x - 4f;
        Vector3 avatarPosition = avatar.position;
        float avatarHeight = chat.InverseTransformVector(corners[1] - corners[0]).y;

        Transform replyRoot = sentReply.transform;
        Vector3 authoredScale = replyRoot.localScale;
        replyRoot.localScale = Vector3.one;
        Vector3 rootPosition = replyRoot.localPosition;
        rootPosition.y = top;
        replyRoot.localPosition = rootPosition;

        avatar.localScale = Vector3.Scale(avatar.localScale, authoredScale);
        Vector3 avatarChatPosition = chat.InverseTransformPoint(avatarPosition);
        avatarChatPosition.y = top - avatarHeight / 2f;
        avatar.position = chat.TransformPoint(avatarChatPosition);

        RectTransform label = sentText.rectTransform;
        label.localScale = Vector3.one;
        sentText.alignment = TextAnchor.MiddleCenter;
        sentText.horizontalOverflow = HorizontalWrapMode.Wrap;
        sentText.verticalOverflow = VerticalWrapMode.Overflow;
        RectTransform screen = (RectTransform)chat.Find("Image");
        screen.GetWorldCorners(corners);
        float maxWidth = right - chat.InverseTransformPoint(corners[0]).x - 4f;
        var settings = sentText.GetGenerationSettings(Vector2.zero);
        settings.horizontalOverflow = HorizontalWrapMode.Overflow;
        float textWidth = Mathf.Ceil(sentText.cachedTextGeneratorForLayout.GetPreferredWidth(
            sentText.text, settings) / sentText.pixelsPerUnit);
        float bubbleWidth = Mathf.Clamp(textWidth + 2f * horizontalPadding, 2f * radius, maxWidth);

        label.sizeDelta = new Vector2(bubbleWidth - 2f * horizontalPadding, 0f);
        float textHeight = sentText.preferredHeight;
        float bubbleHeight = Mathf.Max(2f * radius, textHeight + 10f);
        Vector3 center = new Vector3(right - bubbleWidth / 2f, top - bubbleHeight / 2f, 0f);
        bubble.rectTransform.localScale = Vector3.one;
        bubble.rectTransform.sizeDelta = new Vector2(bubbleWidth, bubbleHeight);
        bubble.rectTransform.position = chat.TransformPoint(center);
        label.sizeDelta = new Vector2(bubbleWidth - 2f * horizontalPadding, textHeight);
        label.position = bubble.rectTransform.position;
    }

    private void CreateRoundedSprite(int radius)
    {
        int size = radius * 2 + 2;
        roundedTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - size / 2f) - 1f);
                float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - size / 2f) - 1f);
                float alpha = Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * alpha));
            }
        }
        roundedTexture.SetPixels32(pixels);
        roundedTexture.Apply(false, true);
        roundedSprite = Sprite.Create(roundedTexture, new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(radius, radius, radius, radius));
    }

    private void OnDestroy()
    {
        if (roundedSprite != null)
            Destroy(roundedSprite);
        if (roundedTexture != null)
            Destroy(roundedTexture);
    }
}
