using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class BreakfastManager : RaccoonScene
{
    [SerializeField] private Text[] systemChineseLabels;
    [SerializeField] private GameObject blackout, kitchen, breakfastResult, invitation;
    [SerializeField] private RectTransform toast;
    [SerializeField] private Image character, feedback;
    [SerializeField] private Sprite mouthPose, missPose, perfectFeedback, earlyFeedback, lateFeedback;
    [SerializeField] private Sprite[] eatPoses;
    [SerializeField] private Text cue, introDialogue, hitCounter, countdown;
    [SerializeField] private Image resultImage;
    [SerializeField] private Sprite[] resultSprites;
    [SerializeField] private Button introPlay;
    [SerializeField] private GameObject phoneDesktop, phoneChat;
    [SerializeField] private Image newChat;
    [SerializeField] private Button newChatButton;
    [SerializeField] private Text replyText;
    [SerializeField] private Image sendImage;
    [SerializeField] private GameObject sentMessage;
    [SerializeField] private Button chatPlay;
    [SerializeField] private AudioClip messageSound;
    [SerializeField] private GameObject[] incomingMessages;
    [SerializeField] private AudioSource transitionAudio, music, effects;
    [SerializeField] private AudioClip toasterSound, breakfastMusic, biteSound, missSound;
    private AudioSource messageAudio;
    private AudioClip generatedMessageSound;
    private Coroutine notificationAnimation;
    private bool replyStarted;

    private void Start()
    {
        ApplyPixelFont(systemChineseLabels);
        kitchen.SetActive(false);
        breakfastResult.SetActive(false);
        blackout.SetActive(true);
        invitation.SetActive(false);
        phoneDesktop.SetActive(true);
        phoneChat.SetActive(false);
        sentMessage.SetActive(false);
        chatPlay.interactable = false;
        introPlay.interactable = false;
        StartCoroutine(PlayIntro());
    }

    public void ContinueAfterBreakfast()
    {
        breakfastResult.SetActive(false);
        feedback.enabled = false;
        kitchen.SetActive(false);
        if (cue != null)
            cue.gameObject.SetActive(false);
        invitation.SetActive(true);
        notificationAnimation = StartCoroutine(ShowInvitationNotification());
    }

    private IEnumerator ShowInvitationNotification()
    {
        newChat.gameObject.SetActive(false);
        yield return new WaitForSecondsRealtime(0.7f);

        RectTransform rect = newChat.rectTransform;
        Vector2 destination = rect.anchoredPosition;
        Vector2 origin = destination + Vector2.down * 60f;
        Color color = newChat.color;
        rect.anchoredPosition = origin;
        newChat.color = new Color(color.r, color.g, color.b, 0f);
        newChatButton.interactable = false;
        newChat.gameObject.SetActive(true);
        PlayMessageSound();

        yield return Animate(0.3f, progress =>
        {
            rect.anchoredPosition = Vector2.LerpUnclamped(origin, destination, progress);
            newChat.color = new Color(color.r, color.g, color.b, progress);
        });
        newChatButton.interactable = true;
    }

    public void OpenBreakfastChat()
    {
        if (!phoneDesktop.activeInHierarchy || phoneChat.activeSelf)
            return;

        if (notificationAnimation != null)
        {
            StopCoroutine(notificationAnimation);
            notificationAnimation = null;
        }
        phoneDesktop.SetActive(false);
        phoneChat.SetActive(true);
        StartCoroutine(ShowIncomingMessages());
    }

    public void TypeChatReply()
    {
        if (replyStarted || !phoneChat.activeInHierarchy)
            return;

        replyStarted = true;
        StartCoroutine(PlayChatReply());
    }

    private IEnumerator PlayChatReply()
    {
        const string reply = "好，等我有空就去";
        var delay = new WaitForSecondsRealtime(0.045f);
        replyText.color = Color.black;
        for (int length = 1; length <= reply.Length; length++)
        {
            replyText.text = reply.Substring(0, length);
            if (length == 1)
            {
                Color color = sendImage.color;
                color.a = 1f;
                sendImage.color = color;
            }
            if (length < reply.Length)
                yield return delay;
        }

        yield return new WaitForSecondsRealtime(0.7f);
        replyText.text = "";
        Color sendColor = sendImage.color;
        sendColor.a = 0.5f;
        sendImage.color = sendColor;
        yield return PopMessage(sentMessage);
        chatPlay.interactable = true;
    }

    private IEnumerator ShowIncomingMessages()
    {
        var delay = new WaitForSecondsRealtime(0.65f);
        foreach (GameObject message in incomingMessages)
        {
            yield return delay;
            yield return PopMessage(message);
        }
    }

    private IEnumerator PopMessage(GameObject message)
    {
        Transform bubble = message.transform;
        Vector3 fullScale = bubble.localScale;
        bubble.localScale = fullScale * 0.8f;
        message.SetActive(true);
        PlayMessageSound();
        yield return Animate(0.15f, progress =>
            bubble.localScale = fullScale * Mathf.LerpUnclamped(0.8f, 1f, progress));
    }

    public void ContinueToStreetRun()
    {
        if (!chatPlay.interactable || !phoneChat.activeInHierarchy)
            return;

        chatPlay.interactable = false;
        SceneManager.LoadScene("StreetRun");
    }

    private void PlayMessageSound()
    {
        if (messageAudio == null)
        {
            messageAudio = gameObject.AddComponent<AudioSource>();
            messageAudio.playOnAwake = false;
        }
        if (messageSound == null && generatedMessageSound == null)
            generatedMessageSound = BuildTone("Message notification", 1250, 0.2f, false);

        messageAudio.PlayOneShot(messageSound ?? generatedMessageSound, 0.75f);
    }

    private void OnDestroy()
    {
        if (generatedMessageSound != null)
            Destroy(generatedMessageSound);
    }

    private IEnumerator PlayIntro()
    {
        var ding = toasterSound == null ? BuildTone("Temporary toaster ding", 1320, 0.43f, false) : null;
        transitionAudio.PlayOneShot(toasterSound ?? ding, 0.65f);
        string[] sentences =
        {
            "因为起不来床，已经连续几天吃面包了，好绝望...",
            "在吐司正巧到达你的嘴里的瞬间，按下空格吃掉它吧！"
        };

        var characterDelay = new WaitForSecondsRealtime(0.045f);
        for (int i = 0; i < sentences.Length; i++)
        {
            string sentence = sentences[i];
            for (int length = 1; length <= sentence.Length; length++)
            {
                introDialogue.text = sentence.Substring(0, length);
                if (length < sentence.Length)
                    yield return characterDelay;
            }
            if (i == 0)
                yield return new WaitForSecondsRealtime(0.5f);
        }

        if (ding != null)
            Destroy(ding);
        introPlay.interactable = true;
    }

    public void StartRhythmGame()
    {
        if (!introPlay.interactable || !blackout.activeSelf)
            return;

        introPlay.interactable = false;
        introPlay.gameObject.SetActive(false);
        introDialogue.gameObject.SetActive(false);
        blackout.SetActive(false);
        kitchen.SetActive(true);
        StartCoroutine(PlayRhythmGame());
    }

    private IEnumerator PlayRhythmGame()
    {
        feedback.enabled = false;
        const float beat = 0.6f;
        const float flight = 0.44f;
        const float perfectWindow = 0.095f;
        int[] catchBeats = { 1, 5, 9, 12, 15, 17, 19, 21, 23, 25 };
        var track = breakfastMusic == null ? BreakfastTrack(catchBeats, beat) : null;
        var good = biteSound == null ? BuildTone("Bite", 1047, 0.18f, false) : null;
        var miss = missSound == null ? BuildTone("Miss", 240, 0.22f, false) : null;
        music.clip = breakfastMusic ?? track;
        const double firstLaunchDelay = 0.7;
        double start = AudioSettings.dspTime + firstLaunchDelay + flight - catchBeats[0] * beat;
        music.PlayScheduled(start);
        int perfect = 0;
        hitCounter.text = "0";
        Sprite defaultPose = character.sprite;
        Vector2 launchPosition = toast.anchoredPosition;
        // The toast is positioned in the scaled toaster's local coordinates.
        const float mouthHeight = 110f;
        float feedbackTime = beat * 0.85f;
        double roundEnd = start + catchBeats[catchBeats.Length - 1] * beat + perfectWindow + feedbackTime;
        StartCoroutine(UpdateCountdown(roundEnd));

        foreach (int beatIndex in catchBeats)
        {
            double catchAt = start + beatIndex * beat;
            while (AudioSettings.dspTime < catchAt - flight)
                yield return null;

            feedback.enabled = false;
            character.sprite = mouthPose;
            PositionToast(toast, launchPosition, mouthHeight, 0f, 0f);
            toast.gameObject.SetActive(true);
            if (cue != null)
                cue.text = "空格  ·  叼住吐司";

            Sprite rating;
            while (true)
            {
                float offset = (float)(AudioSettings.dspTime - catchAt);
                float height = mouthHeight + 8f * Mathf.Clamp01(offset / perfectWindow);
                PositionToast(toast, launchPosition, height, Mathf.Clamp01((offset + flight) / flight), 0f);
                if (offset > perfectWindow)
                {
                    rating = lateFeedback;
                    break;
                }
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    rating = offset < -perfectWindow ? earlyFeedback : perfectFeedback;
                    break;
                }
                yield return null;
            }

            bool caught = rating == perfectFeedback;
            if (caught)
                hitCounter.text = (++perfect).ToString();

            feedback.sprite = rating;
            feedback.enabled = true;
            effects.PlayOneShot(caught ? biteSound ?? good : missSound ?? miss, 0.65f);
            toast.gameObject.SetActive(!caught);
            character.sprite = caught ? eatPoses[0] : missPose;

            if (!caught && AudioSettings.dspTime < catchAt)
            {
                yield return null;
                while (AudioSettings.dspTime < catchAt)
                {
                    float rise = Mathf.Clamp01((float)((AudioSettings.dspTime - catchAt + flight) / flight));
                    PositionToast(toast, launchPosition, mouthHeight, rise, 0f);
                    yield return null;
                }
            }

            float spillHeight = Mathf.Max(mouthHeight, toast.anchoredPosition.y);
            double reactionAt = AudioSettings.dspTime;
            do
            {
                float progress = Mathf.Clamp01((float)(AudioSettings.dspTime - reactionAt) / feedbackTime);
                if (caught)
                {
                    int frame = Mathf.Min(Mathf.FloorToInt(progress * eatPoses.Length), eatPoses.Length - 1);
                    character.sprite = eatPoses[frame];
                }
                else
                    PositionToast(toast, launchPosition, spillHeight, 1f, 0.62f * progress);

                yield return null;
            } while (AudioSettings.dspTime < reactionAt + feedbackTime);

            character.sprite = defaultPose;
            toast.gameObject.SetActive(false);
        }
        while (AudioSettings.dspTime < roundEnd)
            yield return null;

        countdown.text = "00 : 00";
        music.Stop();
        Destroy(track);
        Destroy(good);
        Destroy(miss);
        ShowBreakfastResult(perfect);
    }

    private IEnumerator UpdateCountdown(double roundEnd)
    {
        int displayed = -1;
        while (displayed != 0)
        {
            int remaining = Mathf.Max(0, Mathf.CeilToInt((float)(roundEnd - AudioSettings.dspTime)));
            if (remaining != displayed)
            {
                countdown.text = $"00 : {remaining:00}";
                displayed = remaining;
            }
            yield return null;
        }
    }

    private static void PositionToast(RectTransform toast, Vector2 launchPosition, float mouthHeight, float rise, float offset)
    {
        float spill = Mathf.Max(0f, offset);
        toast.anchoredPosition = new Vector2(launchPosition.x + 840f * spill,
            Mathf.Lerp(launchPosition.y, mouthHeight, rise) + 130f * spill - 420f * spill * spill);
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

    private void ShowBreakfastResult(int perfect)
    {
        int stars = perfect >= 8 ? 3 : perfect >= 6 ? 2 : perfect >= 4 ? 1 : 0;
        RaccoonGameState.BreakfastStars = stars;
        Sprite result = resultSprites[stars];
        if (result == null)
            result = Resources.Load<Sprite>($"breakfast/brekfast_end_{stars}star");

        resultImage.sprite = result;
        resultImage.enabled = result != null;
        breakfastResult.SetActive(true);
    }
}
