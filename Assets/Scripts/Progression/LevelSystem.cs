using System;
using UnityEngine;

public enum HeroSkill { Hp, En, Dmg, Agi, Ult }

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
        "Rookie Hero", "Neighborhood Hero", "City Guardian", "Plumber Ace", "Planetary Champion",
        "Hero of the Universe"
    };

    private static readonly int[] RankLevels = { 1, 3, 6, 10, 15, 22 };

    private LevelData data = new LevelData();
    private ActionPlayerController player;
    private UltimatrixFormManager forms;
    private AlienAbilityController abilities;
    private RexEventAndAllyAI rex;
    private RelationshipSystem bonds;
    private QuestAndStoryManager quests;
    private SmoothyShopAndBuffs shop;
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
    public int Fame { get; private set; } = 10;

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
    public float UltimateDamageMultiplier => 1f + data.ult * 0.05f;
    public float UltimateDrainMultiplier => 1f - data.ult * 0.04f;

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

    public void AddFame(int amount)
    {
        float bonus = bonds != null ? bonds.FameMultiplier : 1f;
        Fame = Mathf.Max(0, Fame + Mathf.RoundToInt(amount * bonus));
        WalletChanged?.Invoke();
    }

    public LevelData Capture()
    {
        return JsonUtility.FromJson<LevelData>(JsonUtility.ToJson(data));
    }

    public void Restore(LevelData saved, int money, int fame)
    {
        data = saved ?? new LevelData();
        data.level = Mathf.Clamp(data.level, 1, MaxLevel);
        Money = Mathf.Max(0, money);
        Fame = Mathf.Max(0, fame);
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
        if (forms == null) forms = FindAnyObjectByType<UltimatrixFormManager>();
        if (abilities == null) abilities = FindAnyObjectByType<AlienAbilityController>();
        if (rex == null) rex = FindAnyObjectByType<RexEventAndAllyAI>();
        if (bonds == null) bonds = FindAnyObjectByType<RelationshipSystem>();
        if (quests == null) quests = FindAnyObjectByType<QuestAndStoryManager>();
        if (shop == null) shop = FindAnyObjectByType<SmoothyShopAndBuffs>();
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
            damage *= 1f + bonds.KevinDamageBonus;
            recharge += bonds.GwenRegenBonus;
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

        if (forms != null && forms.IsUltimate)
        {
            damage *= UltimateDamageMultiplier;
        }

        if (player != null) player.SetExternalStats(health, speed, damage);
        if (forms != null) forms.SetExternalStats(energy, recharge, drain, drain * UltimateDrainMultiplier);
        if (abilities != null) abilities.ExternalDamageMultiplier = damage;
        if (rex != null) rex.SetPlayerLevel(data.level);
    }
}
