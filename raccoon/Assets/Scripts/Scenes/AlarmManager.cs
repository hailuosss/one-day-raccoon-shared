using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class AlarmManager : RaccoonScene
{
    [System.Serializable]
    private sealed class AlarmSpawn
    {
        public RectTransform point;
        public Vector2 size = new Vector2(62f, 52f);
    }

    [SerializeField] private Text[] systemChineseLabels;
    [SerializeField] private GameObject morning, alarmRoom, alarmResult;
    [SerializeField] private Text line, hits, timer, hint;
    [SerializeField] private Button next, alarm;
    [SerializeField] private Image resultImage;
    [SerializeField] private Sprite[] resultSprites;
    [SerializeField, HideInInspector] private RectTransform[] alarmPositions;
    [SerializeField] private AlarmSpawn[] alarmSpawns;
    [SerializeField] private AudioSource speaker;
    [SerializeField] private AudioClip alarmSound;
    private AlarmSpawn[] alarmSpawnCache;
    private Vector2 alarmBaseSize = new Vector2(62f, 52f);

    private void Start()
    {
        RaccoonGameState.ResetStageRatings();
        ApplyPixelFont(systemChineseLabels);
        alarmRoom.SetActive(false);
        alarmResult.SetActive(false);
        morning.SetActive(true);
        next.interactable = false;
        StartCoroutine(PlayMorningDialogue());
        StartConfiguredSounds();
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
        target.sizeDelta = spawn.size;
    }

    private IEnumerator PlayMorningDialogue()
    {
        const string instruction = "在还能赖床的时间里，点击闹钟将它关闭吧！";
        string[] dialogue = { line.text, instruction };
        var characterDelay = new WaitForSecondsRealtime(0.065f);
        foreach (string sentence in dialogue)
        {
            for (int length = 1; length <= sentence.Length; length++)
            {
                line.text = sentence.Substring(0, length);
                if (length < sentence.Length)
                    yield return characterDelay;
            }
            if (sentence != instruction)
                yield return new WaitForSecondsRealtime(0.5f);
        }
        next.interactable = true;
    }

    public void MorningNext()
    {
        if (!next.interactable || !morning.activeSelf)
            return;

        morning.SetActive(false);
        alarmRoom.SetActive(true);
        StartCoroutine(AlarmGame());
    }

    private IEnumerator AlarmGame()
    {
        const int alarmCount = 15;
        var target = (RectTransform)alarm.transform;
        alarmBaseSize = target.sizeDelta;
        var spawns = GetAlarmSpawns();
        if (spawns.Length == 0)
            Debug.LogWarning("Alarm Controller：没有配置出现位置，闹钟会留在原地。");

        var clip = alarmSound == null ? BuildTone("Temporary alarm", 880, 0.7f, true) : null;
        speaker.clip = alarmSound ?? clip;
        speaker.loop = true;
        if (hint != null)
            hint.gameObject.SetActive(false);

        int score = 0;
        hits.text = "0";
        float startedAt = Time.unscaledTime;
        float deadline = startedAt;

        void HitAlarm()
        {
            if (!alarm.gameObject.activeSelf || Time.unscaledTime >= deadline)
                return;

            hits.text = (++score).ToString();
            alarm.gameObject.SetActive(false);
            speaker.Stop();
        }

        alarm.onClick.AddListener(HitAlarm);
        for (int shown = 0; shown < alarmCount; shown++)
        {
            deadline = startedAt + shown + 1;
            timer.text = $"00 : {alarmCount - shown:00}";
            if (spawns.Length > 0)
            {
                int index = shown % spawns.Length;
                int limit = spawns.Length;
                // The last point in the previous pass is still at the end of the array.
                if (shown > 0 && index == 0 && limit > 1)
                    limit--;

                int chosen = UnityEngine.Random.Range(index, limit);
                AlarmSpawn spawn = spawns[chosen];
                spawns[chosen] = spawns[index];
                spawns[index] = spawn;
                PlaceAlarm(spawn, target);
            }

            alarm.gameObject.SetActive(true);
            speaker.Stop();
            speaker.Play();

            const float shakeSeconds = 0.42f;
            const float shakeDegrees = 12f;
            Quaternion restRotation = target.localRotation;
            float shakeStartedAt = Time.unscaledTime;
            while (alarm.gameObject.activeSelf && Time.unscaledTime < deadline)
            {
                float progress = (Time.unscaledTime - shakeStartedAt) / shakeSeconds;
                if (progress >= 1f)
                    break;

                float angle = Mathf.Sin(progress * 4f * Mathf.PI) * shakeDegrees;
                target.localRotation = restRotation * Quaternion.Euler(0f, 0f, angle);
                yield return null;
            }

            target.localRotation = restRotation;
            while (Time.unscaledTime < deadline)
                yield return null;
        }

        timer.text = "00 : 00";
        alarm.onClick.RemoveListener(HitAlarm);
        alarm.gameObject.SetActive(false);
        speaker.Stop();
        if (clip != null)
        {
            speaker.clip = null;
            Destroy(clip);
        }

        int stars = score >= 12 ? 3 : score >= 8 ? 2 : score >= 5 ? 1 : 0;
        RaccoonGameState.AlarmStars = stars;
        Sprite result = resultSprites != null && stars < resultSprites.Length ? resultSprites[stars] : null;
        if (result == null)
            result = Resources.Load<Sprite>($"alarm/alarm_end_{stars}star");
        if (result == null)
            Debug.LogWarning($"Alarm: missing result sprite for {stars} stars.", this);

        resultImage.sprite = result;
        resultImage.enabled = result != null;
        alarmResult.SetActive(true);
    }

    public void ContinueAfterAlarm() => SceneManager.LoadScene("Breakfast");
}
