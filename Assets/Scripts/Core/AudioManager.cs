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

    [Tooltip("Music keys: city, car_radio, boss, rival_battle")]
    [SerializeField] private List<NamedClip> clips = new List<NamedClip>();
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.9f;
    [SerializeField, Range(0f, 1f)] private float voiceVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.5f;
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

        // Cache misses too, so a missing file is only searched once.
        AudioClip clip = Resources.Load<AudioClip>("Audio/" + key);
        if (clip == null && SoundForge.IsMusic(key))
        {
            Compose(key);           // Takes seconds, so it happens beside the game and the music starts when it is ready.
            return null;
        }

        if (clip == null) clip = SoundForge.Clip(key);
        entry = clip != null ? new NamedClip { key = key, clip = clip } : null;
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

    private readonly Dictionary<string, List<int>> bags = new Dictionary<string, List<int>>();
    private readonly Dictionary<string, int> last = new Dictionary<string, int>();

    /// <summary>
    /// Another take each time. Takes are drawn like cards: all of them are heard before one comes back, and never the same one twice
    /// in a row. A real recording under the plain name still wins, and then plays alone.
    /// </summary>
    private NamedClip Draw(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        int takes = SoundForge.Takes(key);
        if (takes < 2 || lookup.TryGetValue(key, out NamedClip real) && real != null && !real.clip.name.StartsWith("Forged")) return Find(key);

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
        foreach (string key in SoundForge.Names)
        {
            for (int i = 0; i < SoundForge.Takes(key) && SoundForge.Takes(key) > 1; i++) names.Add(i == 0 ? key : key + "#" + i);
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

        string wanted = !string.IsNullOrEmpty(battleKey) ? battleKey : driving ? "car_radio" : "city";
        NamedClip entry = Find(wanted);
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

        float step = Time.unscaledDeltaTime / Mathf.Max(0.1f, crossfadeSeconds) * musicVolume;
        float target = entry != null ? entry.volume * musicVolume : 0f;
        music[activeMusic].volume = Mathf.MoveTowards(music[activeMusic].volume, target, step);
        AudioSource old = music[1 - activeMusic];
        old.volume = Mathf.MoveTowards(old.volume, 0f, step);
        if (old.volume <= 0f && old.isPlaying) old.Stop();
    }
}
