using System;
using System.Collections.Generic;
using UnityEngine;

public enum ShopVenue { MrSmoothy, BurgerShack, CoffeeCart }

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
public sealed class SmoothyShopAndBuffs : MonoBehaviour
{
    public const float VipDiscount = 0.3f;

    public static readonly ShopItem[] Items =
    {
        Item("strawberry", "Strawberry Blast", ShopVenue.MrSmoothy, 6, "+35 HP", "Classic. Never lets me down.", heal: 35f),
        Item("mango", "Mango Rush", ShopVenue.MrSmoothy, 8, "Speed 60s", "Okay, my legs are buzzing.", buff: BuffType.Speed, duration: 60f),
        Item("golden", "Golden Smoothy", ShopVenue.MrSmoothy, 18, "Damage 60s", "Liquid victory!", heal: 20f, buff: BuffType.Damage, duration: 60f),
        Item("banana", "Banana Charger", ShopVenue.MrSmoothy, 10, "Energy saver 90s", "The watch likes potassium. Who knew?", buff: BuffType.EnergySaver, duration: 90f),
        Item("bluetofu", "Blueberry-Tofu", ShopVenue.MrSmoothy, 7, "+50 energy", "Blueberry and TOFU? My tongue wants a lawyer!", energy: 50f),
        Item("chilifries", "Chili Fries", ShopVenue.BurgerShack, 9, "Chili fire 75s", "Extra chili, zero regrets.", heal: 20f, buff: BuffType.Chili, duration: 75f),
        Item("burger", "Double Burger", ShopVenue.BurgerShack, 12, "+70 HP", "Now that is a meal.", heal: 70f),
        Item("shake", "Malt Shake", ShopVenue.BurgerShack, 8, "+35 energy", "Brain freeze! Worth it.", energy: 35f),
        Item("espresso", "Espresso", ShopVenue.CoffeeCart, 5, "Speed 40s", "I can hear colors.", buff: BuffType.Speed, duration: 40f),
        Item("pretzel", "Warm Pretzel", ShopVenue.CoffeeCart, 4, "+20 HP", "Salty, twisty, perfect.", heal: 20f)
    };

    private readonly float[] remaining = new float[4];

    private LevelSystem level;
    private QuestAndStoryManager quests;
    private ActionPlayerController player;
    private UltimatrixFormManager forms;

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
        bool vip = item.Venue == ShopVenue.MrSmoothy && quests != null && quests.HasVipDiscount;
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
        if (forms == null) forms = FindAnyObjectByType<UltimatrixFormManager>();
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
