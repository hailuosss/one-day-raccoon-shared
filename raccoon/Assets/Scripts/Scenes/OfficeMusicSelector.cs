using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 上班拼图场景里的音乐选择 icon。点击 icon 打开选择面板，点选曲目后立刻在
/// 工作过程中循环播放；游戏进行中可以随时再次打开切换。
/// UI 在运行时生成，因此 day2 / day3 两个上班场景共用同一套设置。
/// </summary>
public sealed class OfficeMusicSelector : MonoBehaviour
{
    [Header("工作音乐（顺序对应三个选择按钮）")]
    [SerializeField] private AudioClip[] tracks = new AudioClip[3];
    [SerializeField] private string[] trackNames =
    {
        "回家", "はいよろこんで（乐意效劳）", "Whirling-In-Rags, 8 AM"
    };
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.4f;

    [Header("UI（相对父容器中心；父容器通常是 1920x1080 的拼图面板）")]
    [SerializeField] private RectTransform parent;
    [SerializeField] private Sprite iconSprite;
    [SerializeField] private Vector2 iconPosition = new Vector2(-830f, 470f);
    [SerializeField] private Vector2 panelPosition = new Vector2(0f, 0f);
    [SerializeField] private float iconSize = 120f;

    private AudioSource musicSource;
    private GameObject panel;
    private readonly Image[] choiceImages = new Image[3];
    private int selected = -1;
    private Font labelFont;

    private static readonly Color NormalColor = new Color32(46, 44, 52, 255);
    private static readonly Color SelectedColor = new Color32(180, 138, 62, 255);

    private void Start()
    {
        labelFont = Resources.Load<Font>("点点像素体-方形");
        musicSource = GetComponent<AudioSource>();
        if (musicSource == null)
            musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.volume = musicVolume;
        BuildUi();
    }

    private void BuildUi()
    {
        RectTransform host = parent != null ? parent : ResolveCanvas();
        if (host == null)
            return;

        Image icon = MakeImage("Music icon", host, iconPosition,
            new Vector2(iconSize, iconSize), iconSprite, Color.white);
        icon.raycastTarget = true;
        BindButton(icon.gameObject, TogglePanel);

        panel = MakeImage("Music selection", host, panelPosition,
            new Vector2(680f, 470f), null, new Color(0.07f, 0.07f, 0.09f, 0.95f)).gameObject;
        MakeText("Title", panel.transform, new Vector2(0f, 190f), new Vector2(560f, 70f),
            "选择音乐", 42, TextAnchor.MiddleCenter);
        for (int i = 0; i < choiceImages.Length; i++)
        {
            int index = i;
            Image choice = MakeImage($"Track {i + 1}", panel.transform,
                new Vector2(0f, 95f - i * 95f), new Vector2(580f, 78f), null, NormalColor);
            choice.raycastTarget = true;
            BindButton(choice.gameObject, () => SelectTrack(index));
            choiceImages[i] = choice;
            string label = i < trackNames.Length ? trackNames[i] : $"Track {i + 1}";
            MakeText($"Label {i + 1}", choice.transform, Vector2.zero,
                new Vector2(560f, 70f), label, 30, TextAnchor.MiddleCenter);
        }
        Image close = MakeImage("Close", panel.transform, new Vector2(0f, -195f),
            new Vector2(260f, 62f), null, new Color32(78, 74, 84, 255));
        close.raycastTarget = true;
        BindButton(close.gameObject, () => panel.SetActive(false));
        MakeText("Close label", close.transform, Vector2.zero, new Vector2(240f, 56f),
            "关闭", 28, TextAnchor.MiddleCenter);
        panel.SetActive(false);
        panel.transform.SetAsLastSibling();
        icon.transform.SetAsLastSibling();
    }

    private static RectTransform ResolveCanvas()
    {
        Canvas canvas = FindObjectOfType<Canvas>();
        return canvas != null ? canvas.transform as RectTransform : null;
    }

    private void TogglePanel()
    {
        if (panel == null)
            return;
        panel.SetActive(!panel.activeSelf);
        if (panel.activeSelf)
            panel.transform.SetAsLastSibling();
    }

    private void SelectTrack(int index)
    {
        if (index < 0 || index >= tracks.Length || tracks[index] == null)
            return;
        selected = index;
        for (int i = 0; i < choiceImages.Length; i++)
            if (choiceImages[i] != null)
                choiceImages[i].color = i == selected ? SelectedColor : NormalColor;
        musicSource.Stop();
        musicSource.clip = tracks[index];
        musicSource.Play();
    }

    /// <summary>工作结束时由 SlideLayoutManager 调用，停止工作音乐。</summary>
    public void StopMusic()
    {
        if (musicSource != null)
            musicSource.Stop();
    }

    private static void BindButton(GameObject target, UnityEngine.Events.UnityAction action)
    {
        Button button = target.GetComponent<Button>();
        if (button == null)
            button = target.AddComponent<Button>();
        button.targetGraphic = target.GetComponent<Graphic>();
        button.transition = Selectable.Transition.None;
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(action);
    }

    private static Image MakeImage(string name, Transform host, Vector2 position, Vector2 size,
        Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(host, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private Text MakeText(string name, Transform host, Vector2 position, Vector2 size,
        string content, int fontSize, TextAnchor alignment)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.transform.SetParent(host, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Text text = go.GetComponent<Text>();
        text.text = content;
        text.font = labelFont != null ? labelFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }
}
