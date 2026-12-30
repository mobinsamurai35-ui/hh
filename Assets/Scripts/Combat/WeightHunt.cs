using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Unspent Mass has a weight, and the Court can feel it. The more the hero carries, the stronger the hunters that come.
/// Spending Mass is the way to hide. Hunters are also the main source of Seals, so hiding forever is slow.
/// </summary>
[DisallowMultipleComponent]
public sealed class WeightHunt : MonoBehaviour
{
    public static readonly string[] WeightNames = { "UNNOTICED", "NOTICED", "TRACKED", "HUNTED", "BLACK SUN" };
    private static readonly int[] WeightAt = { 0, 150, 450, 1100, 2400 };

    private const float Warning = 14f;

    private readonly List<GameObject> hunters = new List<GameObject>();
    private ActionPlayerController player;
    private LevelSystem level;
    private float heat;          // Reaches 1 when they find him.
    private float arriveAt = -1f;
    private float nextTick;

    public event Action<string> Announced;

    public static WeightHunt Instance { get; private set; }

    public bool IsHunting => hunters.Count > 0;

    public static int WeightOf(int mass)
    {
        int weight = 0;
        for (int i = 0; i < WeightAt.Length; i++) if (mass >= WeightAt[i]) weight = i;
        return weight;
    }

    public int Weight => MassProgression.Instance != null ? WeightOf(MassProgression.Instance.Mass) : 0;

    /// <summary>Minutes of walking around before they find him, by weight.</summary>
    public static float MinutesToFind(int weight) => weight <= 0 ? float.PositiveInfinity : 9f - weight * 0.9f;

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (Time.time < nextTick) return;

        const float step = 0.5f;
        nextTick = Time.time + step;
        if (player == null) player = FindAnyObjectByType<ActionPlayerController>();
        if (level == null) level = FindAnyObjectByType<LevelSystem>();
        if (player == null) return;

        TrackHunters();
        if (IsHunting || player.IsDead) return;

        int weight = Weight;
        if (arriveAt > 0f)
        {
            if (weight == 0)
            {
                arriveAt = -1f;
                Announced?.Invoke("The trail goes cold.");
            }
            else if (Time.time >= arriveAt && !Busy()) Arrive(weight);
            return;
        }

        if (weight == 0)
        {
            heat = Mathf.Max(0f, heat - step / 60f);
            return;
        }

        if (!Busy()) heat += step / (MinutesToFind(weight) * 60f);
        if (heat < 1f) return;

        heat = 0f;
        arriveAt = Time.time + Warning;
        Announced?.Invoke("Something has your weight.  Spend it, or fight.");
        CombatUtility.Shake(0.12f, 0.8f);
    }

    /// <summary>No ambush during a boss, a menu, a drive or any other fight.</summary>
    private bool Busy()
    {
        if (player.InputBlocked) return true;

        foreach (Collider near in Physics.OverlapSphere(player.transform.position, 24f, CombatUtility.EnemyMask()))
        {
            if (near.GetComponentInParent<StoryBossAI>() != null || near.GetComponentInParent<RivalEncounterAI>() != null) return true;
        }

        return false;
    }

    private void TrackHunters()
    {
        for (int i = hunters.Count - 1; i >= 0; i--)
        {
            GameObject hunter = hunters[i];
            bool fallen = hunter == null || hunter.GetComponent<IHealthBarSource>().HealthNormalized <= 0f;
            bool lost = !fallen && (player.IsDead || (hunter.transform.position - player.transform.position).sqrMagnitude > 110f * 110f);
            if (lost)
            {
                hunter.tag = "Untagged";   // Escaping is not a victory.
                Destroy(hunter);
            }

            if (fallen || lost) hunters.RemoveAt(i);
        }
    }

    /// <summary>Which hunters a weight brings: 0 = Hunter, 1 = Elite, 2 = Apex.</summary>
    public static int[] Party(int weight)
    {
        switch (weight)
        {
            case 1: return new[] { 0 };
            case 2: return new[] { 0, 0 };
            case 3: return new[] { 1, 0, 0 };
            default: return new[] { 2, 1, 1 };
        }
    }

    public static EnemyProfile Profile(int rank, int heroLevel)
    {
        EnemyProfile from = EnemyRoster.Find(rank == 0 ? "latch_raider" : rank == 1 ? "needle_warden" : "kiln_brute");
        float tough = (rank == 0 ? 1.6f : rank == 1 ? 1.8f : 2.4f) * (1f + heroLevel * 0.06f);
        float hard = (rank == 2 ? 1.25f : 1.15f) * (1f + heroLevel * 0.02f);
        return new EnemyProfile
        {
            Id = from.Id, DisplayName = rank == 0 ? "Court Hunter" : rank == 1 ? "Elite Hunter" : "Apex Hunter",
            Color = Color.Lerp(from.Color, new Color(0.95f, 0.40f, 0.12f), 0.5f),
            Height = from.Height * 1.1f, Radius = from.Radius * 1.1f, Health = from.Health * tough, Poise = from.Poise * 1.4f,
            Speed = from.Speed * (rank == 2 ? 1.35f : 1.2f), TurnRate = from.TurnRate * 1.1f, Reach = from.Reach * 1.05f,
            HeavyChance = from.HeavyChance, MaxCombo = from.MaxCombo + 1, LightWindup = from.LightWindup * 0.9f,
            HeavyWindup = from.HeavyWindup * 0.95f, Hold = from.Hold + 0.1f,
            LightDamage = from.LightDamage * hard, HeavyDamage = from.HeavyDamage * hard, Hunts = true
        };
    }

    private void Arrive(int weight)
    {
        Vector3 here = player.transform.position;
        Vector3 middle = here + player.transform.forward * -18f;
        if (CityMap.TryFindSidewalk(here, 14f, 34f, out Vector3 from, out Vector3 to))
        {
            middle = Vector3.Lerp(from, to, UnityEngine.Random.Range(0.2f, 0.8f));
        }

        arriveAt = -1f;
        int[] party = Party(weight);
        for (int i = 0; i < party.Length; i++)
        {
            Vector3 spot = middle + Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward * 2.2f + Vector3.up * 0.1f;
            hunters.Add(EnemyRoster.Spawn(Profile(party[i], level != null ? level.Level : 1), spot));
            CombatVfx.Ripple(spot, 0.3f, 3f, new Color(0.95f, 0.40f, 0.12f), 0.7f);
        }

        Announced?.Invoke("THEY FOUND YOU");
    }
}
