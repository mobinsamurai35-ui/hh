using UnityEngine;

/// <summary>Puts sound where things happen: feet, blades, wind over a dead district, the hum under the palace.</summary>
[DisallowMultipleComponent]
public sealed class WorldSound : MonoBehaviour
{
    private AudioSource wind;
    private AudioSource palace;
    private Transform ear;
    private QuestAndStoryManager story;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        if (FindAnyObjectByType<AudioManager>() != null) new GameObject("WorldSound").AddComponent<WorldSound>();
    }

    private static string blow;              // The weapon that struck last, and until when a wound may be its doing.
    private static float blowUntil;

    public static void At(string key, Vector3 place, float volume, float pitch = 1f)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySfx3D(key, place, volume, pitch);
    }

    /// <summary>What lies under the foot decides the sound, and how heavy the foot is decides how low it is.</summary>
    public static void Footstep(Vector3 place, float weight, float size = 1f, bool coat = false)
    {
        string ground = AtmosphereAndWeather.Raining ? "step_wet"
            : place.z > CityMap.Extent || place.x < -CityMap.Extent - 26f || CityMap.InCore(place) && Mathf.Abs(place.x) > CityMap.RoadHalf ? "step_stone"
            : !CityMap.OnRoad(place.x, place.z) && CityMap.DistrictAt(place) == CityDistrict.Gardens ? "step_grass" : "step";
        At(ground, place, Mathf.Clamp(0.28f * weight, 0.1f, 1f), Mathf.Clamp(1f / Mathf.Pow(Mathf.Max(0.5f, size), 0.55f), 0.45f, 1.2f));
        if (coat) At("cloth", place + Vector3.up, Mathf.Clamp(0.10f * weight, 0.04f, 0.2f));
    }

    /// <summary>Called by CombatMotion when a fighter enters a new phase, so sound and movement cannot drift apart. 'arm' is what is in the hand.</summary>
    public static void Phase(MotionPhase phase, bool heavy, Vector3 place, float size, string arm = "")
    {
        float low = Mathf.Clamp(1f / Mathf.Pow(Mathf.Max(0.5f, size), 0.4f), 0.55f, 1.15f);
        switch (phase)
        {
            case MotionPhase.Windup: if (heavy) At("tell", place, 0.6f * size, low); break;
            case MotionPhase.Strike:
                blow = arm;
                blowUntil = Time.time + 0.3f;
                At(arm == "blade" ? heavy ? "swing_blade_heavy" : "swing_blade" : arm.Length > 0 ? "swing_" + arm : heavy ? "swing_heavy" : "swing", place, arm == "short" ? 0.6f : 0.8f, low);
                if (arm == "great" && heavy) At("hit_great", place, 0.55f, low);
                break;
            case MotionPhase.Dodge:
                At("dodge", place, 0.5f, low);
                At("cloth", place, 0.35f, low);
                break;
            case MotionPhase.Hit:
                string by = Time.time < blowUntil ? blow : "";
                At(by == "blade" ? heavy ? "hit_blade_heavy" : "hit_blade" : by == "short" || by == "great" || by == "fist" ? "hit_" + by : heavy ? "hit_heavy" : "hit", place, 0.9f);
                break;
            case MotionPhase.Dead: At("fall", place, 1f, low); break;
        }
    }

    /// <summary>The sound family of a way of fighting.</summary>
    public static string Arm(StyleId style)
    {
        switch (style)
        {
            case StyleId.Edge: return "blade";
            case StyleId.Swift:
            case StyleId.Signhand: return "short";
            case StyleId.Colossus: return "great";
            case StyleId.Brawler: return "fist";
            default: return "";
        }
    }

    private void Start()
    {
        wind = Source("wind");
        StartCoroutine(Palace());
    }

    private System.Collections.IEnumerator Palace()
    {
        System.Threading.Tasks.Task<SoundForge.Sound> work = System.Threading.Tasks.Task.Run(() => SoundForge.Make("palace"));
        while (!work.IsCompleted) yield return null;
        if (work.IsFaulted) yield break;

        palace = Source(null);
        palace.clip = SoundForge.Clip("palace", work.Result);
        palace.Play();
    }

    private AudioSource Source(string key)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.loop = true;
        source.spatialBlend = 0f;
        source.volume = 0f;
        if (key != null)
        {
            AudioClip made = Resources.Load<AudioClip>("Audio/Sfx/" + key + "_0");
            source.clip = made != null ? made : SoundForge.Clip(key);
            source.Play();
        }

        return source;
    }

    private void Update()
    {
        if (ear == null)
        {
            if (Camera.main == null) return;
            ear = Camera.main.transform;
        }

        // Dead streets have nothing to stop the wind. It also grows with height.
        bool alive = DistrictLife.IsAlive(CityMap.DistrictAt(ear.position));
        float high = Mathf.InverseLerp(8f, 70f, ear.position.y);
        float step = Time.deltaTime * 0.25f;
        wind.volume = Mathf.MoveTowards(wind.volume, (alive ? 0.12f : 0.34f) + 0.4f * high, step);
        if (palace == null) return;

        if (story == null) story = FindAnyObjectByType<QuestAndStoryManager>();
        bool fallen = story != null && story.KingFallen;
        float near = 1f - Mathf.InverseLerp(260f, 780f, Vector3.Distance(ear.position, KingPalace.Foot));
        palace.volume = Mathf.MoveTowards(palace.volume, AudioManager.Instance != null && AudioManager.Instance.NearKing ? 0f : 0.30f * near * near * (fallen ? 0.25f : 1f), step);        // Closer, his music takes over.
    }
}
