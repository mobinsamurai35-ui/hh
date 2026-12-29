using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Connects progression, audio, saving and events. Stat bonuses are applied by LevelSystem.
///
/// INSPECTOR SETUP CHECKLIST
/// 1. Layers: Default (world), Player, Enemy. Tag: Enemy.
/// 2. Player: ActionPlayerController (enemyMask = Enemy, obstacleMask = Default),
///    UltimatrixFormManager, AlienAbilityController.
/// 3. Main Camera (tag MainCamera): TargetLockCamera (excludedLayers = Player, Enemy).
/// 4. UI object: MinimalUltimatrixHUD, UltimatrixDialMenuUI, BellwoodWorldUI, FullMenusUI.
///    UITheme, UISettings and UIEffects only need to be in Assets/Scripts/UI (no scene object).
///    In game: F1 switches interface parts on and off, F2 hides the whole HUD.
/// 5. Systems object: LevelSystem, RelationshipSystem, QuestAndStoryManager,
///    SmoothyShopAndBuffs, SaveManager, AudioManager, AtmosphereAndWeather, GameDirector.
/// 6. Rex: empty object with RexEventAndAllyAI at the breach point.
/// 7. AudioManager clips (or Resources/Audio): city, car_radio, boss, rex_battle, dial_open,
///    dial_hum, dial_tick, transform, ultimate_evolve, voice_heatblast, timeout_beep, revert, rain, thunder.
/// Empty slots below are found automatically.
/// </summary>
[DisallowMultipleComponent]
public sealed class GameDirector : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private ActionPlayerController player;
    [SerializeField] private UltimatrixFormManager forms;
    [SerializeField] private AlienAbilityController abilities;

    [Header("Systems")]
    [SerializeField] private LevelSystem level;
    [SerializeField] private RelationshipSystem bonds;
    [SerializeField] private QuestAndStoryManager quests;
    [SerializeField] private SmoothyShopAndBuffs shop;
    [SerializeField] private SaveManager saves;
    [SerializeField] private AudioManager sound;
    [SerializeField] private FullMenusUI menus;
    [SerializeField] private RexEventAndAllyAI rex;

    [Header("Story Boss Spawns (chapters 4, 5, 6)")]
    [SerializeField] private Vector3 psyphonSpawn = CityMap.ParkGreen;
    [SerializeField] private Vector3 sevenSevenSpawn = CityMap.OldTownCourt;
    [SerializeField] private Vector3 aggregorSpawn = CityMap.CivicSquare;

    [Header("Quest Enemy Spawns (all clear of the traffic lanes)")]
    [SerializeField] private Vector3[] knightSpawns =
    {
        CityMap.HarborYard, CityMap.HarborYard + new Vector3(-5f, 0f, 4f),
        CityMap.HarborYard + new Vector3(5f, 0f, 4f)
    };
    [SerializeField] private Vector3[] scoutSpawns =
    {
        new Vector3(-5.2f, 0.1f, -9f), new Vector3(-5.2f, 0.1f, -12.5f), new Vector3(-5.2f, 0.1f, -16f)
    };
    [SerializeField] private Vector3[] thugSpawns =
    {
        CityMap.BackLot + new Vector3(-3f, 0f, -2f), CityMap.BackLot + new Vector3(3f, 0f, -2f),
        CityMap.BackLot + new Vector3(-3f, 0f, 3f), CityMap.BackLot + new Vector3(3f, 0f, 3f)
    };

    [Tooltip("Enables F6, F7 and F8. Only works in the Editor and development builds.")]
    [SerializeField] private bool debugKeys = true;

    private readonly List<Action> unsubscribers = new List<Action>();
    private readonly HashSet<StoryBossAI> bosses = new HashSet<StoryBossAI>();

    private StoryBossAI storyBoss;
    private string storyBossId;
    private float saveAt = -1f;
    private float bossMusicUntil;
    private float nextScan;
    private bool wired;
    private bool sideEnemiesSpawned;
    private bool knightsChecked;

    /// <summary>Finds a script class by name, so optional systems need no compile-time reference.</summary>
    public static Type FindGameType(string typeName)
    {
        foreach (Type type in typeof(GameDirector).Assembly.GetTypes())
        {
            if (type.Name == typeName) return type;
        }

        return null;
    }

    private IEnumerator Start()
    {
        yield return null;   // Everything else has finished Start by now.

        if (player == null) player = FindAnyObjectByType<ActionPlayerController>();
        if (forms == null) forms = FindAnyObjectByType<UltimatrixFormManager>();
        if (abilities == null) abilities = FindAnyObjectByType<AlienAbilityController>();
        if (level == null) level = FindAnyObjectByType<LevelSystem>();
        if (bonds == null) bonds = FindAnyObjectByType<RelationshipSystem>();
        if (quests == null) quests = FindAnyObjectByType<QuestAndStoryManager>();
        if (shop == null) shop = FindAnyObjectByType<SmoothyShopAndBuffs>();
        if (saves == null) saves = FindAnyObjectByType<SaveManager>();
        if (sound == null) sound = FindAnyObjectByType<AudioManager>();
        if (menus == null) menus = FindAnyObjectByType<FullMenusUI>();
        if (rex == null) rex = FindAnyObjectByType<RexEventAndAllyAI>();

        WireBridge();
        WireProgression();
        WireAudio();
        FeedRex();
        wired = true;
    }

    private void OnDestroy()
    {
        foreach (Action unsubscribe in unsubscribers) unsubscribe();
        unsubscribers.Clear();
    }

    /// <summary>Points the world scripts' BellwoodBridge at the real progression systems.</summary>
    private void WireBridge()
    {
        if (bonds != null)
        {
            BellwoodBridge.BondProvider = id => bonds.GetLevel(id.ToLowerInvariant());
            BellwoodBridge.BondChanger = (id, delta) => bonds.AddPoints(id.ToLowerInvariant(), delta);
        }

        if (level != null)
        {
            BellwoodBridge.CashSpender = amt => level.TrySpend(amt);
            BellwoodBridge.Rewarder = (fame, cash) => { level.AddFame(fame); level.AddMoney(cash); };
        }

        Action<string> onMessage = msg => { if (menus != null) menus.ShowToast(msg); };
        BellwoodBridge.Message += onMessage;
        unsubscribers.Add(() =>
        {
            BellwoodBridge.Message -= onMessage;
            BellwoodBridge.BondProvider = null;
            BellwoodBridge.BondChanger = null;
            BellwoodBridge.CashSpender = null;
            BellwoodBridge.Rewarder = null;
        });
    }

    private void WireProgression()
    {
        if (level != null)
        {
            Action<int> onLevel = value =>
            {
                FeedRex();
                Sfx("level_up");
                QueueSave();
            };
            level.LeveledUp += onLevel;
            unsubscribers.Add(() => level.LeveledUp -= onLevel);
        }

        if (bonds != null)
        {
            Action<string, int> onBond = (id, value) =>
            {
                FeedRex();
                QueueSave();
            };
            bonds.BondLeveledUp += onBond;
            unsubscribers.Add(() => bonds.BondLeveledUp -= onBond);
        }

        if (quests != null)
        {
            Action<int> onChapter = number =>
            {
                QueueSave();
                SpawnBossForCurrentChapter();   // ChapterNumber already points at the next chapter.
            };
            Action<QuestAndStoryManager.SideQuest> onSide = quest => QueueSave();
            quests.ChapterCompleted += onChapter;
            quests.SideQuestCompleted += onSide;
            unsubscribers.Add(() =>
            {
                quests.ChapterCompleted -= onChapter;
                quests.SideQuestCompleted -= onSide;
            });
        }

        if (rex != null)
        {
            Action<RexEventAndAllyAI.RexState> onRex = state =>
            {
                if (state == RexEventAndAllyAI.RexState.Truce || state == RexEventAndAllyAI.RexState.Ally)
                {
                    QueueSave();
                }
            };
            rex.StateChanged += onRex;
            unsubscribers.Add(() => rex.StateChanged -= onRex);
        }

        if (shop != null)
        {
            Action<ShopItem, int> onBuy = (item, price) => Sfx("purchase");
            shop.Purchased += onBuy;
            unsubscribers.Add(() => shop.Purchased -= onBuy);
        }
    }

    private void WireAudio()
    {
        if (sound == null) return;

        if (forms != null)
        {
            Action opened = () => sound.PlaySfx("dial_open");
            Action<bool> idle = on => Loop("dial_hum", on);
            Action ticked = () => sound.PlaySfx("dial_tick");
            Action<string, bool> transformed = (id, ultimate) =>
            {
                sound.PlaySfx(ultimate ? "ultimate_evolve" : "transform");
                sound.PlayVoice("voice_" + id + (ultimate ? "_ult" : string.Empty));
            };
            Action<bool> low = on => Loop("timeout_beep", on);
            Action reverted = () => sound.PlaySfx("revert");

            forms.DialOpened += opened;
            forms.DialIdleLoopChanged += idle;
            forms.DialTicked += ticked;
            forms.FormTransformedAudio += transformed;
            forms.LowEnergyWarningChanged += low;
            forms.RevertedAudio += reverted;
            unsubscribers.Add(() =>
            {
                forms.DialOpened -= opened;
                forms.DialIdleLoopChanged -= idle;
                forms.DialTicked -= ticked;
                forms.FormTransformedAudio -= transformed;
                forms.LowEnergyWarningChanged -= low;
                forms.RevertedAudio -= reverted;
            });
        }

        if (abilities != null)
        {
            // "humungousaur+:q" becomes "ability_humungousaur_ult_q".
            Action<string> ability = key =>
                sound.PlaySfx("ability_" + key.Replace("+", "_ult").Replace(':', '_'));
            abilities.AbilitySfxRequested += ability;
            unsubscribers.Add(() => abilities.AbilitySfxRequested -= ability);
        }
    }

    private void Loop(string key, bool on)
    {
        if (on) sound.StartLoop(key);
        else sound.StopLoop(key);
    }

    private void Sfx(string key)
    {
        if (sound != null) sound.PlaySfx(key);
    }

    private void QueueSave()
    {
        saveAt = Time.unscaledTime + 1f;   // Groups several milestones into one write.
    }

    private void FeedRex()
    {
        if (rex == null) return;

        if (level != null) rex.SetPlayerLevel(level.Level);
        if (bonds != null) rex.SetBondLevel(Mathf.Max(1, bonds.GetLevel("rex")));
    }

    private void Update()
    {
        if (!wired) return;

        ReadKeys();

        if (saveAt > 0f && Time.unscaledTime >= saveAt && saves != null && saves.IsReady)
        {
            saveAt = -1f;
            saves.Save();
        }

        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 0.5f;
            SpawnBossForCurrentChapter();   // Covers a fresh start and loaded saves.
            SpawnQuestEnemies();
            WatchBosses();
            FeedVehicles();
            UpdateMusic();
        }
    }

    private void ReadKeys()
    {
        Keyboard keys = Keyboard.current;
        if (keys == null || player == null || player.InputBlocked || Time.timeScale <= 0f) return;

        if (keys.vKey.wasPressedThisFrame) TriggerRexEvent();

        if (!debugKeys || !Debug.isDebugBuild) return;

        if (keys.f6Key.wasPressedThisFrame && level != null) level.AddXp(level.XpToNext - level.Xp);
        if (keys.f8Key.wasPressedThisFrame && level != null) level.AddMoney(100);
        if (keys.f7Key.wasPressedThisFrame)
        {
            player.Heal(100000f);
            if (forms != null) forms.AddEnergy(100000f);
        }
    }

    private void TriggerRexEvent()
    {
        if (rex == null) return;

        FeedRex();
        if (!rex.StartEncounter() && menus != null)
        {
            menus.ShowToast(rex.State == RexEventAndAllyAI.RexState.Locked
                ? "Nanite Breach unlocks at level " + RexEventAndAllyAI.UnlockLevel
                : "The breach is already open or closed.");
        }
    }

    /// <summary>
    /// Makes the story boss in the world match the chapter: 4 Psyphon, 5 SevenSeven, 6 Aggregor.
    /// Safe to call repeatedly. Any other number removes a boss this director spawned.
    /// </summary>
    public void SpawnBossForChapter(int chapterNumber)
    {
        string id;
        Vector3 position;
        switch (chapterNumber)
        {
            case 4: id = "psyphon"; position = psyphonSpawn; break;
            case 5: id = "sevenseven"; position = sevenSevenSpawn; break;
            case 6: id = "aggregor"; position = aggregorSpawn; break;
            default: id = null; position = Vector3.zero; break;
        }

        if (storyBoss != null && storyBossId == id) return;

        RemoveStaleBoss();
        if (id == null) return;

        storyBossId = id;
        storyBoss = FindLivingBoss(id);
        if (storyBoss != null) return;   // One was placed in the scene by hand.

        GameObject go = new GameObject("StoryBoss_" + id);
        go.SetActive(false);             // Configure before Awake runs.
        go.transform.position = ClearSpot(position, 1.6f);
        go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        try
        {
            go.tag = "Enemy";
        }
        catch (UnityException)
        {
            Debug.LogWarning("Add an 'Enemy' tag in Project Settings > Tags and Layers.", this);
        }

        storyBoss = go.AddComponent<StoryBossAI>();
        storyBoss.Configure(id);
        go.SetActive(true);
    }

    /// <summary>The nearest free standing room, so nobody spawns inside a car, a prop or the player.</summary>
    private static Vector3 ClearSpot(Vector3 wanted, float radius)
    {
        for (int i = 0; i < 25; i++)
        {
            // Zero first, then an outward spiral.
            Vector3 spot = wanted + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (Mathf.Sqrt(i) * 1.8f);
            if (!Physics.CheckSphere(spot + Vector3.up * (radius + 0.3f), radius, ~0, QueryTriggerInteraction.Ignore))
            {
                return spot;
            }
        }

        return wanted;
    }

    private void SpawnBossForCurrentChapter()
    {
        if (quests == null || (saves != null && !saves.IsReady)) return;

        SpawnBossForChapter(quests.StoryComplete ? 0 : quests.ChapterNumber);
    }

    /// <summary>
    /// Side quest enemies appear once, after the save has loaded. Knights appear in the harbor yard when
    /// chapter 2 begins, so kills made earlier cannot stall it.
    /// </summary>
    private void SpawnQuestEnemies()
    {
        if (quests == null || (saves != null && !saves.IsReady)) return;

        if (!sideEnemiesSpawned)
        {
            sideEnemiesSpawned = true;
            if (!quests.IsCompleted("julie")) SpawnGroup("Scout Bot", scoutSpawns, new Color(0.15f, 0.45f, 0.6f));
            if (!quests.IsCompleted("baumann")) SpawnGroup("Alley Thug", thugSpawns, new Color(0.45f, 0.3f, 0.15f));
        }

        if (quests.StoryComplete || quests.ChapterNumber != 2)
        {
            knightsChecked = false;
            return;
        }

        if (knightsChecked) return;
        knightsChecked = true;

        int living = 0;
        foreach (TestEnemySouls enemy in SceneQuery.All<TestEnemySouls>())
        {
            // Only knights count. Counting the street grunts left the harbor yard empty.
            if (enemy.HealthNormalized > 0f && enemy.name == "Knight") living++;
        }

        if (living == 0) SpawnGroup("Knight", knightSpawns, new Color(0.4f, 0.42f, 0.48f));
    }

    /// <summary>Same tag and layer setup as the slice builder. QuestAndStoryManager matches the name.</summary>
    private void SpawnGroup(string enemyName, Vector3[] positions, Color color)
    {
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        foreach (Vector3 position in positions)
        {
            GameObject go = new GameObject(enemyName);
            go.SetActive(false);   // Configure before Awake runs.
            if (enemyLayer >= 0) go.layer = enemyLayer;
            go.transform.position = ClearSpot(position, 0.8f);
            try
            {
                go.tag = "Enemy";
            }
            catch (UnityException)
            {
                Debug.LogWarning("Add an 'Enemy' tag in Project Settings > Tags and Layers.", this);
            }

            go.AddComponent<TestEnemySouls>();
            CharacterController mover = go.GetComponent<CharacterController>();
            mover.height = 1.9f;
            mover.radius = 0.45f;
            mover.center = Vector3.up * 0.95f;
            go.SetActive(true);

            foreach (Renderer part in go.GetComponentsInChildren<Renderer>())
            {
                part.material.SetColor("_BaseColor", color);
            }
        }
    }

    /// <summary>A living boss from another chapter is only left over after loading a save.</summary>
    private void RemoveStaleBoss()
    {
        if (storyBoss != null && storyBoss.HealthNormalized > 0f)
        {
            Destroy(storyBoss.gameObject);
            MinimalUltimatrixHUD hud = FindAnyObjectByType<MinimalUltimatrixHUD>();
            if (hud != null) hud.HideBoss();
        }

        storyBoss = null;
        storyBossId = null;
    }

    private static StoryBossAI FindLivingBoss(string id)
    {
        foreach (StoryBossAI boss in SceneQuery.All<StoryBossAI>())
        {
            if (boss.HealthNormalized > 0f && boss.DisplayName != null &&
                boss.DisplayName.IndexOf(id, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return boss;
            }
        }

        return null;
    }

    private void WatchBosses()
    {
        foreach (StoryBossAI boss in SceneQuery.All<StoryBossAI>())
        {
            if (!bosses.Add(boss)) continue;

            Action<string, float, bool> telegraph = (attack, windup, parryable) =>
                bossMusicUntil = Time.time + 12f;
            Action<StoryBossAI> defeated = fallen =>
            {
                bossMusicUntil = 0f;
                QueueSave();
            };
            boss.AttackTelegraphed += telegraph;
            boss.BossDefeated += defeated;
            unsubscribers.Add(() =>
            {
                if (boss == null) return;

                boss.AttackTelegraphed -= telegraph;
                boss.BossDefeated -= defeated;
            });
        }
    }

    private void UpdateMusic()
    {
        if (sound == null) return;

        bool rexFight = rex != null && rex.State == RexEventAndAllyAI.RexState.Hostile;
        bool bossFight = Time.time < bossMusicUntil && player != null && !player.IsDead;
        sound.SetBattleMusic(rexFight ? "rex_battle" : bossFight ? "boss" : null);
    }

    private void FeedVehicles()
    {
        bool driving = false;
        foreach (ArcadeVehicleController car in SceneQuery.All<ArcadeVehicleController>())
        {
            if (bonds != null) car.ExternalSpeedMultiplier = bonds.CarSpeedMultiplier;
            driving |= car.IsOccupied;
        }

        if (sound != null) sound.SetDrivingRadio(driving);
    }
}
