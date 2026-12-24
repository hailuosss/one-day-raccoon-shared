using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// 音响店支线的一句话，可在 Inspector 中逐条编辑。
/// </summary>
[Serializable]
public sealed class AudioShopLine
{
    [Tooltip("说话人：老板 / 主角 / 旁白（旁白用黑蒙层白字，动作括号也用旁白）")]
    public string speaker = "老板";

    [Tooltip("本句台词或动作描述（单行，一次对话框只显示一行）")]
    public string text;

    [Tooltip("每秒打出多少字")]
    [Min(1f)] public float charsPerSecond = 16f;

    [Tooltip("本句开始时播放门铃声")]
    public bool playBell;

    [Tooltip("显示唱片 ¥50 封底特写")]
    public bool showCdCallout;
    public string returnToBossAt;

    [Tooltip("切换为拿着唱片的小浣熊老板立绘")]
    public bool useVinylBoss;

    [Tooltip("本句打完后进入「拖动铲子铲贴纸」小游戏")]
    public bool beginScrape;
}

/// <summary>
/// 每一层贴纸的排布配置，可在 Inspector 中逐层调整。
/// 数组下标 0 = 最上层（最先铲到），依次往下；数组长度即层数。
/// </summary>
[Serializable]
public sealed class StickerLayerConfig
{
    [Tooltip("本层贴纸数量（填写 manualPositions 时以手动位置数量为准）")]
    [Min(1)] public int count = 9;

    [Tooltip("本层随机种子：0 = 每次进场景重排；填固定数字可锁定当前排布，改数字换一批位置")]
    public int seed;

    [Tooltip("本层随机区域相对玻璃中心的偏移（画布像素）")]
    public Vector2 areaOffset = Vector2.zero;

    [Tooltip("本层随机区域大小（画布像素；某个轴为 0 表示该轴沿用玻璃区域）")]
    public Vector2 areaSize = Vector2.zero;

    [Tooltip("本层贴纸整体尺寸倍率")]
    [Min(0.2f)] public float sizeScale = 1f;

    [Tooltip("手动指定本层贴纸位置（相对玻璃中心，画布像素）；留空则按上述参数随机排布")]
    public Vector2[] manualPositions = Array.Empty<Vector2>();
}

/// <summary>
/// 第三天上班路：黑屏打字提示（可编辑）→ 音响店支线对话 → 15 秒三层贴纸铲除小游戏 → 第三天挤地铁。
/// 所有文案、速度、音量、贴纸布局、透明度步进、倒计时均为 Inspector 槽位。
/// </summary>
public sealed class AudioShopManager : RaccoonScene
{
    [Header("黑屏提示（复制自第一天上班路，可编辑）")]
    [Tooltip("黑屏开场容器")]
    [SerializeField] private GameObject introPage;

    [Tooltip("黑屏打字文字")]
    [SerializeField] private Text introDialogue;

    [Tooltip("黑屏继续按钮")]
    [SerializeField] private Button introPlay;

    [Tooltip("黑屏依次打字显示的提示（可自由编辑）")]
    [TextArea(1, 6)] [SerializeField] private string[] introLines =
    {
        "完蛋，睡过头了，今天就算是变成博尔特也赶不上地铁了",
        "算了，趁这个机会，去之前大学常去的音像店看看吧"
    };

    [Tooltip("黑屏提示打字速度（字/秒）；默认 17 ≈ 0.06 秒/字，每句打完点击 play_button 才进入下一句")]
    [Min(1f)] [SerializeField] private float introCharsPerSecond = 17f;

#pragma warning disable 0414
    [Tooltip("黑屏提示句间停顿（秒；现已改为点击推进，此参数保留不再生效）")]
    [Min(0f)] [SerializeField] private float introLinePause = 0.5f;
#pragma warning restore 0414

    [Header("音响店画面")]
    [Tooltip("音响店页面容器")]
    [SerializeField] private GameObject shopPage;

    [Tooltip("老板普通立绘（boss1.png）")]
    [SerializeField] private Image bossSprite;

    [Tooltip("老板拿唱片立绘（boss2.png）")]
    [SerializeField] private Image bossVinylSprite;

    [Tooltip("主角立绘（me.png）")]
    [SerializeField] private Image meSprite;

    [Tooltip("对话框底图（切换老板/主角名字框）")]
    [SerializeField] private Image dialogueBoxSprite;

    [Tooltip("剧情用字体（思源黑体）")]
    [SerializeField] private Font dialogueFont;

    [Tooltip("老板名字框底图（boss_kuang.png，自带「音像店老板：」）")]
    [SerializeField] private Sprite bossBoxSprite;

    [Tooltip("主角名字框底图（you_kuang_bar.png，与老板对话框同尺寸对齐）")]
    [SerializeField] private Sprite playerBoxSprite;

    [Tooltip("对话正文")]
    [SerializeField] private Text shopDialogueText;
    [SerializeField] private Button shopNext;

    [Tooltip("半透明黑色滤镜（旁白/动作白字）")]
    [SerializeField] private GameObject narrationOverlay;

    [Tooltip("旁白/动作文字")]
    [SerializeField] private Text narrationText;

    [Tooltip("唱片 ¥50 封底特写（about cd.png）")]
    [SerializeField] private GameObject cdCallout;

    [Header("铲贴纸小游戏：画面与倒计时")]
    [Tooltip("玻璃贴纸层容器（常驻显示，贴纸仅覆盖店玻璃区域）")]
    [SerializeField] private GameObject scrapePage;

    [Tooltip("小游戏背景图（与原音响店场景一致，不放大）")]
    [SerializeField] private Image scrapeBackground;

#pragma warning disable 0414
    [Tooltip("小游戏背景缩放（1 = 原尺寸，不放大）")]
    [Min(1f)] [SerializeField] private float scrapeZoomScale = 1f;
#pragma warning restore 0414

    [Tooltip("小游戏背景偏移（0,0 = 与音响店原场景完全对齐）")]
    [SerializeField] private Vector2 scrapeZoomOffset = Vector2.zero;

    [Tooltip("左上角已铲除数量文字（只显示纯数字）")]
    [SerializeField] private Text scrapedCountText;

    [Tooltip("已铲除数量显示格式（{0} = 已铲掉张数，默认只显示数字）")]
    [SerializeField] private string scrapedCountFormat = "{0}";

    [Header("HUD 样式（沿用挤地铁小游戏，位置可手动调整）")]
    [Tooltip("HUD 字体（默认 unkempt.ttf，与挤地铁一致）")]
    [SerializeField] private Font hudFont;

    [Tooltip("HUD 字号（与挤地铁一致 = 21）")]
    [SerializeField] private int hudFontSize = 21;

    [Tooltip("HUD 字体颜色（与挤地铁一致 = 金黄）")]
    [SerializeField] private Color hudColor = new Color(0.9411765f, 0.8039216f, 0.36078432f, 1f);

    [Tooltip("已铲除计数位置（相对 960×540 画布中心，可直接改数字微调）")]
    [SerializeField] private Vector2 scrapedCountPosition = new Vector2(-398f, 201f);

    [Header("铲贴纸小游戏：三层贴纸")]
    [Tooltip("三层贴纸的生成父容器")]
    [SerializeField] private RectTransform stickerRoot;

    [Tooltip("逐层排布配置：下标 0 = 最上层，数组长度 = 层数；可分别调数量/随机种子/区域/尺寸，也可直接填手动坐标")]
    [SerializeField] private StickerLayerConfig[] stickerLayerConfigs =
    {
        new StickerLayerConfig { count = 9, seed = 101 },
        new StickerLayerConfig { count = 9, seed = 202 },
        new StickerLayerConfig { count = 9, seed = 303 },
    };

    [Tooltip("单张贴纸基准尺寸（画布像素，实际会按尺寸变化系数缩放）")]
    [SerializeField] private Vector2 stickerSize = new Vector2(100f, 75f);

    [Tooltip("贴纸尺寸随机变化幅度（0.22 = 每张在基准尺寸 ±22% 之间）")]
    [Range(0f, 0.5f)] [SerializeField] private float stickerSizeVariation = 0.22f;

    [Tooltip("贴纸轻微旋转角度范围（度）")]
    [Range(0f, 20f)] [SerializeField] private float stickerRotationVariation = 8f;

    [Tooltip("贴纸中心距玻璃边界的最小距离（相对贴纸宽高，0.35 = 允许少量探出边界）")]
    [Range(0f, 0.5f)] [SerializeField] private float stickerEdgeInset = 0.35f;

    [Tooltip("三种贴纸素材池（清仓大甩卖 / 全场5折起 / BOOM，每层均混合出现）")]
    [SerializeField] private Sprite[] stickerSprites = Array.Empty<Sprite>();

    [Tooltip("每划过一遍提高的透明度，四次合计 100%（默认每次 25%，第四遍消失）")]
    [SerializeField] private float[] opacitySteps = { 0.25f, 0.25f, 0.25f, 0.25f };

    [Tooltip("可拖动的铲子（knife.png）")]
    [SerializeField] private RectTransform knife;

    [Tooltip("划过贴纸多少比例（相对短边）才算一遍完整划除")]
    [Range(0.2f, 1f)] [SerializeField] private float strokePassRatio = 0.55f;

    [Tooltip("铲贴纸音效（杂七杂八/铲.mp3）")]
    [SerializeField] private AudioClip scrapeSound;

    [Tooltip("铲贴纸音效播放间隔（秒，按住铲动时规律播放）")]
    [Min(0.05f)] [SerializeField] private float scrapeSoundInterval = 0.35f;

    [Tooltip("铲贴纸音效音量")]
    [Range(0f, 1f)] [SerializeField] private float scrapeVolume = 0.5f;

    [Tooltip("铲贴纸专用音源")]
    [SerializeField] private AudioSource scrapeAudioSource;

    [Header("音效")]
    [Tooltip("门铃音效（上班/bell.mp3）")]
    [SerializeField] private AudioClip bellClip;

    [Tooltip("门铃音量")]
    [Range(0f, 1f)] [SerializeField] private float bellVolume = 0.6f;

    [Header("剧情台词（逐句分开、单行显示，可编辑）")]
    [SerializeField] private AudioShopLine[] shopLines = Array.Empty<AudioShopLine>();

    [Header("推进与衔接")]
    [Tooltip("对话需点击才进入下一条：打字中点一下补全当前句，打完后点一下进入下一句")]
    [SerializeField] private bool clickToAdvance = true;

    [Tooltip("打字尚未结束时点击，是否立即补全当前句")]
    [SerializeField] private bool clickCompletesCurrentLine = true;

    [Tooltip("剧情结束后加载的场景（第三天挤地铁）")]
    [SerializeField] private string nextScene = "SubwayPlatform day3";

    [Tooltip("剧情结束到切场景的等待（秒）")]
    [Min(0f)] [SerializeField] private float sceneTransitionDelay = 0.8f;

    private sealed class StickerItem
    {
        public Image image;
        public RectTransform rect;
        public int layer;
        public int strokes;
        public float opacityRemoved;
        public bool cleared;
    }

    private readonly List<StickerItem> allStickers = new List<StickerItem>();
    private StickerItem strokeActiveSticker;
    private Vector2 strokeStartPointer;
    private float strokeMaxDistance;
    private bool scraping;
    private bool dialogueClickPending;
    private bool introClickPending;
    private bool introAdvancePending;
    private int introLineIndex;
    private int introLineCount;
    private int scrapedCount;
    private int totalStickers;
    private float scrapeSoundTimer;
    private bool scrapeSoundPrimed;

    private void Start()
    {
        if (shopNext != null)
        {
            shopNext.interactable = true;
            if (shopNext.targetGraphic != null)
                shopNext.targetGraphic.raycastTarget = true;
            shopNext.transform.SetAsLastSibling();
            shopNext.onClick = new Button.ButtonClickedEvent();
            shopNext.onClick.AddListener(() =>
            {
                if (!scraping && shopPage.activeSelf && !introPage.activeSelf)
                    dialogueClickPending = true;
            });
        }
        if (introDialogue != null && dialogueFont != null)
            introDialogue.font = dialogueFont;
        if (shopDialogueText != null && dialogueFont != null)
            shopDialogueText.font = dialogueFont;
        if (narrationText != null && dialogueFont != null)
            narrationText.font = dialogueFont;

        ApplyHudStyle();

        if (shopPage != null) shopPage.SetActive(false);
        if (scrapePage != null) scrapePage.SetActive(true);
        if (narrationOverlay != null) narrationOverlay.SetActive(false);
        if (cdCallout != null) cdCallout.SetActive(false);
        SetHudActive(false);
        if (knife != null) knife.gameObject.SetActive(false);
        if (introPage != null) introPage.SetActive(true);
        if (introPlay != null) introPlay.interactable = false;

        StartCoroutine(PlayIntro());
        StartConfiguredSounds();
    }

    /// <summary>把挤地铁小游戏的 HUD 字体样式与手动坐标应用到已铲除计数。</summary>
    private void ApplyHudStyle()
    {
        Text t = scrapedCountText;
        if (t != null)
        {
            if (hudFont != null) t.font = hudFont;
            t.fontSize = Mathf.Max(8, hudFontSize);
            t.color = hudColor;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Truncate;
        }
        RectTransform countParent = scrapedCountText != null ? scrapedCountText.transform.parent as RectTransform : null;
        if (countParent != null) countParent.anchoredPosition = scrapedCountPosition;
    }

    /// <summary>同时切换 HUD 文字与其父容器，避免父节点关闭导致文字一直不可见。</summary>
    private void SetHudActive(bool active)
    {
        if (scrapedCountText != null)
        {
            if (scrapedCountText.transform.parent != null)
                scrapedCountText.transform.parent.gameObject.SetActive(active);
            scrapedCountText.gameObject.SetActive(active);
        }
    }

    private void Update()
    {
        if (introPage != null && introPage.activeSelf && introPlay != null && !introPlay.interactable)
        {
            bool introPressed = Input.GetMouseButtonDown(0);
            if (!introPressed && Input.touchCount > 0)
                introPressed = Input.GetTouch(0).phase == TouchPhase.Began;
            if (introPressed)
                introClickPending = true;
        }

        if (scraping)
        {
            HandleScrapeDrag();
            UpdateScrapeSound();
            return;
        }
        scrapeSoundPrimed = false;
        scrapeSoundTimer = 0f;
        if (shopNext != null || !clickToAdvance || introPage == null || introPage.activeSelf || shopPage == null || !shopPage.activeSelf)
            return;

        bool pressed = Input.GetMouseButtonDown(0);
        if (!pressed && Input.touchCount > 0)
            pressed = Input.GetTouch(0).phase == TouchPhase.Began;
        if (pressed)
            dialogueClickPending = true;
    }

    private IEnumerator PlayIntro()
    {
        if (introDialogue == null)
        {
            if (introPlay != null) introPlay.interactable = true;
            yield break;
        }

        introClickPending = false;
        float interval = 1f / Mathf.Max(1f, introCharsPerSecond);
        if (introLines != null)
        {
            introLineCount = introLines.Length;
            for (int i = 0; i < introLines.Length; i++)
            {
                introLineIndex = i;
                string line = introLines[i] ?? "";
                introDialogue.text = "";
                bool completedByClick = false;
                for (int c = 0; c < line.Length; c++)
                {
                    if (introClickPending)
                    {
                        introDialogue.text = line;
                        completedByClick = true;
                        break;
                    }
                    introDialogue.text += line[c];
                    yield return new WaitForSecondsRealtime(interval);
                }
                if (!completedByClick) introDialogue.text = line;

                if (i < introLines.Length - 1)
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
        }
        introClickPending = false;
        if (introPlay != null) introPlay.interactable = true;
    }

    /// <summary>黑屏按钮点击：进入音响店支线。</summary>
    public void StartShopStory()
    {
        if (introPage == null || introPage.activeSelf == false || introPlay == null || !introPlay.interactable)
            return;

        // 还有下一句：本次点击只推进对白，不进入游戏
        if (introLineIndex < introLineCount - 1)
        {
            introAdvancePending = true;
            return;
        }

        introPlay.interactable = false;
        introPage.SetActive(false);
        if (shopPage != null) shopPage.SetActive(true);
        HideAllCharacters();
        BuildStickerLayers();
        dialogueClickPending = false;
        StartCoroutine(PlayShopLines());
    }

    private IEnumerator PlayShopLines()
    {
        if (shopLines == null) yield break;

        for (int i = 0; i < shopLines.Length; i++)
        {
            AudioShopLine line = shopLines[i];
            if (line == null) continue;

            if (line.playBell)
                PlayBell();

            bool isNarration = string.IsNullOrEmpty(line.speaker) || line.speaker == "旁白";
            if (narrationOverlay != null) narrationOverlay.SetActive(isNarration);
            if (cdCallout != null) cdCallout.SetActive(line.showCdCallout);
            SetSpeakerArt(line);

            Text target = isNarration ? narrationText : shopDialogueText;
            if (dialogueBoxSprite != null)
                dialogueBoxSprite.gameObject.SetActive(!isNarration);
            if (!isNarration && dialogueBoxSprite != null)
                dialogueBoxSprite.sprite = line.speaker == "主角" ? playerBoxSprite : bossBoxSprite;
            if (target == null) continue;

            target.text = "";
            string content = line.text ?? "";
            int bossReturnIndex = string.IsNullOrEmpty(line.returnToBossAt)
                ? -1 : content.IndexOf(line.returnToBossAt, StringComparison.Ordinal);
            float interval = 1f / Mathf.Max(1f, line.charsPerSecond);

            if (clickToAdvance)
            {
                dialogueClickPending = false;
                bool completedByClick = false;
                for (int c = 0; c < content.Length; c++)
                {
                    if (dialogueClickPending && clickCompletesCurrentLine)
                    {
                        target.text = content;
                        if (bossReturnIndex >= 0)
                            ReturnToNormalBoss(line);
                        completedByClick = true;
                        break;
                    }
                    if (c == bossReturnIndex) ReturnToNormalBoss(line);
                    target.text += content[c];
                    yield return new WaitForSecondsRealtime(interval);
                }
                if (!completedByClick) target.text = content;
                dialogueClickPending = false;
                while (!line.beginScrape && !dialogueClickPending)
                    yield return null;
                dialogueClickPending = false;
            }
            else
            {
                for (int c = 0; c < content.Length; c++)
                {
                    if (c == bossReturnIndex) ReturnToNormalBoss(line);
                    target.text += content[c];
                    yield return new WaitForSecondsRealtime(interval);
                }
                yield return new WaitForSecondsRealtime(Mathf.Max(0.15f, content.Length * interval * 0.35f));
            }

            if (line.beginScrape)
            {
                target.text = "";
                if (narrationOverlay != null) narrationOverlay.SetActive(false);
                HideAllCharacters();
                yield return StartCoroutine(RunScrapeGame());
            }
        }

        if (narrationOverlay != null) narrationOverlay.SetActive(false);
        if (cdCallout != null) cdCallout.SetActive(false);
        HideAllCharacters();
        if (sceneTransitionDelay > 0f)
            yield return new WaitForSecondsRealtime(sceneTransitionDelay);
        if (!string.IsNullOrEmpty(nextScene))
            SceneManager.LoadScene(nextScene);
    }

    /// <summary>只有当前说话人自己出台词时才显示对应人物形象：旁白全隐藏，老板/主角互斥。</summary>
    private void ReturnToNormalBoss(AudioShopLine line)
    {
        SetSpeakerArt(line, forceNormalBoss: true);
        if (cdCallout != null) cdCallout.SetActive(false);
    }

    private void SetSpeakerArt(AudioShopLine line, bool forceNormalBoss = false)
    {
        bool isNarration = string.IsNullOrEmpty(line.speaker) || line.speaker == "旁白";
        bool isPlayer = line.speaker == "主角";
        bool showBoss = !isNarration && !isPlayer;
        bool withVinyl = showBoss && line.useVinylBoss && !forceNormalBoss;

        if (bossSprite != null) bossSprite.gameObject.SetActive(showBoss && !withVinyl);
        if (bossVinylSprite != null) bossVinylSprite.gameObject.SetActive(withVinyl);
        if (meSprite != null) meSprite.gameObject.SetActive(isPlayer);
    }

    private void HideAllCharacters()
    {
        if (bossSprite != null) bossSprite.gameObject.SetActive(false);
        if (bossVinylSprite != null) bossVinylSprite.gameObject.SetActive(false);
        if (meSprite != null) meSprite.gameObject.SetActive(false);
    }

    private void PlayBell()
    {
        if (bellClip == null) return;
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.PlayOneShot(bellClip, bellVolume);
        StartCoroutine(DestroyAfter(source, bellClip.length + 0.2f));
    }

    private static IEnumerator DestroyAfter(AudioSource source, float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        if (source != null) Destroy(source);
    }

    private void UpdateScrapedCount()
    {
        if (scrapedCountText != null)
            scrapedCountText.text = string.Format(scrapedCountFormat, scrapedCount);
    }

    private void ClearStickers()
    {
        for (int i = 0; i < allStickers.Count; i++)
        {
            if (allStickers[i] != null && allStickers[i].image != null)
                Destroy(allStickers[i].image.gameObject);
        }
        allStickers.Clear();
        strokeActiveSticker = null;
    }

    /// <summary>
    /// 按 stickerLayerConfigs 逐层生成贴纸：位置/大小/角度随机，也可在每层配置里手动指定坐标。
    /// 从最下层往上生成，保证 layer 0（最上层）最后绘制、盖住下层。
    /// </summary>
    private void BuildStickerLayers()
    {
        ClearStickers();
        if (stickerRoot == null) return;
        Canvas.ForceUpdateCanvases();

        int layers = stickerLayerConfigs != null ? stickerLayerConfigs.Length : 0;
        if (layers == 0)
            layers = 1;
        float rootW = stickerRoot.rect.width;
        float rootH = stickerRoot.rect.height;
        int kindCount = stickerSprites != null ? stickerSprites.Length : 0;
        float sizeVar = Mathf.Clamp(stickerSizeVariation, 0f, 0.5f);
        float rotVar = Mathf.Clamp(stickerRotationVariation, 0f, 20f);
        float inset = Mathf.Clamp(stickerEdgeInset, 0f, 0.5f);

        UnityEngine.Random.State savedState = UnityEngine.Random.state;
        for (int layer = layers - 1; layer >= 0; layer--)
        {
            StickerLayerConfig cfg = (stickerLayerConfigs != null && layer < stickerLayerConfigs.Length && stickerLayerConfigs[layer] != null)
                ? stickerLayerConfigs[layer]
                : new StickerLayerConfig();

            bool manual = cfg.manualPositions != null && cfg.manualPositions.Length > 0;
            int perLayer = manual ? cfg.manualPositions.Length : Mathf.Max(1, cfg.count);
            if (cfg.seed != 0)
                UnityEngine.Random.InitState(cfg.seed);

            float areaW = cfg.areaSize.x > 0f ? cfg.areaSize.x : rootW;
            float areaH = cfg.areaSize.y > 0f ? cfg.areaSize.y : rootH;

            // 每层按三种贴纸轮流分配后打乱，确保每层都同时出现全部贴纸类型
            List<int> kinds = new List<int>(perLayer);
            for (int k = 0; k < perLayer; k++)
                kinds.Add(kindCount > 0 ? (k + layer) % kindCount : 0);
            for (int k = kinds.Count - 1; k > 0; k--)
            {
                int j = UnityEngine.Random.Range(0, k + 1);
                int tmp = kinds[k];
                kinds[k] = kinds[j];
                kinds[j] = tmp;
            }

            for (int k = 0; k < perLayer; k++)
            {
                GameObject go = new GameObject($"Sticker_L{layer}_{k}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.SetParent(stickerRoot, false);

                float layerScale = Mathf.Max(0.2f, cfg.sizeScale);
                float randomScale = 1f + (sizeVar > 0f ? UnityEngine.Random.Range(-sizeVar, sizeVar) : 0f);
                float w = Mathf.Max(1f, stickerSize.x * layerScale * randomScale);
                float h = Mathf.Max(1f, stickerSize.y * layerScale * randomScale);
                rt.sizeDelta = new Vector2(w, h);

                // 边缘留余量避免整张贴纸跑出玻璃；手动坐标与随机坐标都限制在玻璃范围内
                float limitX = Mathf.Max(0f, rootW * 0.5f - w * inset);
                float limitY = Mathf.Max(0f, rootH * 0.5f - h * inset);
                Vector2 pos;
                if (manual)
                {
                    pos = cfg.manualPositions[k];
                }
                else
                {
                    pos = new Vector2(
                        cfg.areaOffset.x + UnityEngine.Random.Range(-areaW * 0.5f, areaW * 0.5f),
                        cfg.areaOffset.y + UnityEngine.Random.Range(-areaH * 0.5f, areaH * 0.5f));
                }
                rt.anchoredPosition = new Vector2(Mathf.Clamp(pos.x, -limitX, limitX), Mathf.Clamp(pos.y, -limitY, limitY));
                rt.localRotation = rotVar > 0f
                    ? Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-rotVar, rotVar))
                    : Quaternion.identity;
                rt.localScale = Vector3.one;
                Image img = go.GetComponent<Image>();
                img.raycastTarget = false;
                img.preserveAspect = true;
                if (kindCount > 0)
                    img.sprite = stickerSprites[Mathf.Clamp(kinds[k], 0, kindCount - 1)];
                img.color = Color.white;
                rt.SetAsLastSibling();
                allStickers.Add(new StickerItem { image = img, rect = rt, layer = layer });
            }
        }
        UnityEngine.Random.state = savedState;

        totalStickers = allStickers.Count;
        scrapedCount = 0;
        scrapeSoundPrimed = false;
        scrapeSoundTimer = 0f;
        UpdateScrapedCount();
    }

    private IEnumerator RunScrapeGame()
    {
        // 贴纸已贴在店玻璃上，这里只收起立绘/对话框，显示倒计时、计数与铲子
        bool bossActive = bossSprite != null && bossSprite.gameObject.activeSelf;
        bool bossVinylActive = bossVinylSprite != null && bossVinylSprite.gameObject.activeSelf;
        bool meActive = meSprite != null && meSprite.gameObject.activeSelf;
        bool boxActive = dialogueBoxSprite != null && dialogueBoxSprite.gameObject.activeSelf;
        bool cdActive = cdCallout != null && cdCallout.gameObject.activeSelf;
        bool narrationActive = narrationOverlay != null && narrationOverlay.gameObject.activeSelf;

        if (bossSprite != null) bossSprite.gameObject.SetActive(false);
        if (bossVinylSprite != null) bossVinylSprite.gameObject.SetActive(false);
        if (meSprite != null) meSprite.gameObject.SetActive(false);
        if (dialogueBoxSprite != null) dialogueBoxSprite.gameObject.SetActive(false);
        if (cdCallout != null) cdCallout.gameObject.SetActive(false);
        if (narrationOverlay != null) narrationOverlay.SetActive(false);

        SetHudActive(true);
        UpdateScrapedCount();
        if (knife != null) knife.gameObject.SetActive(true);

        if (totalStickers == 0)
            BuildStickerLayers();
        if (totalStickers == 0)
        {
            SetHudActive(false);
            if (knife != null) knife.gameObject.SetActive(false);
            yield break;
        }

        // 无倒计时：一直停留在铲贴纸阶段，直到最后一张被铲除后由 ApplyOneStroke 结束
        scraping = true;
        dialogueClickPending = false;
        strokeActiveSticker = null;

        while (scraping)
            yield return null;

        scraping = false;
        scrapeSoundPrimed = false;
        scrapeSoundTimer = 0f;
        SetHudActive(false);
        if (knife != null) knife.gameObject.SetActive(false);
        if (bossSprite != null) bossSprite.gameObject.SetActive(bossActive);
        if (bossVinylSprite != null) bossVinylSprite.gameObject.SetActive(bossVinylActive);
        if (meSprite != null) meSprite.gameObject.SetActive(meActive);
        if (dialogueBoxSprite != null) dialogueBoxSprite.gameObject.SetActive(boxActive);
        if (cdCallout != null) cdCallout.gameObject.SetActive(cdActive);
        if (narrationOverlay != null) narrationOverlay.SetActive(narrationActive);
        yield return new WaitForSecondsRealtime(0.35f);
    }

    private Camera ScrapeCamera()
    {
        Camera cam = null;
        Canvas canvas = knife != null ? knife.GetComponentInParent<Canvas>() : null;
        if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            cam = canvas.worldCamera;
        return cam;
    }

    private void BeginStroke(Vector2 pointer)
    {
        strokeActiveSticker = null;
        strokeStartPointer = pointer;
        strokeMaxDistance = 0f;
    }

    private void EndStroke(Vector2 pointer)
    {
        FinishActiveStroke(pointer);
        strokeActiveSticker = null;
        strokeMaxDistance = 0f;
    }

    /// <summary>按住鼠标从贴纸一侧划到另一侧 = 一遍；不足半张的轻点不算。</summary>
    private void FinishActiveStroke(Vector2 pointer)
    {
        float minPass = Mathf.Min(stickerSize.x, stickerSize.y) * strokePassRatio;
        if (strokeActiveSticker != null && !strokeActiveSticker.cleared &&
            (strokeMaxDistance >= minPass || Vector2.Distance(pointer, strokeStartPointer) >= minPass))
            ApplyOneStroke(strokeActiveSticker);
    }

    /// <summary>按住鼠标从贴纸一侧划到另一侧 = 一遍；默认共四遍，每遍 +25%，第四遍消失。</summary>
    private void ApplyOneStroke(StickerItem item)
    {
        if (item == null || item.cleared)
            return;

        float step = (opacitySteps != null && opacitySteps.Length > 0)
            ? opacitySteps[Mathf.Min(item.strokes, opacitySteps.Length - 1)]
            : 0.34f;
        item.opacityRemoved += Mathf.Max(0f, step);
        item.strokes++;

        // 铲音效由 UpdateScrapeSound() 按住拖动时按 scrapeSoundInterval 规律播放，这里不重复触发

        bool finished = opacitySteps != null && opacitySteps.Length > 0
            ? item.strokes >= opacitySteps.Length
            : item.opacityRemoved >= 0.999f;
        if (finished || item.opacityRemoved >= 0.999f)
        {
            item.cleared = true;
            item.image.gameObject.SetActive(false);
            scrapedCount++;
            UpdateScrapedCount();
            if (scrapedCount >= totalStickers)
                scraping = false;
        }
        else
        {
            Color col = item.image.color;
            col.a = Mathf.Clamp01(1f - item.opacityRemoved);
            item.image.color = col;
        }
    }

    /// <summary>找出当前指针下视觉最上层（layer 最小、同层 sibling 最大）未清除的贴纸；下层被盖住时不可铲。</summary>
    private StickerItem FindTopStickerUnder(Vector2 pointer, Camera cam)
    {
        StickerItem best = null;
        int bestOrder = int.MinValue;
        for (int i = 0; i < allStickers.Count; i++)
        {
            StickerItem item = allStickers[i];
            if (item == null || item.cleared || item.rect == null)
                continue;
            int order = -item.layer * 100000 + item.rect.GetSiblingIndex();
            if (order <= bestOrder)
                continue;
            RectTransform parent = item.rect.parent as RectTransform;
            if (parent == null)
                continue;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, pointer, cam, out Vector2 local))
                continue;
            Vector2 d = local - item.rect.anchoredPosition;
            if (Mathf.Abs(d.x) <= item.rect.rect.width * 0.5f &&
                Mathf.Abs(d.y) <= item.rect.rect.height * 0.5f)
            {
                best = item;
                bestOrder = order;
            }
        }
        return best;
    }

    /// <summary>按住铲子铲贴纸时，按固定间隔规律播放「铲」音效；松手或离开贴纸即停止。</summary>
    private void UpdateScrapeSound()
    {
        if (scrapeSound == null || !scrapeSoundPrimed)
            return;
        scrapeSoundTimer -= Time.unscaledDeltaTime;
        if (scrapeSoundTimer <= 0f)
        {
            AudioSource source = scrapeAudioSource != null ? scrapeAudioSource : gameObject.AddComponent<AudioSource>();
            source.PlayOneShot(scrapeSound, scrapeVolume);
            scrapeSoundTimer = Mathf.Max(0.05f, scrapeSoundInterval);
        }
    }

    private void HandleScrapeDrag()
    {
        if (knife == null || !knife.gameObject.activeSelf)
        {
            scrapeSoundPrimed = false;
            scrapeSoundTimer = 0f;
            return;
        }

        Vector2 pointer = Input.mousePosition;
        bool pressed = Input.GetMouseButton(0);
        bool justPressed = Input.GetMouseButtonDown(0);
        if (Input.touchCount > 0)
        {
            pointer = Input.GetTouch(0).position;
            pressed = Input.GetTouch(0).phase != TouchPhase.Ended && Input.GetTouch(0).phase != TouchPhase.Canceled;
            justPressed = Input.GetTouch(0).phase == TouchPhase.Began;
        }

        Camera cam = ScrapeCamera();
        RectTransform knifeParent = knife.parent as RectTransform;
        if (knifeParent != null &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(knifeParent, pointer, cam, out Vector2 knifeLocal))
            knife.anchoredPosition = knifeLocal;

        if (justPressed)
        {
            BeginStroke(pointer);
        }
        else if (!pressed)
        {
            EndStroke(pointer);
            scrapeSoundPrimed = false;
            scrapeSoundTimer = 0f;
            return;
        }

        StickerItem hit = FindTopStickerUnder(pointer, cam);
        if (hit != null && pressed)
        {
            if (!scrapeSoundPrimed)
            {
                scrapeSoundPrimed = true;
                scrapeSoundTimer = 0f; // 接触贴纸的第一下立刻响，之后按间隔规律播放
            }
        }
        else
        {
            scrapeSoundPrimed = false;
            scrapeSoundTimer = 0f;
        }

        if (hit != strokeActiveSticker)
        {
            // 划离当前贴纸：若横穿足够距离，记为一遍
            if (strokeActiveSticker != null && !strokeActiveSticker.cleared)
                FinishActiveStroke(pointer);
            strokeActiveSticker = hit;
            strokeStartPointer = pointer;
            strokeMaxDistance = 0f;
        }
        else if (strokeActiveSticker != null)
        {
            strokeMaxDistance = Mathf.Max(strokeMaxDistance, Vector2.Distance(pointer, strokeStartPointer));
        }
    }
}
