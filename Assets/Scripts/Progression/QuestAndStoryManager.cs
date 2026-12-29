using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class QuestEntry
{
    public string id;
    public int progress;
    public int collectedMask;
    public bool completed;
}

[Serializable]
public sealed class QuestData
{
    public int chapterIndex;
    public int chapterProgress;
    public List<string> defeatedBosses = new List<string>();
    public List<QuestEntry> side = new List<QuestEntry>();
}

/// <summary>Six-chapter main story and five side quests.</summary>
[DisallowMultipleComponent]
public sealed class QuestAndStoryManager : MonoBehaviour
{
    public sealed class Chapter
    {
        public string Title;
        public string Objective;
        public string ChatWith;    // Completes by talking to this contact.
        public string Boss;        // Completes by defeating this boss.
        public int Target = 1;     // Otherwise: number of enemies to defeat.
        public int Money;
        public int Xp;
    }

    public sealed class SideQuest
    {
        public string Id;
        public string Title;
        public string Objective;
        public int Target;
        public int Money;
        public int Xp;
        public int Fame;
    }

    public static readonly Chapter[] Chapters =
    {
        new Chapter { Title = "Smoothies with Gwen", Objective = "Talk to Gwen", ChatWith = "gwen", Money = 15, Xp = 120 },
        new Chapter { Title = "Knights at Beacon Docks", Objective = "Defeat enemies", Target = 3, Money = 30, Xp = 200 },
        new Chapter { Title = "Plumber HQ", Objective = "Talk to Max for your blaster", ChatWith = "max", Money = 20, Xp = 150 },
        new Chapter { Title = "Psyphon in the Park", Objective = "Defeat Psyphon", Boss = "PSYPHON", Money = 50, Xp = 350 },
        new Chapter { Title = "SevenSeven's Alley", Objective = "Defeat SevenSeven", Boss = "SEVENSEVEN", Money = 60, Xp = 450 },
        new Chapter { Title = "Aggregor Unbound", Objective = "Defeat Ultimate Aggregor", Boss = "AGGREGOR", Money = 120, Xp = 900 }
    };

    public static readonly SideQuest[] SideQuests =
    {
        new SideQuest { Id = "smoothy", Title = "Spilled Shipment", Objective = "Recover smoothy crates", Target = 3, Money = 50, Xp = 100 },
        new SideQuest { Id = "kevin", Title = "Need for Nitro", Objective = "Find turbo parts", Target = 3, Money = 60, Xp = 100 },
        new SideQuest { Id = "julie", Title = "Scout Sweep", Objective = "Destroy scout bots", Target = 3, Money = 45, Xp = 120 },
        new SideQuest { Id = "baumann", Title = "Alley Trouble", Objective = "Stop alley thugs", Target = 4, Money = 40, Xp = 140, Fame = 15 },
        new SideQuest { Id = "jimmy", Title = "Hero Shots", Objective = "Transform at landmarks", Target = 3, Money = 55, Xp = 120, Fame = 50 }
    };

    [Tooltip("Transform within 10 m of each for Jimmy's quest.")]
    [SerializeField] private Vector3[] landmarks =
    {
        new Vector3(9f, 0f, -37f), new Vector3(0f, 0f, 18f), new Vector3(0f, 0f, 55f)
    };

    private readonly Dictionary<string, QuestEntry> entries = new Dictionary<string, QuestEntry>();
    private readonly Dictionary<GameObject, string> trackedEnemies = new Dictionary<GameObject, string>();
    private readonly HashSet<StoryBossAI> trackedBosses = new HashSet<StoryBossAI>();
    private readonly List<string> defeatedBosses = new List<string>();
    private readonly List<int> jimmyShots = new List<int>();

    private LevelSystem level;
    private RelationshipSystem bonds;
    private UltimatrixFormManager forms;
    private AlienAbilityController abilities;
    private int chapterIndex;
    private int chapterProgress;
    private float nextScan;

    public event Action<int> ChapterCompleted;       // (chapter number)
    public event Action<SideQuest> SideQuestCompleted;
    public event Action ProgressChanged;

    public IReadOnlyList<Vector3> Landmarks => landmarks;
    public IReadOnlyList<int> JimmyShots => jimmyShots;
    public bool StoryComplete => chapterIndex >= Chapters.Length;
    public Chapter CurrentChapter => StoryComplete ? null : Chapters[chapterIndex];
    public int ChapterNumber => Mathf.Min(chapterIndex + 1, Chapters.Length);
    public int ChapterProgress => chapterProgress;

    public bool HasVipDiscount => IsCompleted("smoothy");
    public bool HasNitro => IsCompleted("kevin");
    public bool HasShipAlly => IsCompleted("julie");
    public bool PlumberBlasterUnlocked => chapterIndex >= 3;
    public float BonusMaxHealth => IsCompleted("smoothy") ? 20f : 0f;
    public float BonusMaxEnergy => IsCompleted("julie") ? 25f : 0f;

    private void Awake()
    {
        Restore(null, null);
    }

    private void Start()
    {
        level = FindAnyObjectByType<LevelSystem>();
        bonds = FindAnyObjectByType<RelationshipSystem>();
        if (bonds != null) bonds.Chatted += OnChatted;
    }

    private void OnDestroy()
    {
        if (bonds != null) bonds.Chatted -= OnChatted;
        if (forms != null) forms.FormTransformedAudio -= OnTransformed;
        foreach (StoryBossAI boss in trackedBosses)
        {
            if (boss != null) boss.BossDefeated -= OnBossDefeated;
        }
    }

    public QuestEntry GetSide(string id)
    {
        return entries.TryGetValue(id, out QuestEntry entry) ? entry : null;
    }

    public bool IsCompleted(string id)
    {
        return entries.TryGetValue(id, out QuestEntry entry) && entry.completed;
    }

    public void ReportProgress(string id, int amount = 1)
    {
        QuestEntry entry = GetSide(id);
        SideQuest quest = Array.Find(SideQuests, q => q.Id == id);
        if (entry == null || quest == null || entry.completed || amount <= 0)
        {
            return;
        }

        entry.progress = Mathf.Min(quest.Target, entry.progress + amount);
        if (entry.progress >= quest.Target)
        {
            entry.completed = true;
            if (level != null)
            {
                level.AddMoney(quest.Money);
                level.AddXp(quest.Xp);
                level.AddFame(quest.Fame);
            }

            SideQuestCompleted?.Invoke(quest);
        }

        ProgressChanged?.Invoke();
    }

    /// <summary>For world pickups (crates, turbo parts). Each index counts once.</summary>
    public bool Collect(string id, int index)
    {
        QuestEntry entry = GetSide(id);
        if (entry == null || entry.completed || (entry.collectedMask & (1 << index)) != 0)
        {
            return false;
        }

        entry.collectedMask |= 1 << index;
        ReportProgress(id);
        return true;
    }

    public void ReportBossDefeated(string displayName)
    {
        string upper = displayName.ToUpperInvariant();
        foreach (Chapter chapter in Chapters)
        {
            if (chapter.Boss != null && upper.Contains(chapter.Boss) && !defeatedBosses.Contains(chapter.Boss))
            {
                defeatedBosses.Add(chapter.Boss);
            }
        }

        ResolveBossChapters();
    }

    private void OnChatted(string id, string line)
    {
        if (!StoryComplete && CurrentChapter.ChatWith == id)
        {
            CompleteChapter();
        }
    }

    private void OnBossDefeated(StoryBossAI boss)
    {
        if (level != null) level.AddXp(200);
        ReportBossDefeated(boss.DisplayName);
    }

    private void ResolveBossChapters()
    {
        while (!StoryComplete && CurrentChapter.Boss != null && defeatedBosses.Contains(CurrentChapter.Boss))
        {
            CompleteChapter();
        }
    }

    private void CompleteChapter()
    {
        Chapter done = CurrentChapter;
        int number = ChapterNumber;
        chapterIndex++;
        chapterProgress = 0;

        if (level != null)
        {
            level.AddMoney(done.Money);
            level.AddXp(done.Xp);
        }

        UnlockBlaster();
        ChapterCompleted?.Invoke(number);
        ProgressChanged?.Invoke();
        ResolveBossChapters();   // A boss beaten early counts once its chapter arrives.
    }

    private void UnlockBlaster()
    {
        if (PlumberBlasterUnlocked && abilities != null)
        {
            abilities.UnlockPlumberBlaster();
        }
    }

    private void OnTransformed(string id, bool ultimate)
    {
        if (forms == null || IsCompleted("jimmy"))
        {
            return;
        }

        for (int i = 0; i < landmarks.Length; i++)
        {
            Vector3 offset = forms.transform.position - landmarks[i];
            offset.y = 0f;
            if (offset.sqrMagnitude <= 100f && !jimmyShots.Contains(i))
            {
                jimmyShots.Add(i);
                ReportProgress("jimmy");
                return;
            }
        }
    }

    private void Update()
    {
        if (Time.time < nextScan)
        {
            return;
        }

        nextScan = Time.time + 0.25f;

        if (forms == null)
        {
            forms = FindAnyObjectByType<UltimatrixFormManager>();
            if (forms != null) forms.FormTransformedAudio += OnTransformed;
        }

        if (abilities == null)
        {
            abilities = FindAnyObjectByType<AlienAbilityController>();
            UnlockBlaster();
        }

        foreach (StoryBossAI boss in FindObjectsByType<StoryBossAI>(FindObjectsSortMode.None))
        {
            if (trackedBosses.Add(boss)) boss.BossDefeated += OnBossDefeated;
        }

        TrackEnemies();
    }

    private void TrackEnemies()
    {
        GameObject[] found;
        try
        {
            found = GameObject.FindGameObjectsWithTag("Enemy");
        }
        catch (UnityException)
        {
            return;
        }

        foreach (GameObject enemy in found)
        {
            if (!trackedEnemies.ContainsKey(enemy) && enemy.GetComponent<StoryBossAI>() == null &&
                enemy.GetComponent<RexEventAndAllyAI>() == null &&
                enemy.GetComponent<IHealthBarSource>() is IHealthBarSource source && source.HealthNormalized > 0f)
            {
                trackedEnemies.Add(enemy, enemy.name.ToUpperInvariant());
            }
        }

        List<GameObject> fallen = new List<GameObject>();
        foreach (GameObject enemy in trackedEnemies.Keys)
        {
            if (enemy == null || enemy.GetComponent<IHealthBarSource>().HealthNormalized <= 0f)
            {
                fallen.Add(enemy);
            }
        }

        foreach (GameObject enemy in fallen)
        {
            string enemyName = trackedEnemies[enemy];
            trackedEnemies.Remove(enemy);
            OnEnemyDefeated(enemyName);
        }
    }

    private void OnEnemyDefeated(string enemyName)
    {
        if (level != null) level.AddXp(40);
        if (enemyName.Contains("SCOUT")) ReportProgress("julie");
        if (enemyName.Contains("THUG")) ReportProgress("baumann");

        Chapter chapter = CurrentChapter;
        if (chapter != null && chapter.Boss == null && chapter.ChatWith == null)
        {
            chapterProgress++;
            if (chapterProgress >= chapter.Target) CompleteChapter();
            else ProgressChanged?.Invoke();
        }

        // Boss chapters count only StoryBossAI, so the placeholder "AGGREGOR" grunt cannot skip CH6.
    }

    public QuestData Capture()
    {
        QuestData data = new QuestData { chapterIndex = chapterIndex, chapterProgress = chapterProgress };
        data.defeatedBosses.AddRange(defeatedBosses);
        data.side.AddRange(entries.Values);
        return data;
    }

    public List<int> CaptureShots()
    {
        return new List<int>(jimmyShots);
    }

    public void Restore(QuestData data, List<int> shots)
    {
        entries.Clear();
        foreach (SideQuest quest in SideQuests)
        {
            entries[quest.Id] = new QuestEntry { id = quest.Id };
        }

        defeatedBosses.Clear();
        jimmyShots.Clear();
        if (shots != null) jimmyShots.AddRange(shots);

        data = data ?? new QuestData();
        chapterIndex = Mathf.Clamp(data.chapterIndex, 0, Chapters.Length);
        chapterProgress = Mathf.Max(0, data.chapterProgress);
        if (data.defeatedBosses != null) defeatedBosses.AddRange(data.defeatedBosses);

        if (data.side != null)
        {
            foreach (QuestEntry saved in data.side)
            {
                if (saved != null && saved.id != null && entries.ContainsKey(saved.id)) entries[saved.id] = saved;
            }
        }

        UnlockBlaster();
        ProgressChanged?.Invoke();
    }
}
