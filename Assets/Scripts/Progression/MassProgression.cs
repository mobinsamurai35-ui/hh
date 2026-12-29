using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class BeingEntry
{
    public string id;
    public int trust;       // Grows by fighting together and by sharing Mass.
    public bool bound;
}

[Serializable]
public sealed class MassData
{
    public int mass;        // Spendable.
    public int lifetime;    // Everything ever carried. Decides Depth.
    public int givenBack;   // Boss cores returned to the city.
    public int kept;        // Boss cores kept.
    public bool endingTold;
    public int pendingCore; // A core waiting for the player's choice.
    public List<BeingEntry> beings = new List<BeingEntry>();
}

/// <summary>One dark being the hero can carry.</summary>
public sealed class BeingInfo
{
    public string Id;
    public string Name;
    public int Depth;       // Needed before it will listen.
    public int Cost;        // Mass to bind it.
    public string Nature;
}

/// <summary>
/// Dark matter is power here, and everyone is weighed by it. The hero was born with none, which leaves room
/// for others. Mass comes from the King's Court; carrying more takes him Deeper; each Depth wakes stronger beings.
/// Trust, earned one being at a time, makes each of them stronger and finally Awakens it.
/// </summary>
[DisallowMultipleComponent]
public sealed class MassProgression : MonoBehaviour
{
    public const int KingMass = 100000;
    public const int MaxRank = 5;
    public const int ShareCost = 25;
    private const int ShareTrust = 40;

    public static readonly string[] DepthNames = { "Smoke", "Slate", "Ink", "Pitch", "Abyss", "Eclipse", "Singularity" };
    private static readonly int[] DepthAt = { 0, 150, 450, 1000, 2000, 3600, 6000 };
    private static readonly int[] RankAt = { 0, 100, 260, 480, 760, 1100 };

    public static readonly BeingInfo[] Beings =
    {
        new BeingInfo { Id = "flicker", Name = "Flicker", Depth = 0, Cost = 0, Nature = "Soot and one stubborn flame. Fast, fragile, first." },
        new BeingInfo { Id = "kitewright", Name = "Kitewright", Depth = 1, Cost = 60, Nature = "Black sailcloth on the wind. Ties enemies together." },
        new BeingInfo { Id = "reefbound", Name = "Reefbound", Depth = 1, Cost = 80, Nature = "A drowned guard whose arm became a reef." },
        new BeingInfo { Id = "palimpsest", Name = "Palimpsest", Depth = 2, Cost = 150, Nature = "A beast of burnt pages. Writes copies of itself." },
        new BeingInfo { Id = "tollwarden", Name = "Tollwarden", Depth = 3, Cost = 300, Nature = "A belfry of black clay. Pays back every blow." },
        new BeingInfo { Id = "stillheron", Name = "Stillheron", Depth = 4, Cost = 450, Nature = "It hunts by making the moment wait." },
        new BeingInfo { Id = "orrery", Name = "Orrery", Depth = 5, Cost = 700, Nature = "Dead moons still circling. Everything falls toward it." },
        new BeingInfo { Id = "oldnight", Name = "Old Night", Depth = 6, Cost = 1200, Nature = "What the dark was before anyone owned it." }
    };

    private MassData data = new MassData();
    private ActionPlayerController player;
    private GuestManager forms;
    private LevelSystem level;
    private float nextLook;

    public event Action Changed;
    public event Action<string> Announced;

    public static MassProgression Instance { get; private set; }

    public int Mass => data.mass;
    public int Lifetime => data.lifetime;
    public int GivenBack => data.givenBack;
    public int Kept => data.kept;
    public int Depth
    {
        get
        {
            int depth = 0;
            for (int i = 0; i < DepthAt.Length; i++) if (data.lifetime >= DepthAt[i]) depth = i;
            return depth;
        }
    }

    public string DepthName => DepthNames[Depth];

    /// <summary>Lifetime Mass still needed for the next Depth. Zero at the bottom.</summary>
    public int ToNextDepth => Depth + 1 < DepthAt.Length ? DepthAt[Depth + 1] - data.lifetime : 0;

    /// <summary>Depth itself makes the hero sturdier, in any body.</summary>
    public float HealthBonus => Depth * 12f;

    private void Awake()
    {
        Instance = this;
        Restore(null);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (player != null) player.HitLanded -= OnHit;
    }

    private void Update()
    {
        if (Time.time < nextLook) return;

        nextLook = Time.time + 0.5f;
        if (level == null) level = FindAnyObjectByType<LevelSystem>();
        if (forms == null)
        {
            forms = FindAnyObjectByType<GuestManager>();
            if (forms != null) Apply();
        }

        if (player == null)
        {
            player = FindAnyObjectByType<ActionPlayerController>();
            if (player != null) player.HitLanded += OnHit;
        }
    }

    private BeingEntry Entry(string id) => data.beings.Find(b => b.id == id);

    public bool IsBound(string id) => Entry(id)?.bound ?? false;

    public int Trust(string id) => Entry(id)?.trust ?? 0;

    public int Rank(string id)
    {
        int trust = Trust(id);
        int rank = 0;
        for (int i = 0; i < RankAt.Length; i++) if (trust >= RankAt[i]) rank = i;
        return rank;
    }

    /// <summary>0 to 1 through the current rank.</summary>
    public float RankProgress(string id)
    {
        int rank = Rank(id);
        return rank >= MaxRank ? 1f : Mathf.InverseLerp(RankAt[rank], RankAt[rank + 1], Trust(id));
    }

    public float DamageMultiplier(string id) => 1f + Rank(id) * 0.07f;
    public float DrainMultiplier(string id) => 1f - Rank(id) * 0.06f;
    public bool HasDeepSpecial(string id) => Rank(id) >= 2;    // The special grows into its second shape.
    public bool CanAwaken(string id) => Rank(id) >= MaxRank;

    // ---------------------------------------------------------------- Earning

    public void AddMass(int amount, string reason = null)
    {
        if (amount <= 0) return;

        int before = Depth;
        data.mass += amount;
        data.lifetime += amount;
        if (reason != null) Announced?.Invoke(reason + "  +" + amount + " Mass");
        if (Depth > before)
        {
            Announced?.Invoke("DEPTH: " + DepthName.ToUpperInvariant());
            foreach (BeingInfo being in Beings)
            {
                if (being.Depth == Depth) Announced?.Invoke(being.Name + " can hear you now.");
            }
        }

        Changed?.Invoke();
    }

    /// <summary>What each member of the Court is carrying when it falls.</summary>
    public void OnEnemyDefeated(string enemyName)
    {
        string name = enemyName.ToUpperInvariant();
        AddMass(name.Contains("BRUTE") ? 40 : name.Contains("WARDEN") ? 32 : name.Contains("LAMPFLY") ? 8 : 14);
        AddTrust(25);
        if (BodySystem.Instance != null) BodySystem.Instance.OnEnemyDefeated();
    }

    private void OnHit(Transform target, DamageInfo info) => AddTrust(info.IsHeavy ? 3 : 1);

    private void AddTrust(int amount)
    {
        if (forms == null || !forms.IsTransformed) return;

        AddTrustTo(forms.CurrentForm.id, amount);
    }

    private void AddTrustTo(string id, int amount)
    {
        BeingEntry entry = Entry(id);
        if (entry == null || !entry.bound) return;

        int before = Rank(id);
        if (BodySystem.Instance != null && BodySystem.Instance.Style.Id == StyleId.Choir) amount += amount / 2;
        entry.trust = Mathf.Min(RankAt[MaxRank], entry.trust + amount);
        if (Rank(id) > before)
        {
            string gained = CanAwaken(id) ? "It can Awaken (U)." : Rank(id) == 2 ? "Its special has deepened." : "It hits harder and tires less.";
            Announced?.Invoke(Array.Find(Beings, b => b.Id == id).Name + " trusts you: rank " + Rank(id) + ". " + gained);
        }

        Changed?.Invoke();
    }

    // ---------------------------------------------------------------- Spending

    public bool TrySpendMass(int amount)
    {
        if (amount < 0 || amount > data.mass) return false;

        data.mass -= amount;
        Changed?.Invoke();
        return true;
    }

    public bool CanBind(BeingInfo being) => !IsBound(being.Id) && Depth >= being.Depth && data.mass >= being.Cost;

    public bool Bind(string id)
    {
        BeingInfo being = Array.Find(Beings, b => b.Id == id);
        if (being == null || !CanBind(being)) return false;

        data.mass -= being.Cost;
        Entry(id).bound = true;
        Apply();
        Announced?.Invoke(being.Name + " walks with you.");
        Changed?.Invoke();
        return true;
    }

    /// <summary>Feeds a being some of your own Mass.</summary>
    public bool Share(string id)
    {
        if (!IsBound(id) || data.mass < ShareCost || Rank(id) >= MaxRank) return false;

        data.mass -= ShareCost;
        AddTrustTo(id, ShareTrust);
        return true;
    }

    /// <summary>
    /// After a boss: keep its core for a lot of Mass, or return it to the people it was taken from.
    /// Returning it is slower power: hope, and the trust of everyone you carry.
    /// </summary>
    public void ResolveCore(bool keep)
    {
        int coreMass = data.pendingCore;
        if (coreMass <= 0) return;

        data.pendingCore = 0;
        if (keep)
        {
            data.kept++;
            AddMass(coreMass, "You kept the core.");
        }
        else
        {
            data.givenBack++;
            AddMass(coreMass / 4, "The dark goes home.");
            foreach (BeingEntry entry in data.beings) AddTrustTo(entry.id, 120);
            if (level != null) level.AddHope(60);
        }

        Changed?.Invoke();
    }

    public int PendingCore => data.pendingCore;

    /// <summary>One of two endings, told once.</summary>
    public bool TellEnding(out string speaker, out string[] lines)
    {
        speaker = LeansToThrone ? "The Crown" : "Flicker";
        lines = LeansToThrone
            ? new[]
            {
                "The scale moves for you now. It cannot stop moving.",
                "They kneel, all of Vesper, and not because you asked.",
                "You have room, the crown says. You always had so much room."
            }
            : new[]
            {
                "Every lamp in Vesper went out at once. Then, one by one, they came back.",
                "The needle still does not move for you, Kian.",
                "We could leave now. We talked about it. We would rather stay."
            };
        if (data.endingTold) return false;

        data.endingTold = true;
        return true;
    }

    public void OfferCore(int coreMass)
    {
        data.pendingCore += coreMass;
        Changed?.Invoke();
    }

    /// <summary>Which ending the choices so far lead to.</summary>
    public bool LeansToThrone => data.kept > data.givenBack;

    // ---------------------------------------------------------------- Save

    private void Apply()
    {
        if (forms == null) return;

        foreach (BeingEntry entry in data.beings)
        {
            if (entry.bound) forms.UnlockForm(entry.id);
        }
    }

    public MassData Capture() => JsonUtility.FromJson<MassData>(JsonUtility.ToJson(data));

    public void Restore(MassData saved)
    {
        data = saved ?? new MassData();
        data.beings ??= new List<BeingEntry>();
        foreach (BeingInfo being in Beings)
        {
            if (Entry(being.Id) == null) data.beings.Add(new BeingEntry { id = being.Id, bound = being.Cost == 0 });
        }

        Apply();
        Changed?.Invoke();
    }
}
