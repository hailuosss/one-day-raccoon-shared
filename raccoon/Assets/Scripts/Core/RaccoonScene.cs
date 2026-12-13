using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Cross-scene values that must survive a SceneManager.LoadScene call.
/// </summary>
public static class RaccoonGameState
{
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
/// Shared helpers for every per-scene manager. No serialized fields live here,
/// so each scene keeps exactly the same inspector layout as before.
/// </summary>
public abstract class RaccoonScene : MonoBehaviour
{
    protected static readonly Vector2 Frame = new Vector2(960, 540);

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
