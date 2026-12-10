using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class BreakfastManager : RaccoonScene
{
    [SerializeField] private Text[] systemChineseLabels;
    [SerializeField] private GameObject blackout, kitchen, breakfastResult, invitation;
    [SerializeField] private RectTransform head, mouth, gulp, toast;
    [SerializeField] private RectTransform breakfastLeftEye, breakfastRightEye;
    [SerializeField] private GameObject breakfastSweat;
    [SerializeField] private Text cue, feedback, breakfastStars, breakfastCount, breakfastComment;
    [SerializeField] private Button breakfastContinue;
    [SerializeField] private GameObject phoneNotification, phoneChat, breakfastNarration, unsentDraft;
    [SerializeField] private GameObject[] incomingMessages;
    [SerializeField] private Button chatNext;
    [SerializeField] private AudioSource transitionAudio, music, effects;
    [SerializeField] private AudioClip toasterSound, breakfastMusic, biteSound, missSound;
    private int shownMessages;

    private void Start()
    {
        ApplyPixelFont(systemChineseLabels);
        StartCoroutine(BreakfastOpening());
    }

    public void ContinueAfterBreakfast()
    {
        breakfastResult.SetActive(false);
        kitchen.SetActive(true);
        cue.gameObject.SetActive(false);
        invitation.SetActive(true);
    }

    public void OpenBreakfastChat()
    {
        phoneNotification.SetActive(false);
        phoneChat.SetActive(true);
        AdvanceBreakfastChat();
    }

    public void AdvanceBreakfastChat()
    {
        if (unsentDraft.activeSelf)
        {
            SceneManager.LoadScene("StreetRun");
            return;
        }
        if (shownMessages < incomingMessages.Length)
        {
            incomingMessages[shownMessages++].SetActive(true);
            return;
        }
        unsentDraft.SetActive(true);
        breakfastNarration.SetActive(true);
    }

    private IEnumerator BreakfastOpening()
    {
        blackout.SetActive(true);
        var ding = toasterSound == null ? BuildTone("Temporary toaster ding", 1320, 0.43f, false) : null;
        transitionAudio.PlayOneShot(toasterSound ?? ding, 0.65f);
        yield return new WaitForSecondsRealtime(0.45f);
        blackout.SetActive(false);
        if (ding != null)
            Destroy(ding);
        kitchen.SetActive(true);
        const float beat = 0.6f;
        const float flight = 0.44f;
        const float perfectWindow = 0.095f;
        const float lateWindow = 0.19f;
        int[] catchBeats = { 4, 8, 12, 15, 18, 20, 22, 24, 26, 28 };
        var track = breakfastMusic == null ? BreakfastTrack(catchBeats, beat) : null;
        var good = biteSound == null ? BuildTone("Bite", 1047, 0.18f, false) : null;
        var miss = missSound == null ? BuildTone("Miss", 240, 0.22f, false) : null;
        music.clip = breakfastMusic ?? track;
        double start = AudioSettings.dspTime + 0.2;
        music.PlayScheduled(start);
        int perfect = 0;
        Vector2 swallowAt = gulp.anchoredPosition;
        Vector2 swallowSize = gulp.sizeDelta;
        Vector2 restMouthSize = mouth.sizeDelta;
        Quaternion leftEyeRest = breakfastLeftEye.localRotation;
        Quaternion rightEyeRest = breakfastRightEye.localRotation;
        foreach (int beatIndex in catchBeats)
        {
            double catchAt = start + beatIndex * beat;
            while (AudioSettings.dspTime < catchAt - flight)
                yield return null;

            toast.gameObject.SetActive(true);
            cue.text = "空格  ·  叼住吐司";
            string verdict = null;
            float offset = 0f;
            while (offset < lateWindow)
            {
                offset = (float)(AudioSettings.dspTime - catchAt);
                float rise = Mathf.Clamp01((offset + flight) / flight);
                PositionToast(toast, rise, 0f);
                mouth.sizeDelta = new Vector2(26, rise > 0.67f ? 21 : 5);
                if (Input.GetKeyDown(KeyCode.Space) && offset <= lateWindow)
                {
                    verdict = Mathf.Abs(offset) <= perfectWindow ? "完美" : offset < 0 ? "过早" : "过晚";
                    break;
                }
                yield return null;
            }

            bool caught = verdict == "完美";
            if (caught)
                perfect++;
            feedback.text = verdict ?? "漏拍";
            effects.PlayOneShot(caught ? biteSound ?? good : missSound ?? miss, 0.65f);
            mouth.sizeDelta = caught ? restMouthSize : new Vector2(15, 10);
            breakfastSweat.SetActive(!caught);
            if (!caught)
            {
                breakfastLeftEye.localRotation = leftEyeRest * Quaternion.Euler(0, 0, -22f);
                breakfastRightEye.localRotation = rightEyeRest * Quaternion.Euler(0, 0, 22f);
            }
            toast.gameObject.SetActive(!caught);
            gulp.gameObject.SetActive(caught);
            double reactionAt = AudioSettings.dspTime;
            float reactionTime = beat * 0.85f;
            do
            {
                float t = Mathf.Clamp01((float)(AudioSettings.dspTime - reactionAt) / reactionTime);
                if (caught)
                {
                    float bulge = Mathf.Sin(t * Mathf.PI);
                    head.localScale = new Vector3(1f + 0.05f * bulge, 1f, 1f);
                    gulp.anchoredPosition = swallowAt + Vector2.down * (39f * t);
                    gulp.sizeDelta = swallowSize * (0.5f + 0.5f * bulge) * (1f - 0.8f * t);
                }
                else
                    PositionToast(toast, 1f, 0.62f * t);
                yield return null;
            } while (AudioSettings.dspTime < reactionAt + reactionTime);
            head.localScale = Vector3.one;
            gulp.gameObject.SetActive(false);
            toast.gameObject.SetActive(false);
            breakfastSweat.SetActive(false);
            breakfastLeftEye.localRotation = leftEyeRest;
            breakfastRightEye.localRotation = rightEyeRest;
            mouth.sizeDelta = restMouthSize;
            feedback.text = "";
        }
        music.Stop();
        kitchen.SetActive(false);
        Destroy(track);
        Destroy(good);
        Destroy(miss);
        ShowBreakfastResult(perfect, catchBeats.Length);
    }

    private static void PositionToast(RectTransform toast, float rise, float offset)
    {
        float spill = Mathf.Max(0f, offset);
        toast.anchoredPosition = new Vector2(840f * spill,
            Mathf.Lerp(-102f, 74f, rise) + 130f * spill - 420f * spill * spill);
        toast.localRotation = Quaternion.Euler(0, 0, -160f * spill);
    }

    private static AudioClip BreakfastTrack(int[] catchBeats, float beat)
    {
        const int rate = 22050;
        int beatCount = catchBeats[catchBeats.Length - 1] + 2;
        var samples = new float[Mathf.CeilToInt(beatCount * beat * rate)];
        int[] melody = { 392, 494, 587, 494, 440, 523, 659, 523 };
        for (int index = 0; index < beatCount; index++)
        {
            MixBreakfastNote(samples, rate, index * beat, melody[index % melody.Length], 0.22f, 0.14f);
            MixBreakfastNote(samples, rate, index * beat, index % 4 == 0 ? 105 : 155, 0.09f, 0.20f);
            MixBreakfastNote(samples, rate, (index + 0.5f) * beat, 784, 0.08f, 0.045f);
        }
        foreach (int catchBeat in catchBeats)
            MixBreakfastNote(samples, rate, catchBeat * beat - 0.44f, 1510, 0.16f, 0.15f);
        var result = AudioClip.Create("Breakfast backing and toaster cues", samples.Length, 1, rate, false);
        result.SetData(samples, 0);
        return result;
    }

    private static void MixBreakfastNote(float[] samples, int rate, float at, int pitch, float duration, float volume)
    {
        int first = Mathf.RoundToInt(at * rate);
        int length = Mathf.Min(Mathf.RoundToInt(duration * rate), samples.Length - first);
        for (int i = 0; i < length; i++)
        {
            float time = i / (float)rate;
            float envelope = Mathf.Clamp01(time * 350f) * Mathf.Clamp01(1f - time / duration);
            samples[first + i] += volume * envelope * Mathf.Sin(time * pitch * 2f * Mathf.PI);
        }
    }

    private void ShowBreakfastResult(int perfect, int total)
    {
        int stars = perfect >= 8 ? 3 : perfect >= 5 ? 2 : perfect > 0 ? 1 : 0;
        breakfastStars.text = new string('★', stars) + new string('☆', 3 - stars);
        breakfastCount.text = $"完美 {perfect} / {total}";
        breakfastComment.text = stars >= 2 ? "这回好歹吃上了热的。" : "她把剩下的吐司扫到盘子里。";
        breakfastResult.SetActive(true);
    }
}
