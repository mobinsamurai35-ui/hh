using System;
using UnityEngine;

/// <summary>One swing. Gameplay owns these times; CombatMotion stretches the animation to fit them.</summary>
[Serializable]
public sealed class StrikeData
{
    public float Startup;
    public float Active;
    public float Recovery;
    public float Damage;
    public float Poise;
    public float Knockback;
    public float Range;
    public float Lunge;
    public bool IsHeavy;

    public StrikeData(float startup, float active, float recovery, float damage,
        float poise, float knockback, float range, float lunge, bool isHeavy)
    {
        Startup = startup;
        Active = active;
        Recovery = recovery;
        Damage = damage;
        Poise = poise;
        Knockback = knockback;
        Range = range;
        Lunge = lunge;
        IsHeavy = isHeavy;
    }

    public float Total => Startup + Active + Recovery;

    /// <summary>Copies a swing with the body's bonuses applied. The active window never shrinks.</summary>
    public void Fill(StrikeData source, float speed, float damage, float heavy, float poise, float reach)
    {
        Startup = source.Startup / speed;
        Active = source.Active;
        Recovery = source.Recovery / speed;
        Damage = source.Damage * damage * (source.IsHeavy ? heavy : 1f);
        Poise = source.Poise * poise;
        Knockback = source.Knockback;
        Range = source.Range * reach;
        Lunge = source.Lunge;
        IsHeavy = source.IsHeavy;
    }
}

public enum StyleId { Signhand, Brawler, Edge, Swift, Colossus, Choir }

/// <summary>Rules a body can break. Each one is real behaviour, not a number.</summary>
[Flags]
public enum BodyPerk
{
    None = 0,
    EchoSign = 1,        // Signs land a second time, weaker.
    Shockwave = 2,       // The last swing of a combo cracks the ground.
    Riposte = 4,         // After a parry the next hit lands for double.
    Momentum = 8,        // Every hit speeds up the next swings.
    Steadfast = 16,      // Light hits cannot interrupt a swing.
    LampDrinker = 32,    // Hits landed as a being feed the light back.
    Afterimage = 64,     // Rolling through a blow slows everyone near.
    BlackBlood = 128,    // Each kill heals.
    SpareHeart = 256,    // Survives one killing blow every two minutes.
    RedHour = 512,       // Hits harder under a third of health.
    FourSigns = 1024,    // Four-letter signs without being a Shinobi.
    EmptySheath = 2048   // A perfect roll doubles the next hit.
}

/// <summary>Bonuses a body adds up from its style and grafts. All start at "no change".</summary>
public sealed class BodyMods
{
    public float Melee = 1f;
    public float Poise = 1f;
    public float Reach = 1f;
    public float AttackSpeed = 1f;
    public float MoveSpeed = 1f;
    public float SignPower = 1f;
    public float SignCost = 1f;
    public float ParryBonus;
    public float StaminaRegen = 1f;
    public float RollCost = 1f;
    public float RollSpeed = 1f;
    public float Health;
    public float HealthScale = 1f;
    public float Guard;
    public float Toughness;
    public float Drain = 1f;
    public float BeingPower = 1f;
    public float HeavyDamage = 1f;
    public float SignHaste = 1f;
    public int SummonSlots = 1;
    public float SummonPower = 1f;
    public float SummonTime = 1f;
    public int VowSlots = 1;
    public float VowPower = 1f;
    public BodyPerk Perks;

    public bool Has(BodyPerk perk) => (Perks & perk) != 0;
}

/// <summary>A way of fighting: its own swings, its own body, and one rule it breaks once mastered.</summary>
public sealed class StyleInfo
{
    public StyleId Id;
    public string Name;
    public string[] Titles;        // Earned at mastery 0, 3, 6 and 10.
    public string Nature;
    public string VowText;         // What it teaches a being it has vowed to.
    public Color Color;
    public StrikeData[] Combo;     // The last swing needs mastery 3.
    public StrikeData Roll;
    public StrikeData Sprint;
    public BodyPerk Perk;          // Free at mastery 6.
    public string PerkText;
    public Action<BodyMods> Apply;
}

public static class FightStyles
{
    public static readonly StyleInfo[] All =
    {
        new StyleInfo
        {
            Id = StyleId.Signhand, Name = "Shinobi",
            Titles = new[] { "Ink Novice", "Shinobi", "Sign Master", "Ninefold Sage" },
            VowText = "Its special returns 25% sooner",
            Color = new Color(0.66f, 0.55f, 1f),
            Nature = "Hold X and write signs with W A S D. Weak fists, strong words.",
            Combo = new[]
            {
                Swing(0.10f, 0.10f, 0.24f, 7f, 8f, 1.5f, 1.5f, 1.5f),
                Swing(0.10f, 0.10f, 0.26f, 8f, 9f, 2f, 1.5f, 1.5f),
                Swing(0.16f, 0.12f, 0.36f, 14f, 22f, 7f, 2f, 0f, true)
            },
            Roll = Swing(0.08f, 0.12f, 0.30f, 10f, 12f, 4f, 1.7f, 2f),
            Sprint = Swing(0.14f, 0.14f, 0.38f, 13f, 18f, 6f, 2f, 5f, true),
            Perk = BodyPerk.EchoSign, PerkText = "Every sign lands twice",
            Apply = m => { m.SignPower *= 1.45f; m.SignCost *= 0.8f; }
        },
        new StyleInfo
        {
            Id = StyleId.Brawler, Name = "Berserker",
            Titles = new[] { "Street Fist", "Berserker", "Guardbreaker", "Red Calamity" },
            VowText = "+10% more damage",
            Color = new Color(1f, 0.52f, 0.25f),
            Nature = "Close, loud and hard to push back. Breaks guards.",
            Combo = new[]
            {
                Swing(0.10f, 0.10f, 0.22f, 10f, 14f, 1.5f, 1.4f, 2.5f),
                Swing(0.10f, 0.10f, 0.22f, 11f, 14f, 1.5f, 1.4f, 2.5f),
                Swing(0.13f, 0.12f, 0.28f, 14f, 20f, 3f, 1.5f, 3f),
                Swing(0.26f, 0.14f, 0.50f, 27f, 42f, 8f, 1.8f, 3.5f, true)
            },
            Roll = Swing(0.10f, 0.14f, 0.34f, 17f, 24f, 5f, 1.6f, 4.5f),
            Sprint = Swing(0.17f, 0.18f, 0.44f, 22f, 34f, 8f, 1.8f, 9f, true),
            Perk = BodyPerk.Shockwave, PerkText = "Finishers crack the ground",
            Apply = m => { m.Poise *= 1.2f; m.StaminaRegen *= 1.1f; m.Toughness += 10f; }
        },
        new StyleInfo
        {
            Id = StyleId.Edge, Name = "Ronin",
            Titles = new[] { "Stray Blade", "Ronin", "Kensei", "Sword Saint" },
            VowText = "Its first ability returns 25% sooner",
            Color = new Color(0.62f, 0.82f, 1f),
            Nature = "A blade of black glass. Reach, timing and the parry.",
            Combo = new[]
            {
                Swing(0.15f, 0.12f, 0.30f, 14f, 11f, 2f, 2.4f, 2f),
                Swing(0.15f, 0.12f, 0.32f, 15f, 11f, 2f, 2.4f, 2f),
                Swing(0.24f, 0.14f, 0.46f, 26f, 26f, 5f, 2.8f, 4f, true),
                Swing(0.32f, 0.16f, 0.60f, 36f, 32f, 6f, 3.1f, 6f, true)
            },
            Roll = Swing(0.12f, 0.14f, 0.34f, 19f, 16f, 3f, 2.6f, 5f),
            Sprint = Swing(0.18f, 0.16f, 0.46f, 24f, 24f, 5f, 2.9f, 8f, true),
            Perk = BodyPerk.Riposte, PerkText = "After a parry, the next hit doubles",
            Apply = m => m.ParryBonus += 0.05f
        },
        new StyleInfo
        {
            Id = StyleId.Swift, Name = "Phantom",
            Titles = new[] { "Runner", "Phantom", "Ghoststep", "Unseen" },
            VowText = "It moves 10% faster",
            Color = new Color(0.80f, 0.84f, 0.90f),
            Nature = "Five quick cuts and gone. Rolls are cheap, mistakes are not.",
            Combo = new[]
            {
                Swing(0.07f, 0.08f, 0.15f, 6f, 5f, 0.8f, 1.6f, 3f),
                Swing(0.07f, 0.08f, 0.15f, 6f, 5f, 0.8f, 1.6f, 3f),
                Swing(0.07f, 0.08f, 0.16f, 7f, 6f, 1f, 1.6f, 3f),
                Swing(0.08f, 0.08f, 0.18f, 9f, 7f, 1.5f, 1.7f, 3.5f),
                Swing(0.15f, 0.12f, 0.34f, 18f, 18f, 4f, 2f, 7f, true)
            },
            Roll = Swing(0.05f, 0.12f, 0.22f, 15f, 12f, 3f, 1.9f, 8f),
            Sprint = Swing(0.10f, 0.16f, 0.32f, 17f, 16f, 4f, 2f, 12f, true),
            Perk = BodyPerk.Momentum, PerkText = "Hits build speed, up to +30%",
            Apply = m => { m.MoveSpeed *= 1.12f; m.RollCost *= 0.65f; m.RollSpeed *= 1.2f; m.Health -= 10f; }
        },
        new StyleInfo
        {
            Id = StyleId.Colossus, Name = "Titan",
            Titles = new[] { "Porter", "Titan", "Bulwark", "Moving Mountain" },
            VowText = "+40 health while you are it",
            Color = new Color(0.80f, 0.46f, 0.26f),
            Nature = "Two hands, one iron weight. Slow, and nothing stays standing.",
            Combo = new[]
            {
                Swing(0.34f, 0.16f, 0.52f, 30f, 38f, 7f, 2.3f, 2f, true),
                Swing(0.38f, 0.16f, 0.58f, 35f, 44f, 8f, 2.4f, 2f, true),
                Swing(0.52f, 0.18f, 0.80f, 58f, 70f, 12f, 2.8f, 3f, true)
            },
            Roll = Swing(0.24f, 0.16f, 0.50f, 28f, 36f, 7f, 2.3f, 3f, true),
            Sprint = Swing(0.30f, 0.20f, 0.62f, 40f, 50f, 10f, 2.5f, 8f, true),
            Perk = BodyPerk.Steadfast, PerkText = "Light hits cannot stop your swing",
            Apply = m => { m.MoveSpeed *= 0.92f; m.RollCost *= 1.25f; m.Guard += 0.12f; m.Toughness += 30f; m.Health += 25f; }
        },
        new StyleInfo
        {
            Id = StyleId.Choir, Name = "Summoner",
            Titles = new[] { "Lamp Whisperer", "Summoner", "Dark Shepherd", "Lord of the Choir" },
            VowText = "It stays 50% longer when called",
            Color = new Color(1f, 0.8f, 0.42f),
            Nature = "C calls beings to fight beside you. Two at once, and more later.",
            Combo = new[]
            {
                Swing(0.12f, 0.12f, 0.28f, 9f, 10f, 2f, 1.6f, 2f),
                Swing(0.12f, 0.12f, 0.30f, 11f, 12f, 2.5f, 1.6f, 2f),
                Swing(0.20f, 0.14f, 0.42f, 19f, 28f, 6f, 1.9f, 3f, true)
            },
            Roll = Swing(0.10f, 0.14f, 0.35f, 14f, 18f, 4f, 1.8f, 4f),
            Sprint = Swing(0.16f, 0.16f, 0.42f, 17f, 25f, 6f, 2f, 7f, true),
            Perk = BodyPerk.LampDrinker, PerkText = "Hits landed as a being return light",
            Apply = m => { m.Drain *= 0.75f; m.BeingPower *= 1.1f; m.SummonSlots += 1; m.SummonPower *= 1.3f; m.SummonTime *= 1.4f; }
        }
    };

    public static StyleInfo Get(StyleId id) => All[(int)id];

    private static StrikeData Swing(float startup, float active, float recovery, float damage, float poise,
        float knockback, float range, float lunge, bool heavy = false)
    {
        // Weight is time: a coil you can see, a beat, then the blow. The numbers above only rank the styles.
        startup = 0.16f + startup * 1.15f;
        active = Mathf.Max(0.12f, active * 1.15f);
        recovery = 0.10f + recovery * 1.25f;
        damage *= 1.45f;
        poise *= 1.35f;
        return new StrikeData(startup, active, recovery, damage, poise, knockback, range, lunge, heavy);
    }
}
