using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class RaccoonOpening : MonoBehaviour
{
    private static readonly Color Ink = new Color32(43, 43, 41, 255);
    private static readonly Color Pale = new Color32(226, 230, 224, 255);
    private static readonly Color Night = new Color32(17, 21, 29, 255);
    private static readonly Vector2 Frame = new Vector2(960, 540);
    [System.Serializable]
    private sealed class AlarmSpawn
    {
        public RectTransform point;
        public Vector2 size = new Vector2(62f, 52f);
    }

    private enum Chapter { Opening, Alarm, Breakfast }
    [SerializeField] private Chapter chapter;
    [SerializeField] private RectTransform stage;
    [SerializeField] private Text[] systemChineseLabels;
    [Header("Opening")]
    [SerializeField] private RectTransform shot, menu, leaf, light, flash;
    [SerializeField] private CanvasGroup menuInput;
    [SerializeField] private RectTransform graduation, directions, airport, hallway;
    [SerializeField] private RectTransform cap, throwingHand, suitcase, leftShoe, rightShoe;
    [SerializeField] private RectTransform capWalker, capBag, capLeftLeg, capRightLeg;
    [SerializeField] private RectTransform mirrorFrame, tie, keys, reachingHand, introDoor;
    [SerializeField] private Text[] skyText, floorText, mirrorText;
    [SerializeField] private AudioSource introAudio;
    [SerializeField] private AudioClip graduationAmbience, airportAmbience, hallwayAmbience;
    [SerializeField] private GameObject settingsPanel, menuButtons;
    [SerializeField] private Button startButton, settingsButton, backButton, quitButton;
    [Header("Alarm")]
    [SerializeField] private GameObject morning, alarmRoom, alarmResult;
    [SerializeField] private Text line, hits, timer, hint, alarmStars, alarmCount, alarmComment;
    [SerializeField] private Button next, alarm, alarmContinue;
    [SerializeField, HideInInspector] private RectTransform[] alarmPositions;
    [SerializeField] private AlarmSpawn[] alarmSpawns;
    private AlarmSpawn[] alarmSpawnCache;
    private Vector2 alarmBaseSize = new Vector2(62f, 52f);
    [SerializeField] private AudioSource speaker;
    [Header("Breakfast")]
    [SerializeField] private GameObject blackout, kitchen, breakfastResult, invitation;
    [SerializeField] private RectTransform head, mouth, gulp, toast;
    [SerializeField] private RectTransform breakfastLeftEye, breakfastRightEye;
    [SerializeField] private GameObject breakfastSweat;
    [SerializeField] private Text cue, feedback, breakfastStars, breakfastCount, breakfastComment;
    [SerializeField] private Button breakfastContinue;
    [Header("Breakfast phone")]
    [SerializeField] private GameObject phoneNotification, phoneChat, breakfastNarration, unsentDraft;
    [SerializeField] private GameObject[] incomingMessages;
    [SerializeField] private Button chatNext;
    private int shownMessages;
    [SerializeField] private AudioSource transitionAudio, music, effects;
    [Header("Optional audio replacements")]
    [SerializeField] private AudioClip alarmSound, toasterSound, breakfastMusic, biteSound, missSound;

    private void Start()
    {
        var pixelFont = Resources.Load<Font>("点点像素体-方形");
        var defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        foreach (var label in systemChineseLabels)
            if (label != null && pixelFont != null && (label.font == null || label.font == defaultFont))
                label.font = pixelFont;

        switch (chapter)
        {
            case Chapter.Opening:
                graduation.gameObject.SetActive(true);
                directions.gameObject.SetActive(false);
                airport.gameObject.SetActive(false);
                hallway.gameObject.SetActive(false);
                flash.gameObject.SetActive(false);
                menu.gameObject.SetActive(false);
                menu.anchoredPosition = Vector2.left * Frame.x;
                shot.gameObject.SetActive(true);
                menuInput.interactable = false;
                StartCoroutine(Intro());
                break;
            case Chapter.Alarm:
                alarmRoom.SetActive(false);
                alarmResult.SetActive(false);
                morning.SetActive(true);
                break;
            case Chapter.Breakfast:
                StartCoroutine(BreakfastOpening());
                break;
        }
    }

    public void StartGame()
    {
        menuButtons.SetActive(false);
        StartCoroutine(EnterDay());
    }

    public void OpenSettings()
    {
        menuButtons.SetActive(false);
        settingsPanel.SetActive(true);
    }

    public void CloseSettings()
    {
        settingsPanel.SetActive(false);
        menuButtons.SetActive(true);
    }

    public void StartAlarm()
    {
        morning.SetActive(false);
        alarmRoom.SetActive(true);
        StartCoroutine(AlarmGame());
    }

    public void ContinueAfterAlarm()
    {
        alarmResult.SetActive(false);
        line.text = "还来得及。前提是我现在就站起来。";
        alarmFinished = true;
        morning.SetActive(true);
    }

    public void MorningNext()
    {
        if (alarmFinished)
            LoadBreakfast();
        else
            StartAlarm();
    }

    private bool alarmFinished;
    private static void LoadBreakfast() => SceneManager.LoadScene("Breakfast");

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

    private IEnumerator Intro()
    {
        var skyLines = HideIntroText(skyText);
        var floorLines = HideIntroText(floorText);
        var mirrorLines = HideIntroText(mirrorText);
        PlayIntroAudio(graduationAmbience);
        Vector2 held = cap.anchoredPosition;
        Vector2 handAt = throwingHand.anchoredPosition;
        yield return Animate(0.6f, t =>
        {
            cap.anchoredPosition = held + Vector2.up * (48f * t);
            throwingHand.anchoredPosition = handAt + Vector2.up * (48f * t);
        });
        Vector2 release = cap.anchoredPosition;
        var flightEnd = new Vector2(290, 162);
        StartCoroutine(TypeIntro(skyText, skyLines));
        yield return Animate(3.2f, t =>
        {
            cap.anchoredPosition = Vector2.Lerp(release, flightEnd, t)
                + Vector2.up * (Mathf.Sin(t * Mathf.PI) * 65f);
            cap.localScale = Vector3.one * Mathf.Lerp(1f, 0.20f, t);
            cap.localRotation = Quaternion.Euler(0, 0, -140f * t);
            throwingHand.anchoredPosition = Vector2.Lerp(handAt + Vector2.up * 48f, handAt, t);
        });

        cap.SetAsLastSibling();
        yield return Animate(0.62f, t =>
        {
            // Match the enlarged diamond to the board in the next shot.
            cap.anchoredPosition = Vector2.Lerp(flightEnd, new Vector2(0, -47), t);
            cap.localScale = Vector3.one * Mathf.Lerp(0.20f, 3.6f, t);
            cap.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-140f, 0f, t));
        });
        directions.gameObject.SetActive(true);
        graduation.gameObject.SetActive(false);
        yield return WalkAcrossCap();

        airport.gameObject.SetActive(true);
        directions.gameObject.SetActive(false);
        PlayIntroAudio(airportAmbience);
        StartCoroutine(TypeIntro(floorText, floorLines));
        Vector2 bagAt = suitcase.anchoredPosition;
        Vector2 leftAt = leftShoe.anchoredPosition;
        Vector2 rightAt = rightShoe.anchoredPosition;
        yield return Animate(5.3f, t =>
        {
            float stride = Mathf.Sin(t * Mathf.PI * 12f);
            leftShoe.anchoredPosition = leftAt + Vector2.up * (stride * 33f);
            rightShoe.anchoredPosition = rightAt - Vector2.up * (stride * 33f);
            suitcase.anchoredPosition = Vector2.Lerp(bagAt, new Vector2(254, -12), t)
                + Vector2.up * (Mathf.Abs(stride) * 3f);
            suitcase.localScale = Vector3.one * Mathf.Lerp(1f, 0.74f, t);
        });
        RectTransform bagArt = suitcase;
        Vector2 bagEnd = bagArt.anchoredPosition;
        yield return Animate(0.8f, t =>
        {
            airport.anchoredPosition = Vector2.down * (70f * t);
            bagArt.anchoredPosition = Vector2.Lerp(bagEnd, mirrorFrame.anchoredPosition + Vector2.up * 70f, t);
            bagArt.localScale = Vector3.Lerp(Vector3.one * 0.74f, new Vector3(5.32f, 4.62f, 1f), t);
        });

        hallway.gameObject.SetActive(true);
        airport.gameObject.SetActive(false);
        PlayIntroAudio(hallwayAmbience);
        StartCoroutine(TypeIntro(mirrorText, mirrorLines));
        Vector2 tieAt = tie.anchoredPosition;
        Quaternion tieRotation = tie.localRotation;
        yield return Animate(1.25f, t =>
        {
            tie.anchoredPosition = tieAt + Vector2.down * (22f * (1f - t));
            tie.localRotation = Quaternion.Slerp(tieRotation, Quaternion.identity, t);
        });
        yield return new WaitForSecondsRealtime(2.65f);
        Vector2 reachAt = reachingHand.anchoredPosition;
        Vector2 keyAt = keys.anchoredPosition;
        yield return Animate(0.7f, t => reachingHand.anchoredPosition = Vector2.Lerp(reachAt, keyAt + new Vector2(-59f, -5f), t));
        Vector2 grasp = reachingHand.anchoredPosition;
        yield return Animate(0.55f, t =>
        {
            reachingHand.anchoredPosition = Vector2.Lerp(grasp, reachAt, t);
            keys.anchoredPosition = keyAt + reachingHand.anchoredPosition - grasp;
        });
        Vector2 doorAt = introDoor.anchoredPosition;
        yield return Animate(0.85f, t =>
        {
            introDoor.localScale = new Vector3(Mathf.Lerp(1f, 0.07f, t), 1f, 1f);
            introDoor.anchoredPosition = doorAt + Vector2.right * (introDoor.rect.width * 0.465f * t);
        });
        if (introAudio != null)
            introAudio.Stop();

        menu.gameObject.SetActive(true);
        yield return Animate(0.8f, progress =>
        {
            shot.anchoredPosition = new Vector2(Frame.x * progress, 0);
            menu.anchoredPosition = new Vector2(Frame.x * (progress - 1), 0);
        });
        shot.gameObject.SetActive(false);
        menuInput.interactable = true;
    }

    private IEnumerator WalkAcrossCap()
    {
        Vector2 walkerStart = capWalker.anchoredPosition;
        Vector2 bagStart = capBag.anchoredPosition;
        Vector2 leftStart = capLeftLeg.anchoredPosition;
        Vector2 rightStart = capRightLeg.anchoredPosition;
        const float duration = 2f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float progress = elapsed / duration;
            float step = Mathf.Sin(progress * Mathf.PI * 8f);
            Vector2 travel = Vector2.up * (178f * progress);
            capWalker.anchoredPosition = walkerStart + travel + new Vector2(step * 2f, 0f);
            capLeftLeg.anchoredPosition = leftStart + Vector2.up * (step * 9f);
            capRightLeg.anchoredPosition = rightStart - Vector2.up * (step * 9f);
            capBag.anchoredPosition = bagStart + travel - Vector2.up * (Mathf.Abs(step) * 3f);
            yield return null;
        }
    }

    private void PlayIntroAudio(AudioClip clip)
    {
        if (introAudio == null)
            return;
        introAudio.Stop();
        introAudio.clip = clip;
        if (clip != null)
            introAudio.Play();
    }

    private static string[] HideIntroText(Text[] labels)
    {
        var lines = new string[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            lines[i] = labels[i].text;
            labels[i].text = "";
        }
        return lines;
    }

    private static IEnumerator TypeIntro(Text[] labels, string[] lines)
    {
        var letterDelay = new WaitForSecondsRealtime(0.044f);
        var lineDelay = new WaitForSecondsRealtime(0.10f);
        for (int i = 0; i < labels.Length; i++)
        {
            for (int length = 1; length <= lines[i].Length; length++)
            {
                labels[i].text = lines[i].Substring(0, length);
                yield return letterDelay;
            }
            yield return lineDelay;
        }
    }

    private IEnumerator EnterDay()
    {
        // Anchor the right edge of the leaf at the hinge while it swings away from the light.
        float hingeX = leaf.anchoredPosition.x + leaf.rect.width / 2;
        yield return Animate(0.85f, progress =>
        {
            leaf.localScale = new Vector3(Mathf.Lerp(1f, 0.08f, progress), 1f, 1f);
            leaf.anchoredPosition = new Vector2(hingeX - leaf.rect.width / 2 * leaf.localScale.x, -2);
        });

        Vector3 lightCenter = stage.InverseTransformPoint(light.position);
        flash.gameObject.SetActive(true);
        yield return Animate(0.56f, progress =>
        {
            flash.anchoredPosition = Vector2.Lerp(lightCenter, Vector2.zero, progress);
            flash.sizeDelta = Vector2.Lerp(light.sizeDelta, Frame, progress);
        });
        menu.gameObject.SetActive(false);
        yield return new WaitForSecondsRealtime(0.18f);
        SceneManager.LoadScene("Alarm");
    }

    private void OnValidate()
    {
        if (alarmSpawns != null && alarmSpawns.Length > 0)
            return;
        if (alarmPositions == null || alarmPositions.Length == 0)
            return;
        Vector2 baseSize = alarm != null ? ((RectTransform)alarm.transform).sizeDelta : alarmBaseSize;
        alarmSpawns = new AlarmSpawn[alarmPositions.Length];
        for (int i = 0; i < alarmPositions.Length; i++)
            alarmSpawns[i] = new AlarmSpawn { point = alarmPositions[i], size = baseSize };
    }

    private AlarmSpawn[] GetAlarmSpawns()
    {
        if (alarmSpawnCache != null)
            return alarmSpawnCache;
        var result = new List<AlarmSpawn>();
        if (alarmSpawns != null)
            foreach (var spawn in alarmSpawns)
                if (spawn != null && spawn.point != null)
                    result.Add(spawn);
        if (result.Count == 0 && alarmPositions != null)
            foreach (var point in alarmPositions)
                if (point != null)
                    result.Add(new AlarmSpawn { point = point, size = alarmBaseSize });
        alarmSpawnCache = result.ToArray();
        return alarmSpawnCache;
    }

    private void PlaceAlarm(AlarmSpawn spawn, RectTransform target)
    {
        RectTransform parent = target.parent as RectTransform;
        target.anchoredPosition = parent != null
            ? (Vector2)parent.InverseTransformPoint(spawn.point.position)
            : spawn.point.anchoredPosition;
        float sx = alarmBaseSize.x > 0f ? spawn.size.x / alarmBaseSize.x : 1f;
        float sy = alarmBaseSize.y > 0f ? spawn.size.y / alarmBaseSize.y : 1f;
        target.localScale = new Vector3(sx, sy, 1f);
    }

    private IEnumerator AlarmGame()
    {
        const float roundSeconds = 12f;
        const float moveSeconds = 1.65f;
        var target = (RectTransform)alarm.transform;
        alarmBaseSize = target.sizeDelta;
        var spawns = GetAlarmSpawns();
        if (spawns.Length == 0)
            Debug.LogWarning("Alarm Controller：没有配置出现位置，闹钟会留在原地。");
        var clip = alarmSound == null ? BuildTone("Temporary alarm", 880, 0.7f, true) : null;
        speaker.clip = alarmSound ?? clip;
        speaker.loop = true;
        timer.text = "12";
        yield return new WaitForSecondsRealtime(1.2f);
        hint.gameObject.SetActive(false);
        alarm.gameObject.SetActive(true);
        speaker.Play();

        int slot = spawns.Length > 0 ? UnityEngine.Random.Range(0, spawns.Length) : -1;
        int score = 0;
        float end = Time.unscaledTime + roundSeconds;
        float moveAt = Time.unscaledTime + moveSeconds;
        if (slot >= 0)
            PlaceAlarm(spawns[slot], target);
        float nextRingAt = 0f;
        void MoveAlarm()
        {
            if (spawns.Length > 1)
                slot = (slot + UnityEngine.Random.Range(1, spawns.Length)) % spawns.Length;
            if (slot >= 0)
                PlaceAlarm(spawns[slot], target);
            moveAt = Time.unscaledTime + moveSeconds;
            nextRingAt = 0f;
            alarm.gameObject.SetActive(true);
            speaker.Stop();
            speaker.Play();
        }

        alarm.onClick.AddListener(() =>
        {
            if (Time.unscaledTime >= end)
                return;
            hits.text = "命中 " + ++score;
            speaker.Stop();
            alarm.gameObject.SetActive(false);
            nextRingAt = Time.unscaledTime + 0.24f;
        });

        while (Time.unscaledTime < end)
        {
            timer.text = Mathf.CeilToInt(end - Time.unscaledTime).ToString();
            float relocateAt = nextRingAt > 0f ? nextRingAt : moveAt;
            if (Time.unscaledTime >= relocateAt)
                MoveAlarm();
            yield return null;
        }

        speaker.Stop();
        alarm.gameObject.SetActive(false);
        alarm.onClick.RemoveAllListeners();
        alarmRoom.SetActive(false);
        if (clip != null)
            Destroy(clip);
        ShowAlarmResult(score);
    }

    private void ShowAlarmResult(int score)
    {
        int stars = score >= 10 ? 3 : score >= 5 ? 2 : score > 0 ? 1 : 0;
        string comment = stars == 3 ? "今天赶在铃声前面了。" :
            stars == 2 ? "再响一声，她也得起来。" : "她想再闭一会儿眼睛。";

        alarmStars.text = new string('★', stars) + new string('☆', 3 - stars);
        alarmCount.text = "命中 " + score;
        alarmComment.text = comment;
        alarmResult.SetActive(true);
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

    internal static AudioClip BuildTone(string name, int frequency, float duration, bool alarm)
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

    private static IEnumerator Animate(float duration, Action<float> draw)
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

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
