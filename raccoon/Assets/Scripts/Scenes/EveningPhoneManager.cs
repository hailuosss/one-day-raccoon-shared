using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public sealed partial class EveningPhoneManager : RaccoonScene
{
    [SerializeField] private RectTransform evening;
    [SerializeField, TextArea(2, 4)] private string[] eveningLines;

    private CanvasGroup intro;
    private Text dialogue, activeHint, draft;
    private Button next, send;
    private GameObject phone, rules, list, guide, rulePopup, composer;
    private readonly GameObject[] chats = new GameObject[5];
    private readonly GameObject[] unreadBadges = new GameObject[5];
    private readonly ReplyTarget[] messages = new ReplyTarget[8];
    private readonly List<ReplyTarget> sentReplies = new();
    private GameObject friendRow, friendFollowupRow, friendFollowupUnread, friendTime;
    private bool friendFollowupUnlocked;
    private GameObject fatherRow;
    private Image results;
    private ReplyTarget activeReply;
    private int handledCount, sentCount, errorCount, activeChat = -1;

    private enum Message
    {
        Leader, WeeklyReport, Mother, Lunch, Father, Friend, RecordStore, RecordStoreFollowup
    }

    private sealed class ReplyTarget
    {
        public RectTransform Message;
        public GameObject Composer, SentReply;
        public Text Draft;
        public Image SentImage;
        public Sprite RepliedSprite;
        public Button Send;
        public string Placeholder;
        public Color PlaceholderColor;
        public Message Kind;
        public bool Handled, Available;
        public readonly string[] Options = new string[4];
    }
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
        Bind(results.transform.Find("play_button (1)"), OpenNextPage).interactable = true;
        SetupAnalysis();
        guide.GetComponent<Image>().raycastTarget = false;
        rulePopup.GetComponent<Image>().raycastTarget = false;
    }

    private void SetupChats()
    {
        Transform friend = SetupChat(0, "chat_friend1");
        friendTime = friend.Find("time").gameObject;
        friendTime.GetComponent<Graphic>().raycastTarget = false;
        friendTime.SetActive(false);
        SetupReplyTarget(friend, "friend_message_1", "huifu back_up", "my reply1", Message.Friend);
        SetupReplyTarget(friend, "friend_message_2", "huifu back_up2", "my reply2", Message.RecordStore);
        SetupReplyTarget(friend, "friend_message_3", "huifu back_up3", "my reply3", Message.RecordStoreFollowup);
        SetupReplyTarget(SetupChat(1, "chat_mom1"), "mom_message_1", "huifu back_up", "my reply", Message.Mother);
        SetupReplyTarget(SetupChat(2, "chat_zuzhang1"), "zuzhang_message_1", "huifu back_up", "my reply", Message.Leader);
        Transform work = SetupChat(3, "chat_work group1");
        SetupReplyTarget(work, "workgroup_message_1", "huifu back_up_1", "my reply1", Message.WeeklyReport);
        SetupReplyTarget(work, "workgroup_message_2", "huifu back_up_2", "my reply2", Message.Lunch);
        SetupReplyTarget(SetupChat(4, "chat_baba"), "baba_message_1", "huifu back_up", "my reply", Message.Father);

        foreach (GameObject chat in chats)
            chat.SetActive(false);
        chatsReady = true;
    }

    private void SetupListButtons()
    {
        string[] rows = { "friend", "mom", "zuzhang", "work group", "baba" };
        string[] badges = { "new_friend", "new_mom", "new_zuzhang", "new_workgroup", "new_baba" };
        fatherRow = list.transform.Find("baba").gameObject;
        friendRow = list.transform.Find("friend").gameObject;
        Transform followup = list.transform.Find("friend2");
        friendFollowupRow = followup.gameObject;
        friendFollowupUnread = followup.Find("new_friend2").gameObject;
        friendFollowupUnread.GetComponent<Graphic>().raycastTarget = false;
        Bind(followup, () => OpenChat(0));
        friendFollowupRow.SetActive(false);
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

    private Transform SetupChat(int index, string pageName)
    {
        Transform chat = evening.Find(pageName);
        chats[index] = chat.gameObject;
        Bind(chat.Find("back_button"), OpenList);
        Bind(chat.Find("guize_button"), ToggleRules);
        Text hint = chat.Find("huifu").GetComponent<Text>();
        Bind(hint.transform, () => EmphasizeHint(hint));
        return chat;
    }

    private void SetupReplyTarget(Transform chat, string messageName, string panelName, string replyName, Message kind)
    {
        var message = (RectTransform)chat.Find(messageName);
        Transform panel = chat.Find(panelName);
        GameObject reply = chat.Find(replyName).gameObject;
        Text preview = panel.Find("huifu_up").GetComponent<Text>();
        var target = new ReplyTarget
        {
            Kind = kind,
            Available = kind != Message.Father && !IsFriendFollowup(kind),
            Message = message,
            RepliedSprite = Resources.Load<Sprite>($"message/{(kind == Message.RecordStoreFollowup ? "friend_message_4" : messageName)}_replied"),
            Composer = panel.gameObject,
            SentReply = reply,
            Draft = preview,
            Send = Bind(panel.Find("send_up"), SendReply),
            Placeholder = preview.text,
            PlaceholderColor = preview.color
        };

        messages[(int)kind] = target;
        message.gameObject.SetActive(target.Available);
        Bind(message, () => OpenComposer(target));
        DisableCopiedButton(preview);
        panel.GetComponent<Image>().raycastTarget = false;
        foreach (Graphic graphic in reply.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;
        for (int i = 1; i <= 4; i++)
        {
            Transform tab = panel.Find($"tab{i}");
            Text label = tab.GetComponentInChildren<Text>(true);
            DisableCopiedButton(label);
            int option = i;
            target.Options[option - 1] = label.text.Trim();
            Bind(tab, () => SelectReply(label.text, option));
        }
        panel.gameObject.SetActive(false);
        reply.SetActive(false);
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
        friendRow.SetActive(!friendFollowupUnlocked);
        friendFollowupRow.SetActive(friendFollowupUnlocked);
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
        if (index == 0 && friendFollowupUnlocked)
        {
            friendFollowupUnread.SetActive(false);
            ShowFriendFollowup();
        }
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
        draft = target.Draft;
        send = target.Send;
        selectedReply = null;
        draft.text = target.Placeholder;
        draft.color = target.PlaceholderColor;
        composer.transform.SetAsLastSibling();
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
        bool skipsReply = selectedTab == 4 &&
            (activeReply.Kind == Message.Lunch || IsFriendFollowup(activeReply.Kind));
        int option = skipsReply ? 0 : selectedTab;
        if (option != 0)
            ShowSentImage(activeReply, option);
        Resolve(activeReply, option);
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

        bool correctContent = IsCorrectReply(target.Kind, option);
        RecordAnalysis(target, option, correctContent, priority);
        if (!correctContent || target != priority)
            errorCount++;

        target.Handled = true;
        Image messageArt = target.Message.GetComponent<Image>();
        messageArt.sprite = target.RepliedSprite;
        messageArt.raycastTarget = false;
        handledCount++;
        if (option != 0)
            sentCount++;

        if (sentCount >= 2 && !messages[(int)Message.Father].Available)
            RevealMessage(Message.Father, 4);
        if (handledCount == 6)
        {
            friendFollowupUnlocked = true;
            friendFollowupUnread.SetActive(activeChat != 0);
            if (activeChat == 0)
                ShowFriendFollowup();
        }

        if (handledCount == messages.Length)
            ShowResults();
    }

    private static bool IsCorrectReply(Message kind, int option) => kind switch
    {
        Message.Leader or Message.WeeklyReport => option == 1,
        Message.Lunch or Message.RecordStore or Message.RecordStoreFollowup => option == 0,
        Message.Mother or Message.Friend => option >= 1 && option <= 3,
        Message.Father => option == 1 || option == 2,
        _ => false
    };

    private void RevealMessage(Message kind, int chatIndex)
    {
        ReplyTarget message = messages[(int)kind];
        message.Available = true;
        message.Message.gameObject.SetActive(true);
        unreadBadges[chatIndex].SetActive(activeChat != chatIndex);
    }

    private static bool IsFriendFollowup(Message kind) =>
        kind == Message.RecordStore || kind == Message.RecordStoreFollowup;

    private void ShowFriendFollowup()
    {
        ReplyTarget second = messages[(int)Message.RecordStore];
        if (second.Available)
            return;

        RevealMessage(Message.RecordStore, 0);
        RevealMessage(Message.RecordStoreFollowup, 0);
        friendTime.SetActive(true);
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
        SceneManager.LoadScene("new and buy 1");
    }

    private void ShowSentImage(ReplyTarget target, int option)
    {
        Transform container = target.SentReply.transform;
        var selected = container.Find($"tab{option}").GetComponent<Image>();
        foreach (Transform variant in container)
            variant.gameObject.SetActive(variant == selected.transform);
        selected.preserveAspect = true;
        RectTransform art = selected.rectTransform;
        art.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, art.rect.height *
            selected.sprite.rect.width / selected.sprite.rect.height);
        target.SentImage = selected;
        target.SentReply.SetActive(true);
        sentReplies.Add(target);
        if (target.Kind == Message.Friend)
        {
            Transform chat = target.Message.parent;
            float top = EdgeY(art, chat, true);
            container.localPosition += Vector3.up * (EdgeY(target.Message, chat, false) - 4f - top);
        }
        else
            LayoutSentImages(target.Message.parent);
    }

    private void LayoutSentImages(Transform chat)
    {
        float bottom = float.PositiveInfinity;
        foreach (ReplyTarget target in messages)
        {
            if (target.Available && target.Message.parent == chat)
                bottom = Mathf.Min(bottom, EdgeY(target.Message, chat, false));
        }

        foreach (ReplyTarget reply in sentReplies)
        {
            if (reply.Message.parent != chat || reply.Kind == Message.Friend)
                continue;
            RectTransform art = reply.SentImage.rectTransform;
            Transform container = reply.SentReply.transform;
            float top = EdgeY(art, chat, true);
            container.localPosition += Vector3.up * (bottom - 4f - top);
            bottom = EdgeY(art, chat, false);
        }
    }

    private static float EdgeY(RectTransform rect, Transform chat, bool top)
    {
        Vector3 point = new Vector3(rect.rect.center.x, top ? rect.rect.yMax : rect.rect.yMin);
        return chat.InverseTransformPoint(rect.TransformPoint(point)).y;
    }
}
