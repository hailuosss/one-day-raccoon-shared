using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// Cross-scene values that must survive a SceneManager.LoadScene call.
/// </summary>
public static class RaccoonGameState
{
    [Flags]
    public enum OfficeDecorations { None = 0, Plant = 1, Bear = 2, Xixi = 4, Book = 8 }

    public static OfficeDecorations PurchasedDecorations { get; set; }
    public static int DayToShow { get; private set; } = 1;
    private static bool skipOpeningIntro;
    public static bool IsDayTwoScene =>
        SceneManager.GetActiveScene().name.EndsWith(" day2", StringComparison.Ordinal);

    public static bool IsDayThreeScene =>
        SceneManager.GetActiveScene().name.EndsWith(" day3", StringComparison.Ordinal);

    public static void ShowDay(int day)
    {
        DayToShow = day;
        SceneManager.LoadScene("day 123");
    }

    /// <summary>只重置当前天数，不切场景（结局返回标题菜单时用）。</summary>
    public static void PrepareMainMenu()
    {
        DayToShow = 1;
        skipOpeningIntro = true;
    }

    public static bool ConsumeTitleMenuRequest()
    {
        bool requested = skipOpeningIntro;
        skipOpeningIntro = false;
        return requested;
    }

    /// <summary>第一天商店是否买过唱片（决定第二/三天上班能否选背景音乐）。</summary>
    public static bool CdPurchasedDayOne { get; set; }

    /// <summary>第二天商店是否买过唱片（只决定第三天上班能否选背景音乐）。</summary>
    public static bool CdPurchasedDayTwo { get; set; }

    /// <summary>上班场景是否开放背景音乐选择：第二天只看第一天；第三天看第一天或第二天。</summary>
    public static bool WorkMusicUnlocked(bool dayTwoWork)
    {
        return CdPurchasedDayOne || (!dayTwoWork && CdPurchasedDayTwo);
    }

    public static bool? BoardedTrain;
    public static int? AlarmStars;
    public static int? BreakfastStars;
    public static int? StreetRunStars;
    public static int? SubwayPlatformStars;

    public static void ResetStageRatings()
    {
        AlarmStars = null;
        BreakfastStars = null;
        StreetRunStars = null;
        SubwayPlatformStars = null;
    }
}

/// <summary>
/// One inspector-configurable sound inserted into a scene, independent of the gameplay audio.
/// Each entry is a single clip you can add/remove freely in the Inspector.
/// </summary>
[System.Serializable]
public sealed class ConfiguredSound
{
    [Tooltip("名称，仅用于在 Inspector 中区分不同条目")]
    public string name = "Sound";

    [Tooltip("要播放的音效或音乐片段（留空则跳过）")]
    public AudioClip clip;

    [Tooltip("用哪个音源播放；留空则运行时自动创建一个")]
    public AudioSource output;

    [Tooltip("场景开始后多少秒进行第一次播放")]
    [Min(0f)] public float startDelay = 0f;

    [Tooltip("是否在场景启动时自动开始；关闭后可用按钮调用 PlayConfiguredSound")]
    public bool playOnStart = true;

    [Tooltip("播放遍数：1 = 只播一次；>1 = 重复该次数；0 或 -1 = 无限循环")]
    [Min(-1)] public int playCount = 1;

    [Tooltip("两次播放之间的间隔（秒）；为 0 时等上一次播完再播下一次")]
    [Min(0f)] public float interval = 0f;

    [Tooltip("随机化时间：开始延迟在 [0, 开始延迟] 内随机，间隔在 [0, 间隔] 内随机")]
    public bool randomizeTiming;

    [Range(0f, 1f)] public float volume = 1f;
}

/// <summary>
/// Shared helpers for every per-scene manager.
/// </summary>
public abstract class RaccoonScene : MonoBehaviour
{
    protected static readonly Vector2 Frame = new Vector2(960, 540);

    /// <summary>
    /// Turns a raw count (clicks / perfect eats) into a 0-3 star rating using the editable
    /// thresholds exposed on each scene manager. A threshold of 0 disables that tier, so an
    /// empty run never earns a star by accident.
    /// </summary>
    protected static int StarsFromCount(int count, int threeStars, int twoStars, int oneStar)
    {
        if (threeStars > 0 && count >= threeStars) return 3;
        if (twoStars > 0 && count >= twoStars) return 2;
        if (oneStar > 0 && count >= oneStar) return 1;
        return 0;
    }

    /// <summary>Picks the result sound for a 0-3 star rating; null means "play nothing".</summary>
    protected static AudioClip StarClip(int stars, AudioClip three, AudioClip two, AudioClip one, AudioClip zero)
    {
        switch (stars)
        {
            case 3: return three;
            case 2: return two;
            case 1: return one;
            default: return zero;
        }
    }

    /// <summary>
    /// Loads the star-result sprite for the current day. Day-2 / day-3 scenes use the
    /// _day2 / _day3 variants in the matching Resources folder; when a variant is missing
    /// it falls back step by step (day3 -> day2 -> plain day1 art) so the result never goes blank.
    /// </summary>
    protected static Sprite LoadDayResultSprite(string folder, string prefix, int stars)
    {
        string suffix = RaccoonGameState.IsDayThreeScene ? "_day3"
                      : RaccoonGameState.IsDayTwoScene ? "_day2" : "";
        if (suffix.Length > 0)
        {
            Sprite specific = Resources.Load<Sprite>($"{folder}/{prefix}_{stars}star{suffix}");
            if (specific != null) return specific;
            if (suffix == "_day3")
            {
                Sprite day2 = Resources.Load<Sprite>($"{folder}/{prefix}_{stars}star_day2");
                if (day2 != null) return day2;
            }
        }
        return Resources.Load<Sprite>($"{folder}/{prefix}_{stars}star");
    }

    /// <summary>
    /// Starts a standalone group of configured sounds (independent of the scene-start group),
    /// e.g. ambience that only runs while a minigame is active. Returns the routines so the
    /// caller can stop them when play ends.
    /// </summary>
    protected Coroutine[] StartSoundGroup(ConfiguredSound[] group)
    {
        if (group == null || group.Length == 0)
            return System.Array.Empty<Coroutine>();
        var routines = new Coroutine[group.Length];
        for (int i = 0; i < group.Length; i++)
        {
            ConfiguredSound sound = group[i];
            if (sound == null || sound.clip == null || !sound.playOnStart)
                continue;
            routines[i] = StartCoroutine(PlayConfiguredSound(sound, ResolveConfiguredSource(sound)));
        }
        return routines;
    }

    protected void StopSoundGroup(Coroutine[] routines)
    {
        if (routines == null)
            return;
        foreach (Coroutine routine in routines)
            if (routine != null)
                StopCoroutine(routine);
    }

    [Header("插入音效 / 音乐 (Configured Sounds)")]
    [SerializeField] private ConfiguredSound[] configuredSounds = System.Array.Empty<ConfiguredSound>();

    private Coroutine[] configuredSoundRoutines;
    private AudioSource[] configuredSoundSources;

    protected void ApplyPixelFont(Text[] labels)
    {
        if (labels == null)
            return;
        var pixelFont = Resources.Load<Font>("点点像素体-方形");
        var defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        foreach (var label in labels)
            if (label != null && pixelFont != null && (label.font == null || label.font == defaultFont))
                label.font = pixelFont;
    }

    protected static IEnumerator Animate(float duration, Action<float> draw)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            draw(Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
        draw(1f);
    }

    /// <summary>
    /// Starts every configured sound whose playOnStart is true. Call once from each
    /// scene manager's Start(). Gameplay audio in the managers is left untouched.
    /// </summary>
    protected void StartConfiguredSounds()
    {
        if (configuredSounds == null || configuredSounds.Length == 0)
            return;

        configuredSoundRoutines = new Coroutine[configuredSounds.Length];
        configuredSoundSources = new AudioSource[configuredSounds.Length];
        for (int i = 0; i < configuredSounds.Length; i++)
        {
            ConfiguredSound sound = configuredSounds[i];
            if (sound == null || sound.clip == null || !sound.playOnStart)
                continue;

            AudioSource source = ResolveConfiguredSource(sound);
            configuredSoundRoutines[i] = StartCoroutine(PlayConfiguredSound(sound, source));
        }
    }

    private AudioSource ResolveConfiguredSource(ConfiguredSound sound)
    {
        if (sound.output != null)
            return sound.output;

        // Always create a dedicated source so configured audio never shares state
        // (volume, loop, scheduled playback) with the manager's gameplay audio.
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        return source;
    }

    private IEnumerator PlayConfiguredSound(ConfiguredSound sound, AudioSource source)
    {
        float delay = sound.randomizeTiming
            ? UnityEngine.Random.Range(0f, Mathf.Max(0f, sound.startDelay))
            : sound.startDelay;
        if (delay > 0f)
            yield return new WaitForSecondsRealtime(delay);

        bool infinite = sound.playCount <= 0;
        int played = 0;
        while (infinite || played < sound.playCount)
        {
            source.PlayOneShot(sound.clip, sound.volume);
            played++;

            if (!infinite && played >= sound.playCount)
                break;

            float wait = sound.randomizeTiming
                ? UnityEngine.Random.Range(0f, Mathf.Max(0f, sound.interval))
                : sound.interval;
            if (wait <= 0f)
                wait = sound.clip.length;
            yield return new WaitForSecondsRealtime(Mathf.Max(0.02f, wait));
        }
    }

    /// <summary>Plays one configured entry by list index (0-based). Safe to call from a UI button.</summary>
    public void PlayConfiguredSound(int index)
    {
        if (configuredSounds == null || index < 0 || index >= configuredSounds.Length)
            return;
        ConfiguredSound sound = configuredSounds[index];
        if (sound == null || sound.clip == null)
            return;
        if (configuredSoundRoutines == null)
        {
            configuredSoundRoutines = new Coroutine[configuredSounds.Length];
            configuredSoundSources = new AudioSource[configuredSounds.Length];
        }
        if (configuredSoundRoutines[index] != null)
            StopCoroutine(configuredSoundRoutines[index]);
        AudioSource source = configuredSoundSources[index] != null
            ? configuredSoundSources[index]
            : ResolveConfiguredSource(sound);
        configuredSoundSources[index] = source;
        configuredSoundRoutines[index] = StartCoroutine(PlayConfiguredSound(sound, source));
    }

    /// <summary>Plays one configured entry by its Inspector name.</summary>
    public void PlayConfiguredSound(string soundName)
    {
        if (configuredSounds == null)
            return;
        for (int i = 0; i < configuredSounds.Length; i++)
            if (configuredSounds[i] != null && configuredSounds[i].name == soundName)
            {
                PlayConfiguredSound(i);
                return;
            }
    }

    /// <summary>Stops one configured entry by index.</summary>
    public void StopConfiguredSound(int index)
    {
        if (configuredSoundRoutines == null || index < 0 || index >= configuredSoundRoutines.Length)
            return;
        if (configuredSoundRoutines[index] != null)
        {
            StopCoroutine(configuredSoundRoutines[index]);
            configuredSoundRoutines[index] = null;
        }
    }

    /// <summary>Stops all configured entries.</summary>
    public void StopAllConfiguredSounds()
    {
        if (configuredSoundRoutines == null)
            return;
        for (int i = 0; i < configuredSoundRoutines.Length; i++)
            StopConfiguredSound(i);
    }

    /// <summary>
    /// Shared tone generator, kept byte-for-byte identical to the original helper.
    /// </summary>
    public static AudioClip BuildTone(string name, int frequency, float duration, bool alarm)
    {
        const int sampleRate = 22050;
        var samples = new float[Mathf.RoundToInt(duration * sampleRate)];
        for (int i = 0; i < samples.Length; i++)
        {
            float time = i / (float)sampleRate;
            float phase = alarm ? time % 0.19f : time;
            float envelope = alarm
                ? (time < 0.38f ? Mathf.Clamp01(Mathf.Min(phase, 0.12f - phase) * 160f) : 0f)
                : Mathf.Clamp01(time * 300f) * Mathf.Exp(-9f * time) *
                  Mathf.Clamp01((duration - time) * 100f);
            samples[i] = 0.23f * envelope * Mathf.Sin(2f * Mathf.PI * frequency * time);
        }
        var clip = AudioClip.Create(name, samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
