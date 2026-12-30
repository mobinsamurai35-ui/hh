using System;
using UnityEngine;

public enum HeroSkill { Hp, En, Dmg, Agi, Ult }

/// <summary>
/// Magic is the fifth skill, and all of Kian's bargain with the beings hangs on it: first one of them comes when he calls,
/// then two, then three; late in the story he can become one himself while the others still stand beside him.
/// </summary>
public static class Magic
{
    public const int SecondBeing = 3, ThirdBeing = 6, Become = 8, Awaken = 10;

    public static int Rank => LevelSystem.Instance != null ? LevelSystem.Instance.GetRank(HeroSkill.Ult) : 0;
    public static int Beings => Rank >= ThirdBeing ? 3 : Rank >= SecondBeing ? 2 : 1;
    public static bool CanBecome => Rank >= Become;
    public static bool CanAwaken => Rank >= Awaken;

    /// <summary>What he can do now, and what the next step brings.</summary>
    public static string Describe()
    {
        string now = CanBecome ? "Three beside you, and you can become one" : Beings == 1 ? "One being fights beside you" : (Beings == 2 ? "Two" : "Three") + " beings fight beside you";
        string next = Rank < SecondBeing ? "   Rank 3: two" : Rank < ThirdBeing ? "   Rank 6: three" : Rank < Become ? "   Rank 8: become one" : Rank < Awaken ? "   Rank 10: awaken it" : string.Empty;
        return now + next;
    }
}

[Serializable]
public sealed class LevelData
{
    public int level = 1;
    public int xp;
    public int skillPoints;
    public int hp;
    public int en;
    public int dmg;
    public int agi;
    public int ult;
}

/// <summary>XP, ranks, skills and wallet. Also feeds every stat bonus into the combat scripts.</summary>
[DisallowMultipleComponent]
public sealed class LevelSystem : MonoBehaviour
{
    public const int MaxLevel = 30;
    public const int MaxSkillRank = 10;

    private static readonly string[] Ranks =
    {
        "Weightless", "Lamp Hand", "Night Warden", "Street Legend", "Court Breaker",
        "Keeper of Vesper"
    };

    private static readonly int[] RankLevels = { 1, 3, 6, 10, 15, 22 };

    private LevelData data = new LevelData();
    private static LevelSystem instance;

    public static LevelSystem Instance => instance != null ? instance : (instance = FindAnyObjectByType<LevelSystem>());

    private ActionPlayerController player;
    private GuestManager forms;
    private GuestAbilityController abilities;
    private RivalEncounterAI rival;
    private RelationshipSystem bonds;
    private QuestAndStoryManager quests;
    private FoodStallsAndBuffs shop;
    private float nextSync;

    public event Action<int> LeveledUp;
    public event Action<int, int, int> XpChanged;   // (xp, xpToNext, level)
    public event Action StatsChanged;
    public event Action WalletChanged;

    public int Level => data.level;
    public int Xp => data.xp;
    public int SkillPoints => data.skillPoints;
    public int XpToNext => 100 + (data.level - 1) * 60;
    public int Money { get; private set; } = 35;
    public int Hope { get; private set; } = 10;

    public string RankName
    {
        get
        {
            int index = 0;
            for (int i = 0; i < RankLevels.Length; i++)
            {
                if (data.level >= RankLevels[i])
                {
                    index = i;
                }
            }

            return Ranks[index];
        }
    }

    // Skill multipliers.
    public float HealthBonus => data.hp * 10f;
    public float EnergyBonus => data.en * 10f;
    public float DamageMultiplier => 1f + data.dmg * 0.05f;
    public float SpeedMultiplier => 1f + data.agi * 0.03f;
    public float AwakenedDamageMultiplier => 1f + data.ult * 0.05f;
    public float AwakenedDrainMultiplier => 1f - data.ult * 0.04f;

    public int GetRank(HeroSkill skill)
    {
        switch (skill)
        {
            case HeroSkill.Hp: return data.hp;
            case HeroSkill.En: return data.en;
            case HeroSkill.Dmg: return data.dmg;
            case HeroSkill.Agi: return data.agi;
            default: return data.ult;
        }
    }

    public bool TrySpendSkillPoint(HeroSkill skill)
    {
        if (data.skillPoints <= 0 || GetRank(skill) >= MaxSkillRank)
        {
            return false;
        }

        data.skillPoints--;
        switch (skill)
        {
            case HeroSkill.Hp: data.hp++; break;
            case HeroSkill.En: data.en++; break;
            case HeroSkill.Dmg: data.dmg++; break;
            case HeroSkill.Agi: data.agi++; break;
            default: data.ult++; break;
        }

        StatsChanged?.Invoke();
        return true;
    }

    public void AddXp(int amount)
    {
        if (amount <= 0 || data.level >= MaxLevel)
        {
            return;
        }

        data.xp += amount;
        while (data.level < MaxLevel && data.xp >= XpToNext)
        {
            data.xp -= XpToNext;
            data.level++;
            data.skillPoints++;
            LeveledUp?.Invoke(data.level);
        }

        if (data.level >= MaxLevel)
        {
            data.xp = 0;
        }

        XpChanged?.Invoke(data.xp, XpToNext, data.level);
        StatsChanged?.Invoke();
    }

    public void AddMoney(int amount)
    {
        Money = Mathf.Max(0, Money + amount);
        WalletChanged?.Invoke();
    }

    public bool TrySpend(int amount)
    {
        if (amount < 0 || amount > Money)
        {
            return false;
        }

        AddMoney(-amount);
        return true;
    }

    public void AddHope(int amount)
    {
        float bonus = bonds != null ? bonds.HopeMultiplier : 1f;
        Hope = Mathf.Max(0, Hope + Mathf.RoundToInt(amount * bonus));
        WalletChanged?.Invoke();
    }

    public LevelData Capture()
    {
        return JsonUtility.FromJson<LevelData>(JsonUtility.ToJson(data));
    }

    public void Restore(LevelData saved, int money, int hope)
    {
        data = saved ?? new LevelData();
        data.level = Mathf.Clamp(data.level, 1, MaxLevel);
        Money = Mathf.Max(0, money);
        Hope = Mathf.Max(0, hope);
        XpChanged?.Invoke(data.xp, XpToNext, data.level);
        StatsChanged?.Invoke();
        WalletChanged?.Invoke();
    }

    [ContextMenu("Debug/Add 500 XP")]
    private void DebugAddXp()
    {
        AddXp(500);
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime < nextSync)
        {
            return;
        }

        nextSync = Time.unscaledTime + 0.25f;
        Resolve();
        ApplyStats();
    }

    private void Resolve()
    {
        if (player == null) player = FindAnyObjectByType<ActionPlayerController>();
        if (forms == null) forms = FindAnyObjectByType<GuestManager>();
        if (abilities == null) abilities = FindAnyObjectByType<GuestAbilityController>();
        if (rival == null) rival = FindAnyObjectByType<RivalEncounterAI>();
        if (bonds == null) bonds = FindAnyObjectByType<RelationshipSystem>();
        if (quests == null) quests = FindAnyObjectByType<QuestAndStoryManager>();
        if (shop == null) shop = FindAnyObjectByType<FoodStallsAndBuffs>();
    }

    private void ApplyStats()
    {
        float health = HealthBonus;
        float energy = EnergyBonus;
        float damage = DamageMultiplier;
        float speed = SpeedMultiplier;
        float recharge = 1f;
        float drain = 1f;

        if (bonds != null)
        {
            health += bonds.MaxHealthBonus;
            damage *= 1f + bonds.IlseDamageBonus;
            recharge += bonds.TaraRegenBonus;
        }

        if (quests != null)
        {
            health += quests.BonusMaxHealth;
            energy += quests.BonusMaxEnergy;
        }

        if (shop != null)
        {
            damage *= 1f + shop.DamageBonus;
            speed *= 1f + shop.SpeedBonus;
            drain = shop.DrainMultiplier;
        }

        MassProgression growth = MassProgression.Instance;
        if (growth != null) health += growth.HealthBonus;

        float abilityDamage = 1f;
        if (BodySystem.Instance != null)
        {
            BodyMods mods = BodySystem.Instance.Mods;
            health += mods.Health;
            health = (100f + health) * mods.HealthScale - 100f;   // Overload eats into the whole bar.
            speed *= mods.MoveSpeed;
            drain *= mods.Drain;
            if (forms != null && forms.IsTransformed)
            {
                string being = forms.CurrentForm.id;
                abilityDamage = mods.BeingPower;
                if (BodySystem.Instance.Teaches(StyleId.Swift, being)) speed *= 1.1f;
                if (BodySystem.Instance.Teaches(StyleId.Colossus, being)) health += 40f;
            }
        }

        if (forms != null && forms.IsAwakened)
        {
            damage *= AwakenedDamageMultiplier;
        }

        if (player != null) player.SetExternalStats(health, speed, damage);
        if (forms != null) forms.SetExternalStats(energy, recharge, drain, drain * AwakenedDrainMultiplier);
        if (abilities != null) abilities.ExternalDamageMultiplier = damage * abilityDamage;
        if (rival != null) rival.SetPlayerLevel(data.level);
    }
}
