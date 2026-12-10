using System;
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
    [SerializeField] private Text line, hits, timer, hint, alarmStars, alarmCount, alarmComment;
    [SerializeField] private Button next, alarm, alarmContinue;
    [SerializeField, HideInInspector] private RectTransform[] alarmPositions;
    [SerializeField] private AlarmSpawn[] alarmSpawns;
    [SerializeField] private AudioSource speaker;
    [SerializeField] private AudioClip alarmSound;
    private AlarmSpawn[] alarmSpawnCache;
    private Vector2 alarmBaseSize = new Vector2(62f, 52f);
    private bool alarmFinished;

    private void Start()
    {
        ApplyPixelFont(systemChineseLabels);
        alarmRoom.SetActive(false);
        alarmResult.SetActive(false);
        morning.SetActive(true);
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

    public void StartAlarm()
    {
        morning.SetActive(false);
        alarmRoom.SetActive(true);
        StartCoroutine(AlarmGame());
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

    private static void LoadBreakfast() => SceneManager.LoadScene("Breakfast");
}
