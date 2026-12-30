using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Pooled SFX, voice, loops and music crossfade. Assign clips by key in the Inspector,
/// or drop files with the same names into Resources/Audio. Missing ones are made by SoundForge. [N] mutes.
/// </summary>
[DisallowMultipleComponent]
public sealed class AudioManager : MonoBehaviour
{
    [Serializable]
    public sealed class NamedClip
    {
        public string key;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
    }

    [Tooltip("Music keys: city, city_hunt, city_free, palace, car_radio, boss, rival_battle")]
    [SerializeField] private List<NamedClip> clips = new List<NamedClip>();
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.9f;
    [SerializeField, Range(0f, 1f)] private float voiceVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.6f;
    [SerializeField] private float crossfadeSeconds = 2f;

    private readonly Dictionary<string, NamedClip> lookup = new Dictionary<string, NamedClip>();
    private readonly Dictionary<string, AudioSource> loops = new Dictionary<string, AudioSource>();
    private readonly AudioSource[] flat = new AudioSource[8];
    private readonly AudioSource[] spatial = new AudioSource[20];
    private readonly AudioSource[] music = new AudioSource[2];

    private readonly HashSet<string> composing = new HashSet<string>();
    private AudioSource voice;
    private string battleKey;
    private string musicKey = string.Empty;
    private int nextFlat;
    private int nextSpatial;
    private int activeMusic;
    private bool driving;

    public static AudioManager Instance { get; private set; }
    public bool Muted { get; private set; }

    private void Awake()
    {
        Instance = this;
        foreach (NamedClip entry in clips)
        {
            if (entry != null && !string.IsNullOrEmpty(entry.key) && entry.clip != null) lookup[entry.key] = entry;
        }

        for (int i = 0; i < flat.Length; i++) flat[i] = CreateSource("Sfx", 0f);
        for (int i = 0; i < spatial.Length; i++) spatial[i] = CreateSource("Sfx3D", 1f);
        for (int i = 0; i < music.Length; i++)
        {
            music[i] = CreateSource("Music", 0f);
            music[i].loop = true;
            music[i].volume = 0f;
        }

        voice = CreateSource("Voice", 0f);
        Rehearse();
    }

    private void OnDestroy()
    {
        AudioListener.volume = 1f;
        if (Instance == this) Instance = null;
    }

    private AudioSource CreateSource(string sourceName, float spatialBlend)
    {
        GameObject go = new GameObject(sourceName);
        go.transform.SetParent(transform, false);
        AudioSource source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = spatialBlend;
        source.minDistance = 3f;
        source.maxDistance = 45f;
        return source;
    }

    private NamedClip Find(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (lookup.TryGetValue(key, out NamedClip entry)) return entry;

        UnityEngine.Profiling.Profiler.BeginSample("Sound read too late: " + key);
        try { return Fetch(key); }
        finally { UnityEngine.Profiling.Profiler.EndSample(); }
    }

    private NamedClip Fetch(string key)
    {
        // Cache misses too, so a missing file is only searched once. A recording under the plain name wins over the takes made for the game.
        AudioClip clip = Resources.Load<AudioClip>("Audio/" + key);
        if (clip == null && Foley.ContainsKey(key.Split('#')[0])) clip = Resources.Load<AudioClip>("Audio/Sfx/" + (key.Contains('#') ? key.Replace('#', '_') : key + "_0"));
        if (clip == null && SoundForge.IsMusic(key))
        {
            Compose(key);           // Takes seconds, so it happens beside the game and the music starts when it is ready.
            return null;
        }

        if (clip == null) clip = SoundForge.Clip(key);
        NamedClip entry = clip != null ? new NamedClip { key = key, clip = clip } : null;
        lookup[key] = entry;
        return entry;
    }

    private async void Compose(string key)
    {
        if (!composing.Add(key)) return;

        SoundForge.Sound sound = await System.Threading.Tasks.Task.Run(() => SoundForge.Make(key));
        if (this == null) return;   // The scene ended while we were writing.

        AudioClip clip = SoundForge.Clip(key, sound);
        lookup[key] = clip != null ? new NamedClip { key = key, clip = clip } : null;
        if (musicKey == key) musicKey = string.Empty;   // Ask again.
    }

    private Dictionary<string, int> foley;

    /// <summary>The sounds that come from Tools/music/foley.py, and how many takes there are of each.</summary>
    private Dictionary<string, int> Foley
    {
        get
        {
            if (foley != null) return foley;
            foley = new Dictionary<string, int>();
            TextAsset index = Resources.Load<TextAsset>("Audio/Sfx/index");
            if (index == null) return foley;
            foreach (string line in index.text.Split('\n'))
            {
                string[] parts = line.Trim().Split(' ');
                if (parts.Length == 2 && int.TryParse(parts[1], out int takes)) foley[parts[0]] = takes;
            }

            return foley;
        }
    }

    private readonly Dictionary<string, List<int>> bags = new Dictionary<string, List<int>>();
    private readonly Dictionary<string, int> last = new Dictionary<string, int>();

    /// <summary>
    /// Another take each time. Takes are drawn like cards: all of them are heard before one comes back, and never the same one twice
    /// in a row. A real recording under the plain name still wins, and then plays alone.
    /// </summary>
    private NamedClip Draw(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (!Foley.ContainsKey(key) && key.Contains("_ult") && Foley.ContainsKey(key.Replace("_ult", string.Empty))) key = key.Replace("_ult", string.Empty);
        int takes = Foley.TryGetValue(key, out int made) ? made : SoundForge.Takes(key);
        if (takes < 2 || lookup.TryGetValue(key, out NamedClip real) && real != null && real.clip.name == key) return Find(key);

        if (!bags.TryGetValue(key, out List<int> bag)) bags[key] = bag = new List<int>();
        if (bag.Count == 0) for (int i = 0; i < takes; i++) bag.Add(i);
        int pick = UnityEngine.Random.Range(0, bag.Count);
        if (last.TryGetValue(key, out int before) && bag[pick] == before && bag.Count > 1) pick = (pick + 1) % bag.Count;
        int take = bag[pick];
        bag.RemoveAt(pick);
        last[key] = take;
        return Find(take == 0 ? key : key + "#" + take);
    }

    /// <summary>All takes are made beside the game while it starts, so the first blow of a fight does not have to wait for its sound.</summary>
    private async void Rehearse()
    {
        List<string> names = new List<string>();
        // Ready before the first blow needs them, and read beside the game: on a slow disk one sound read at the moment it is heard stops
        // the picture for three frames.
        List<(string key, ResourceRequest file)> reading = new List<(string, ResourceRequest)>();
        foreach (KeyValuePair<string, int> ready in Foley)
        {
            for (int i = 0; i < ready.Value; i++) reading.Add((i == 0 ? ready.Key : ready.Key + "#" + i, Resources.LoadAsync<AudioClip>("Audio/Sfx/" + ready.Key + "_" + i)));
            if (reading.Count < 24) continue;
            await Shelve(reading);
            if (this == null) return;
        }

        await Shelve(reading);
        if (this == null) return;

        foreach (string key in SoundForge.Names)
        {
            if (Foley.ContainsKey(key)) continue;
            for (int i = 0; i < SoundForge.Takes(key) && !SoundForge.IsMusic(key); i++) names.Add(i == 0 ? key : key + "#" + i);
        }

        foreach (string name in names)
        {
            if (lookup.ContainsKey(name)) continue;
            string plain = name.Split('#')[0];
            if (plain == name && Resources.Load<AudioClip>("Audio/" + name) != null) continue;
            SoundForge.Sound sound = await System.Threading.Tasks.Task.Run(() => SoundForge.Make(name));
            if (this == null) return;
            if (!lookup.ContainsKey(name)) lookup[name] = new NamedClip { key = name, clip = SoundForge.Clip(name, sound) };
        }
    }

    private async System.Threading.Tasks.Task Shelve(List<(string key, ResourceRequest file)> reading)
    {
        foreach ((string key, ResourceRequest file) in reading)
        {
            while (!file.isDone) await System.Threading.Tasks.Task.Yield();
            if (this == null) return;
            if (!(file.asset is AudioClip clip)) continue;

            clip.LoadAudioData();
            if (!lookup.TryGetValue(key, out NamedClip there) || there == null) lookup[key] = new NamedClip { key = key, clip = clip };
        }

        reading.Clear();
    }

    public void PlaySfx(string key, float volume = 1f)
    {
        NamedClip entry = Draw(key);
        if (entry == null) return;

        AudioSource source = flat[nextFlat++ % flat.Length];
        source.PlayOneShot(entry.clip, entry.volume * volume * sfxVolume);
    }

    public void PlaySfx3D(string key, Vector3 position, float volume = 1f, float pitch = 1f)
    {
        NamedClip entry = Draw(key);
        if (entry == null) return;

        AudioSource source = spatial[nextSpatial++ % spatial.Length];
        source.transform.position = position;
        source.clip = entry.clip;
        if (key.StartsWith("swing")) volume *= Mathf.Lerp(0.5f, 1f, danger);        // A blade in an empty street is not the main thing.
        source.volume = entry.volume * volume * sfxVolume * UnityEngine.Random.Range(0.90f, 1f);
        source.pitch = pitch * UnityEngine.Random.Range(0.97f, 1.03f);
        source.Play();
    }

    /// <summary>One voice line at a time: a new line cuts off the old one.</summary>
    public void PlayVoice(string key)
    {
        NamedClip entry = Find(key);
        if (entry == null) return;

        voice.Stop();
        voice.clip = entry.clip;
        voice.volume = entry.volume * voiceVolume;
        voice.Play();
    }

    public void StartLoop(string key)
    {
        NamedClip entry = Find(key);
        if (entry == null) return;

        if (!loops.TryGetValue(key, out AudioSource source))
        {
            source = CreateSource("Loop " + key, 0f);
            source.loop = true;
            loops.Add(key, source);
        }

        source.clip = entry.clip;
        source.volume = entry.volume * sfxVolume;
        if (!source.isPlaying) source.Play();
    }

    public void StopLoop(string key)
    {
        if (loops.TryGetValue(key, out AudioSource source)) source.Stop();
    }

    /// <summary>"boss" or "rival_battle" overrides the city music. Null returns to it.</summary>
    public void SetBattleMusic(string key)
    {
        battleKey = key;
    }

    public void SetDrivingRadio(bool isDriving)
    {
        driving = isDriving;
    }

    public void ToggleMute()
    {
        Muted = !Muted;
        AudioListener.volume = Muted ? 0f : 1f;
    }

    private void Update()
    {
        Keyboard keys = Keyboard.current;
        if (keys != null && keys.nKey.wasPressedThisFrame) ToggleMute();

        Listen();
        string wanted = !string.IsNullOrEmpty(battleKey) ? battleKey : driving ? "car_radio" : nearKing ? "palace" : Night;
        float step = Time.unscaledDeltaTime / Mathf.Max(0.1f, crossfadeSeconds) * musicVolume;
        bool atNight = wanted == Night && PlayNight();
        NamedClip entry = atNight ? null : Find(wanted);
        if (wanted != musicKey)
        {
            musicKey = wanted;
            activeMusic = 1 - activeMusic;
            music[activeMusic].Stop();
            if (entry != null)
            {
                music[activeMusic].clip = entry.clip;
                music[activeMusic].Play();
            }
        }

        float target = entry != null ? entry.volume * musicVolume : 0f;
        music[activeMusic].volume = Mathf.MoveTowards(music[activeMusic].volume, target, step);
        AudioSource old = music[1 - activeMusic];
        old.volume = Mathf.MoveTowards(old.volume, 0f, step);
        if (old.volume <= 0f && old.isPlaying) old.Stop();
        MixNight(atNight, step);
    }

    // ---------------------------------------------------------------- The city's music

    private const string Night = "city";
    private static readonly string[] NightParts = { "city", "city_hunt", "city_free" };
    private readonly AudioSource[] night = new AudioSource[3];
    private float duck;

    /// <summary>The music steps back for a moment, for a parry or a voice.</summary>
    public void Duck(float much) => duck = Mathf.Max(duck, Mathf.Clamp01(much));

    /// <summary>The King's music plays: he is that near.</summary>
    public bool NearKing => nearKing;
    public bool InDanger => danger > 0.3f;
    private float danger, dangerUntil, nextListen, dawn;
    private bool nearKing, freed, nightReady, nightRuns;

    /// <summary>What the music has to know: who is after him, whether this district has its life back, and how near the King is.</summary>
    private void Listen()
    {
        if (Time.unscaledTime < nextListen) return;
        nextListen = Time.unscaledTime + 0.25f;
        ActionPlayerController him = ActionPlayerController.Current;
        if (him == null) return;

        Vector3 here = him.transform.position;
        nearKing = nearKing ? here.z > CityMap.Extent - 12f : here.z > CityMap.Extent + 30f;       // From the bridge over the black water on.
        freed = MassProgression.Instance != null && MassProgression.Instance.IsFreed(DistrictLife.PlaceOf(CityMap.DistrictAt(here)));
        foreach (Collider body in Physics.OverlapSphere(here, 24f, CombatUtility.EnemyMask(), QueryTriggerInteraction.Ignore))
        {
            TestEnemySouls enemy = body.GetComponentInParent<TestEnemySouls>();
            if (enemy == null || !enemy.IsHunting) continue;
            dangerUntil = Time.unscaledTime + 5f;       // The drums do not stop between two of them.
            break;
        }
    }

    /// <summary>
    /// The night, the hunt and the free district are one piece in three layers of the same length. They run side by side all the time,
    /// so the drums can come in on any beat, and when a district is freed the same tune goes on over other chords.
    /// </summary>
    private bool PlayNight()
    {
        if (!nightReady)
        {
            nightReady = true;
            for (int i = 0; i < night.Length; i++)
            {
                AudioClip clip = Resources.Load<AudioClip>("Audio/" + NightParts[i]);
                if (clip == null) continue;
                night[i] = CreateSource("Night " + i, 0f);
                night[i].clip = clip;
                night[i].loop = true;
                night[i].volume = 0f;
                night[i].priority = 0;
            }
        }

        if (night[0] == null) return false;
        if (nightRuns) return true;
        nightRuns = true;
        double start = AudioSettings.dspTime + 0.25;
        foreach (AudioSource part in night)
        {
            if (part == null) continue;
            part.timeSamples = 0;
            part.PlayScheduled(start);
        }

        return true;
    }

    private void MixNight(bool heard, float step)
    {
        if (night[0] == null || !nightRuns) return;

        bool hunted = Time.unscaledTime < dangerUntil;
        danger = Mathf.MoveTowards(danger, hunted ? 1f : 0f, Time.unscaledDeltaTime / (hunted ? 0.9f : 4.5f));
        dawn = Mathf.MoveTowards(dawn, freed && !hunted ? 1f : 0f, Time.unscaledDeltaTime / 3.5f);
        if (duck > 0f) duck = Mathf.MoveTowards(duck, 0f, Time.unscaledDeltaTime * 0.8f);
        float all = 0f;
        for (int i = 0; i < night.Length; i++)
        {
            if (night[i] == null) continue;
            float part = i == 1 ? danger * 0.95f : i == 2 ? Mathf.Sin(dawn * Mathf.PI * 0.5f) : (night[2] != null ? Mathf.Cos(dawn * Mathf.PI * 0.5f) : 1f) * (1f - 0.22f * danger);
            part *= 1f - 0.45f * duck;
            night[i].volume = Mathf.MoveTowards(night[i].volume, heard ? part * musicVolume : 0f, step * (hunted || duck > 0f ? 3f : 1f));
            all += night[i].volume;
        }

        if (heard || all > 0f) return;
        nightRuns = false;                   // Other music has taken over. It starts from the top when he is back.
        foreach (AudioSource part in night) if (part != null) part.Stop();
    }
}
