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
    [Tooltip("点击闹钟关闭时的反馈音（留空则只有响铃停止）")]
    [SerializeField] private AudioClip alarmClickSound;
    [Tooltip("第一个闹钟的出现间隔（秒），随后逐渐缩短到下方的最小间隔，默认 0.7 秒")]
    [SerializeField, Min(0.1f)] private float alarmSpawnInterval = 0.7f;
    [Tooltip("后期最快的出现间隔（秒），默认 0.45 秒；必须不大于起始间隔")]
    [SerializeField, Min(0.1f)] private float alarmSpawnIntervalMin = 0.45f;
    [Tooltip("关卡时长（秒）：timer 从此值倒计时到 0，归零立即结算。默认 15 秒，可改成 20/30 测试")]
    [SerializeField, Min(1f)] private float alarmRoundSeconds = 15f;

    [Header("星级结算音效槽位 (分别对应 0/1/2/3 星，可手动区分)")]
    [SerializeField] private AudioClip star3Sound, star2Sound, star1Sound, star0Sound;
    [SerializeField, Range(0f, 1f)] private float starSoundVolume = 1f;

    [Header("星级标准 (按点击次数；从高到低填，达到即给对应星)")]
    [Tooltip("拿到 3 星所需的最少点击次数；0 = 关闭 3 星档。15 秒约生成 37 个，默认 31")]
    [SerializeField, Min(0)] private int stars3Clicks = 31;
    [Tooltip("拿到 2 星所需的最少点击次数；0 = 关闭 2 星档；应小于 3 星阈值")]
    [SerializeField, Min(0)] private int stars2Clicks = 27;
    [Tooltip("拿到 1 星所需的最少点击次数；0 = 关闭 1 星档；应小于 2 星阈值")]
    [SerializeField, Min(0)] private int stars1Clicks = 22;

    [Header("开场对话 (可在 Inspector 调整)")]
    [Tooltip("开场每字间隔（秒）；越大越慢，默认 0.055 ≈ 18 字/秒。每句打完点击 play_button 才进入下一句，打字中点一下可补全当前句")]
    [SerializeField, Min(0.01f)] private float morningCharDelay = 0.055f;

    private bool morningClickPending;
    private bool morningAdvancePending;
    private int morningLineIndex;
    private string[] morningDialogue;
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

    private void Update()
    {
        if (morning == null || !morning.activeSelf || next == null || next.interactable)
            return;
        bool pressed = Input.GetMouseButtonDown(0);
        if (!pressed && Input.touchCount > 0)
            pressed = Input.GetTouch(0).phase == TouchPhase.Began;
        if (pressed)
            morningClickPending = true;
    }

    private IEnumerator PlayMorningDialogue()
    {
        const string instruction = "在还能赖床的时间里，点击闹钟将它关闭吧！";
        morningDialogue = new[] { line.text, instruction };
        morningClickPending = false;
        morningAdvancePending = false;
        var characterDelay = new WaitForSecondsRealtime(morningCharDelay);
        for (int i = 0; i < morningDialogue.Length; i++)
        {
            morningLineIndex = i;
            string sentence = morningDialogue[i] ?? string.Empty;
            line.text = "";
            bool completedByClick = false;
            for (int length = 1; length <= sentence.Length; length++)
            {
                if (morningClickPending)
                {
                    line.text = sentence;
                    completedByClick = true;
                    break;
                }
                line.text = sentence.Substring(0, length);
                yield return characterDelay;
            }
            if (!completedByClick)
                line.text = sentence;
            morningClickPending = false;

            if (i < morningDialogue.Length - 1)
            {
                // 第一句打完：点亮 play_button，点击后才进入下一句
                next.interactable = true;
                morningAdvancePending = false;
                while (!morningAdvancePending)
                    yield return null;
                next.interactable = false;
            }
        }
        morningAdvancePending = false;
        morningClickPending = false;
        next.interactable = true;
    }

    public void MorningNext()
    {
        if (!next.interactable || !morning.activeSelf)
            return;

        // 还有下一句时只推进对白，不进入游戏；最后一句才切到闹钟玩法
        if (morningDialogue != null && morningLineIndex < morningDialogue.Length - 1)
        {
            morningAdvancePending = true;
            return;
        }

        morning.SetActive(false);
        alarmRoom.SetActive(true);
        StartCoroutine(AlarmGame());
    }

    private sealed class LiveAlarm
    {
        public GameObject gameObject;
        public AudioSource source;
        public float bornAt;
        public Quaternion restRotation;
        public int spawnIndex; // which spawn point this alarm occupies, so it can be freed
    }

    private IEnumerator AlarmGame()
    {
        var template = (RectTransform)alarm.transform;
        alarmBaseSize = template.sizeDelta;
        Transform parent = template.parent;
        var spawns = GetAlarmSpawns();
        if (spawns.Length == 0)
            Debug.LogWarning("Alarm Controller：没有配置出现位置，闹钟会留在原地。");

        var ringClip = alarmSound == null ? BuildTone("Temporary alarm", 880, 0.7f, true) : null;
        AudioClip ring = alarmSound ?? ringClip;
        var clickClip = alarmClickSound ?? BuildTone("Alarm click", 660, 0.12f, false);
        if (hint != null)
            hint.gameObject.SetActive(false);

        int score = 0;
        int total = spawns.Length;
        float roundEnd = Time.unscaledTime + Mathf.Max(1f, alarmRoundSeconds);
        hits.text = "0";
        timer.text = $"00 : {Mathf.CeilToInt(alarmRoundSeconds):00}";

        var live = new List<LiveAlarm>();
        var occupied = new bool[total];
        int next = 0;
        float lastSpawnAt = Time.unscaledTime - alarmSpawnInterval;
        const float shakeSeconds = 0.42f;
        const float shakeDegrees = 12f;

        void HitAlarm(GameObject target)
        {
            int index = live.FindIndex(a => a.gameObject == target);
            if (index < 0)
                return;
            LiveAlarm entry = live[index];
            live.RemoveAt(index);
            if (entry.spawnIndex >= 0 && entry.spawnIndex < occupied.Length)
                occupied[entry.spawnIndex] = false;
            if (entry.source != null)
                entry.source.Stop();
            hits.text = (++score).ToString();
            if (clickClip != null)
                speaker.PlayOneShot(clickClip, 1f);
            Destroy(target);
        }

        // Spawn a new alarm every interval for the whole timed round. Every spawn picks a
        // random currently-free point; clicking an alarm frees its point so new ones keep
        // coming until the countdown hits zero. The interval eases from alarmSpawnInterval
        // down to alarmSpawnIntervalMin during the first full pass, then holds at the min.
        float minInterval = Mathf.Min(alarmSpawnIntervalMin, alarmSpawnInterval);
        while (Time.unscaledTime < roundEnd)
        {
            int remaining = Mathf.CeilToInt(Mathf.Max(0f, roundEnd - Time.unscaledTime));
            timer.text = $"00 : {remaining:00}";

            float progress = total > 1 ? Mathf.Clamp01(next / (float)(total - 1)) : 0f;
            float interval = Mathf.Lerp(alarmSpawnInterval, minInterval, progress);
            if (total > 0 && Time.unscaledTime - lastSpawnAt >= interval)
            {
                var free = new List<int>();
                for (int i = 0; i < total; i++)
                    if (!occupied[i])
                        free.Add(i);

                if (free.Count > 0)
                {
                    int spawnIndex = free[UnityEngine.Random.Range(0, free.Count)];
                    occupied[spawnIndex] = true;
                    AlarmSpawn spawn = spawns[spawnIndex];
                    GameObject go = Instantiate(alarm.gameObject, parent);
                    go.name = "Alarm clock (spawned)";
                    RectTransform rt = (RectTransform)go.transform;
                    PlaceAlarm(spawn, rt);
                    go.SetActive(true);

                    AudioSource source = go.AddComponent<AudioSource>();
                    source.clip = ring;
                    source.loop = true;
                    source.playOnAwake = false;
                    source.Play();

                    go.GetComponent<Button>().onClick.AddListener(() => HitAlarm(go));
                    live.Add(new LiveAlarm
                    {
                        gameObject = go,
                        source = source,
                        bornAt = Time.unscaledTime,
                        restRotation = rt.localRotation,
                        spawnIndex = spawnIndex
                    });
                    next++;
                    lastSpawnAt = Time.unscaledTime;
                }
            }

            float now = Time.unscaledTime;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                LiveAlarm entry = live[i];
                if (entry.gameObject == null)
                {
                    if (entry.spawnIndex >= 0 && entry.spawnIndex < occupied.Length)
                        occupied[entry.spawnIndex] = false;
                    live.RemoveAt(i);
                    continue;
                }
                float shakeProgress = (now - entry.bornAt) / shakeSeconds;
                if (shakeProgress >= 1f)
                {
                    ((RectTransform)entry.gameObject.transform).localRotation = entry.restRotation;
                    continue;
                }
                float angle = Mathf.Sin(shakeProgress * 4f * Mathf.PI) * shakeDegrees;
                ((RectTransform)entry.gameObject.transform).localRotation =
                    entry.restRotation * Quaternion.Euler(0f, 0f, angle);
            }
            yield return null;
        }

        timer.text = "00 : 00";
        foreach (LiveAlarm entry in live)
        {
            if (entry.spawnIndex >= 0 && entry.spawnIndex < occupied.Length)
                occupied[entry.spawnIndex] = false;
            if (entry.source != null)
                entry.source.Stop();
            if (entry.gameObject != null)
                Destroy(entry.gameObject);
        }
        live.Clear();
        speaker.Stop();
        if (ringClip != null)
            Destroy(ringClip);
        if (alarmClickSound == null && clickClip != null)
            Destroy(clickClip);

        // Star rating = absolute click count, three thresholds editable in the Inspector.
        int stars = StarsFromCount(score, stars3Clicks, stars2Clicks, stars1Clicks);
        RaccoonGameState.AlarmStars = stars;
        AudioClip starCue = StarClip(stars, star3Sound, star2Sound, star1Sound, star0Sound);
        if (starCue != null)
            speaker.PlayOneShot(starCue, starSoundVolume);
        Sprite result = resultSprites != null && stars < resultSprites.Length ? resultSprites[stars] : null;
        if (result == null)
            result = LoadDayResultSprite("alarm", "alarm_end", stars);
        if (result == null)
            Debug.LogWarning($"Alarm: missing result sprite for {stars} stars.", this);

        resultImage.sprite = result;
        resultImage.enabled = result != null;
        alarmResult.SetActive(true);
    }

    public void ContinueAfterAlarm() => SceneManager.LoadScene(RaccoonGameState.IsDayTwoScene ? "Breakfast day2" : "Breakfast");
}
