using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class StreetRunManager : RaccoonScene
{
    [SerializeField] private Text[] labels;
    [SerializeField] private GameObject street, result, introPage;
    [SerializeField] private Text introDialogue;
    [SerializeField] private Button introPlay;
    [SerializeField] private RectTransform runner, standingArt, slidingArt, course, subwayEntrance;
    [SerializeField] private RectTransform[] obstacles;
    [SerializeField] private Text instructions, collisionCount, resultStars, resultCount, resultComment;
    [SerializeField] private AudioSource audioSource, musicSource;
    [SerializeField] private AudioClip doorSound, jumpSound, slideSound, bumpSound, music;
    [SerializeField, Min(1f)] private float speed = 310f;
    private readonly List<AudioClip> temporaryAudio = new();

    private void Start()
    {
        ApplyPixelFont(labels);
        street.SetActive(false);
        result.SetActive(false);
        introPage.SetActive(true);
        introPlay.interactable = false;
        StartCoroutine(PlayIntro());
    }

    private void OnDestroy()
    {
        foreach (AudioClip clip in temporaryAudio)
            Destroy(clip);
    }

    private AudioClip Cue(AudioClip clip, string name, int pitch, float duration)
    {
        if (clip != null)
            return clip;
        clip = RaccoonScene.BuildTone(name, pitch, duration, false);
        temporaryAudio.Add(clip);
        return clip;
    }

    private IEnumerator PlayIntro()
    {
        string[] sentences =
        {
            "这个破班，真的要上吗？！每天地铁通勤单程两小时的日子，什么时候是个头啊！",
            "长按→开始向地铁冲刺，遇到路障需要及时起跳↑或滑铲↓"
        };
        var delay = new WaitForSecondsRealtime(0.045f);
        for (int i = 0; i < sentences.Length; i++)
        {
            string sentence = sentences[i];
            for (int length = 1; length <= sentence.Length; length++)
            {
                introDialogue.text = sentence.Substring(0, length);
                if (length < sentence.Length)
                    yield return delay;
            }

            if (i == 0)
                yield return new WaitForSecondsRealtime(0.5f);
        }

        introPlay.interactable = true;
    }

    public void StartRun()
    {
        if (!introPage.activeSelf || !introPlay.interactable)
            return;

        introPlay.interactable = false;
        introPage.SetActive(false);
        street.SetActive(true);
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        audioSource.PlayOneShot(Cue(doorSound, "Door latch", 145, 0.26f));
        yield return new WaitForSecondsRealtime(0.34f);
        var jump = Cue(jumpSound, "Jump", 440, 0.13f);
        var slide = Cue(slideSound, "Slide", 230, 0.15f);
        var bump = Cue(bumpSound, "Collision", 110, 0.25f);
        musicSource.clip = music != null ? music : BuildRunBeat();
        musicSource.Play();
        Vector2 origin = runner.anchoredPosition;
        Vector2 courseOrigin = course.anchoredPosition;
        const float jumpDuration = 0.72f;
        const float slideDuration = 0.64f;
        float jumpLeft = 0f;
        float slideLeft = 0f;
        float distance = 0f;
        float elapsed = 0f;
        int collisions = 0;
        var touched = new bool[obstacles.Length];
        var feet = new Vector3[4];
        var hazard = new Vector3[4];
        while (subwayEntrance.anchoredPosition.x + courseOrigin.x - distance > origin.x)
        {
            float dt = Time.deltaTime;
            distance += speed * dt;
            elapsed += dt;
            course.anchoredPosition = courseOrigin + Vector2.left * distance;
            jumpLeft = Mathf.Max(0f, jumpLeft - dt);
            slideLeft = Mathf.Max(0f, slideLeft - dt);
            if (jumpLeft == 0f && slideLeft == 0f)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.UpArrow))
                {
                    jumpLeft = jumpDuration;
                    audioSource.PlayOneShot(jump, 0.45f);
                }
                else if (Input.GetKeyDown(KeyCode.DownArrow))
                {
                    slideLeft = slideDuration;
                    audioSource.PlayOneShot(slide, 0.45f);
                }
            }
            bool sliding = slideLeft > 0;
            float height = Mathf.Sin(jumpLeft / jumpDuration * Mathf.PI) * 125f;
            runner.anchoredPosition = origin + Vector2.up * height;
            standingArt.gameObject.SetActive(!sliding);
            slidingArt.gameObject.SetActive(sliding);
            standingArt.localRotation = Quaternion.Euler(0, 0, jumpLeft > 0f ? -8f : Mathf.Sin(elapsed * 23f) * 3f);
            (sliding ? slidingArt : standingArt).GetWorldCorners(feet);
            for (int i = 0; i < obstacles.Length; i++)
            {
                if (touched[i])
                    continue;
                obstacles[i].GetWorldCorners(hazard);
                if (feet[0].x >= hazard[2].x || feet[2].x <= hazard[0].x ||
                    feet[0].y >= hazard[2].y || feet[2].y <= hazard[0].y)
                    continue;
                touched[i] = true;
                collisionCount.text = "碰撞 " + ++collisions;
                audioSource.PlayOneShot(bump, 0.65f);
                obstacles[i].GetComponent<CanvasGroup>().alpha = 0.44f;
            }
            yield return null;
        }

        musicSource.Stop();
        runner.gameObject.SetActive(false);
        instructions.text = "地铁入口";
        yield return new WaitForSecondsRealtime(0.35f);
        street.SetActive(false);
        int stars = collisions == 0 ? 3 : collisions <= 2 ? 2 : collisions <= 4 ? 1 : 0;
        RaccoonGameState.StreetRunStars = stars;
        resultStars.text = new string('★', stars) + new string('☆', 3 - stars);
        resultCount.text = "碰撞 " + collisions;
        resultComment.text = collisions <= 2 ? "她赶在关门前跑进了站。" : "她扶着栏杆缓了一口气。";
        result.SetActive(true);
    }

    private AudioClip BuildRunBeat()
    {
        const int rate = 16000;
        const int beatSamples = 6400;
        var samples = new float[beatSamples * 8];
        for (int beat = 0; beat < 8; beat++)
        {
            float pitch = beat % 4 == 0 ? 95f : 156f;
            for (int i = 0; i < 1700; i++)
            {
                float t = i / (float)rate;
                samples[beat * beatSamples + i] = 0.16f * Mathf.Sin(2f * Mathf.PI * pitch * t) *
                    Mathf.Sin(Mathf.PI * i / 1700f);
            }
        }
        var clip = AudioClip.Create("Temporary commute beat", samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        temporaryAudio.Add(clip);
        return clip;
    }

    public void GoToPlatform() => SceneManager.LoadScene("SubwayPlatform");
}
