using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public sealed class SaveData
{
    public int version = 1;
    public int money = 35;
    public int hope = 10;
    public List<int> signalSpots = new List<int>();
    public LevelData level = new LevelData();
    public MassData mass = new MassData();
    public BodyData body = new BodyData();
    public RelationshipData bonds = new RelationshipData();
    public QuestData quests = new QuestData();
    public List<BuffEntry> buffs = new List<BuffEntry>();
    public int rivalPhase;
    public bool rivalHolding;
    public bool hasDialData;
    public List<string> unlockedForms = new List<string>();
    public List<string> activeForms = new List<string>();
}

/// <summary>Atomic JSON save with a backup copy. Loads on start, autosaves on pause and quit.</summary>
[DisallowMultipleComponent]
public sealed class SaveManager : MonoBehaviour
{
    [SerializeField] private bool loadOnStart = true;
    [Tooltip("Seconds between autosaves. 0 turns the timer off.")]
    [SerializeField] private float autosaveInterval = 60f;

    private SaveData data = new SaveData();
    private bool ready;
    private bool rivalRestored;
    private float nextAutosave;

    public event Action Saved;
    public event Action Loaded;

    /// <summary>False until loading has finished, and after Delete.</summary>
    public bool IsReady => ready;

    public static string SavePath => Application.persistentDataPath + "/lamplit_save.json";
    private static string TempPath => SavePath + ".tmp";
    private static string BackupPath => SavePath + ".bak";

    private IEnumerator Start()
    {
        yield return null;   // Let every other system finish Start first.
        if (loadOnStart) Load();
        ready = true;
        nextAutosave = Time.unscaledTime + autosaveInterval;
    }

    private void Update()
    {
        if (!ready) return;

        RestoreRival();
        if (autosaveInterval > 0f && Time.unscaledTime >= nextAutosave)
        {
            nextAutosave = Time.unscaledTime + autosaveInterval;
            Save();
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && ready) Save();
    }

    private void OnApplicationQuit()
    {
        if (ready) Save();
    }

    [ContextMenu("Save Now")]
    public bool Save()
    {
        Gather();
        try
        {
            File.WriteAllText(TempPath, JsonUtility.ToJson(data, true));
            if (File.Exists(SavePath))
            {
                File.Replace(TempPath, SavePath, BackupPath);
            }
            else
            {
                File.Move(TempPath, SavePath);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Save failed: " + exception.Message, this);
            return false;
        }

        ready = true;
        Saved?.Invoke();
        return true;
    }

    [ContextMenu("Load Now")]
    public void Load()
    {
        data = Read(SavePath);
        if (data == null)
        {
            Quarantine();
            data = Read(BackupPath) ?? new SaveData();
        }

        Apply();
        Loaded?.Invoke();
    }

    [ContextMenu("Delete Save")]
    public void Delete()
    {
        ready = false;   // Stops autosave from writing the old progress straight back.
        foreach (string path in new[] { SavePath, TempPath, BackupPath })
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Could not delete save: " + exception.Message, this);
            }
        }

        data = new SaveData();
    }

    private static SaveData Read(string path)
    {
        try
        {
            return File.Exists(path) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(path)) : null;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Unreadable save at " + path + ": " + exception.Message);
            return null;
        }
    }

    /// <summary>Moves a corrupt save aside so it cannot overwrite the good backup.</summary>
    private static void Quarantine()
    {
        try
        {
            if (!File.Exists(SavePath)) return;

            File.Copy(SavePath, SavePath + ".corrupt", true);
            File.Delete(SavePath);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not move corrupt save: " + exception.Message);
        }
    }

    private void Gather()
    {
        LevelSystem level = FindAnyObjectByType<LevelSystem>();
        if (level != null)
        {
            data.level = level.Capture();
            data.money = level.Money;
            data.hope = level.Hope;
        }

        RelationshipSystem bonds = FindAnyObjectByType<RelationshipSystem>();
        if (bonds != null) data.bonds = bonds.Capture();

        QuestAndStoryManager quests = FindAnyObjectByType<QuestAndStoryManager>();
        if (quests != null)
        {
            data.quests = quests.Capture();
            data.signalSpots = quests.CaptureShots();
        }

        FoodStallsAndBuffs shop = FindAnyObjectByType<FoodStallsAndBuffs>();
        if (shop != null) data.buffs = shop.Capture();

        if (MassProgression.Instance != null) data.mass = MassProgression.Instance.Capture();
        if (BodySystem.Instance != null) data.body = BodySystem.Instance.Capture();

        RivalEncounterAI rival = FindAnyObjectByType<RivalEncounterAI>();
        if (rival != null && rival.IsReady && rivalRestored)
        {
            data.rivalPhase = (int)rival.State;
            data.rivalHolding = rival.IsHolding;
        }

        GuestManager forms = FindAnyObjectByType<GuestManager>();
        if (forms == null) return;

        data.hasDialData = true;
        data.unlockedForms.Clear();
        data.activeForms.Clear();
        foreach (FormDefinition form in forms.GetAllForms())
        {
            if (form.isUnlocked) data.unlockedForms.Add(form.id);
            if (form.isInActiveDial) data.activeForms.Add(form.id);
        }
    }

    private void Apply()
    {
        LevelSystem level = FindAnyObjectByType<LevelSystem>();
        if (level != null) level.Restore(data.level, data.money, data.hope);

        RelationshipSystem bonds = FindAnyObjectByType<RelationshipSystem>();
        if (bonds != null) bonds.Restore(data.bonds);

        QuestAndStoryManager quests = FindAnyObjectByType<QuestAndStoryManager>();
        if (quests != null) quests.Restore(data.quests, data.signalSpots);

        FoodStallsAndBuffs shop = FindAnyObjectByType<FoodStallsAndBuffs>();
        if (shop != null) shop.Restore(data.buffs);

        if (MassProgression.Instance != null) MassProgression.Instance.Restore(data.mass);
        if (BodySystem.Instance != null) BodySystem.Instance.Restore(data.body);

        GuestManager forms = FindAnyObjectByType<GuestManager>();
        if (forms != null && data.hasDialData)
        {
            foreach (string id in data.unlockedForms) forms.UnlockForm(id);
            foreach (FormDefinition form in forms.GetAllForms()) forms.SetFormInActiveDial(form.id, false);
            foreach (string id in data.activeForms) forms.SetFormInActiveDial(id, true);
        }

        rivalRestored = false;
        RestoreRival();
    }

    private void RestoreRival()
    {
        if (rivalRestored) return;

        RivalEncounterAI rival = FindAnyObjectByType<RivalEncounterAI>();
        if (rival == null || !rival.IsReady) return;

        rival.RestoreState((RivalEncounterAI.RivalState)data.rivalPhase, data.rivalHolding, data.level.level);
        rivalRestored = true;
    }
}
