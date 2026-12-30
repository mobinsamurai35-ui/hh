using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One enemy design: how it looks, how it fights, how much it can take.</summary>
public sealed class EnemyProfile
{
    public string Id;
    public string DisplayName;
    public Color Color;
    public float Height;
    public float Radius;
    public float Health;
    public float Poise;
    public float Speed;
    public float TurnRate;
    public float Reach;
    public float HeavyChance;
    public int MaxCombo;          // Most swings in one string.
    public float LightWindup;
    public float HeavyWindup;
    public float Hold;            // Up to this much extra delay on a windup, to catch early rolls.
    public float LightDamage;
    public float HeavyDamage;
    public bool Hunts;            // Knows where the hero is and does not give up easily.

    /// <summary>The same being, weaker or stronger.</summary>
    public EnemyProfile Scaled(float strength)
    {
        EnemyProfile copy = (EnemyProfile)MemberwiseClone();
        copy.Health *= strength;
        copy.LightDamage *= Mathf.Lerp(1f, strength, 0.6f);
        copy.HeavyDamage *= Mathf.Lerp(1f, strength, 0.6f);
        return copy;
    }
}

/// <summary>The Salvage Court: scavengers who strip crashed ships and wear what they find. Original to this game.</summary>
public static class EnemyRoster
{
    public static readonly EnemyProfile[] All =
    {
        // Quick and thin-skinned. Three-hit strings with short tells.
        new EnemyProfile { Id = "latch_raider", DisplayName = "Latch Raider", Color = new Color(0.95f, 0.5f, 0.2f),
            Height = 1.9f, Radius = 0.42f, Health = 120f, Poise = 35f, Speed = 4.1f, TurnRate = 360f, Reach = 2.2f,
            HeavyChance = 0.2f, MaxCombo = 3, LightWindup = 0.5f, HeavyWindup = 0.95f, Hold = 0.2f,
            LightDamage = 12f, HeavyDamage = 24f },
        // Slow, armoured, and it waits. Rolling on instinct gets you caught.
        new EnemyProfile { Id = "kiln_brute", DisplayName = "Kiln Brute", Color = new Color(1f, 0.32f, 0.12f),
            Height = 2.7f, Radius = 0.7f, Health = 340f, Poise = 120f, Speed = 2.3f, TurnRate = 170f, Reach = 3f,
            HeavyChance = 0.6f, MaxCombo = 2, LightWindup = 0.85f, HeavyWindup = 1.3f, Hold = 0.55f,
            LightDamage = 22f, HeavyDamage = 42f },
        // A duellist. Long reach, long recovery, turns to face you mid-string.
        new EnemyProfile { Id = "needle_warden", DisplayName = "Needle Warden", Color = new Color(0.45f, 0.75f, 1f),
            Height = 2.35f, Radius = 0.45f, Health = 230f, Poise = 60f, Speed = 3.4f, TurnRate = 420f, Reach = 3.6f,
            HeavyChance = 0.35f, MaxCombo = 4, LightWindup = 0.6f, HeavyWindup = 1.05f, Hold = 0.4f,
            LightDamage = 16f, HeavyDamage = 30f }
    };

    public static EnemyProfile Find(string id) => Array.Find(All, p => p.Id == id);

    /// <summary>Creates a ready enemy. Uses a linked model when there is one, otherwise a stand-in.</summary>
    public static GameObject Spawn(EnemyProfile profile, Vector3 position, string name = null)
    {
        GameObject go = new GameObject(name ?? profile.DisplayName);
        go.SetActive(false);   // Configure before Awake runs.
        int layer = LayerMask.NameToLayer("Enemy");
        if (layer >= 0) go.layer = layer;
        go.transform.position = position;
        try
        {
            go.tag = "Enemy";
        }
        catch (UnityException)
        {
            Debug.LogWarning("Add an 'Enemy' tag in Project Settings > Tags and Layers.");
        }

        TestEnemySouls enemy = go.AddComponent<TestEnemySouls>();
        CharacterController body = go.GetComponent<CharacterController>();
        body.height = profile.Height;
        body.radius = profile.Radius;
        body.center = Vector3.up * (profile.Height * 0.5f);
        enemy.ApplyProfile(profile);
        go.SetActive(true);
        return go;
    }
}

/// <summary>Small Salvage Court patrols in whichever district the player is exploring. Never in the core.</summary>
public sealed class DistrictPatrols : MonoBehaviour
{
    private const int Limit = 5;
    private const float Leave = 140f;

    private readonly List<GameObject> active = new List<GameObject>();
    private ActionPlayerController player;
    private float nextWave;

    private void Update()
    {
        if (Time.time < nextWave) return;

        nextWave = Time.time + 6f;
        if (player == null) player = FindAnyObjectByType<ActionPlayerController>();
        if (player == null) return;

        Vector3 here = player.transform.position;
        for (int i = active.Count - 1; i >= 0; i--)
        {
            GameObject enemy = active[i];
            bool gone = enemy == null || (enemy.transform.position - here).sqrMagnitude > Leave * Leave;
            if (!gone) continue;

            if (enemy != null)
            {
                enemy.tag = "Untagged";   // Walking away is not a victory, so no XP.
                Destroy(enemy);
            }

            active.RemoveAt(i);
        }

        if (player.IsDead || CityMap.InCore(here) || active.Count > 0) return;
        if (!CityMap.TryFindSidewalk(here, 38f, 85f, out Vector3 from, out Vector3 to)) return;

        Vector3 middle = Vector3.Lerp(from, to, UnityEngine.Random.Range(0.3f, 0.7f));
        if (CityMap.InCore(middle)) return;

        Vector3 along = (to - from).normalized;
        CityDistrict district = CityMap.DistrictAt(middle);
        bool tough = district == CityDistrict.Harbor || district == CityDistrict.Works;
        int count = tough ? 2 : 3;
        for (int i = 0; i < count && active.Count < Limit; i++)
        {
            string id = i > 0 ? "latch_raider" : tough ? "kiln_brute" : district == CityDistrict.Uptown ? "needle_warden" : "latch_raider";
            active.Add(EnemyRoster.Spawn(EnemyRoster.Find(id), middle + along * (i * 2.4f) + Vector3.up * 0.1f));
        }

        nextWave = Time.time + 25f;
    }
}
