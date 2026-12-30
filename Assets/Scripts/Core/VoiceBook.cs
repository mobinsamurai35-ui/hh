using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Every spoken line of the game, and who says it when. The words are in Resources/Voice/lines.txt; the recordings in
/// Resources/Voice/fa, made with Lamplit > Voice Booth and named after the line: king_start_1, king_start_2. A line without a recording
/// stays silent. Beings and kings are recorded in a plain voice and get their size here.
/// </summary>
[DisallowMultipleComponent]
public sealed class VoiceBook : MonoBehaviour
{
    public sealed class Line
    {
        public string Id, Who, English, Persian, How;
        public int Takes;
    }

    private static List<Line> lines;
    private static Dictionary<string, Line> byId, byText;

    public static IReadOnlyList<Line> Lines
    {
        get
        {
            if (lines == null) Read();
            return lines;
        }
    }

    public static Line Find(string id)
    {
        if (lines == null) Read();
        return id != null && byId.TryGetValue(id, out Line line) ? line : null;
    }

    public static VoiceBook Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        lines = null;
        Instance = null;
    }

    private static void Read()
    {
        lines = new List<Line>();
        byId = new Dictionary<string, Line>();
        byText = new Dictionary<string, Line>();
        TextAsset text = Resources.Load<TextAsset>("Voice/lines");
        if (text == null) return;
        foreach (string row in text.text.Split('\n'))
        {
            string[] part = row.TrimEnd('\r').Split(new[] { " | " }, StringSplitOptions.None);
            if (row.StartsWith("#") || part.Length < 6) continue;
            Line line = new Line { Id = part[0].Trim(), Who = part[1], Takes = int.TryParse(part[2], out int n) ? n : 1, English = part[3], Persian = part[4], How = part[5] };
            lines.Add(line);
            byId[line.Id] = line;
            byText[line.English] = line;
        }
    }

    private readonly Dictionary<string, AudioClip[]> takes = new Dictionary<string, AudioClip[]>();
    private readonly Dictionary<string, int> last = new Dictionary<string, int>();
    private readonly Dictionary<string, float> quiet = new Dictionary<string, float>();
    private readonly List<Action> undo = new List<Action>();
    private AudioSource his, theirs;
    private AudioLowPassFilter muffle;
    private AudioReverbFilter hall;
    private AudioEchoFilter echo;
    private float hisWordsUntil;
    private string speaking;

    private ActionPlayerController hero;
    private IMotionSource body;
    private MotionPhase phase;
    private GuestManager forms;
    private GuestAbilityController powers;
    private FoodStallsAndBuffs shops;
    private RelationshipSystem bonds;
    private RivalEncounterAI rival;
    private CitizenAndNPCSpawner street;
    private MassProgression growth;
    private readonly HashSet<StoryBossAI> bosses = new HashSet<StoryBossAI>();
    private readonly HashSet<StoryBossAI> halved = new HashSet<StoryBossAI>();
    private float nextLook, nextWalk = 150f;
    private bool sawPalace, crossed, wasLow;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        if (Instance == null) new GameObject("Voices").AddComponent<VoiceBook>();
    }

    private void Awake()
    {
        Instance = this;
        StartCoroutine(ReadAhead());
        his = Mouth("Kian");
        theirs = Mouth("Others");
        muffle = theirs.gameObject.AddComponent<AudioLowPassFilter>();
        hall = theirs.gameObject.AddComponent<AudioReverbFilter>();
        echo = theirs.gameObject.AddComponent<AudioEchoFilter>();
    }

    private AudioSource Mouth(string owner)
    {
        GameObject root = new GameObject(owner);
        root.transform.SetParent(transform, false);
        AudioSource source = root.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.priority = 10;
        source.minDistance = 4f;
        source.maxDistance = 60f;
        return source;
    }

    private void OnDestroy()
    {
        foreach (Action action in undo) action();
        if (Instance == this) Instance = null;
    }

    // ---------------------------------------------------------------- Saying something

    public static bool Say(string id, Transform from = null, float rest = 0f) => Instance != null && Instance.Speak(Find(id), from, rest);

    /// <summary>For text that is already on the screen: says it if someone has recorded it.</summary>
    public static bool SayText(string english, Transform from = null)
    {
        if (Instance == null || string.IsNullOrEmpty(english)) return false;
        if (lines == null) Read();
        return byText.TryGetValue(english, out Line line) && Instance.Speak(line, from, 0f);
    }

    public static void Hush()
    {
        if (Instance != null) Instance.theirs.Stop();
    }

#if UNITY_EDITOR
    /// <summary>For the self test: everything counts as recorded, and what was said is written down.</summary>
    public static AudioClip Pretend;
    public static readonly List<string> Spoken = new List<string>();
#endif

    /// <summary>The recordings are read beside the game while it starts. One read at the moment it is spoken would stop the picture.</summary>
    private System.Collections.IEnumerator ReadAhead()
    {
        yield return new WaitForSeconds(2f);
        if (lines == null) Read();
        foreach (Line line in new List<Line>(lines))
        {
            List<AudioClip> found = new List<AudioClip>();
            for (int i = 1; i <= 8; i++)
            {
                ResourceRequest file = Resources.LoadAsync<AudioClip>("Voice/fa/" + line.Id + "_" + i);
                yield return file;
                if (!(file.asset is AudioClip clip)) break;

                clip.LoadAudioData();
                found.Add(clip);
            }

            takes[line.Id] = found.ToArray();       // Nothing recorded is an answer too: nobody asks the disk again.
        }
    }

    private AudioClip[] Recorded(Line line)
    {
#if UNITY_EDITOR
        if (Pretend != null) return new[] { Pretend, Pretend };
#endif
        // Never read from the disk here. Asking for a line that nobody has recorded cost up to 26 ms, in the middle of a fight.
        return takes.TryGetValue(line.Id, out AudioClip[] known) ? known : Array.Empty<AudioClip>();
    }

    /// <summary>'rest' keeps the same line from coming again for so many seconds.</summary>
    private bool Speak(Line line, Transform from, float rest)
    {
        if (line == null || quiet.TryGetValue(line.Id, out float until) && Time.time < until) return false;
        AudioClip[] clips = Recorded(line);
        if (clips.Length == 0) return false;

        bool him = line.Who == "kian", words = !line.English.StartsWith("(");
        if (him && !words && Time.time < hisWordsUntil) return false;       // He does not grunt into his own sentence.
        int pick = UnityEngine.Random.Range(0, clips.Length);
        if (clips.Length > 1 && last.TryGetValue(line.Id, out int before) && pick == before) pick = (pick + 1) % clips.Length;
        last[line.Id] = pick;
        if (rest > 0f) quiet[line.Id] = Time.time + rest;

        AudioSource mouth = him ? his : theirs;
        if (words && mouth.isPlaying && mouth.time < 1.5f && speaking == line.Id) return true;      // Two parts of the game may ask for the same line.
        speaking = line.Id;
        mouth.Stop();
        mouth.clip = clips[pick];
        mouth.transform.position = from != null ? from.position + Vector3.up * 1.6f : transform.position;
        mouth.spatialBlend = him || from == null ? 0f : 0.75f;
        mouth.volume = 1f;
        mouth.pitch = 1f;
        if (him)
        {
            if (words) hisWordsUntil = Time.time + clips[pick].length;
            else mouth.pitch = UnityEngine.Random.Range(0.97f, 1.03f);
        }
        else Shape(line.Who);

        mouth.Play();
#if UNITY_EDITOR
        Spoken.Add(line.Id);
#endif
        if (words && AudioManager.Instance != null) AudioManager.Instance.Duck(1f);
        return true;
    }

    /// <summary>What a throat like theirs does to a voice.</summary>
    private void Shape(string who)
    {
        bool king = who == "king", being = who == "flicker" || who == "teller", radio = who == "pim";
        theirs.pitch = king ? 0.84f : who == "flicker" ? 1.16f : who == "appraiser" ? 0.95f : 1f;
        muffle.cutoffFrequency = radio ? 3400f : king ? 9000f : 22000f;
        hall.reverbPreset = king ? AudioReverbPreset.Auditorium : being ? AudioReverbPreset.Cave : AudioReverbPreset.Alley;
        hall.dryLevel = 0f;
        hall.room = king ? -900f : being ? -1100f : -2600f;
        echo.delay = who == "flicker" ? 43f : 90f;
        echo.decayRatio = who == "flicker" ? 0.30f : 0.2f;
        echo.wetMix = being ? 0.35f : king ? 0.12f : 0f;
    }

    // ---------------------------------------------------------------- When

    private void Watch<T>(ref T seen, Action<T> meet) where T : Component
    {
        if (seen != null) return;
        seen = FindAnyObjectByType<T>();
        if (seen != null) meet(seen);
    }

    private void Meet()
    {
        Watch(ref hero, h =>
        {
            body = h;
            Action<float, Vector3> hurt = (damage, _) => Say(damage >= 24f ? "kian_hurt_heavy" : "kian_hurt");
            Action died = () => Say("kian_death");
            Action parried = () =>
            {
                if (AudioManager.Instance != null) AudioManager.Instance.Duck(0.8f);
                if (UnityEngine.Random.value < 0.35f) Say(UnityEngine.Random.value < 0.5f ? "kian_parry_1" : "kian_parry_2", null, 18f);
            };
            h.DamageTaken += hurt;
            h.Died += died;
            h.Parried += parried;
            undo.Add(() => { if (h != null) { h.DamageTaken -= hurt; h.Died -= died; h.Parried -= parried; } });
        });
        Watch(ref forms, f =>
        {
            Action<string, bool> called = (id, awake) => Say(awake ? "kian_awaken" : "kian_call_" + id);
            f.FormTransformedAudio += called;
            undo.Add(() => { if (f != null) f.FormTransformedAudio -= called; });
        });
        Watch(ref powers, p =>
        {
            Action<string> cast = key => { if (key.StartsWith("sign:")) Say("kian_sign_" + key.Substring(5)); };
            Action<string> failed = why => { if (why == "Not enough light") Say("kian_no_light", null, 9f); };
            p.AbilitySfxRequested += cast;
            p.AbilityFailed += failed;
            undo.Add(() => { if (p != null) { p.AbilitySfxRequested -= cast; p.AbilityFailed -= failed; } });
        });
        Watch(ref shops, s =>
        {
            Action<ShopItem, int> ate = (item, _) => Say("food_" + item.Id);
            s.Purchased += ate;
            undo.Add(() => { if (s != null) s.Purchased -= ate; });
        });
        Watch(ref bonds, b =>
        {
            Action<string, string> chat = (_, line) => SayText(line);
            b.Chatted += chat;
            undo.Add(() => { if (b != null) b.Chatted -= chat; });
        });
        Watch(ref rival, r =>
        {
            Action<string> banter = line => SayText(line, r.transform);
            r.BanterSpoken += banter;
            undo.Add(() => { if (r != null) r.BanterSpoken -= banter; });
        });
        Watch(ref street, s =>
        {
            Action<Transform, string> said = (who, line) => { if (!theirs.isPlaying) SayText(line, who); };
            s.SpeechRequested += said;
            undo.Add(() => { if (s != null) s.SpeechRequested -= said; });
        });
        Watch(ref growth, g =>
        {
            Action<string> freed = _ => Say("kian_free");
            g.Freed += freed;
            undo.Add(() => { if (g != null) g.Freed -= freed; });
        });
        foreach (StoryBossAI boss in SceneQuery.All<StoryBossAI>())
        {
            if (!bosses.Add(boss)) continue;
            string name = Short(boss);
            StoryBossAI it = boss;
            Action<string, float, bool> warned = (blow, _, _) => Say(Blow(name, blow), it.transform, 11f);
            Action<StoryBossAI> beaten = _ => Say(name + "_fall", it != null ? it.transform : null);
            boss.AttackTelegraphed += warned;
            boss.BossDefeated += beaten;
            undo.Add(() => { if (it != null) { it.AttackTelegraphed -= warned; it.BossDefeated -= beaten; } });
        }
    }

    private static string Short(StoryBossAI boss)
    {
        string name = boss.DisplayName;
        return name.Contains("KING") ? "king" : name.Contains("LATCH") ? "latch" : name.Contains("AUCTION") ? "auction" : "appraiser";
    }

    private static string Blow(string who, string blow)
    {
        switch (blow)
        {
            case "Kneel": return "king_kneel";
            case "Royal Weight": return "king_lunge";
            case "Black Tithe": return "king_tithe";
            case "Opening Bid": return "auction_bid";
            case "Sold": return "auction_sold";
            case "Snap Shut": return "latch_snap";
            case "Three Keys": return "latch_keys";
            case "Fine Print": return "appraiser_print";
            case "Valuation": return "appraiser_value";
            default: return who == "king" ? "king_effort" : null;
        }
    }

    private void Update()
    {
        if (Time.time >= nextLook)
        {
            nextLook = Time.time + 0.5f;
            Meet();
            Around();
        }

        if (body == null || hero == null || body.Phase == phase) return;
        phase = body.Phase;
        if (phase == MotionPhase.Strike && UnityEngine.Random.value < (body.IsHeavyMove ? 0.8f : 0.38f)) Say(body.IsHeavyMove ? "kian_effort_heavy" : "kian_effort");
        else if (phase == MotionPhase.Dodge && UnityEngine.Random.value < 0.5f) Say("kian_dodge");
    }

    /// <summary>What he sees and what he thinks, never in the middle of a fight.</summary>
    private void Around()
    {
        if (hero == null || hero.IsDead) return;
        Vector3 here = hero.transform.position;
        foreach (StoryBossAI boss in bosses)
        {
            if (boss == null || (boss.transform.position - here).sqrMagnitude > 24f * 24f) continue;
            string name = Short(boss);
            Say(name + "_start", boss.transform, 9999f);
            if (boss.HealthNormalized < 0.5f && halved.Add(boss)) Say(name + "_half", boss.transform);
        }

        bool low = hero.HealthNormalized < 0.22f;
        if (low && !wasLow) Say("kian_low", null, 40f);
        wasLow = low;
        bool danger = AudioManager.Instance != null && AudioManager.Instance.InDanger;
        if (danger || theirs.isPlaying || his.isPlaying)
        {
            nextWalk = Mathf.Max(nextWalk, Time.time + 25f);
            return;
        }

        if (!sawPalace && here.z > CityMap.Extent - 60f) sawPalace = Say("kian_palace") || true;
        else if (!crossed && here.z > CityMap.Extent + 44f) crossed = Say("kian_bridge") || true;
        else if (Time.time > nextWalk)
        {
            nextWalk = Time.time + UnityEngine.Random.Range(170f, 320f);
            Say("kian_walk_" + UnityEngine.Random.Range(1, 4), null, 900f);
        }
    }
}
