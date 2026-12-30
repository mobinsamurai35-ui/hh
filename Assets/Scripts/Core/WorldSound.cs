using UnityEngine;

/// <summary>Puts sound where things happen: feet, blades, wind over a dead district, the hum under the palace.</summary>
[DisallowMultipleComponent]
public sealed class WorldSound : MonoBehaviour
{
    private static readonly string[] Steps = { "step", "step2", "step3" };

    private AudioSource wind;
    private AudioSource palace;
    private Transform ear;
    private QuestAndStoryManager story;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        if (FindAnyObjectByType<AudioManager>() != null) new GameObject("WorldSound").AddComponent<WorldSound>();
    }

    public static void At(string key, Vector3 place, float volume)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySfx3D(key, place, volume);
    }

    public static void Footstep(Vector3 place, float weight)
    {
        bool wet = AtmosphereAndWeather.Raining;
        At(wet ? "step_wet" : Steps[Random.Range(0, Steps.Length)], place, Mathf.Clamp(0.28f * weight, 0.1f, 1f));
    }

    /// <summary>Called by CombatMotion when a fighter enters a new phase, so sound and movement cannot drift apart.</summary>
    public static void Phase(MotionPhase phase, bool heavy, Vector3 place, float size)
    {
        switch (phase)
        {
            case MotionPhase.Windup: if (heavy) At("tell", place, 0.6f * size); break;
            case MotionPhase.Strike: At(heavy ? "swing_heavy" : "swing", place, 0.8f); break;
            case MotionPhase.Dodge: At("dodge", place, 0.6f); break;
            case MotionPhase.Hit: At(heavy ? "hit_heavy" : "hit", place, 0.9f); break;
            case MotionPhase.Dead: At("fall", place, 1f); break;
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
            source.clip = SoundForge.Clip(key);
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
        palace.volume = Mathf.MoveTowards(palace.volume, 0.45f * near * near * (fallen ? 0.25f : 1f), step);
    }
}
