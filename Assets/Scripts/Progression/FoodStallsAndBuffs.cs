using System;
using System.Collections.Generic;
using UnityEngine;

public enum ShopVenue { CloudCup, ThirdRail, TeaCart, Greenhouse, KeyAndKettle, NightBakery, NetAndNoodle }

public enum BuffType { Speed, Damage, Chili, EnergySaver }

[Serializable]
public sealed class BuffEntry
{
    public int type;
    public float remaining;
}

public sealed class ShopItem
{
    public string Id;
    public string Name;
    public ShopVenue Venue;
    public int Price;
    public float Heal;
    public float Energy;
    public BuffType? Buff;
    public float Duration;
    public string Effect;
    public string Quote;
}

/// <summary>Food vendors and timed buffs. Buff timers stop while the game is paused.</summary>
[DisallowMultipleComponent]
public sealed class FoodStallsAndBuffs : MonoBehaviour
{
    public const float VipDiscount = 0.3f;

    /// <summary>The place a shop belongs to, or null when it is always open.</summary>
    public static string PlaceOf(ShopVenue venue)
    {
        switch (venue)
        {
            case ShopVenue.Greenhouse: return "Gardens";
            case ShopVenue.KeyAndKettle: return "OldTown";
            case ShopVenue.NightBakery: return "Uptown";
            case ShopVenue.NetAndNoodle: return "Harbor";
            default: return null;
        }
    }

    public static string NameOf(ShopVenue venue)
    {
        switch (venue)
        {
            case ShopVenue.CloudCup: return "Cloud Cup";
            case ShopVenue.ThirdRail: return "Third Rail Diner";
            case ShopVenue.TeaCart: return "Yun's Tea Cart";
            case ShopVenue.Greenhouse: return "The Greenhouse";
            case ShopVenue.KeyAndKettle: return "Key and Kettle";
            case ShopVenue.NightBakery: return "The Night Bakery";
            default: return "Net and Noodle";
        }
    }

    public static readonly ShopItem[] Items =
    {
        Item("strawberry", "Strawberry Cloud", ShopVenue.CloudCup, 6, "+35 HP", "Pink and honest.", heal: 35f),
        Item("mango", "Mango Rush", ShopVenue.CloudCup, 8, "Speed 60s", "Okay, my legs are buzzing.", buff: BuffType.Speed, duration: 60f),
        Item("golden", "Golden Hour", ShopVenue.CloudCup, 18, "Damage 60s", "Tastes like four in the afternoon.", heal: 20f, buff: BuffType.Damage, duration: 60f),
        Item("banana", "Banana Night Shift", ShopVenue.CloudCup, 10, "Energy saver 90s", "They like it too. All of them.", buff: BuffType.EnergySaver, duration: 90f),
        Item("bluetofu", "Blueberry Static", ShopVenue.CloudCup, 7, "+50 energy", "My teeth can hear the radio.", energy: 50f),
        Item("chilifries", "Chili Fries", ShopVenue.ThirdRail, 9, "Chili fire 75s", "Extra chili, zero regrets.", heal: 20f, buff: BuffType.Chili, duration: 75f),
        Item("burger", "Double Burger", ShopVenue.ThirdRail, 12, "+70 HP", "Now that is a meal.", heal: 70f),
        Item("shake", "Malt Shake", ShopVenue.ThirdRail, 8, "+35 energy", "Brain freeze! Worth it.", energy: 35f),
        Item("espresso", "Black Leaf Tea", ShopVenue.TeaCart, 5, "Speed 40s", "Awake. Extremely awake.", buff: BuffType.Speed, duration: 40f),
        Item("pretzel", "Sesame Bun", ShopVenue.TeaCart, 4, "+20 HP", "Still warm.", heal: 20f),

        // These open only where the lamps are lit again.
        Item("firstpear", "First Pear", ShopVenue.Greenhouse, 14, "+90 HP", "It tastes like the tree is relieved.", heal: 90f),
        Item("mossbroth", "Moss Broth", ShopVenue.Greenhouse, 18, "Speed 120s", "Green, in a good way.", buff: BuffType.Speed, duration: 120f),
        Item("ironkettle", "Iron Kettle Stew", ShopVenue.KeyAndKettle, 20, "Damage 120s", "Heavy. I like heavy.", heal: 30f, buff: BuffType.Damage, duration: 120f),
        Item("latchbread", "Latch Bread", ShopVenue.KeyAndKettle, 12, "+70 energy", "Someone unlocked the oven.", energy: 70f),
        Item("blackrye", "Black Rye", ShopVenue.NightBakery, 16, "Energy saver 180s", "They fight over the crust.", buff: BuffType.EnergySaver, duration: 180f),
        Item("moonroll", "Moon Roll", ShopVenue.NightBakery, 15, "+50 HP, +40 energy", "Still warm at three in the morning.", heal: 50f, energy: 40f),
        Item("dockramen", "Dock Ramen", ShopVenue.NetAndNoodle, 24, "Chili fire 150s", "The sea, but angry.", heal: 50f, buff: BuffType.Chili, duration: 150f),
        Item("saltrice", "Salt Rice", ShopVenue.NetAndNoodle, 18, "+120 HP", "My sister makes it like this.", heal: 120f)
    };

    private readonly float[] remaining = new float[4];

    private LevelSystem level;
    private QuestAndStoryManager quests;
    private ActionPlayerController player;
    private GuestManager forms;

    public event Action<ShopItem, int> Purchased;   // (item, price paid)
    public event Action BuffsChanged;

    public float SpeedBonus => IsActive(BuffType.Speed) ? 0.2f : 0f;
    public float DamageBonus => (IsActive(BuffType.Damage) ? 0.25f : 0f) + (IsActive(BuffType.Chili) ? 0.15f : 0f);
    public float DrainMultiplier => IsActive(BuffType.EnergySaver) ? 0.6f : 1f;

    public bool IsActive(BuffType type)
    {
        return remaining[(int)type] > 0f;
    }

    public float GetRemaining(BuffType type)
    {
        return remaining[(int)type];
    }

    public int GetPrice(ShopItem item)
    {
        bool vip = item.Venue == ShopVenue.CloudCup && quests != null && quests.HasVipDiscount;
        return vip ? Mathf.CeilToInt(item.Price * (1f - VipDiscount)) : item.Price;
    }

    public bool Buy(string itemId)
    {
        ShopItem item = Array.Find(Items, candidate => candidate.Id == itemId);
        Resolve();
        if (item == null || level == null || player == null || player.IsDead)
        {
            return false;
        }

        int price = GetPrice(item);
        if (!level.TrySpend(price))
        {
            return false;
        }

        player.Heal(item.Heal);
        if (forms != null) forms.AddEnergy(item.Energy);

        if (item.Buff.HasValue)
        {
            int index = (int)item.Buff.Value;
            remaining[index] = Mathf.Max(remaining[index], item.Duration);
            BuffsChanged?.Invoke();
        }

        Purchased?.Invoke(item, price);
        return true;
    }

    public List<BuffEntry> Capture()
    {
        List<BuffEntry> list = new List<BuffEntry>();
        for (int i = 0; i < remaining.Length; i++)
        {
            if (remaining[i] > 0f) list.Add(new BuffEntry { type = i, remaining = remaining[i] });
        }

        return list;
    }

    public void Restore(List<BuffEntry> saved)
    {
        Array.Clear(remaining, 0, remaining.Length);
        if (saved != null)
        {
            foreach (BuffEntry entry in saved)
            {
                if (entry != null && entry.type >= 0 && entry.type < remaining.Length)
                {
                    remaining[entry.type] = Mathf.Max(0f, entry.remaining);
                }
            }
        }

        BuffsChanged?.Invoke();
    }

    private void Resolve()
    {
        if (level == null) level = FindAnyObjectByType<LevelSystem>();
        if (quests == null) quests = FindAnyObjectByType<QuestAndStoryManager>();
        if (player == null) player = FindAnyObjectByType<ActionPlayerController>();
        if (forms == null) forms = FindAnyObjectByType<GuestManager>();
    }

    private void Start()
    {
        Resolve();
    }

    private void Update()
    {
        for (int i = 0; i < remaining.Length; i++)
        {
            if (remaining[i] <= 0f) continue;

            remaining[i] -= Time.deltaTime;
            if (remaining[i] <= 0f)
            {
                remaining[i] = 0f;
                BuffsChanged?.Invoke();
            }
        }
    }

    private static ShopItem Item(string id, string name, ShopVenue venue, int price, string effect, string quote,
        float heal = 0f, float energy = 0f, BuffType? buff = null, float duration = 0f)
    {
        return new ShopItem
        {
            Id = id,
            Name = name,
            Venue = venue,
            Price = price,
            Effect = effect,
            Quote = quote,
            Heal = heal,
            Energy = energy,
            Buff = buff,
            Duration = duration
        };
    }
}
