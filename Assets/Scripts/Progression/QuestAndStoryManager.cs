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

/// <summary>Eight-chapter main story and five side quests.</summary>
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
        public int Mass;
        public int Core;           // Mass in the boss's core, offered to the player as a choice.
        public string Place;       // The district that core was taken from.
        public string Graft;       // Given when the chapter ends.
        public string Speaker;     // Who talks when the chapter ends.
        public string[] Lines;
    }

    public sealed class SideQuest
    {
        public string Id;
        public string Title;
        public string Objective;
        public int Target;
        public int Money;
        public int Xp;
        public int Hope;
    }

    public static readonly Chapter[] Chapters =
    {
        new Chapter { Title = "The Boy Who Weighs Nothing", Objective = "Talk to Tara", ChatWith = "tara", Money = 20, Xp = 120, Mass = 40,
            Speaker = "Tara", Lines = new[] {
                "They came round with the scales again tonight. Every soul in Vesper has some dark in it, and the Court writes down how much.",
                "The King carries more than the rest of us together. That is all a king is.",
                "And you, Kian. The needle does not move for you. It never has. So stay off the docks." } },
        new Chapter { Title = "Collectors at Beacon Docks", Objective = "Stop the dock raiders", Target = 3, Money = 35, Xp = 200, Mass = 60,
            Speaker = "Flicker", Lines = new[] {
                "You have room. Do you know how rare that is? Everyone else is full of themselves.",
                "I am a being. We are what the dark was before it was money. They pull us out of the lamps and press us flat.",
                "Carry us, and we will lend you hands." } },
        new Chapter { Title = "The Astronomer's Scale", Objective = "Talk to Adaeze", ChatWith = "adaeze", Money = 25, Xp = 150, Mass = 60,
            Speaker = "Adaeze", Lines = new[] {
                "I was dismissed for counting. The city loses a little dark every night, and the palace gains exactly that much.",
                "Take the Arc Lamp. It only points at what is there. For the Court, that is an insult." } },
        new Chapter { Title = "Going, Going", Objective = "Defeat the Auctioneer", Boss = "AUCTIONEER", Money = 60, Xp = 350, Mass = 120, Core = 260, Place = "Gardens" },
        new Chapter { Title = "Under Ilse's Lamp", Objective = "Talk to Ilse", ChatWith = "ilse", Money = 20, Xp = 150, Mass = 60, Graft = "basalt_skin",
            Speaker = "Ilse", Lines = new[] {
                "Dark can be worked, like iron. A finger here, a nerve there. I call them grafts.",
                "Your body has a limit. I will let you go past it, because you will anyway. Expect to break sooner.",
                "The first one is free. Press P when you want the rest." } },
        new Chapter { Title = "Madame Latch Keeps Everything", Objective = "Defeat Madame Latch", Boss = "MADAME LATCH", Money = 80, Xp = 450, Mass = 180, Core = 420, Place = "OldTown" },
        new Chapter { Title = "The Appraiser Sets a Price", Objective = "Defeat the Appraiser", Boss = "APPRAISER", Money = 120, Xp = 700, Mass = 260, Core = 700, Place = "Uptown" },
        new Chapter { Title = "The Heaviest Man Alive", Objective = "Face the King", Boss = "KING", Money = 300, Xp = 1500, Mass = 600, Core = 1500, Place = "Harbor" }
    };

    public static readonly SideQuest[] SideQuests =
    {
        new SideQuest { Id = "cloudcup", Title = "Spilled Delivery", Objective = "Recover Cloud Cup crates", Target = 3, Money = 50, Xp = 100 },
        new SideQuest { Id = "ilse", Title = "Parts That Fell Off", Objective = "Find Ilse's tram parts", Target = 3, Money = 60, Xp = 100 },
        new SideQuest { Id = "mina", Title = "Too Close to the Flame", Objective = "Put out the Court's lampflies", Target = 3, Money = 45, Xp = 120 },
        new SideQuest { Id = "yun", Title = "The Alley Behind the Tea", Objective = "Stop the alley wreckers", Target = 4, Money = 40, Xp = 140, Hope = 15 },
        new SideQuest { Id = "pim", Title = "Dead Air", Objective = "Wake a being at the landmarks", Target = 3, Money = 55, Xp = 120, Hope = 50 }
    };

    [Tooltip("Transform within 10 m of each for Pim's quest.")]
    [SerializeField] private Vector3[] landmarks =
    {
        new Vector3(9f, 0f, -37f), CityMap.ParkGreen, CityMap.CivicSquare
    };

    private readonly Dictionary<string, QuestEntry> entries = new Dictionary<string, QuestEntry>();
    private readonly Dictionary<GameObject, string> trackedEnemies = new Dictionary<GameObject, string>();
    private readonly HashSet<StoryBossAI> trackedBosses = new HashSet<StoryBossAI>();
    private readonly List<string> defeatedBosses = new List<string>();
    private readonly List<int> signalSpots = new List<int>();

    private LevelSystem level;
    private RelationshipSystem bonds;
    private GuestManager forms;
    private GuestAbilityController abilities;
    private int chapterIndex;
    private int chapterProgress;
    private float nextScan;

    public event Action<int> ChapterCompleted;       // (chapter number)
    public event Action<SideQuest> SideQuestCompleted;
    public event Action ProgressChanged;

    public IReadOnlyList<Vector3> Landmarks => landmarks;
    public IReadOnlyList<int> SignalSpots => signalSpots;
    public bool StoryComplete => chapterIndex >= Chapters.Length;
    /// <summary>The King is dead, and his palace shows it.</summary>
    public bool KingFallen => defeatedBosses.Contains("KING") || StoryComplete;
    public Chapter CurrentChapter => StoryComplete ? null : Chapters[chapterIndex];
    public int ChapterNumber => Mathf.Min(chapterIndex + 1, Chapters.Length);
    public int ChapterProgress => chapterProgress;

    public bool HasVipDiscount => IsCompleted("cloudcup");
    public bool HasNitro => IsCompleted("ilse");
    public bool HasWick => IsCompleted("mina");
    public bool ArcLampUnlocked => chapterIndex >= 3;
    public float BonusMaxHealth => IsCompleted("cloudcup") ? 20f : 0f;
    public float BonusMaxEnergy => IsCompleted("mina") ? 25f : 0f;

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
                level.AddHope(quest.Hope);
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

        MassProgression growth = MassProgression.Instance;
        if (growth != null)
        {
            growth.AddMass(done.Mass, done.Title);
            if (done.Core > 0)
            {
                growth.OfferCore(done.Core, done.Place);
                growth.AddSeals(3);
            }
        }

        if (done.Graft != null && BodySystem.Instance != null) BodySystem.Instance.Give(done.Graft);
        UnlockBlaster();
        ChapterCompleted?.Invoke(number);
        ProgressChanged?.Invoke();
        ResolveBossChapters();   // A boss beaten early counts once its chapter arrives.
    }

    private void UnlockBlaster()
    {
        if (ArcLampUnlocked && abilities != null)
        {
            abilities.UnlockArcLamp();
        }
    }

    private void OnTransformed(string id, bool awakened)
    {
        if (forms == null || IsCompleted("pim"))
        {
            return;
        }

        for (int i = 0; i < landmarks.Length; i++)
        {
            Vector3 offset = forms.transform.position - landmarks[i];
            offset.y = 0f;
            if (offset.sqrMagnitude <= 100f && !signalSpots.Contains(i))
            {
                signalSpots.Add(i);
                ReportProgress("pim");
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
            forms = FindAnyObjectByType<GuestManager>();
            if (forms != null) forms.FormTransformedAudio += OnTransformed;
        }

        if (abilities == null)
        {
            abilities = FindAnyObjectByType<GuestAbilityController>();
            UnlockBlaster();
        }

        foreach (StoryBossAI boss in SceneQuery.All<StoryBossAI>())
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
                enemy.GetComponent<RivalEncounterAI>() == null &&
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
        if (MassProgression.Instance != null) MassProgression.Instance.OnEnemyDefeated(enemyName);
        if (enemyName.Contains("LAMPFLY")) ReportProgress("mina");
        if (enemyName.Contains("WRECKER")) ReportProgress("yun");

        Chapter chapter = CurrentChapter;
        if (chapter != null && chapter.Boss == null && chapter.ChatWith == null && enemyName.Contains("RAIDER"))
        {
            chapterProgress++;
            if (chapterProgress >= chapter.Target) CompleteChapter();
            else ProgressChanged?.Invoke();
        }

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
        return new List<int>(signalSpots);
    }

    public void Restore(QuestData data, List<int> shots)
    {
        entries.Clear();
        foreach (SideQuest quest in SideQuests)
        {
            entries[quest.Id] = new QuestEntry { id = quest.Id };
        }

        defeatedBosses.Clear();
        signalSpots.Clear();
        if (shots != null) signalSpots.AddRange(shots);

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
