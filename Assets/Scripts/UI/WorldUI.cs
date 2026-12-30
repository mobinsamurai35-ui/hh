using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// World markers, pickups and progression HUD. F talks, shops or plays; H gifts a snack.
/// Menus come from FullMenusUI when present; otherwise K and number keys work here.
/// </summary>
[DisallowMultipleComponent]
public sealed class WorldUI : MonoBehaviour
{
    private sealed class Spot
    {
        public string Label;
        public string Contact;
        public ShopVenue Venue;
        public bool Arcade;
        public string Place;          // A heart that can be given its core back, or a shop that needs a living district.
        public GameObject Marker;
        public Vector3 Position;
    }

    private sealed class Pickup
    {
        public string Quest;
        public int Index;
        public GameObject Visual;
    }

    private sealed class Toast
    {
        public CanvasGroup Group;
        public float Age;
    }

    private static readonly Color Gold = UITheme.Gold;
    private static readonly Color Emerald = UITheme.Lime;

    private readonly List<Spot> spots = new List<Spot>();
    private readonly List<Pickup> pickups = new List<Pickup>();
    private readonly List<Toast> toasts = new List<Toast>();
    private readonly List<GameObject> landmarkMarks = new List<GameObject>();
    private readonly List<TextMesh> labels = new List<TextMesh>();

    private LevelSystem level;
    private RelationshipSystem bonds;
    private QuestAndStoryManager quests;
    private FoodStallsAndBuffs shop;
    private ActionPlayerController player;
    private RivalEncounterAI rival;
    private GuestAbilityController abilities;
    private FullMenusUI menus;
    private GuestManager forms;
    private Spot nearbySpot;

    /// <summary>
    /// True while a contact/shop/arcade marker is in reach and F may be used by this script.
    /// InteractableScanner yields its own F interaction on those frames so one press never fires twice.
    /// </summary>
    public bool HasNearbySpot => nearbySpot != null;

    private Font font;
    private Transform canvas;
    private Text status;
    private Text levelNumber;
    private Text buffs;
    private GameObject progressCard;
    private GameObject trackerRoot;
    private GameObject toastRoot;
    private Text tracker;
    private Text prompt;
    private Text menu;
    private UILiquidBar xpBar;
    private GameObject menuPanel;
    private GameObject promptPanel;
    private Spot openShop;
    private InteractableScanner scanner;
    private Text usePrompt;
    private GameObject usePanel;
    private Text signText;
    private GameObject signPanel;
    private string useText = string.Empty;
    private bool skillsOpen;
    private float nextRefresh;

    private void Start()
    {
        level = FindAnyObjectByType<LevelSystem>();
        bonds = FindAnyObjectByType<RelationshipSystem>();
        quests = FindAnyObjectByType<QuestAndStoryManager>();
        shop = FindAnyObjectByType<FoodStallsAndBuffs>();
        player = FindAnyObjectByType<ActionPlayerController>();
        forms = FindAnyObjectByType<GuestManager>();
        menus = FindAnyObjectByType<FullMenusUI>();

        if (level == null || bonds == null || quests == null || shop == null)
        {
            Debug.LogError("WorldUI needs the level, bond, quest and shop systems.", this);
            enabled = false;
            return;
        }

        BuildCanvas();
        BuildWorld();

        level.LeveledUp += OnLevelUp;
        bonds.BondLeveledUp += OnBondUp;
        bonds.Chatted += OnChatted;
        bonds.PerkTriggered += Say;
        quests.ChapterCompleted += OnChapter;
        quests.SideQuestCompleted += OnSideQuest;
        if (MassProgression.Instance != null) MassProgression.Instance.Announced += Say;
        if (BodySystem.Instance != null) BodySystem.Instance.Announced += Say;
        if (WeightHunt.Instance != null) WeightHunt.Instance.Announced += Say;
        PowerMastery.Grew += Grown;
        if (SummonSystem.Instance != null) SummonSystem.Instance.Failed += Say;
        if (forms != null) forms.Refused += Say;
        if (MassProgression.Instance != null) MassProgression.Instance.Freed += OnFreed;
        shop.Purchased += OnPurchased;
    }

    private void OnDestroy()
    {
        if (level != null) level.LeveledUp -= OnLevelUp;
        if (bonds != null)
        {
            bonds.BondLeveledUp -= OnBondUp;
            bonds.Chatted -= OnChatted;
            bonds.PerkTriggered -= Say;
        }

        if (quests != null)
        {
            quests.ChapterCompleted -= OnChapter;
            quests.SideQuestCompleted -= OnSideQuest;
        }

        if (shop != null) shop.Purchased -= OnPurchased;
        if (MassProgression.Instance != null) MassProgression.Instance.Announced -= Say;
        if (BodySystem.Instance != null) BodySystem.Instance.Announced -= Say;
        if (WeightHunt.Instance != null) WeightHunt.Instance.Announced -= Say;
        PowerMastery.Grew -= Grown;
        if (SummonSystem.Instance != null) SummonSystem.Instance.Failed -= Say;
        if (forms != null) forms.Refused -= Say;
        if (MassProgression.Instance != null) MassProgression.Instance.Freed -= OnFreed;
        if (rival != null) rival.BanterSpoken -= OnBanter;
        if (abilities != null)
        {
            abilities.QuoteSpoken -= OnQuote;
            abilities.AbilityFailed -= Say;
            abilities.SignChanged -= OnSign;
        }

        if (scanner != null) scanner.PromptChanged -= OnUsePrompt;
    }

    /// <summary>Shows the letters as they are written, and the sign they spell.</summary>
    private void OnSign(string word, GuestAbilityController.SignInfo sign)
    {
        signPanel.SetActive(word != null);
        if (word == null) return;

        string letters = word.Length == 0 ? "W  A  S  D" : string.Join("  ", word.ToCharArray());
        signText.text = sign == null ? letters : letters + "     <color=#FFE2A0><b>" + sign.Name + "</b></color>";
    }

    private void OnFreed(string place)
    {
        foreach (Spot spot in spots) if (spot.Place == place) Say(spot.Label + " is open.");
        if (menus == null) return;

        foreach (CityDistrict district in DistrictLife.Captive)
        {
            if (district.ToString() == place) menus.ShowDistrictBanner(CityMap.DistrictName(DistrictLife.HeartOf(district)) + " breathes");
        }
    }

    private void OnUsePrompt(string value) => useText = value;

    private void OnLevelUp(int value) => Say("LEVEL " + value + "!  " + level.RankName + "  (K for skills)");
    private void OnBondUp(string id, int value) => Say("Bond up: " + Title(id) + " is now level " + value);
    private void OnChatted(string id, string line)
    {
        if (menus != null) menus.ShowDialog(Title(id), line);
        else Say(Title(id) + ": " + line);
    }

    private void OnChapter(int number) => Say("CHAPTER " + number + " COMPLETE");
    private void OnSideQuest(QuestAndStoryManager.SideQuest quest) => Say(quest.Title + " complete!  +$" + quest.Money);
    private void OnPurchased(ShopItem item, int price) => Say("Kian: " + item.Quote);
    private void OnBanter(string line) => Say("Sable: " + line);
    private void OnQuote(string line) => Say("" + line);

    private static string Title(string id) => char.ToUpperInvariant(id[0]) + id.Substring(1);

    private void Update()
    {
        ApplyVisibility();
        ShowUsePrompt();
        AnimateToasts();
        AnimatePickups();

        if (player == null)
        {
            player = FindAnyObjectByType<ActionPlayerController>();
            nearbySpot = null;
            return;
        }

        Spot near = NearestSpot();
        nearbySpot = CanUseSpot(near) ? near : null;
        HandleInput(near);

        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.2f;
            Subscribe();
            Refresh(near);
        }
    }

    private void Subscribe()
    {
        if (scanner == null)
        {
            scanner = FindAnyObjectByType<InteractableScanner>();
            if (scanner != null) scanner.PromptChanged += OnUsePrompt;
        }

        if (rival == null)
        {
            rival = FindAnyObjectByType<RivalEncounterAI>();
            if (rival != null) rival.BanterSpoken += OnBanter;
        }

        if (abilities == null)
        {
            abilities = FindAnyObjectByType<GuestAbilityController>();
            if (abilities != null)
            {
                abilities.QuoteSpoken += OnQuote;
                abilities.AbilityFailed += Say;
                abilities.SignChanged += OnSign;
            }
        }
    }

    private void ApplyVisibility()
    {
        progressCard.SetActive(UISettings.IsVisible(UIElement.ProgressCard));
        buffs.enabled = progressCard.activeSelf;
        trackerRoot.SetActive(UISettings.IsVisible(UIElement.QuestTracker));
        toastRoot.SetActive(UISettings.IsVisible(UIElement.Notifications));

        bool tags = UISettings.IsVisible(UIElement.NameTags);
        foreach (TextMesh label in labels) label.gameObject.SetActive(tags);

        if (!UISettings.IsVisible(UIElement.InteractPrompt)) promptPanel.SetActive(false);
    }

    /// <summary>The InteractableScanner prompt, stacked above the talk and shop card.</summary>
    private void ShowUsePrompt()
    {
        bool show = useText.Length > 0 && UISettings.IsVisible(UIElement.InteractPrompt);
        usePanel.SetActive(show);
        if (show) usePrompt.text = useText;
    }

    // ---------------------------------------------------------------- World

    private void BuildWorld()
    {
        AddContact("tara", new Vector3(8.5f, 0.2f, -44f));
        AddContact("ilse", new Vector3(-8.5f, 0.2f, -46f));
        AddContact("adaeze", new Vector3(8.5f, 0.2f, -14f));
        AddContact("mina", new Vector3(-8.5f, 0.2f, 4f));
        AddContact("yun", new Vector3(-8.5f, 0.2f, 22f));
        AddContact("pim", new Vector3(8.5f, 0.2f, 40f));
        AddVenue("Cloud Cup", ShopVenue.CloudCup, new Vector3(10f, 0.2f, -35f), Emerald);
        AddVenue("Third Rail Diner", ShopVenue.ThirdRail, new Vector3(-9f, 0.2f, -20f), new Color(1f, 0.4f, 0.1f));
        AddVenue("Yun's Tea Cart", ShopVenue.TeaCart, new Vector3(-9f, 0.2f, 34f), Gold);

        AddFreedShop(ShopVenue.Greenhouse, CityDistrict.Gardens, new Color(0.78f, 0.74f, 0.42f));
        AddFreedShop(ShopVenue.KeyAndKettle, CityDistrict.OldTown, new Color(0.86f, 0.72f, 0.46f));
        AddFreedShop(ShopVenue.NightBakery, CityDistrict.Uptown, new Color(1f, 0.75f, 0.4f));
        AddFreedShop(ShopVenue.NetAndNoodle, CityDistrict.Harbor, new Color(1f, 0.45f, 0.35f));

        if (menus != null)
        {
            Vector3 arcade = new Vector3(9f, 0.2f, 26f);
            spots.Add(new Spot { Label = "Crane Dancers", Arcade = true, Position = arcade });
            AddBeacon("Crane Dancers", arcade, Gold);
        }

        AddPickups("cloudcup", new Color(1f, 0.35f, 0.65f),
            new Vector3(-9f, 1f, -28f), new Vector3(-86f, 1f, 38f), new Vector3(226f, 1f, -112f));
        AddPickups("ilse", new Color(1f, 0.70f, 0.34f),
            new Vector3(9f, 1f, -52f), new Vector3(38f, 1f, -86f), new Vector3(156f, 1f, -182f));

        foreach (Vector3 landmark in quests.Landmarks)
        {
            GameObject mark = new GameObject("Landmark");
            mark.transform.position = landmark;
            CombatVfxKit.Swirl(mark.transform, 1.6f, 3f, Gold * 0.7f, 14f);
            landmarkMarks.Add(mark);
        }
    }

    private void AddContact(string id, Vector3 position)
    {
        spots.Add(new Spot { Label = Title(id), Contact = id, Position = position });
        AddBeacon(Title(id), position, Emerald);
    }

    private void AddVenue(string label, ShopVenue venue, Vector3 position, Color color)
    {
        spots.Add(new Spot { Label = label, Venue = venue, Position = position });
        AddBeacon(label, position, color);
    }

    /// <summary>A stall that appears once its district is alive again. Until then the same spot takes back the core.</summary>
    private void AddFreedShop(ShopVenue venue, CityDistrict district, Color color)
    {
        string place = FoodStallsAndBuffs.PlaceOf(venue);
        string label = FoodStallsAndBuffs.NameOf(venue);
        Vector3 at = DistrictLife.HeartOf(district) + new Vector3(0f, 0f, -8.5f);
        GameObject stall = AddBeacon(label, at, color);
        Color black = new Color(0.05f, 0.05f, 0.07f);
        Vector3 back = Vector3.back * 1.9f;
        Prims.Part(stall.transform, "Cube", back + Vector3.up * 0.5f, new Vector3(3.4f, 1f, 0.7f), black);
        Prims.Part(stall.transform, "Cube", back + new Vector3(0f, 1.02f, 0f), new Vector3(3.5f, 0.06f, 0.85f), color * 0.5f);
        foreach (float x in new[] { -1.65f, 1.65f }) Prims.Part(stall.transform, "Cylinder", back + new Vector3(x, 1.25f, -0.9f), new Vector3(0.08f, 1.25f, 0.08f), black);
        GameObject roof = Prims.Part(stall.transform, "Cube", back + new Vector3(0f, 2.55f, -0.3f), new Vector3(3.9f, 0.08f, 2.2f), color * 0.6f);
        roof.transform.localRotation = Quaternion.Euler(9f, 0f, 0f);
        foreach (float x in new[] { -1.1f, 0f, 1.1f }) Prims.Part(stall.transform, "Sphere", back + new Vector3(x, 2.25f, 0.45f), Vector3.one * 0.18f, color, 5f);
        spots.Add(new Spot { Label = label, Venue = venue, Position = at, Place = place, Marker = stall });
    }

    private void RefreshFreedShops()
    {
        MassProgression growth = MassProgression.Instance;
        foreach (Spot spot in spots)
        {
            if (spot.Marker != null) spot.Marker.SetActive(growth != null && growth.IsFreed(spot.Place));
        }
    }

    /// <summary>Handles a spot in a district that is still grey. True when it did.</summary>
    private bool TryRepay(Spot near)
    {
        MassProgression growth = MassProgression.Instance;
        if (near.Place == null || growth == null || growth.IsFreed(near.Place)) return false;

        int owed = growth.Owed(near.Place);
        if (owed > 0 && !growth.Repay(near.Place)) Say("It needs " + owed + " Mass. You carry " + growth.Mass + ".");
        return true;
    }

    private GameObject AddBeacon(string label, Vector3 position, Color color)
    {
        GameObject root = new GameObject(label + " Marker");
        root.transform.position = position;
        CombatVfxKit.Swirl(root.transform, 0.7f, 2.6f, color * 0.6f, 7f);
        HangingLamp(root.transform, Vector3.up * 2.45f, 0.26f, color);

        TextMesh text = new GameObject("Name", typeof(MeshRenderer), typeof(TextMesh)).GetComponent<TextMesh>();
        labels.Add(text);
        text.transform.SetParent(root.transform, false);
        text.transform.localPosition = Vector3.up * 2.82f;
        text.font = font;
        text.text = label;
        text.anchor = TextAnchor.MiddleCenter;
        text.fontSize = 64;
        text.characterSize = 0.036f;
        text.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        return root;
    }

    /// <summary>A small iron lamp with one light in it: what marks people, places and things to pick up.</summary>
    private static GameObject HangingLamp(Transform parent, Vector3 at, float size, Color color)
    {
        GameObject lamp = new GameObject("Lamp");
        lamp.transform.SetParent(parent, false);
        lamp.transform.localPosition = at;
        lamp.transform.localScale = Vector3.one * size;
        Color iron = new Color(0.035f, 0.03f, 0.028f);
        Prims.Part(lamp.transform, "Sphere", Vector3.zero, new Vector3(0.30f, 0.42f, 0.30f), color * 0.5f, 7f);
        Prims.Part(lamp.transform, "Cylinder", new Vector3(0f, -0.42f, 0f), new Vector3(0.56f, 0.05f, 0.56f), iron);
        Prims.Part(lamp.transform, "Cylinder", new Vector3(0f, 0.42f, 0f), new Vector3(0.62f, 0.04f, 0.62f), iron);
        Prims.Part(lamp.transform, "Cylinder", new Vector3(0f, 0.52f, 0f), new Vector3(0.36f, 0.08f, 0.36f), iron);
        Prims.Part(lamp.transform, "Cylinder", new Vector3(0f, 0.70f, 0f), new Vector3(0.05f, 0.14f, 0.05f), iron);
        for (int i = 0; i < 4; i++)
        {
            float a = (i + 0.5f) * Mathf.PI * 0.5f;
            Prims.Part(lamp.transform, "Cube", new Vector3(Mathf.Cos(a) * 0.23f, 0f, Mathf.Sin(a) * 0.23f), new Vector3(0.05f, 0.82f, 0.05f), iron);
        }

        return lamp;
    }

    private void AddPickups(string quest, Color color, params Vector3[] positions)
    {
        for (int i = 0; i < positions.Length; i++)
        {
            GameObject visual = HangingLamp(null, positions[i], 0.3f, color);
            CombatVfxKit.Swirl(visual.transform, 1.2f, 1.6f, color * 0.7f, 10f);
            pickups.Add(new Pickup { Quest = quest, Index = i, Visual = visual });
        }
    }

    private void AnimatePickups()
    {
        foreach (Pickup pickup in pickups)
        {
            QuestEntry entry = quests.GetSide(pickup.Quest);
            bool available = !entry.completed && (entry.collectedMask & (1 << pickup.Index)) == 0;
            pickup.Visual.SetActive(available);
            if (!available) continue;

            pickup.Visual.transform.rotation = Quaternion.Euler(25f, Time.time * 90f, 0f);
            if (player != null &&
                (player.transform.position + Vector3.up - pickup.Visual.transform.position).sqrMagnitude < 3f)
            {
                quests.Collect(pickup.Quest, pickup.Index);
            }
        }

        bool signalsDone = quests.IsCompleted("pim");
        for (int i = 0; i < landmarkMarks.Count; i++)
        {
            bool taken = false;
            foreach (int shot in quests.SignalSpots) taken |= shot == i;
            landmarkMarks[i].SetActive(!signalsDone && !taken);
        }

        Camera view = Camera.main;
        if (view == null) return;

        // Only this script's name tags turn to the camera; building signs stay put.
        foreach (TextMesh label in labels)
        {
            label.transform.rotation = Quaternion.LookRotation(label.transform.position - view.transform.position);
        }
    }

    private Spot NearestSpot()
    {
        if (rival != null && rival.State == RivalEncounterAI.RivalState.Ally &&
            (rival.transform.position - player.transform.position).sqrMagnitude < 9f)
        {
            return new Spot { Label = "Sable", Contact = "sable" };
        }

        foreach (Spot spot in spots)
        {
            if ((spot.Position - player.transform.position).sqrMagnitude >= 6.5f) continue;

            // A grey district has no shop. The spot matters only if its core was kept.
            MassProgression growth = MassProgression.Instance;
            if (spot.Place != null && (growth == null || (!growth.IsFreed(spot.Place) && growth.Owed(spot.Place) == 0))) continue;
            return spot;
        }

        return null;
    }

    // ---------------------------------------------------------------- Input

    private bool CanUseSpot(Spot near)
    {
        return near != null && player != null && !player.IsDead && !player.InputBlocked &&
               Time.timeScale > 0f && (forms == null || !forms.CapturesInput);
    }

    private void HandleInput(Spot near)
    {
        Keyboard keys = Keyboard.current;
        if (keys == null || !CanUseSpot(near)) return;

        if (openShop != null && openShop != near) openShop = null;

        if (menus == null && keys.kKey.wasPressedThisFrame)
        {
            skillsOpen = !skillsOpen;
            openShop = null;
            nextRefresh = 0f;
        }

        if (keys.fKey.wasPressedThisFrame)   // Shared interact key with InteractableScanner (vehicles, selfies, Ship).
        {
            if (TryRepay(near))
            {
            }
            else if (near.Contact != null)
            {
                if (!bonds.Chat(near.Contact, out _)) Say(near.Label + " is busy. Try again shortly.");
            }
            else if (menus != null)
            {
                if (near.Arcade) menus.OpenArcade();
                else menus.OpenShop(near.Venue);
            }
            else
            {
                openShop = openShop == null ? near : null;
                skillsOpen = false;
            }

            nextRefresh = 0f;
        }

        if (near != null && near.Contact != null && keys.hKey.wasPressedThisFrame)
        {
            Say(bonds.GiftSnack(near.Contact)
                ? "You shared a snack with " + near.Label + "."
                : "Can't gift right now (costs $" + RelationshipSystem.GiftCost + ").");
        }

        for (int i = 0; i < 5; i++)
        {
            if (!keys[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) continue;

            if (skillsOpen)
            {
                level.TrySpendSkillPoint((HeroSkill)i);
            }
            else if (openShop != null)
            {
                ShopItem[] items = System.Array.FindAll(FoodStallsAndBuffs.Items, x => x.Venue == openShop.Venue);
                if (i < items.Length && !shop.Buy(items[i].Id)) Say("Not enough cash.");
            }

            nextRefresh = 0f;
        }
    }

    // ---------------------------------------------------------------- HUD

    private void Refresh(Spot near)
    {
        levelNumber.text = level.Level.ToString();
        RefreshFreedShops();

        StringBuilder text = new StringBuilder();
        text.Append("<color=#FFE2A0><b>").Append((BodySystem.Instance != null ? BodySystem.Instance.Title : level.RankName).ToUpperInvariant()).Append("</b></color>\n");
        text.Append('$').Append(level.Money).Append("    <color=#A89A86>HOPE</color> ").Append(level.Hope);
        MassProgression growth = MassProgression.Instance;
        if (growth != null) text.Append("    <color=#C9A3E6>MASS</color> ").Append(growth.Mass);
        int weight = WeightHunt.Instance != null ? WeightHunt.Instance.Weight : 0;
        if (weight > 0)
            text.Append(weight >= 3 ? "  <color=#E0555A>" : "  <color=#A89A86>").Append(WeightHunt.WeightNames[weight]).Append("</color>");
        if (level.SkillPoints > 0) text.Append("    <color=#D9B777>K  ").Append(level.SkillPoints).Append(" SP</color>");

        status.text = UITheme.Calm(text.ToString());
        xpBar.Set(level.Xp / (float)level.XpToNext);

        text.Clear();
        foreach (BuffType buff in (BuffType[])System.Enum.GetValues(typeof(BuffType)))
        {
            if (shop.IsActive(buff))
            {
                text.Append(buff.ToString().ToUpperInvariant()).Append(' ')
                    .Append(Mathf.CeilToInt(shop.GetRemaining(buff))).Append("s     ");
            }
        }

        buffs.text = UITheme.Calm(text.ToString());

        text.Clear();
        QuestAndStoryManager.Chapter chapter = quests.CurrentChapter;
        if (chapter == null)
        {
            text.Append("<color=#FFE2A0><b>STORY COMPLETE</b></color>");
        }
        else
        {
            text.Append("<color=#FFE2A0><b>CH").Append(quests.ChapterNumber).Append("  ").Append(chapter.Title)
                .Append("</b></color>\n").Append(chapter.Objective);
            if (chapter.Target > 1)
                text.Append("  ").Append(quests.ChapterProgress).Append('/').Append(chapter.Target);
        }

        text.Append('\n');
        foreach (QuestAndStoryManager.SideQuest quest in QuestAndStoryManager.SideQuests)
        {
            QuestEntry entry = quests.GetSide(quest.Id);
            if (!entry.completed)
            {
                text.Append("\n<color=#A89A86>").Append(quest.Objective).Append("  ")
                    .Append(entry.progress).Append('/').Append(quest.Target).Append("</color>");
            }
        }

        tracker.text = UITheme.Calm(text.ToString());

        promptPanel.SetActive(near != null && UISettings.IsVisible(UIElement.InteractPrompt));
        if (near != null)
        {
            MassProgression mass = MassProgression.Instance;
            bool grey = near.Place != null && mass != null && !mass.IsFreed(near.Place);
            prompt.text = grey ? "F  Give the core back    " + mass.Owed(near.Place) + " Mass"
                : near.Contact != null
                ? "F  Talk to " + near.Label + "    H  Gift    Bond " + bonds.GetLevel(near.Contact) + "/5"
                : "F  " + (near.Arcade ? "Play " : "Browse ") + near.Label;
        }

        RefreshMenu();
    }

    private void RefreshMenu()
    {
        menuPanel.SetActive(skillsOpen || openShop != null);
        if (!menuPanel.activeSelf) return;

        StringBuilder text = new StringBuilder();
        if (skillsOpen)
        {
            string[] names = { "Vitality (+HP)", "Charge (+Energy)", "Power (+Damage)", "Agility (+Speed)", "Awakened" };
            text.Append("<color=#FFE2A0><b>SKILLS</b></color>   ").Append(level.SkillPoints).Append(" points\n");
            for (int i = 0; i < names.Length; i++)
            {
                text.Append('\n').Append(i + 1).Append("   ").Append(names[i]).Append("   ")
                    .Append(level.GetRank((HeroSkill)i)).Append('/').Append(LevelSystem.MaxSkillRank);
            }
        }
        else
        {
            text.Append("<color=#FFE2A0><b>").Append(openShop.Label).Append("</b></color>\n");
            int number = 1;
            foreach (ShopItem item in FoodStallsAndBuffs.Items)
            {
                if (item.Venue != openShop.Venue) continue;

                text.Append('\n').Append(number++).Append("   ").Append(item.Name).Append("   <color=#D9B777>$")
                    .Append(shop.GetPrice(item)).Append("</color>\n      <color=#A89A86>")
                    .Append(item.Effect).Append("</color>");
            }
        }

        menu.text = UITheme.Calm(text.ToString());
    }

    // ---------------------------------------------------------------- Toasts and layout

    /// <summary>He has used it so often that more of it shows.</summary>
    private void Grown(string id, int rank)
    {
        GuestAbilityController powers = FindAnyObjectByType<GuestAbilityController>();
        string name = powers == null ? id : id.StartsWith("sign:") ? powers.NameOf(id.Substring(5), false) : powers.NameOf(id.Split(':')[0], id.EndsWith(":q"));
        Say(name + " has grown.  Rank " + rank + " of " + PowerMastery.Highest);
        if (powers == null) return;

        FxStyle style = UIFormStyles.For(id.StartsWith("sign:") ? "oldnight" : id.Split(':')[0]);
        using (Elements.Grown(rank)) Elements.Wave(style, powers.transform.position, 2.4f);
    }

    private readonly Queue<string> waiting = new Queue<string>();

    /// <summary>How many fit above the line where the name of a place appears. Two on a wide window, four on a full screen.</summary>
    private int Room => Mathf.Clamp(Mathf.FloorToInt((((RectTransform)canvas.transform).rect.height * 0.5f - 332f) / 52f), 1, 4);

    private void Say(string message)
    {
        if (!UISettings.IsVisible(UIElement.Notifications)) return;

        if (toasts.Count >= Room)
        {
            waiting.Enqueue(message);       // Nothing is thrown away: it comes when there is room.
            return;
        }

        UnityEngine.Profiling.Profiler.BeginSample("Notice");
        Text label = CreateCard(new Vector2(0.5f, 1f), Vector2.zero, new Vector2(560f, 44f), out GameObject card);
        label.alignment = TextAnchor.MiddleCenter;
        label.text = UITheme.Calm(message);
        card.transform.SetParent(toastRoot.transform, false);
        toasts.Add(new Toast { Group = card.AddComponent<CanvasGroup>() });
        UnityEngine.Profiling.Profiler.EndSample();
    }

    private void AnimateToasts()
    {
        if (waiting.Count > 0 && toasts.Count < Room) Say(waiting.Dequeue());

        for (int i = toasts.Count - 1; i >= 0; i--)
        {
            Toast toast = toasts[i];
            toast.Age += Time.unscaledDeltaTime * (1f + Mathf.Min(waiting.Count, 4) * 0.35f);
            toast.Group.alpha = Mathf.Min(1f, toast.Age * 6f) * Mathf.Clamp01((4f - toast.Age) * 2f);
            RectTransform rect = (RectTransform)toast.Group.transform;
            Vector2 goal = new Vector2(0f, -112f - (toasts.Count - 1 - i) * 52f);
            rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, goal, Time.unscaledDeltaTime * 12f);

            if (toast.Age >= 4f)
            {
                Destroy(toast.Group.gameObject);
                toasts.RemoveAt(i);
            }
        }
    }

    private void BuildCanvas()
    {
        font = UITheme.Typeface;
        canvas = UITheme.MakeCanvas(transform, "WorldCanvas", 90, false);
        toastRoot = UITheme.Group(canvas, "Toasts").gameObject;

        BuildProgressCard();
        BuildTracker();

        prompt = CreateCard(new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(520f, 42f), out promptPanel);
        prompt.alignment = TextAnchor.MiddleCenter;
        menu = CreateCard(new Vector2(1f, 0.5f), new Vector2(-32f, -60f), new Vector2(390f, 390f), out menuPanel);
        usePrompt = CreateCard(new Vector2(0.5f, 0f), new Vector2(0f, 144f), new Vector2(520f, 42f), out usePanel);
        usePrompt.alignment = TextAnchor.MiddleCenter;
        signText = CreateCard(new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(420f, 46f), out signPanel);
        signText.alignment = TextAnchor.MiddleCenter;
        signPanel.SetActive(false);
        promptPanel.SetActive(false);
        usePanel.SetActive(false);
        menuPanel.SetActive(false);
    }

    private void BuildProgressCard()
    {
        RectTransform card = UITheme.Group(canvas, "Progress");       // No plate: it stands on the world, like the rest.
        UITheme.Pin(card, new Vector2(0f, 1f), new Vector2(26f, -22f), new Vector2(470f, 92f));
        progressCard = card.gameObject;

        Image badge = UITheme.Lozenge(card, -195f, 0f, 76f, false, UITheme.Gold);
        levelNumber = UITheme.Label(badge.transform, "1", 29, UITheme.Gold);
        UITheme.Stretch(levelNumber);

        status = UITheme.Shade(UITheme.Label(card, string.Empty, 19, UITheme.White, TextAnchor.UpperLeft));
        status.lineSpacing = 1.15f;
        UITheme.Pin(status, new Vector2(0f, 1f), new Vector2(92f, -10f), new Vector2(380f, 54f));

        xpBar = UILiquidBar.Create(card, "Experience", 230f, 6f, 1, 0);
        UITheme.Pin(xpBar, Vector2.zero, new Vector2(92f, 16f), new Vector2(230f, 6f));
        xpBar.Paint(UIFormStyles.Experience);
        xpBar.Snap(0f);

        buffs = UITheme.Shade(UITheme.Label(canvas, string.Empty, 14, UITheme.Cyan, TextAnchor.UpperLeft));
        UITheme.Pin(buffs, new Vector2(0f, 1f), new Vector2(34f, -134f), new Vector2(520f, 20f));
    }

    private void BuildTracker()
    {
        trackerRoot = UITheme.Group(canvas, "Tracker").gameObject;

        tracker = UITheme.Shade(UITheme.Label(trackerRoot.transform, string.Empty, 19, UITheme.White,
            TextAnchor.UpperRight));
        tracker.lineSpacing = 1.15f;
        tracker.horizontalOverflow = HorizontalWrapMode.Wrap;
        UITheme.Pin(tracker, Vector2.one, new Vector2(-32f, -28f), new Vector2(460f, 260f));
    }

    private Text CreateCard(Vector2 anchor, Vector2 position, Vector2 size, out GameObject card)
    {
        Image back = UITheme.Card(canvas, UITheme.Ink);
        card = back.gameObject;
        UITheme.Pin(back, anchor, position, size);

        Text text = UITheme.Label(back.transform, string.Empty, 19, UITheme.White, TextAnchor.UpperLeft);
        text.lineSpacing = 1.1f;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        UITheme.Stretch(text);
        text.rectTransform.offsetMin = new Vector2(16f, 8f);
        text.rectTransform.offsetMax = new Vector2(-16f, -8f);
        return text;
    }
}
