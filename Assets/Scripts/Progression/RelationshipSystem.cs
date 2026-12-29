using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class BondEntry
{
    public string id;
    public int points;
    public long lastChatUnix;
    public long lastGiftUnix;
    public long lastTeaUnix;
}

[Serializable]
public sealed class RelationshipData
{
    public List<BondEntry> entries = new List<BondEntry>();
    public bool cartBroken;
}

/// <summary>Bond levels 0-5 (100 points each) with gameplay perks. Cooldowns use real time.</summary>
[DisallowMultipleComponent]
public sealed class RelationshipSystem : MonoBehaviour
{
    public const int MaxPoints = 500;
    public const int GiftCost = 6;
    private const int ChatCooldown = 60;
    private const int GiftCooldown = 30;
    private const int TeaCooldown = 120;

    public static readonly string[] Ids = { "tara", "ilse", "adaeze", "mina", "sable", "pim", "yun" };

    private static readonly Dictionary<string, string[]> Lines = new Dictionary<string, string[]>
    {
        { "tara", new[] { "Twelve calls tonight. Nine of them were weighed too hard.", "Come home before the lamps go blue. That is all I ask." } },
        { "ilse", new[] { "Trams, hearts, same rule. If it squeaks, it still works.", "You want it stronger or you want it comfortable? Pick." } },
        { "adaeze", new[] { "Dark matter has no smell. The Court does.", "I named a star after my mother. The King bought it." } },
        { "mina", new[] { "Wick sleeps in the oil can. Do not tell the inspector.", "People buy less oil when they are frightened. Odd, no?" } },
        { "sable", new[] { "I weighed people for nine years. I still guess, when they walk in.", "The Court taught me to take. You are a strange lesson." } },
        { "pim", new[] { "You are listening to the only station the King cannot find.", "A caller says her lamp said thank you. Was that you?" } },
        { "yun", new[] { "Sit. Drink. The end of the world keeps.", "I have served tea to three kings. They all tip badly." } }
    };

    private readonly Dictionary<string, BondEntry> entries = new Dictionary<string, BondEntry>();

    private LevelSystem level;
    private QuestAndStoryManager quests;
    private ActionPlayerController player;
    private RivalEncounterAI rival;
    private float nextWickHeal;
    private float nextSync;

    public event Action<string, int> BondChanged;          // (id, points)
    public event Action<string, int> BondLeveledUp;        // (id, level)
    public event Action<string, string> Chatted;           // (id, line)
    public event Action<string> PerkTriggered;             // (message)

    public float TaraRegenBonus => GetLevel("tara") * 0.08f;
    public float IlseDamageBonus => GetLevel("ilse") * 0.03f;
    public float CarSpeedMultiplier => 1f + GetLevel("ilse") * 0.06f +
                                       (quests != null && quests.HasNitro ? 0.15f : 0f);
    public float MaxHealthBonus => GetLevel("adaeze") * 10f;
    public float HopeMultiplier => 1f + GetLevel("pim") * 0.1f;
    public bool IsYunCalm => !GameBridge.YunCartBroken;
    public bool HasRivalBlade => GetLevel("sable") >= 2;

    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    private void Awake()
    {
        Restore(null);
    }

    private void Start()
    {
        level = FindAnyObjectByType<LevelSystem>();
        quests = FindAnyObjectByType<QuestAndStoryManager>();
        if (quests != null) quests.SideQuestCompleted += OnSideQuest;
    }

    private void OnDestroy()
    {
        if (quests != null) quests.SideQuestCompleted -= OnSideQuest;
    }

    private static void OnSideQuest(QuestAndStoryManager.SideQuest quest)
    {
        if (quest.Id == "yun") GameBridge.YunCartBroken = false;   // Clearing the alley squares it.
    }

    public int GetPoints(string id)
    {
        return entries.TryGetValue(id, out BondEntry entry) ? entry.points : 0;
    }

    public int GetLevel(string id)
    {
        return Mathf.Min(5, GetPoints(id) / 100);
    }

    public float ChatSecondsLeft(string id)
    {
        return entries.TryGetValue(id, out BondEntry entry)
            ? Mathf.Clamp(entry.lastChatUnix + ChatCooldown - Now, 0, ChatCooldown)
            : 0f;
    }

    public void AddPoints(string id, int amount)
    {
        if (!entries.TryGetValue(id, out BondEntry entry))
        {
            return;
        }

        int before = GetLevel(id);
        entry.points = Mathf.Clamp(entry.points + amount, 0, MaxPoints);
        BondChanged?.Invoke(id, entry.points);

        if (GetLevel(id) > before)
        {
            BondLeveledUp?.Invoke(id, GetLevel(id));
        }
    }

    public bool Chat(string id, out string line)
    {
        line = string.Empty;
        if (!entries.TryGetValue(id, out BondEntry entry) || ChatSecondsLeft(id) > 0f)
        {
            return false;
        }

        entry.lastChatUnix = Now;
        string[] options = Lines[id];
        line = options[UnityEngine.Random.Range(0, options.Length)];
        AddPoints(id, 20);

        if (id == "pim" && level != null)
        {
            int tip = 2 + GetLevel(id);
            level.AddMoney(tip);
            level.AddHope(3 + GetLevel(id));
            PerkTriggered?.Invoke("A listener sent $" + tip);
        }

        if (id == "yun")
        {
            TryClaimFreeTea();
        }

        Chatted?.Invoke(id, line);
        return true;
    }

    public bool GiftSnack(string id)
    {
        if (level == null || !entries.TryGetValue(id, out BondEntry entry) ||
            Now - entry.lastGiftUnix < GiftCooldown || entry.points >= MaxPoints || !level.TrySpend(GiftCost))
        {
            return false;
        }

        entry.lastGiftUnix = Now;
        if (id == "yun") GameBridge.YunCartBroken = false;   // An apology he accepts.
        AddPoints(id, 35);
        return true;
    }

    public bool TryClaimFreeTea()
    {
        BondEntry entry = entries["yun"];
        if (player == null || player.IsDead || GameBridge.YunCartBroken || GetLevel("yun") < 2 || Now - entry.lastTeaUnix < TeaCooldown)
        {
            return false;
        }

        entry.lastTeaUnix = Now;
        player.Heal(25f);
        PerkTriggered?.Invoke("Master Yun pours you a cup. +25 HP");
        return true;
    }

    public RelationshipData Capture()
    {
        RelationshipData data = new RelationshipData { cartBroken = GameBridge.YunCartBroken };
        data.entries.AddRange(entries.Values);
        return data;
    }

    public void Restore(RelationshipData data)
    {
        GameBridge.YunCartBroken = data != null && data.cartBroken;
        entries.Clear();
        foreach (string id in Ids)
        {
            entries[id] = new BondEntry { id = id };
        }

        if (data == null || data.entries == null)
        {
            return;
        }

        foreach (BondEntry saved in data.entries)
        {
            if (saved != null && saved.id != null && entries.ContainsKey(saved.id))
            {
                saved.points = Mathf.Clamp(saved.points, 0, MaxPoints);
                entries[saved.id] = saved;
                BondChanged?.Invoke(saved.id, saved.points);
            }
        }
    }

    private void Update()
    {
        if (Time.time < nextSync)
        {
            return;
        }

        nextSync = Time.time + 0.5f;
        if (player == null) player = FindAnyObjectByType<ActionPlayerController>();
        if (rival == null) rival = FindAnyObjectByType<RivalEncounterAI>();
        if (rival != null) rival.SetBondLevel(Mathf.Max(1, GetLevel("sable")));

        bool hasWick = GetLevel("mina") >= 1 || (quests != null && quests.HasWick);
        if (hasWick && player != null && !player.IsDead && player.HealthNormalized < 0.35f &&
            Time.time >= nextWickHeal)
        {
            nextWickHeal = Time.time + 45f;
            player.Heal(10f + GetLevel("mina") * 5f);
            PerkTriggered?.Invoke("Wick warms you back up.");
        }
    }
}
