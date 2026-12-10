using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class OpeningManager : RaccoonScene
{
    [SerializeField] private Text[] systemChineseLabels;
    [SerializeField] private RectTransform stage;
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

    private void Start()
    {
        ApplyPixelFont(systemChineseLabels);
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

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
