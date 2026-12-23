using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 第三天上班拼图场景的压力条 + 桌上解压小玩具。
/// 压力随时间上涨；有咖啡订单时上涨速度加快（两段速度都可在 Inspector 调整）。
/// 点击玩具降低压力，播放配音效槽位，并把 toyFrames 逐帧播一遍。
/// </summary>
public sealed class 第三天压力条与解压玩具 : MonoBehaviour
{
    [Header("① 压力上涨速度（主要调这里）")]
    [Tooltip("基础速度：每秒涨多少。默认 0.004，调大涨得更快")]
    [SerializeField, Min(0f)] private float 压力上涨速度_每秒 = 0.004f;

    [Tooltip("有咖啡订单时额外叠加的速度。默认 0.006；设 0 则订单不影响压力")]
    [SerializeField, Min(0f)] private float 订单额外速度_每秒 = 0.006f;

    [Header("② 点玩具降多少压力")]
    [Tooltip("点一次解压玩具减少的压力（0~1）。默认 0.12 即 12%")]
    [SerializeField, Min(0f)] private float 点一次降压力 = 0.12f;

    [Header("③ 压力条外观（一般不用改）")]
    [SerializeField] private RectTransform parent;
    [SerializeField] private Vector2 barPosition = new Vector2(0f, 470f);
    [SerializeField] private Vector2 barSize = new Vector2(900f, 46f);
    [SerializeField] private Color fillColor = new Color32(196, 112, 86, 255);
    [Tooltip("压力二字的大小。默认 30，调大变小按这里")]
    [SerializeField, Min(1)] private int 压力二字字号 = 30;
    [Tooltip("压力二字的颜色。默认跟进度条填充色一致，可单独改")]
    [SerializeField] private Color 压力二字颜色 = new Color32(196, 112, 86, 255);

    [Header("④ 解压玩具与配音")]
    [Tooltip("场景里预置的解压玩具（Stress toy），打开场景即可拖动位置与改大小")]
    [SerializeField] private Image toyImage;
    [SerializeField] private Sprite[] toyFrames;
    [SerializeField, Min(0.01f)] private float frameSeconds = 0.07f;
    [SerializeField] private AudioClip toySound;
    [SerializeField, Range(0f, 1f)] private float toySoundVolume = 0.8f;
    [SerializeField] private DayTwoCoffeeStation coffeeStation;

    [Header("⑤ 压力满了之后（倒计时加速）")]
    [Tooltip("压力涨满后工作倒计时流逝速度变为多少倍。默认 2 = 快一倍；1 = 不加速")]
    [SerializeField, Min(1f)] private float 满压力倒计时加速倍率 = 2f;

    [Header("⑥ 压力第一次涨满时的一次性引导")]
    [Tooltip("场景里预置的 Toy guide 引导图（默认 toy_yindao.png），它是解压玩具的子对象，拖玩具会自动跟着走；改它的 Pos X/Y 可微调相对位置。运行时先隐藏，压力首次涨满才显示")]
    [SerializeField] private Image toyGuideImage;

    private Slider pressureBar;
    private AudioSource sfxSource;
    private float pressure;
    private bool playingFrames;
    private bool toyGuideTriggered;
    private Font labelFont;

    private AudioSource Sfx
    {
        get
        {
            if (sfxSource == null)
                sfxSource = GetComponent<AudioSource>();
            if (sfxSource == null)
                sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
            return sfxSource;
        }
    }

    // 有订单时由咖啡站统计，压力条读取；未挂咖啡站则按无订单处理。
    private bool HasActiveOrder => coffeeStation != null && coffeeStation.HasActiveOrder;

    public float Pressure => pressure;

    /// <summary>压力是否已涨满（供工作倒计时加速使用）。</summary>
    public bool PressureFull => pressure >= 0.999f;

    /// <summary>压力涨满后倒计时流逝倍率（Inspector 可调）。</summary>
    public float FullPressureTimeScale => 满压力倒计时加速倍率;

    private void Start()
    {
        labelFont = Resources.Load<Font>("alarm/SourceHanSansCN-Regular");
        RectTransform host = parent != null ? parent : ResolveCanvas();
        if (host == null)
            return;
        BuildPressureBar(host);
        SetupToy();
        if (toyGuideImage != null)
            toyGuideImage.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (pressureBar == null)
            return;
        // 只在咖啡站班次运行期间推进；开场剧情/结算/首次引导时不涨压力。
        if (coffeeStation == null || !coffeeStation.ShiftRunning || coffeeStation.GuideActive)
            return;
        float speed = 压力上涨速度_每秒 + (HasActiveOrder ? 订单额外速度_每秒 : 0f);
        pressure = Mathf.Clamp01(pressure + speed * Time.unscaledDeltaTime);
        pressureBar.normalizedValue = pressure;

        // 仅在压力第一次涨满时弹出一次引导，点解压玩具后消失，后续再满不再弹
        if (!toyGuideTriggered && pressure >= 0.999f)
        {
            toyGuideTriggered = true;
            if (toyGuideImage != null)
                toyGuideImage.gameObject.SetActive(true);
        }
    }

    private void BuildPressureBar(RectTransform host)
    {
        var root = new GameObject("Pressure bar", typeof(RectTransform), typeof(Slider));
        root.transform.SetParent(host, false);
        var rect = (RectTransform)root.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = barPosition;
        rect.sizeDelta = barSize;

        Image background = MakeImage("Background", rect, Vector2.zero, barSize, null,
            new Color(0.08f, 0.08f, 0.1f, 0.9f));
        Stretch(background.rectTransform);

        RectTransform fillArea = MakeRect("Fill Area", rect);
        Stretch(fillArea);
        Image fill = MakeImage("Fill", fillArea, Vector2.zero, Vector2.zero, null, fillColor);
        Stretch(fill.rectTransform);

        pressureBar = root.GetComponent<Slider>();
        pressureBar.interactable = false;
        pressureBar.transition = Selectable.Transition.None;
        pressureBar.fillRect = fill.rectTransform;
        pressureBar.targetGraphic = fill;
        pressureBar.normalizedValue = 0f;

        // 标签高度与压力条高度解耦，避免把条调矮后文字被裁掉
        float labelHeight = Mathf.Max(60f, 压力二字字号 * 2f);
        Text caption = MakeText("Pressure label", rect, new Vector2(-barSize.x / 2f - 92f, 0f),
            new Vector2(180f, labelHeight), "压力", 压力二字字号, TextAnchor.MiddleCenter);
        caption.color = 压力二字颜色;
    }

    private void SetupToy()
    {
        if (toyImage == null)
            return;
        toyImage.raycastTarget = true;
        if (toyFrames != null && toyFrames.Length > 0 && toyFrames[0] != null)
            toyImage.sprite = toyFrames[0];
        Button button = toyImage.GetComponent<Button>();
        if (button == null)
            button = toyImage.gameObject.AddComponent<Button>();
        button.targetGraphic = toyImage;
        button.transition = Selectable.Transition.None;
        button.onClick.RemoveListener(PressToy);
        button.onClick.AddListener(PressToy);
    }

    private void PressToy()
    {
        if (toyGuideImage != null && toyGuideImage.gameObject.activeSelf)
            toyGuideImage.gameObject.SetActive(false);
        pressure = Mathf.Max(0f, pressure - 点一次降压力);
        if (pressureBar != null)
            pressureBar.normalizedValue = pressure;
        if (toySound != null)
            Sfx.PlayOneShot(toySound, toySoundVolume);
        if (!playingFrames)
            StartCoroutine(PlayToyFrames());
    }

    private IEnumerator PlayToyFrames()
    {
        if (toyFrames == null || toyFrames.Length == 0 || toyImage == null)
            yield break;
        playingFrames = true;
        foreach (Sprite frame in toyFrames)
        {
            if (frame != null)
                toyImage.sprite = frame;
            yield return new WaitForSecondsRealtime(frameSeconds);
        }
        toyImage.sprite = toyFrames[0];
        playingFrames = false;
    }

    private static RectTransform ResolveCanvas()
    {
        Canvas canvas = FindObjectOfType<Canvas>();
        return canvas != null ? canvas.transform as RectTransform : null;
    }

    private static RectTransform MakeRect(string name, Transform host)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(host, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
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
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }
}
