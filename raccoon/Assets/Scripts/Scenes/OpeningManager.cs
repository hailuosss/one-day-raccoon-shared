using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>镜头切入方向。</summary>
public enum OpeningSlide
{
    None = 0,
    /// <summary>页面从右往左滑动接入（旧镜头向左移出，新镜头从右侧进入）</summary>
    FromRight = 1,
    /// <summary>页面从下往上滑动接入（旧镜头向上移出，新镜头从下方进入）</summary>
    FromBottom = 2,
    /// <summary>新镜头从下方往上滑入并覆盖在旧镜头之上（旧镜头保持不动，结束后隐藏）</summary>
    FromBottomCover = 3,
    /// <summary>页面从上往下滑动接入（旧镜头向下移出，新镜头从上方进入，非覆盖）</summary>
    FromTop = 4
}

/// <summary>一行打字机文字框：直接使用场景中的 Text，可在 Scene 视图拖动位置、改字号与内容。</summary>
[Serializable]
public sealed class OpeningTypewriterLine
{
    [Tooltip("场景中的文字框：直接改 Text 内容与 RectTransform 位置，打字机按数组顺序逐行打出来")]
    public Text label;

    [Tooltip("本行开始前的等待（秒）")]
    public float delayBefore = 0f;

    [Tooltip("每字间隔（秒）")]
    public float letterDelay = 0.065f;

    [Tooltip("本行打完后的停顿（秒）")]
    public float holdAfter = 0.2f;
}

/// <summary>一个开场镜头：场景里真实的背景图 + 若干文字框 + 切入滑动方向。</summary>
[Serializable]
public sealed class OpeningShotView
{
    [Tooltip("整个镜头的容器（滑动转场移动的就是它）")]
    public RectTransform layer;

    [Tooltip("背景图：在 Scene 视图拖四角，或在 Inspector 改 RectTransform 的 Width / Height 调整大小")]
    public Image background;

    [Tooltip("按数组顺序逐行打字（每行对应场景里的一个文字框）")]
    public OpeningTypewriterLine[] lines;

    [Tooltip("切入本镜头时的页面滑动方向（None=直接出现，FromRight=右往左，FromBottom=下往上，FromBottomCover=从下往上覆盖，FromTop=从上往下非覆盖）")]
    public OpeningSlide enterSlide = OpeningSlide.None;

    [Tooltip("滑动转场时长（秒）")]
    public float slideSeconds = 0.6f;

    [Tooltip("全部文字打完后的停留（秒）")]
    public float holdAfter = 1f;
}

public sealed class OpeningManager : RaccoonScene
{
    [Header("开场结构")]
    [SerializeField] private Text[] systemChineseLabels;
    [SerializeField] private RectTransform cgRoot, menu;
    [SerializeField] private CanvasGroup menuInput, logoFade, playFade;

    [Header("结尾：mirror → 纯色 → 开始页面")]
    [Tooltip("全屏纯色过渡层：mirror 先渐隐到此颜色，再从该颜色中逐渐浮现开始页面")]
    [SerializeField] private Image transitionOverlay;
    [Tooltip("纯色颜色（点色块自选，默认白色）")]
    [SerializeField] private Color transitionColor = Color.white;
    [Tooltip("mirror 渐隐到纯色的时长（秒）")]
    [SerializeField, Min(0f)] private float fadeToColorSeconds = 0.8f;
    [Tooltip("纯色停留时长（秒）")]
    [SerializeField, Min(0f)] private float colorHoldSeconds = 0.2f;
    [Tooltip("从纯色中逐渐浮现开始页面的时长（秒）")]
    [SerializeField, Min(0f)] private float fadeFromColorSeconds = 0.8f;

    [Header("镜头 1：hat1（从上到下逐行打字）")]
    [SerializeField] private OpeningShotView hat1Shot;

    [Header("镜头 2：hat2（打字同时转身，最后蹲下）")]
    [SerializeField] private OpeningShotView hat2Shot;
    [Tooltip("场景中的人物图片：可在 Scene 视图直接拖动与缩放；打字过程中依次换图")]
    [SerializeField] private Image hat2Pose;
    [Tooltip("依次：背对 back → 左转 left → 右转 right → 正面 front → 蹲下 squat")]
    [SerializeField] private Sprite[] hat2Poses;
    [Tooltip("每个转身姿态停留多少秒")]
    [SerializeField] private float hat2PoseSeconds = 0.4f;
    [Tooltip("按原图比例自动适配各姿态尺寸并对齐脚底；关闭后不同尺寸的图片（如蹲下）会被拉伸")]
    [SerializeField] private bool fitHat2PoseSprites = true;
    [Tooltip("蹲下姿态水平微调（像素）")]
    [SerializeField] private float hat2SquatOffsetX = 0f;

    [Header("镜头 3：walk（文字从下往上逐行打字，左右脚循环）")]
    [SerializeField] private OpeningShotView walkShot;
    [Tooltip("场景中的左右脚图片：可在 Scene 视图直接拖动与缩放")]
    [SerializeField] private Image leftFoot, rightFoot;
    [Tooltip("走路动画一个完整循环时长（秒）")]
    [SerializeField] private float walkSeconds = 2.34f;
    [Tooltip("左右脚交替幅度（像素）")]
    [SerializeField] private float walkStride = 33f;
    [Tooltip("一个循环内的步数")]
    [SerializeField] private int walkSteps = 1;

    [Header("镜头 4：mirror（从左到右逐行打字）")]
    [SerializeField] private OpeningShotView mirrorShot;

    [Header("打字速度（Inspector 全局微调）")]
    [Tooltip("全局打字速度倍率：1=原速，2=快一倍，0.5=慢一倍；每行 letterDelay 仍可单独微调")]
    [SerializeField, Range(0.1f, 5f)] private float typeSpeed = 1f;
    [Tooltip("行前等待与行后停顿的速度倍率：越大停顿越短")]
    [SerializeField, Range(0.1f, 5f)] private float pauseSpeed = 1f;

    [Header("打字音效（打字期间持续循环播放）")]
    [Tooltip("打字过程中持续播放打字音效，循环播放直到本镜头文字打完")]
    [SerializeField] private bool playTypeSound = true;
    [Tooltip("打字音效专用音源（Loop 开启）；留空则复用 introAudio")]
    [SerializeField] private AudioSource typingAudio;
    [Tooltip("打字期间循环播放的音效（默认 杂七杂八/typing.mp3）")]
    [SerializeField] private AudioClip typeSound;
    [Tooltip("打字音效音量")]
    [SerializeField, Range(0f, 1f)] private float typeSoundVolume = 0.4f;

    [Header("配音（目前关闭）")]
    [SerializeField] private bool playShotAudio = false;
    [SerializeField] private AudioSource introAudio;
    [SerializeField] private AudioClip[] shotAmbience;

    [Header("暂停 / 继续 / 重开 控制按钮 (置于 Opening CG 下)")]
    [Tooltip("暂停按钮：点击后冻结开场动画、隐藏自身并显示 start 继续按钮")]
    [SerializeField] private GameObject pauseButton;
    [Tooltip("继续按钮：点击后恢复开场动画、隐藏自身并显示 pause 暂停按钮")]
    [SerializeField] private GameObject startButton;
    [Tooltip("重开按钮：点击后重新加载本场景，从头播放开场")]
    [SerializeField] private GameObject restartButton;

    private string[][] originalTexts;
    private AudioSource activeTypeSource;

    // 暂停状态：所有开场动画计时都走 unscaledDeltaTime / WaitForSecondsRealtime，
    // 因此不能用 Time.timeScale=0 暂停，改由本标志配合可暂停的等待/计时实现。
    private bool paused;

    private void Start()
    {
        ApplyPixelFont(systemChineseLabels);
        menu.gameObject.SetActive(false);
        logoFade.alpha = 0f;
        playFade.alpha = 0f;
        cgRoot.gameObject.SetActive(true);
        menuInput.interactable = false;
        menuInput.blocksRaycasts = false;
        if (transitionOverlay != null)
            transitionOverlay.gameObject.SetActive(false);

        SetupControlButtons();

        if (RaccoonGameState.ConsumeTitleMenuRequest())
        {
            cgRoot.gameObject.SetActive(false);
            menu.gameObject.SetActive(true);
            logoFade.alpha = 1f;
            playFade.alpha = 1f;
            menuInput.interactable = true;
            menuInput.blocksRaycasts = true;
            StartConfiguredSounds();
            return;
        }

        OpeningShotView[] shots = { hat1Shot, hat2Shot, walkShot, mirrorShot };
        originalTexts = new string[shots.Length][];
        for (int i = 0; i < shots.Length; i++)
        {
            if (shots[i] == null || shots[i].lines == null)
                continue;
            originalTexts[i] = new string[shots[i].lines.Length];
            for (int j = 0; j < shots[i].lines.Length; j++)
                originalTexts[i][j] = shots[i].lines[j] != null && shots[i].lines[j].label != null
                    ? shots[i].lines[j].label.text
                    : "";
            HideShot(shots[i]);
        }

        StartConfiguredSounds();
        StartCoroutine(Intro(shots));
    }

    /// <summary>标题菜单「开始游戏」按钮：重置状态并进入 day 123 → Alarm。</summary>
    public void StartGame()
    {
        if (!menuInput.interactable)
            return;

        menuInput.interactable = false;
        RaccoonGameState.PurchasedDecorations = RaccoonGameState.OfficeDecorations.None;
        RaccoonGameState.CdPurchasedDayOne = false;
        RaccoonGameState.CdPurchasedDayTwo = false;
        RaccoonGameState.ShowDay(1);
    }

    // ---------- 暂停 / 继续 / 重开 控制按钮 ----------

    private void SetupControlButtons()
    {
        // 若 Inspector 未手动指定，则按约定名称在 Opening CG 下自动查找。
        // 场景里 start 图层对象名历史拼写为 "satrt"，这里同时兼容 "start"。
        if (pauseButton == null && cgRoot != null)
            pauseButton = FindChild(cgRoot, "pause");
        if (startButton == null && cgRoot != null)
            startButton = FindChild(cgRoot, "satrt") ?? FindChild(cgRoot, "start");
        if (restartButton == null && cgRoot != null)
            restartButton = FindChild(cgRoot, "restart");

        BindControlButton(pauseButton, OnPauseClicked);
        BindControlButton(startButton, OnStartClicked);
        BindControlButton(restartButton, OnRestartClicked);

        // 默认显示 pause / restart，隐藏 start 继续图层。
        SetActiveSafe(pauseButton, true);
        SetActiveSafe(restartButton, true);
        SetActiveSafe(startButton, false);
        BringControlsToFront();
        paused = false;
        AudioListener.pause = false;
    }

    private static GameObject FindChild(Transform root, string name)
    {
        Transform t = root.Find(name);
        return t != null ? t.gameObject : null;
    }

    private static void BindControlButton(GameObject go, UnityEngine.Events.UnityAction onClick)
    {
        if (go == null)
            return;
        Button btn = go.GetComponent<Button>();
        if (btn == null)
            btn = go.AddComponent<Button>();
        Graphic graphic = go.GetComponent<Graphic>();
        if (graphic != null)
            btn.targetGraphic = graphic;
        btn.onClick.RemoveListener(onClick);
        btn.onClick.AddListener(onClick);
    }

    private static void SetActiveSafe(GameObject go, bool active)
    {
        if (go != null)
            go.SetActive(active);
    }

    /// <summary>镜头切换会把镜头图层提到最上层，这里把控制按钮重新置顶，避免被背景挡住。</summary>
    private void BringControlsToFront()
    {
        // 依次置顶，保证最终顺序为 restart > start > pause（与原始层级一致）。
        SetAsLastSiblingSafe(pauseButton);
        SetAsLastSiblingSafe(startButton);
        SetAsLastSiblingSafe(restartButton);
    }

    private static void SetAsLastSiblingSafe(GameObject go)
    {
        if (go != null)
            go.transform.SetAsLastSibling();
    }

    /// <summary>点击 pause：冻结开场动画，pause 消失、start 继续图层出现。</summary>
    public void OnPauseClicked()
    {
        if (paused)
            return;
        paused = true;
        AudioListener.pause = true;
        SetActiveSafe(pauseButton, false);
        SetActiveSafe(startButton, true);
    }

    /// <summary>点击 start 继续图层：恢复开场动画，start 消失、pause 出现。</summary>
    public void OnStartClicked()
    {
        if (!paused)
            return;
        paused = false;
        AudioListener.pause = false;
        SetActiveSafe(startButton, false);
        SetActiveSafe(pauseButton, true);
    }

    /// <summary>点击 restart：重置暂停状态并重新加载本场景，从头播放开场。</summary>
    public void OnRestartClicked()
    {
        paused = false;
        AudioListener.pause = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    // 可暂停的等待 / 计时：所有开场动画均基于 unscaledDeltaTime，
    // 因此用 paused 标志控制时间是否推进，而不依赖 Time.timeScale。
    private IEnumerator WaitPausable(float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            yield return null;
            if (!paused)
                elapsed += Time.unscaledDeltaTime;
        }
    }

    private float PausableDelta()
    {
        return paused ? 0f : Time.unscaledDeltaTime;
    }

    private IEnumerator AnimatePausable(float duration, Action<float> draw)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            draw(Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
            if (!paused)
                elapsed += Time.unscaledDeltaTime;
        }
        draw(1f);
    }

    private IEnumerator Intro(OpeningShotView[] shots)
    {
        RectTransform previous = null;
        for (int i = 0; i < shots.Length; i++)
        {
            OpeningShotView shot = shots[i];
            if (shot == null || shot.layer == null)
                continue;

            ShowShot(shot);
            if (previous != null && shot.enterSlide != OpeningSlide.None)
                yield return SlideIn(previous, shot.layer, shot.enterSlide, shot.slideSeconds);

            if (playShotAudio)
                PlayShotAudio(i);

            Coroutine extra = null;
            if (i == 1 && hat2Pose != null && hat2Poses != null && hat2Poses.Length > 0)
                extra = StartCoroutine(PlayHat2Poses());
            if (i == 2 && leftFoot != null && rightFoot != null)
                extra = StartCoroutine(PlayWalkFeet());

            yield return TypeShotLines(shot, originalTexts[i]);
            yield return WaitPausable(Mathf.Max(0f, shot.holdAfter));
            if (extra != null)
                StopCoroutine(extra);

            previous = shot.layer;
        }

        if (playShotAudio)
            PlayShotAudio(-1);

        yield return TransitionToMenu(shots);
    }

    /// <summary>mirror 渐隐到自选纯色 → 纯色停留 → 开始页面从纯色中逐渐浮现。</summary>
    private IEnumerator TransitionToMenu(OpeningShotView[] shots)
    {
        Color solid = transitionColor;
        solid.a = 1f;
        Color transparent = solid;
        transparent.a = 0f;

        if (transitionOverlay != null && fadeToColorSeconds > 0f)
        {
            transitionOverlay.gameObject.SetActive(true);
            transitionOverlay.color = transparent;
            yield return AnimatePausable(fadeToColorSeconds, p =>
                transitionOverlay.color = Color.Lerp(transparent, solid, p));
        }

        if (colorHoldSeconds > 0f)
            yield return WaitPausable(colorHoldSeconds);

        foreach (OpeningShotView shot in shots)
            HideShot(shot);
        cgRoot.gameObject.SetActive(false);
        menu.gameObject.SetActive(true);
        logoFade.alpha = 0f;
        playFade.alpha = 0f;
        menuInput.interactable = false;
        menuInput.blocksRaycasts = false;

        float appear = Mathf.Max(0.01f, fadeFromColorSeconds);
        yield return AnimatePausable(appear, p =>
        {
            logoFade.alpha = p;
            playFade.alpha = p;
            if (transitionOverlay != null)
            {
                Color c = solid;
                c.a = 1f - p;
                transitionOverlay.color = c;
            }
        });

        if (transitionOverlay != null)
        {
            transitionOverlay.color = solid;
            transitionOverlay.gameObject.SetActive(false);
        }
        logoFade.alpha = 1f;
        playFade.alpha = 1f;
        menuInput.interactable = true;
        menuInput.blocksRaycasts = true;
    }

    private static void ShowShot(OpeningShotView shot)
    {
        shot.layer.gameObject.SetActive(true);
        shot.layer.anchoredPosition = Vector2.zero;
        if (shot.lines != null)
        {
            foreach (OpeningTypewriterLine slot in shot.lines)
                if (slot != null && slot.label != null)
                    slot.label.text = "";
        }
    }

    private static void HideShot(OpeningShotView shot)
    {
        if (shot == null || shot.layer == null)
            return;
        shot.layer.anchoredPosition = Vector2.zero;
        shot.layer.gameObject.SetActive(false);
        if (shot.lines != null)
        {
            foreach (OpeningTypewriterLine slot in shot.lines)
                if (slot != null && slot.label != null)
                    slot.label.text = "";
        }
    }

    /// <summary>页面滑动转场：新镜头始终置于旧镜头之上。</summary>
    private IEnumerator SlideIn(RectTransform previous, RectTransform next, OpeningSlide direction, float seconds)
    {
        float duration = Mathf.Max(0.05f, seconds);
        bool cover = direction == OpeningSlide.FromBottomCover;
        Vector2 offset = direction == OpeningSlide.FromRight
            ? new Vector2(Frame.x, 0f)
            : direction == OpeningSlide.FromTop
                ? new Vector2(0f, Frame.y)
                : new Vector2(0f, -Frame.y);
        Vector2 nextEnd = next.anchoredPosition;
        next.SetAsLastSibling(); // 新镜头层级永远在旧镜头之上
        next.anchoredPosition = nextEnd + offset;

        yield return AnimatePausable(duration, p =>
        {
            float eased = Mathf.SmoothStep(0f, 1f, p);
            if (!cover)
                previous.anchoredPosition = -offset * eased;
            next.anchoredPosition = nextEnd + offset * (1f - eased);
        });

        previous.anchoredPosition = Vector2.zero;
        previous.gameObject.SetActive(false);
        next.anchoredPosition = nextEnd;
        BringControlsToFront();
    }

    /// <summary>hat2 默认背对，打字过程中依次向左 / 右 / 前转身，最后蹲下。
    /// 各姿态按原图尺寸等比例缩放并对齐脚底，避免蹲下图片被固定框纵向拉伸。</summary>
    private IEnumerator PlayHat2Poses()
    {
        Sprite first = hat2Poses[0];
        RectTransform rect = hat2Pose.rectTransform;
        Vector2 basePos = rect.anchoredPosition;
        float baseHeight = rect.sizeDelta.y;
        float scale = fitHat2PoseSprites && first != null && first.rect.height > 0f
            ? baseHeight / first.rect.height
            : 0f;
        float wait = Mathf.Max(0.05f, hat2PoseSeconds);
        for (int i = 0; i < hat2Poses.Length; i++)
        {
            ApplyHat2Pose(i, rect, basePos, scale, baseHeight);
            if (i + 1 < hat2Poses.Length)
                yield return WaitPausable(wait);
        }
    }

    private void ApplyHat2Pose(int index, RectTransform rect, Vector2 basePos, float scale, float baseHeight)
    {
        Sprite sprite = hat2Poses[index];
        if (sprite == null)
            return;
        hat2Pose.sprite = sprite;
        if (scale <= 0f)
            return;
        float height = sprite.rect.height * scale;
        float width = sprite.rect.width * scale;
        rect.sizeDelta = new Vector2(width, height);
        float offsetX = index == hat2Poses.Length - 1 ? hat2SquatOffsetX : 0f;
        rect.anchoredPosition = basePos + new Vector2(offsetX, -(baseHeight - height) * 0.5f);
    }

    /// <summary>walk 左右脚交替上下，整个镜头期间循环播放。</summary>
    private IEnumerator PlayWalkFeet()
    {
        Vector2 leftAt = leftFoot.rectTransform.anchoredPosition;
        Vector2 rightAt = rightFoot.rectTransform.anchoredPosition;
        float elapsed = 0f;
        float duration = Mathf.Max(0.1f, walkSeconds);
        float cycles = Mathf.Max(1f, walkSteps);
        while (true)
        {
            float progress = (elapsed % duration) / duration;
            float stride = Mathf.Sin(progress * Mathf.PI * 2f * cycles);
            leftFoot.rectTransform.anchoredPosition = leftAt + Vector2.up * (stride * walkStride);
            rightFoot.rectTransform.anchoredPosition = rightAt - Vector2.up * (stride * walkStride);
            yield return null;
            elapsed += PausableDelta();
        }
    }

    private IEnumerator TypeShotLines(OpeningShotView shot, string[] originals)
    {
        if (shot.lines == null || originals == null)
            yield break;

        StartTypeSound();
        try
        {
            float pauseMul = Mathf.Max(0.01f, pauseSpeed);
            float speedMul = Mathf.Max(0.01f, typeSpeed);
            for (int i = 0; i < shot.lines.Length && i < originals.Length; i++)
            {
                OpeningTypewriterLine slot = shot.lines[i];
                string full = originals[i];
                if (slot == null || slot.label == null || string.IsNullOrEmpty(full))
                    continue;
                if (slot.delayBefore > 0f)
                    yield return WaitPausable(slot.delayBefore / pauseMul);

                int count = VisibleLength(full);
                float delay = Mathf.Max(0.005f, slot.letterDelay / speedMul);
                for (int visible = 1; visible <= count; visible++)
                {
                    slot.label.text = TakeRichPrefix(full, visible);
                    yield return WaitPausable(delay);
                }
                if (slot.holdAfter > 0f)
                    yield return WaitPausable(slot.holdAfter / pauseMul);
            }
        }
        finally
        {
            StopTypeSound();
        }
    }

    /// <summary>打字开始即循环播放，直到本镜头打字结束；与逐字播放不同，不会每个字重新触发。</summary>
    private void StartTypeSound()
    {
        if (!playTypeSound || typeSound == null)
            return;
        activeTypeSource = typingAudio != null ? typingAudio : introAudio;
        if (activeTypeSource == null)
            return;
        activeTypeSource.Stop();
        activeTypeSource.clip = typeSound;
        activeTypeSource.loop = true;
        activeTypeSource.volume = typeSoundVolume;
        activeTypeSource.Play();
    }

    private void StopTypeSound()
    {
        if (activeTypeSource != null)
            activeTypeSource.Stop();
        activeTypeSource = null;
    }

    private void PlayShotAudio(int index)
    {
        if (introAudio == null)
            return;
        introAudio.Stop();
        if (index < 0 || shotAmbience == null || index >= shotAmbience.Length)
            return;
        introAudio.clip = shotAmbience[index];
        if (introAudio.clip != null)
            introAudio.Play();
    }

    /// <summary>
    /// 按可见字符数截取富文本，标签与紧随其后的第一个可见字同时输出，
    /// 并补齐尚未闭合的标签；这样绝不会把 &lt;b&gt;&lt;size=36&gt; 当代码显示出来。
    /// </summary>
    private static string TakeRichPrefix(string rich, int visibleChars)
    {
        var builder = new StringBuilder();
        var pendingTags = new StringBuilder();
        var openTags = new List<string>();
        int shown = 0;
        int i = 0;
        while (i < rich.Length && shown < visibleChars)
        {
            if (rich[i] == '<')
            {
                int end = rich.IndexOf('>', i);
                if (end >= 0)
                {
                    string tag = rich.Substring(i, end - i + 1);
                    pendingTags.Append(tag);
                    string inner = tag.Substring(1, tag.Length - 2).Trim();
                    bool closing = inner.StartsWith("/");
                    string name = (closing ? inner.Substring(1) : inner).Split(' ')[0].Split('=')[0];
                    if (closing)
                    {
                        for (int k = openTags.Count - 1; k >= 0; k--)
                        {
                            if (openTags[k] == name)
                            {
                                openTags.RemoveAt(k);
                                break;
                            }
                        }
                    }
                    else if (name != "br")
                    {
                        openTags.Add(name);
                    }
                    i = end + 1;
                    continue;
                }
            }

            if (pendingTags.Length > 0)
            {
                builder.Append(pendingTags);
                pendingTags.Clear();
            }
            builder.Append(rich[i]);
            shown++;
            i++;
        }

        for (int k = openTags.Count - 1; k >= 0; k--)
            builder.Append("</").Append(openTags[k]).Append('>');
        return builder.ToString();
    }

    private static int VisibleLength(string rich)
    {
        int count = 0;
        bool inTag = false;
        foreach (char c in rich)
        {
            if (c == '<') inTag = true;
            else if (c == '>') inTag = false;
            else if (!inTag) count++;
        }
        return count;
    }
}
