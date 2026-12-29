using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum GraftSlot { Eyes, Hands, Nerves, Spine, Heart, Skin, Legs }

/// <summary>A piece of worked dark matter that Ilse sets into the body.</summary>
public sealed class GraftInfo
{
    public string Id;
    public string Name;
    public string Effect;
    public GraftSlot Slot;
    public StyleId Style;
    public int Depth;       // Needed before the body accepts it.
    public int Money;
    public int Mass;
    public int Strain;
    public Action<BodyMods> Apply;
}

[Serializable]
public sealed class BodyData
{
    public int style = (int)StyleId.Brawler;
    public int[] mastery = new int[6];
    public List<string> owned = new List<string>();
    public List<string> installed = new List<string>();
    public List<string> nodes = new List<string>();
    public List<string> vows = new List<string>();   // "style:being"
}

/// <summary>
/// The hero's build. A fighting style sets the swings, grafts bend the rules, and Strain is what it costs.
/// Going over the Strain limit is allowed: more damage, less life.
/// </summary>
[DisallowMultipleComponent]
public sealed partial class BodySystem : MonoBehaviour
{
    public const int MaxMastery = 10;
    public const int MaxOverload = 4;
    public const int FinisherMastery = 3;
    public const int PerkMastery = 6;

    public static readonly GraftInfo[] Grafts =
    {
        Graft("lantern_iris", "Lantern Iris", GraftSlot.Eyes, StyleId.Signhand, 0, 60, 20, 2, "Signs cost 20% less light", m => m.SignCost *= 0.8f),
        Graft("duelist_blink", "Duelist's Blink", GraftSlot.Eyes, StyleId.Edge, 1, 90, 40, 2, "Wider parry window", m => m.ParryBonus += 0.06f),
        Graft("moth_eyes", "Moth Eyes", GraftSlot.Eyes, StyleId.Swift, 3, 220, 180, 4, "Rolling through a blow slows everyone near", m => m.Perks |= BodyPerk.Afterimage),

        Graft("sixth_finger", "Sixth Finger", GraftSlot.Hands, StyleId.Signhand, 1, 90, 40, 3, "+20% sign power", m => m.SignPower *= 1.2f),
        Graft("anvil_knuckles", "Anvil Knuckles", GraftSlot.Hands, StyleId.Brawler, 0, 60, 20, 3, "+15% melee damage, +20% guard break", m => { m.Melee *= 1.15f; m.Poise *= 1.2f; }),
        Graft("long_wrist", "Long Wrist", GraftSlot.Hands, StyleId.Edge, 1, 110, 50, 3, "+18% reach, +6% melee damage", m => { m.Reach *= 1.18f; m.Melee *= 1.06f; }),

        Graft("mirror_nerve", "Mirror Nerve", GraftSlot.Nerves, StyleId.Edge, 3, 220, 180, 4, "After a parry the next hit doubles", m => m.Perks |= BodyPerk.Riposte),
        Graft("quick_nerve", "Quick Nerve", GraftSlot.Nerves, StyleId.Swift, 1, 120, 60, 3, "+12% attack speed", m => m.AttackSpeed *= 1.12f),
        Graft("choir_nerve", "Choir Nerve", GraftSlot.Nerves, StyleId.Choir, 1, 120, 60, 3, "+12% being damage", m => m.BeingPower *= 1.12f),

        Graft("second_voice", "Second Voice", GraftSlot.Spine, StyleId.Signhand, 3, 260, 220, 5, "Every sign lands twice", m => m.Perks |= BodyPerk.EchoSign),
        Graft("quake_coil", "Quake Coil", GraftSlot.Spine, StyleId.Brawler, 3, 260, 220, 5, "Finishers crack the ground", m => m.Perks |= BodyPerk.Shockwave),
        Graft("deadweight_spine", "Deadweight Spine", GraftSlot.Spine, StyleId.Colossus, 2, 200, 140, 4, "Light hits cannot stop your swing", m => m.Perks |= BodyPerk.Steadfast),

        Graft("drum_heart", "Drum Heart", GraftSlot.Heart, StyleId.Brawler, 1, 100, 50, 2, "+30% stamina recovery", m => m.StaminaRegen *= 1.3f),
        Graft("runaway_heart", "Runaway Heart", GraftSlot.Heart, StyleId.Swift, 3, 240, 200, 4, "Hits build speed, up to +30%", m => m.Perks |= BodyPerk.Momentum),
        Graft("shared_pulse", "Shared Pulse", GraftSlot.Heart, StyleId.Choir, 2, 180, 120, 3, "Hits landed as a being return light", m => m.Perks |= BodyPerk.LampDrinker),
        Graft("spare_heart", "Spare Heart", GraftSlot.Heart, StyleId.Colossus, 4, 400, 380, 6, "Survive one killing blow every 2 minutes", m => m.Perks |= BodyPerk.SpareHeart),

        Graft("basalt_skin", "Basalt Skin", GraftSlot.Skin, StyleId.Colossus, 0, 70, 25, 3, "+35 health, stronger guard", m => { m.Health += 35f; m.Guard += 0.08f; }),
        Graft("open_socket", "Open Socket", GraftSlot.Skin, StyleId.Choir, 0, 70, 25, 2, "Beings use 15% less light", m => m.Drain *= 0.85f),
        Graft("black_blood", "Black Blood", GraftSlot.Skin, StyleId.Brawler, 2, 190, 140, 4, "Each kill heals 14", m => m.Perks |= BodyPerk.BlackBlood),

        Graft("soot_tendons", "Soot Tendons", GraftSlot.Legs, StyleId.Swift, 0, 70, 25, 2, "+8% speed, cheaper rolls", m => { m.MoveSpeed *= 1.08f; m.RollCost *= 0.8f; }),
        Graft("pillar_legs", "Pillar Legs", GraftSlot.Legs, StyleId.Colossus, 1, 100, 50, 2, "Much harder to stagger", m => m.Toughness += 25f)
    };

    private static readonly int[] MasteryAt = { 0, 40, 120, 260, 480, 800, 1250, 1850, 2650, 3700, 5000 };

    private BodyData data = new BodyData();
    private ActionPlayerController player;
    private GuestManager forms;
    private LevelSystem level;
    private GameObject weapon;
    private int weaponStyle = -1;
    private float nextLook;
    private float momentum;
    private float momentumUntil;
    private float spareHeartAt;
    private float riposteUntil;

    public event Action Changed;
    public event Action<string> Announced;

    public static BodySystem Instance { get; private set; }

    public BodyMods Mods { get; private set; } = new BodyMods();
    public StyleInfo Style => FightStyles.Get((StyleId)data.style);
    public int Strain { get; private set; }
    public int StrainLimit => 5 + 2 * (MassProgression.Instance != null ? MassProgression.Instance.Depth : 0) +
                              (level != null ? level.Level / 5 : 0);
    public int Overload => Mathf.Max(0, Strain - StrainLimit);

    /// <summary>Swing speed right now, with the Momentum that hits have built up.</summary>
    public float AttackSpeed => Mods.AttackSpeed * (1f + (Time.time < momentumUntil ? momentum : 0f));

    private void Awake()
    {
        Instance = this;
        Rebuild();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (player == null) return;

        player.HitLanded -= OnHit;
        player.Parried -= OnParry;
        player.BlowDodged -= OnDodge;
        player.ComboFinished -= OnFinisher;
        player.CheatDeath = null;
    }

    private void Update()
    {
        Keyboard keys = Keyboard.current;
        if (keys != null && player != null && !player.InputBlocked && Time.timeScale > 0f && player.CanUseAbility &&
            keys.zKey.wasPressedThisFrame)
        {
            SetStyle((StyleId)((data.style + 1) % FightStyles.All.Length));
        }

        ShowWeapon();
        if (Time.time < nextLook) return;

        nextLook = Time.time + 0.5f;
        if (level == null) level = FindAnyObjectByType<LevelSystem>();
        if (forms == null) forms = FindAnyObjectByType<GuestManager>();
        if (player != null) return;

        player = FindAnyObjectByType<ActionPlayerController>();
        if (player == null) return;

        player.HitLanded += OnHit;
        player.Parried += OnParry;
        player.BlowDodged += OnDodge;
        player.ComboFinished += OnFinisher;
        player.CheatDeath = TryCheatDeath;
        Rebuild();
    }

    // ---------------------------------------------------------------- Style

    public int Mastery(StyleId id)
    {
        int rank = 0;
        for (int i = 0; i < MasteryAt.Length; i++) if (data.mastery[(int)id] >= MasteryAt[i]) rank = i;
        return rank;
    }

    public float MasteryProgress(StyleId id)
    {
        int rank = Mastery(id);
        return rank >= MaxMastery ? 1f : Mathf.InverseLerp(MasteryAt[rank], MasteryAt[rank + 1], data.mastery[(int)id]);
    }

    public void SetStyle(StyleId id)
    {
        if (data.style == (int)id) return;

        data.style = (int)id;
        momentum = 0f;
        Rebuild();
        Announced?.Invoke(Style.Name + "  -  " + Title);
    }

    public void Practise(int amount)
    {
        StyleId id = (StyleId)data.style;
        int before = Mastery(id);
        data.mastery[data.style] = Mathf.Min(MasteryAt[MaxMastery], data.mastery[data.style] + amount);
        int now = Mastery(id);
        if (now == before) return;

        string gained = now == FinisherMastery ? "  New finisher!  You are called " + Title + "." : now == PerkMastery ? "  " + Style.PerkText + ".  You are called " + Title + "."
            : now == MaxMastery ? "  You are called " + Title + "." : string.Empty;
        Announced?.Invoke(Style.Name + " mastery " + now + "." + gained);
        Rebuild();
    }

    // ---------------------------------------------------------------- Grafts

    public static GraftInfo Find(string id) => Array.Find(Grafts, g => g.Id == id);
    public bool Owns(string id) => data.owned.Contains(id);
    public bool IsInstalled(string id) => data.installed.Contains(id);
    public GraftInfo In(GraftSlot slot) => Find(data.installed.Find(id => Find(id)?.Slot == slot));

    /// <summary>Installed grafts made for the current style. Two add 8%, three or more add 16%.</summary>
    public int Matching => data.installed.FindAll(id => Find(id)?.Style == (StyleId)data.style).Count;

    public bool Buy(string id, out string message)
    {
        GraftInfo graft = Find(id);
        MassProgression growth = MassProgression.Instance;
        if (graft == null || growth == null || level == null || Owns(id))
        {
            message = "Not available.";
            return false;
        }

        if (growth.Depth < graft.Depth)
        {
            message = "Your body refuses it. Reach " + MassProgression.DepthNames[graft.Depth] + " first.";
            return false;
        }

        if (growth.Mass < graft.Mass || level.Money < graft.Money)
        {
            message = "It takes $" + graft.Money + " and " + graft.Mass + " Mass.";
            return false;
        }

        level.TrySpend(graft.Money);
        growth.TrySpendMass(graft.Mass);
        data.owned.Add(id);
        return Install(id, out message);
    }

    /// <summary>For story rewards.</summary>
    public void Give(string id)
    {
        if (Find(id) == null || Owns(id)) return;

        data.owned.Add(id);
        Announced?.Invoke("Graft received: " + Find(id).Name + "  (P)");
        Changed?.Invoke();
    }

    public bool Install(string id, out string message)
    {
        GraftInfo graft = Find(id);
        if (graft == null || !Owns(id))
        {
            message = "You do not own it yet.";
            return false;
        }

        GraftInfo old = In(graft.Slot);
        int after = Strain - (old != null ? old.Strain : 0) + graft.Strain;
        if (after > StrainLimit + MaxOverload)
        {
            message = "Too much Strain. Remove something first.";
            return false;
        }

        if (old != null) data.installed.Remove(old.Id);
        data.installed.Add(id);
        Rebuild();
        message = Overload > 0
            ? graft.Name + " set. OVERLOAD " + Overload + ": more damage, less life."
            : graft.Name + " set.";
        return true;
    }

    public void Remove(string id)
    {
        if (data.installed.Remove(id)) Rebuild();
    }

    private void Rebuild()
    {
        BodyMods mods = new BodyMods();
        StyleInfo style = Style;
        style.Apply(mods);
        ApplyTree(mods);

        Strain = 0;
        foreach (string id in data.installed)
        {
            GraftInfo graft = Find(id);
            if (graft == null) continue;

            Strain += graft.Strain;
            graft.Apply(mods);
        }

        int mastery = Mastery(style.Id);
        if (mastery >= PerkMastery) mods.Perks |= style.Perk;

        float skill = 1f + mastery * 0.02f + (Matching >= 3 ? 0.16f : Matching == 2 ? 0.08f : 0f) + Overload * 0.05f;
        mods.Melee *= skill;
        mods.SignPower *= skill;
        if (style.Id == StyleId.Choir) mods.BeingPower *= skill;
        mods.HealthScale = 1f - Overload * 0.07f;

        Mods = mods;
        if (player != null)
        {
            player.SetBody(style, mods, mastery >= FinisherMastery ? style.Combo.Length : style.Combo.Length - 1);
        }

        Changed?.Invoke();
    }

    // ---------------------------------------------------------------- Perks

    private void OnHit(Transform target, DamageInfo info)
    {
        Practise(info.IsHeavy ? 2 : 1);

        if (Mods.Has(BodyPerk.Momentum))
        {
            momentum = Mathf.Min(0.3f, (Time.time < momentumUntil ? momentum : 0f) + 0.05f);
            momentumUntil = Time.time + 2.5f;
        }

        if (Mods.Has(BodyPerk.LampDrinker) && forms != null && forms.IsTransformed) forms.AddEnergy(1.5f);
        riposteUntil = 0f;   // The doubled blow has landed.
    }

    private void OnParry()
    {
        Practise(4);
        if (!Mods.Has(BodyPerk.Riposte)) return;

        riposteUntil = Time.time + 2f;
        CombatVfx.Ripple(player.transform.position + Vector3.up, 0.3f, 2f, Style.Color, 0.35f);
    }

    /// <summary>Multiplier for the swing being dealt right now.</summary>
    public float BlowMultiplier => (Time.time < riposteUntil ? 2f : 1f) *
        (Mods.Has(BodyPerk.RedHour) && player != null && player.HealthNormalized < 0.34f ? 1.2f : 1f);

    private void OnDodge()
    {
        Practise(3);
        if (Mods.Has(BodyPerk.EmptySheath)) riposteUntil = Time.time + 2f;
        if (!Mods.Has(BodyPerk.Afterimage)) return;

        Vector3 at = player.transform.position;
        CombatVfx.Ripple(at + Vector3.up * 0.2f, 0.5f, 7f, Style.Color, 0.5f);
        foreach (Collider near in Physics.OverlapSphere(at, 7f, CombatUtility.EnemyMask()))
        {
            near.GetComponentInParent<ISlowable>()?.ApplySlow(0.35f, 2.5f);
        }
    }

    private void OnFinisher(float damage)
    {
        if (!Mods.Has(BodyPerk.Shockwave)) return;

        Vector3 at = player.transform.position + player.transform.forward * 1.5f;
        DamageInfo info = new DamageInfo
        {
            Damage = damage * 0.45f, PoiseDamage = 20f, Knockback = 6f, IsHeavy = true, Source = player.transform
        };
        CombatUtility.DamageArea(at + Vector3.up, 4f, CombatUtility.EnemyMask(), 1, info, player.transform,
            null, player.transform.forward, 180f);
        CombatVfxKit.Slam(at + Vector3.up * 0.1f, 3f, Style.Color);
        CombatUtility.Shake(0.2f, 0.25f);
    }

    public void OnEnemyDefeated()
    {
        Practise(5);
        if (Mods.Has(BodyPerk.BlackBlood) && player != null) player.Heal(14f);
    }

    private bool TryCheatDeath()
    {
        if (!Mods.Has(BodyPerk.SpareHeart) || Time.time < spareHeartAt) return false;

        spareHeartAt = Time.time + 120f;
        CombatVfx.Ripple(player.transform.position + Vector3.up, 0.3f, 5f, Color.red, 0.8f);
        Announced?.Invoke("The spare heart starts.");
        return true;
    }

    // ---------------------------------------------------------------- Weapon

    /// <summary>A generated stand-in weapon for Edge and Colossus, held only on foot.</summary>
    private void ShowWeapon()
    {
        if (player == null || player.VisualRoot == null) return;

        bool armed = (StyleId)data.style == StyleId.Edge || (StyleId)data.style == StyleId.Colossus;
        if (weaponStyle != data.style)
        {
            weaponStyle = data.style;
            if (weapon != null) Destroy(weapon);
            weapon = armed ? BuildWeapon((StyleId)data.style) : null;
        }

        if (weapon != null) weapon.SetActive(forms == null || !forms.IsTransformed);
    }

    private GameObject BuildWeapon(StyleId id)
    {
        GameObject root = new GameObject("Weapon");
        root.transform.SetParent(player.VisualRoot, false);
        root.transform.localPosition = new Vector3(0.48f, 1.0f, 0.25f);
        root.transform.localRotation = Quaternion.Euler(35f, 0f, -12f);
        Color black = new Color(0.02f, 0.02f, 0.03f);
        Color light = Style.Color;

        void Piece(string shape, Vector3 at, Vector3 size, Color color, float glow = 0f)
        {
            GameObject part = Prims.Part(root.transform, shape, at, size, color);
            if (glow > 0f) part.GetComponent<Renderer>().sharedMaterial = Prims.Mat(color, glow);
        }

        Piece("Cylinder", new Vector3(0f, 0f, 0f), new Vector3(0.05f, 0.16f, 0.05f), black);
        if (id == StyleId.Edge)
        {
            Piece("Cube", new Vector3(0f, 0.18f, 0f), new Vector3(0.05f, 0.04f, 0.2f), black);
            Piece("Cube", new Vector3(0f, 0.78f, 0f), new Vector3(0.025f, 1.16f, 0.09f), black);
            Piece("Cube", new Vector3(0f, 0.78f, 0.05f), new Vector3(0.012f, 1.12f, 0.012f), light, 3f);
        }
        else
        {
            Piece("Cylinder", new Vector3(0f, 0.6f, 0f), new Vector3(0.06f, 0.5f, 0.06f), black);
            Piece("Cylinder", new Vector3(0f, 1.2f, 0f), new Vector3(0.42f, 0.22f, 0.42f), black);
            Piece("Cylinder", new Vector3(0f, 1.2f, 0f), new Vector3(0.44f, 0.03f, 0.44f), light, 3f);
        }

        return root;
    }

    // ---------------------------------------------------------------- Save

    public BodyData Capture() => JsonUtility.FromJson<BodyData>(JsonUtility.ToJson(data));

    public void Restore(BodyData saved)
    {
        data = saved ?? new BodyData();
        data.owned ??= new List<string>();
        data.installed ??= new List<string>();
        data.nodes ??= new List<string>();
        data.vows ??= new List<string>();
        if (data.mastery == null || data.mastery.Length != FightStyles.All.Length)
        {
            int[] mastery = new int[FightStyles.All.Length];
            if (data.mastery != null) Array.Copy(data.mastery, mastery, Mathf.Min(mastery.Length, data.mastery.Length));
            data.mastery = mastery;
        }

        data.style = Mathf.Clamp(data.style, 0, FightStyles.All.Length - 1);
        data.nodes.RemoveAll(id => TechTree.Find(id) == null);
        data.installed.RemoveAll(id => Find(id) == null || !data.owned.Contains(id));
        Rebuild();
    }

    private static GraftInfo Graft(string id, string name, GraftSlot slot, StyleId style, int depth, int money,
        int mass, int strain, string effect, Action<BodyMods> apply)
    {
        return new GraftInfo
        {
            Id = id, Name = name, Slot = slot, Style = style, Depth = depth, Money = money, Mass = mass,
            Strain = strain, Effect = effect, Apply = apply
        };
    }
}
