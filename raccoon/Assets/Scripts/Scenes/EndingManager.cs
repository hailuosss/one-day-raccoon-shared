using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// 结局阶段的一句话台词，可在 Inspector 中逐条编辑。
/// </summary>
[Serializable]
public sealed class EndingLine
{
    [Tooltip("说话人名字（用于区分角色；名字框自带文字，不再额外叠加标签）")]
    public string speaker = "小浣熊";

    [Tooltip("是否为主角（你）说话：勾选后切到「你：」名字框，否则切到「小浣熊：」名字框")]
    public bool isPlayer;

    [Tooltip("台词内容")]
    public string text;

    [Tooltip("每秒打出多少字")]
    [Min(1f)] public float charsPerSecond = 14f;

    [Tooltip("本句打完后的停顿（秒）；仅在关闭「点击推进对话」时生效")]
    [Min(0f)] public float holdAfter = 0.55f;
}

/// <summary>
/// 第三天工作之后的结局演出：
/// 猫眼从开场就在；关门敲门时线条随敲门声出现并摇晃两下（附敲门音效）→ 声毕线条隐藏并弹提示 → 点击猫眼 → 猫眼对话 → 半透明蒙层 → 点击切 leave → leave 对话 → 黑蒙层打字独白 → 最后一张（主菜单 / 退出）。
/// 所有时长、文案、关键帧、颜色都暴露在 Inspector 中。
/// </summary>
public sealed class EndingManager : RaccoonScene
{
    private enum Phase { CloseDoor, Maoyan, LeavePrompt, Leave, Ending, Final }

    [Header("第一张：关门 / 白色线条")]
    [Tooltip("第一张：关门画面（含白色线条、提示、猫眼按钮）")]
    [SerializeField] private GameObject closeDoorPage;

    [Tooltip("白色线条单独图层（qiaomen.png）")]
    [SerializeField] private RectTransform knockLines;

    [Tooltip("摇晃两下的旋转关键帧（值为角度倍率，乘以下方摇晃幅度）")]
    [SerializeField] private AnimationCurve shakeCurve = new AnimationCurve(
        new Keyframe(0f, 0f),
        new Keyframe(0.06f, 1f),
        new Keyframe(0.16f, -1f),
        new Keyframe(0.26f, 1f),
        new Keyframe(0.36f, -1f),
        new Keyframe(0.42f, 0f));

    [Tooltip("摇晃总时长（秒），参考闹钟的 0.42 秒")]
    [Min(0.1f)] [SerializeField] private float shakeDuration = 0.42f;

    [Tooltip("最大摇晃角度（度），参考闹钟的 12 度")]
    [Min(0f)] [SerializeField] private float shakeDegrees = 12f;

    [Tooltip("开始前等待（秒）")]
    [Min(0f)] [SerializeField] private float shakeDelay = 0.35f;

    [Header("第一张：敲门音效")]
    [Tooltip("敲门音源（已挂在本对象上；也可留空自动添加）")]
    [SerializeField] private AudioSource knockAudioSource;

    [Tooltip("敲门音效（knock.mp3）")]
    [SerializeField] private AudioClip knockClip;

    [Tooltip("敲门音量")]
    [Range(0f, 1f)] [SerializeField] private float knockVolume = 0.6f;

    [Tooltip("敲门声音播放次数（1 = 一次；2 = 两下各一声）")]
    [Min(1)] [SerializeField] private int knockPlayCount = 1;

    [Tooltip("多次播放之间的间隔（秒）")]
    [Min(0f)] [SerializeField] private float knockInterval = 0.22f;

    [Tooltip("黄色提示条（maoyan yindao.png）")]
    [SerializeField] private GameObject hintImage;

    [Tooltip("门上猫眼点击按钮（maoyan.png）")]
    [SerializeField] private Button peepholeButton;

    [Header("第二张：猫眼对话")]
    [Tooltip("第二张：猫眼视角与人物")]
    [SerializeField] private GameObject maoyanPage;

    [Tooltip("对话框容器")]
    [SerializeField] private GameObject maoyanDialogueBox;

    [Tooltip("小浣熊名字框（xiong kuang.png）")]
    [SerializeField] private GameObject maoyanXiongFrame;

    [Tooltip("你名字框（you kuang.png）")]
    [SerializeField] private GameObject maoyanYouFrame;

    [Tooltip("对话正文")]
    [SerializeField] private Text maoyanDialogueText, maoyanXiongText;
    [SerializeField] private Button maoyanYouNext, maoyanXiongNext, leaveNext;

    [Tooltip("猫眼阶段依次打出的台词（小浣熊和人的对话）")]
    [SerializeField] private EndingLine[] maoyanDialogue = Array.Empty<EndingLine>();

    [Header("半透明蒙层 / LEAVE 选项")]
    [Tooltip("猫眼对话后弹出的半透明蒙层（含 LEAVE 选项）；切入 leave 后会立即隐藏")]
    [SerializeField] private GameObject leavePromptOverlay;

    [Tooltip("覆盖蒙层的点击按钮，点击后切换 leave 部分")]
    [SerializeField] private Button leavePromptButton;

    [Header("leave 部分")]
    [Tooltip("leave 画面（leave_back.png）")]
    [SerializeField] private GameObject leavePage;

    [Tooltip("leave 对话框容器")]
    [SerializeField] private GameObject leaveDialogueBox;

    [Tooltip("leave 小浣熊名字框（xiong kuang.png）")]
    [SerializeField] private GameObject leaveXiongFrame;

    [Tooltip("leave 你名字框（you kuang.png）")]
    [SerializeField] private GameObject leaveYouFrame;

    [Tooltip("leave 对话正文")]
    [SerializeField] private Text leaveDialogueText;

    [Tooltip("leave 阶段的台词")]
    [SerializeField] private EndingLine[] leaveDialogue = Array.Empty<EndingLine>();

    [Tooltip("切入 leave 后多少秒弹出对话框")]
    [Min(0f)] [SerializeField] private float leaveDialogueDelay = 0.5f;

    [Header("黑蒙层打字独白")]
    [Tooltip("半透明黑色蒙层")]
    [SerializeField] private GameObject darkOverlay;

    [Tooltip("打字机独白文字框")]
    [SerializeField] private Text endingText;

    [Tooltip("独白逐句内容")]
    [SerializeField] private string[] endingLines = Array.Empty<string>();

    [Tooltip("独白打字速度（字/秒）")]
    [Min(1f)] [SerializeField] private float endingCharsPerSecond = 11f;

    [Tooltip("独白每句之间的停顿（秒）")]
    [Min(0f)] [SerializeField] private float endingLinePause = 0.45f;

    [Tooltip("独白打完后的停留（秒）")]
    [Min(0f)] [SerializeField] private float endingHoldAfter = 3f;

    [Header("黑蒙层打字独白：打字音效")]
    [Tooltip("打字期间持续循环播放打字音效，独白打完自动停止")]
    [SerializeField] private bool playTypeSound = true;

    [Tooltip("打字音效专用音源（Loop 开启）")]
    [SerializeField] private AudioSource typingAudio;

    [Tooltip("打字期间循环播放的音效（默认 杂七杂八/typing.mp3）")]
    [SerializeField] private AudioClip typeSound;

    [Tooltip("打字音效音量")]
    [SerializeField, Range(0f, 1f)] private float typeSoundVolume = 0.4f;

    [Header("最后一张 / 按钮")]
    [Tooltip("最后一张：TO BE CONTINUED 与两个按钮")]
    [SerializeField] private GameObject finalPage;

    [Tooltip("回到主菜单按钮（back.png）")]
    [SerializeField] private Button backButton;

    [Tooltip("退出游戏按钮（quit.png）")]
    [SerializeField] private Button quitButton;

    [Tooltip("返回主菜单加载的场景")]
    [SerializeField] private string mainMenuScene = "Opening";

    [Header("对话推进方式")]
    [Tooltip("对话需点击才进入下一条：打字中点一下补全当前句，打完后点一下进入下一句")]
    [SerializeField] private bool clickToAdvanceDialogue = true;

    [Tooltip("打字尚未结束时点击，是否立即补全当前句（关闭则忽略打字中的点击）")]
    [SerializeField] private bool clickCompletesCurrentLine = true;

    [Header("结尾背景音乐（点击 LEAVE 后开始播放）")]
    [Tooltip("是否播放结尾背景音乐")]
    [SerializeField] private bool playEndingBgm = true;

    [Tooltip("结尾背景音乐专用音源（已挂在本对象上；也可留空自动添加）")]
    [SerializeField] private AudioSource endingBgmAudioSource;

    [Tooltip("结尾背景音乐（杂七杂八/结尾背景音乐.mp3）")]
    [SerializeField] private AudioClip endingBgmClip;

    [Tooltip("结尾背景音乐音量（0~1，可直接在 Inspector 里调）")]
    [Range(0f, 1f)] [SerializeField] private float endingBgmVolume = 0.5f;

    [Tooltip("是否循环播放（背景音乐一般勾选）")]
    [SerializeField] private bool endingBgmLoop = true;

    [Tooltip("点击 LEAVE 后延迟多少秒开始播放（秒）")]
    [Min(0f)] [SerializeField] private float endingBgmDelay = 0f;

    [Tooltip("在 final page 点击任意按钮后，背景音乐渐隐时长（秒）")]
    [Min(0f)] [SerializeField] private float endingBgmFadeOutSeconds = 1.5f;

    private Phase phase;
    private AudioSource activeTypingSource;
    private bool dialogueClickPending;
    private bool knockFinished;
    private bool bgmFadingOut;

    private void Start()
    {
        // The peephole uses the active speaker button to advance the dialogue.
        BindDialogueNext(maoyanYouNext, Phase.Maoyan);
        BindDialogueNext(maoyanXiongNext, Phase.Maoyan);
        BindDialogueNext(leaveNext, Phase.Leave);
        ShowOnly(closeDoorPage);
        if (hintImage != null) hintImage.SetActive(false);
        // 白色线条特效随敲门声出现，开场先隐藏
        if (knockLines != null) knockLines.gameObject.SetActive(false);
        // 猫眼从开场就在画面上，不参与显隐；敲门演出期间仅禁止提前点击
        if (peepholeButton != null)
        {
            peepholeButton.gameObject.SetActive(true);
            peepholeButton.interactable = true;
        }
        knockFinished = false;
        if (endingBgmAudioSource != null) endingBgmAudioSource.Stop();
        if (leavePromptOverlay != null) leavePromptOverlay.SetActive(false);
        if (darkOverlay != null) darkOverlay.SetActive(false);
        if (finalPage != null) finalPage.SetActive(false);
        phase = Phase.CloseDoor;
        StartCoroutine(PlayCloseDoor());
    }

    private IEnumerator PlayCloseDoor()
    {
        if (shakeDelay > 0f)
            yield return new WaitForSecondsRealtime(shakeDelay);

        // 白色线条随敲门声出现并同步摇晃，等敲门声完整播完再隐藏线条、弹出提示
        if (knockLines != null) knockLines.gameObject.SetActive(true);
        StartCoroutine(PlayShake());
        yield return StartCoroutine(PlayKnockSound());
        if (knockLines != null) knockLines.gameObject.SetActive(false);

        if (hintImage != null) hintImage.SetActive(true);
        knockFinished = true;
        phase = Phase.CloseDoor;
    }

    private IEnumerator PlayShake()
    {
        if (knockLines == null)
            yield break;

        knockLines.localRotation = Quaternion.identity;
        float elapsed = 0f;
        while (elapsed < shakeDuration)
        {
            float t = Mathf.Clamp01(elapsed / shakeDuration);
            float angle = shakeCurve.Evaluate(t) * shakeDegrees;
            knockLines.localRotation = Quaternion.Euler(0f, 0f, angle);
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        knockLines.localRotation = Quaternion.identity;
    }

    private IEnumerator PlayKnockSound()
    {
        AudioSource source = knockAudioSource;
        if (source == null && knockClip != null)
            source = gameObject.AddComponent<AudioSource>();
        if (source == null)
            yield break;

        AudioClip clip = knockClip != null ? knockClip : source.clip;
        if (clip == null)
            yield break;

        int count = Mathf.Max(1, knockPlayCount);
        for (int i = 0; i < count; i++)
        {
            source.PlayOneShot(clip, knockVolume);
            if (i < count - 1 && knockInterval > 0f)
                yield return new WaitForSecondsRealtime(knockInterval);
        }
        // 等最后一声敲门播完，再让猫眼和提示出现
        yield return new WaitForSecondsRealtime(clip.length);
    }

    public void TapPeephole()
    {
        if (phase != Phase.CloseDoor || !knockFinished)
            return;
        phase = Phase.Maoyan;
        dialogueClickPending = false;
        if (peepholeButton != null) peepholeButton.interactable = false;
        StartCoroutine(PlayMaoyan());
    }

    private void BindDialogueNext(Button button, Phase dialoguePhase)
    {
        if (button == null)
            return;
        button.enabled = true;
        button.interactable = true;
        if (button.targetGraphic != null)
            button.targetGraphic.raycastTarget = true;
        button.transform.SetAsLastSibling();
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() =>
        {
            if (phase == dialoguePhase)
                dialogueClickPending = true;
        });
    }

    private IEnumerator PlayMaoyan()
    {
        ShowOnly(maoyanPage);
        if (maoyanDialogueBox != null) maoyanDialogueBox.SetActive(true);
        if (maoyanDialogue != null)
        {
            foreach (EndingLine line in maoyanDialogue)
                yield return PlayLine(maoyanXiongFrame, maoyanYouFrame,
                    line.isPlayer ? maoyanDialogueText : maoyanXiongText, line);
        }
        if (maoyanDialogueBox != null) maoyanDialogueBox.SetActive(false);
        if (maoyanXiongFrame != null) maoyanXiongFrame.SetActive(false);
        if (maoyanYouFrame != null) maoyanYouFrame.SetActive(false);
        if (leavePromptOverlay != null) leavePromptOverlay.SetActive(true);
        phase = Phase.LeavePrompt;
    }

    public void TapLeavePrompt()
    {
        if (phase != Phase.LeavePrompt)
            return;
        phase = Phase.Leave;
        dialogueClickPending = false;
        if (leavePromptButton != null) leavePromptButton.interactable = false;
        // leave 对话期间不显示该蒙层
        if (leavePromptOverlay != null) leavePromptOverlay.SetActive(false);
        StartEndingBgm();
        StartCoroutine(PlayLeave());
    }

    /// <summary>点击 LEAVE 后才开始播放结尾背景音乐，音量/循环/延迟均在 Inspector 可调。</summary>
    private void StartEndingBgm()
    {
        if (!playEndingBgm)
            return;
        if (endingBgmDelay > 0f)
            StartCoroutine(PlayEndingBgmDelayed());
        else
            PlayEndingBgmNow();
    }

    private IEnumerator PlayEndingBgmDelayed()
    {
        yield return new WaitForSecondsRealtime(endingBgmDelay);
        PlayEndingBgmNow();
    }

    private void PlayEndingBgmNow()
    {
        AudioSource source = endingBgmAudioSource;
        if (source == null)
            source = gameObject.AddComponent<AudioSource>();
        AudioClip clip = endingBgmClip != null ? endingBgmClip : source.clip;
        if (clip == null)
            return;

        source.Stop();
        source.clip = clip;
        source.loop = endingBgmLoop;
        source.volume = endingBgmVolume;
        source.Play();
    }

    private IEnumerator PlayLeave()
    {
        const float fadeSeconds = 0.6f;
        if (leaveDialogueText != null)
            leaveDialogueText.text = "";
        ShowOnly(leavePage);
        if (leaveDialogueDelay > 0f)
            yield return new WaitForSecondsRealtime(leaveDialogueDelay);

        if (leaveDialogueBox != null) leaveDialogueBox.SetActive(true);
        if (leaveDialogue != null)
        {
            for (int i = 0; i < leaveDialogue.Length; i++)
                yield return PlayLine(leaveXiongFrame, leaveYouFrame, leaveDialogueText,
                    leaveDialogue[i], waitForNext: i < leaveDialogue.Length - 1);
        }

        phase = Phase.Ending;
        if (leaveNext != null)
            leaveNext.interactable = false;
        yield return new WaitForSecondsRealtime(2f);

        if (darkOverlay != null)
        {
            Image black = darkOverlay.GetComponent<Image>();
            black.color = Color.clear;
            if (endingText != null)
                endingText.gameObject.SetActive(false);
            darkOverlay.transform.SetAsLastSibling();
            darkOverlay.SetActive(true);
            yield return Animate(fadeSeconds, progress => black.color = new Color(0f, 0f, 0f, progress));
        }
        if (leaveDialogueBox != null)
            leaveDialogueBox.SetActive(false);
        if (leavePage != null)
            leavePage.SetActive(false);

        if (endingText != null)
        {
            endingText.text = "";
            endingText.gameObject.SetActive(true);
        }

        StartTypingSound();
        try
        {
            if (endingLines != null)
            {
                float interval = 1f / Mathf.Max(1f, endingCharsPerSecond);
                for (int i = 0; i < endingLines.Length; i++)
                {
                    string content = endingLines[i] ?? "";
                    if (endingText != null && i > 0)
                        endingText.text += "\n";
                    for (int c = 0; c < content.Length; c++)
                    {
                        if (endingText != null) endingText.text += content[c];
                        yield return new WaitForSecondsRealtime(interval);
                    }
                    if (i < endingLines.Length - 1 && endingLinePause > 0f)
                        yield return new WaitForSecondsRealtime(endingLinePause);
                }
            }
        }
        finally
        {
            StopTypingSound();
        }

        if (endingHoldAfter > 0f)
            yield return new WaitForSecondsRealtime(endingHoldAfter);

        if (endingText != null)
        {
            Color color = endingText.color;
            yield return Animate(fadeSeconds, progress =>
                endingText.color = new Color(color.r, color.g, color.b, color.a * (1f - progress)));
            endingText.gameObject.SetActive(false);
        }

        if (finalPage != null)
        {
            if (!finalPage.TryGetComponent(out CanvasGroup finalFade))
                finalFade = finalPage.AddComponent<CanvasGroup>();
            finalFade.alpha = 0f;
            finalFade.interactable = false;
            finalPage.transform.SetAsLastSibling();
            ShowOnly(finalPage);
            yield return Animate(fadeSeconds, progress => finalFade.alpha = progress);
            finalFade.interactable = true;
        }

        phase = Phase.Final;
    }

    /// <summary>独白打字开始即循环播放，全段打完自动停止；与逐字 one-shot 不同。</summary>
    private void StartTypingSound()
    {
        if (!playTypeSound || typeSound == null)
            return;
        activeTypingSource = typingAudio != null ? typingAudio : gameObject.AddComponent<AudioSource>();
        activeTypingSource.Stop();
        activeTypingSource.clip = typeSound;
        activeTypingSource.loop = true;
        activeTypingSource.volume = typeSoundVolume;
        activeTypingSource.Play();
    }

    private void StopTypingSound()
    {
        if (activeTypingSource != null)
            activeTypingSource.Stop();
        activeTypingSource = null;
    }

    private IEnumerator PlayLine(GameObject xiongFrame, GameObject youFrame, Text body, EndingLine line, bool waitForNext = true)
    {
        if (line == null)
            yield break;

        // 名字框自带「小浣熊：」「你：」文字，同一时刻只显示一个，避免两个名字框叠加
        bool player = line.isPlayer || (line.speaker != null &&
            (line.speaker == "主角" || line.speaker.Contains("你")));
        if (xiongFrame != null) xiongFrame.SetActive(!player);
        if (youFrame != null) youFrame.SetActive(player);
        if (body == null)
            yield break;

        string content = line.text ?? "";
        body.text = "";
        float interval = 1f / Mathf.Max(1f, line.charsPerSecond);

        if (clickToAdvanceDialogue)
        {
            dialogueClickPending = false;
            bool completedByClick = false;
            for (int i = 0; i < content.Length; i++)
            {
                if (waitForNext && dialogueClickPending && clickCompletesCurrentLine)
                {
                    body.text = content;
                    completedByClick = true;
                    break;
                }
                body.text += content[i];
                yield return new WaitForSecondsRealtime(interval);
            }
            if (!completedByClick)
                body.text = content;

            // 打完（或被点击补全）后等待玩家点击才进入下一条
            dialogueClickPending = false;
            while (waitForNext && !dialogueClickPending)
                yield return null;
            dialogueClickPending = false;
        }
        else
        {
            for (int i = 0; i < content.Length; i++)
            {
                body.text += content[i];
                yield return new WaitForSecondsRealtime(interval);
            }
            if (line.holdAfter > 0f)
                yield return new WaitForSecondsRealtime(line.holdAfter);
        }
    }

    private void ShowOnly(GameObject page)
    {
        if (closeDoorPage != null) closeDoorPage.SetActive(page == closeDoorPage);
        if (maoyanPage != null) maoyanPage.SetActive(page == maoyanPage);
        if (leavePage != null) leavePage.SetActive(page == leavePage);
        if (finalPage != null) finalPage.SetActive(page == finalPage);
    }

    /// <summary>final page 点击任意按钮：先让结尾背景音乐渐隐，再执行退出/跳转。</summary>
    private void FadeOutBgmThen(System.Action onDone)
    {
        if (bgmFadingOut)
            return;
        bgmFadingOut = true;
        StartCoroutine(FadeOutEndingBgm(onDone));
    }

    private IEnumerator FadeOutEndingBgm(System.Action onDone)
    {
        AudioSource source = endingBgmAudioSource;
        if (source != null)
        {
            if (source.isPlaying && endingBgmFadeOutSeconds > 0f)
            {
                float startVolume = source.volume;
                float elapsed = 0f;
                while (elapsed < endingBgmFadeOutSeconds)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / endingBgmFadeOutSeconds);
                    source.volume = Mathf.Lerp(startVolume, 0f, t);
                    yield return null;
                }
            }
            source.Stop();
            source.volume = endingBgmVolume;
        }
        if (onDone != null)
            onDone();
    }

    public void ReturnToMainMenu()
    {
        FadeOutBgmThen(() =>
        {
            RaccoonGameState.PrepareMainMenu();
            if (!string.IsNullOrEmpty(mainMenuScene))
                SceneManager.LoadScene(mainMenuScene);
        });
    }

    public void QuitGame()
    {
        FadeOutBgmThen(() =>
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        });
    }
}
