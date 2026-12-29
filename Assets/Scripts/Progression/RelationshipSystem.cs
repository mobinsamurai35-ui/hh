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
    public long lastAppleUnix;
}

[Serializable]
public sealed class RelationshipData
{
    public List<BondEntry> entries = new List<BondEntry>();
    public bool applesBroken;
}

/// <summary>Bond levels 0-5 (100 points each) with gameplay perks. Cooldowns use real time.</summary>
[DisallowMultipleComponent]
public sealed class RelationshipSystem : MonoBehaviour
{
    public const int MaxPoints = 500;
    public const int GiftCost = 6;
    private const int ChatCooldown = 60;
    private const int GiftCooldown = 30;
    private const int AppleCooldown = 120;

    public static readonly string[] Ids = { "gwen", "kevin", "max", "julie", "rex", "jimmy", "baumann" };

    private static readonly Dictionary<string, string[]> Lines = new Dictionary<string, string[]>
    {
        { "gwen", new[] { "You saved me a seat? Suspiciously thoughtful.", "Your energy readings are all over the place. Drink some water." } },
        { "kevin", new[] { "Touch the paint and we have a problem.", "That watch of yours could use a proper tune-up." } },
        { "max", new[] { "Stay sharp, kiddo. The quiet days worry me.", "A good Plumber checks his gear twice." } },
        { "julie", new[] { "Ship missed you. So did I, a little.", "Tennis later, if the city stays in one piece." } },
        { "rex", new[] { "Your watch beeps a lot. Is that normal?", "Back home we punch first and label it later." } },
        { "jimmy", new[] { "Hold still! This one is going on my channel!", "My followers want more alien footage!" } },
        { "baumann", new[] { "No aliens in my store today. Please.", "You break it, you buy it. All of it." } }
    };

    private readonly Dictionary<string, BondEntry> entries = new Dictionary<string, BondEntry>();

    private LevelSystem level;
    private QuestAndStoryManager quests;
    private ActionPlayerController player;
    private RexEventAndAllyAI rex;
    private float nextShipHeal;
    private float nextSync;

    public event Action<string, int> BondChanged;          // (id, points)
    public event Action<string, int> BondLeveledUp;        // (id, level)
    public event Action<string, string> Chatted;           // (id, line)
    public event Action<string> PerkTriggered;             // (message)

    public float GwenRegenBonus => GetLevel("gwen") * 0.08f;
    public float KevinDamageBonus => GetLevel("kevin") * 0.03f;
    public float CarSpeedMultiplier => 1f + GetLevel("kevin") * 0.06f +
                                       (quests != null && quests.HasNitro ? 0.15f : 0f);
    public float MaxHealthBonus => GetLevel("max") * 10f;
    public float FameMultiplier => 1f + GetLevel("jimmy") * 0.1f;
    public bool IsBaumannCalm => !BellwoodBridge.BaumannApplesBroken;
    public bool HasRexSwordAura => GetLevel("rex") >= 2;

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
        if (quest.Id == "baumann") BellwoodBridge.BaumannApplesBroken = false;   // Clearing the alley squares it.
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

        if (id == "jimmy" && level != null)
        {
            int tip = 2 + GetLevel(id);
            level.AddMoney(tip);
            level.AddFame(3 + GetLevel(id));
            PerkTriggered?.Invoke("Selfie tip: $" + tip);
        }

        if (id == "baumann")
        {
            TryClaimFreeApple();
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
        if (id == "baumann") BellwoodBridge.BaumannApplesBroken = false;   // An apology he accepts.
        AddPoints(id, 35);
        return true;
    }

    public bool TryClaimFreeApple()
    {
        BondEntry entry = entries["baumann"];
        if (player == null || player.IsDead || BellwoodBridge.BaumannApplesBroken || GetLevel("baumann") < 2 || Now - entry.lastAppleUnix < AppleCooldown)
        {
            return false;
        }

        entry.lastAppleUnix = Now;
        player.Heal(25f);
        PerkTriggered?.Invoke("Mr. Baumann tossed you a free apple. +25 HP");
        return true;
    }

    public RelationshipData Capture()
    {
        RelationshipData data = new RelationshipData { applesBroken = BellwoodBridge.BaumannApplesBroken };
        data.entries.AddRange(entries.Values);
        return data;
    }

    public void Restore(RelationshipData data)
    {
        BellwoodBridge.BaumannApplesBroken = data != null && data.applesBroken;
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
        if (rex == null) rex = FindAnyObjectByType<RexEventAndAllyAI>();
        if (rex != null) rex.SetBondLevel(Mathf.Max(1, GetLevel("rex")));

        bool hasShip = GetLevel("julie") >= 1 || (quests != null && quests.HasShipAlly);
        if (hasShip && player != null && !player.IsDead && player.HealthNormalized < 0.35f &&
            Time.time >= nextShipHeal)
        {
            nextShipHeal = Time.time + 45f;
            player.Heal(10f + GetLevel("julie") * 5f);
            PerkTriggered?.Invoke("Ship patches you up!");
        }
    }
}
