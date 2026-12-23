using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 全局 UI 点击音效配置（Assets/Resources/UIButtonClickConfig.asset）。
/// 作为场景挂载槽位留空时的默认兜底，换音效或改音量只需改这个资源。
/// </summary>
[CreateAssetMenu(fileName = "UIButtonClickConfig", menuName = "Raccoon/UI Button Click Config")]
public sealed class UIButtonClickConfig : ScriptableObject
{
    [Tooltip("所有可点击 UI 共用的点击音效")]
    public AudioClip clickClip;

    [Tooltip("点击音效音量")]
    [Range(0f, 1f)] public float volume = 0.2f;
}

/// <summary>
/// 全局 UI 点击音效：场景中挂在 [UI Button Click Sound] 对象上，运行时跨场景保留。
/// 用指针射线判断本次点击是否落在可交互 UI（Button / Toggle / Slider / 带 PointerClick 的 EventTrigger）上，
/// 因此场景按钮与运行时动态创建的按钮都会生效，也不受 onClick 被重新赋值的影响。
/// </summary>
public sealed class UIButtonClickSound : MonoBehaviour
{
    private static UIButtonClickSound instance;

    [Header("点击音效")]
    [Tooltip("点击音效，已预填「Assets/音乐音效/杂七杂八/UI点击.mp3」；留空则读取 Resources/UIButtonClickConfig")]
    [SerializeField] private AudioClip clickClip;

    [Tooltip("点击音效音量")]
    [Range(0f, 1f)] [SerializeField] private float volume = 0.2f;

    [Tooltip("在 Inspector 里查看当前实际生效的音效与音量（只读）")]
    [SerializeField] private string status = "运行时生效";

    private AudioSource source;
    private readonly List<RaycastResult> hits = new List<RaycastResult>();

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            // 切场景时新场景也带了一个挂载对象：把本场景设置同步给常驻实例后自毁，避免重复播放
            instance.ApplySettings(clickClip, volume);
            Destroy(gameObject);
            return;
        }

        instance = this;
        ApplySettings(clickClip, volume);
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.volume = 1f;
        DontDestroyOnLoad(gameObject);
    }

    private void ApplySettings(AudioClip clip, float vol)
    {
        if (clip != null)
        {
            clickClip = clip;
            volume = Mathf.Clamp01(vol);
        }
        else
        {
            UIButtonClickConfig config = Resources.Load<UIButtonClickConfig>("UIButtonClickConfig");
            if (config != null)
            {
                clickClip = config.clickClip;
                volume = Mathf.Clamp01(config.volume);
            }
        }
        status = clickClip == null
            ? "未设置音效！请填 clickClip 或 UIButtonClickConfig"
            : "音效: " + clickClip.name + " / 音量: " + volume.ToString("0.00");
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void Update()
    {
        bool pressed = Input.GetMouseButtonDown(0);
        Vector2 position = Input.mousePosition;
        if (!pressed && Input.touchCount > 0)
        {
            Touch touch = Input.GetTouch(0);
            if (touch.phase == TouchPhase.Began)
            {
                pressed = true;
                position = touch.position;
            }
        }
        if (!pressed || source == null || clickClip == null)
            return;

        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return;

        PointerEventData pointer = new PointerEventData(eventSystem) { position = position };
        hits.Clear();
        eventSystem.RaycastAll(pointer, hits);
        foreach (RaycastResult hit in hits)
        {
            if (hit.gameObject == null)
                continue;
            if (HasClickableUI(hit.gameObject))
            {
                source.PlayOneShot(clickClip, Mathf.Clamp01(volume));
                return;
            }
        }
    }

    private static bool HasClickableUI(GameObject target)
    {
        Selectable selectable = target.GetComponentInParent<Selectable>();
        if (selectable != null && selectable.interactable && selectable.isActiveAndEnabled)
            return true;

        EventTrigger trigger = target.GetComponentInParent<EventTrigger>();
        if (trigger != null && trigger.triggers != null)
        {
            foreach (EventTrigger.Entry entry in trigger.triggers)
                if (entry != null && entry.eventID == EventTriggerType.PointerClick && entry.callback != null)
                    return true;
        }
        return false;
    }
}
