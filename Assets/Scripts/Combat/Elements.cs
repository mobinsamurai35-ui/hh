using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// What every being's power is made of: soot and flame, sailcloth thread, reef, burnt pages, metal that has not cooled, clear splinters,
/// falling moons, the dark itself, and the arc lamp's spark. Each has its own thing that flies, line, mark on the ground, pieces that
/// come off it and weight in the air. LampElement.shader draws them; here they are placed, moved and let go.
/// All of it is show. Reach, damage and cost belong to the abilities: nothing here may change who is hit or how hard.
/// </summary>
public sealed class Elements : MonoBehaviour
{
    private enum Shape { Flying, Line, Ground, Shell, Lens, Tall, Blast }

    /// <summary>The pieces that come off: how many, how they fall, how long they stay.</summary>
    private struct Matter
    {
        public int Piece;             // Picture in the atlas: 0 shard, 1 scrap, 2 chip, 3 thread, 4 drop, 5 soot.
        public float Count, Size, Speed, Gravity, Life, Turn, Stretch;
        public bool Lit;              // Glows, or is only a dark shape against the light.
        public float Soot;            // How much black smoke hangs behind.
        public string Sound;
    }

    private static readonly Matter[] Of =
    {
        new Matter { Piece = 5, Count = 1.0f, Size = 0.10f, Speed = 3.2f, Gravity = -0.12f, Life = 1.1f, Turn = 60f, Soot = 1.0f, Sound = "flame" },
        new Matter { Piece = 3, Count = 0.8f, Size = 0.13f, Speed = 2.6f, Gravity = 0.05f, Life = 1.5f, Turn = 90f, Lit = true, Soot = 0.15f, Sound = "silk" },
        new Matter { Piece = 2, Count = 1.1f, Size = 0.085f, Speed = 5.2f, Gravity = 1.5f, Life = 1.1f, Turn = 420f, Soot = 0.3f, Sound = "coral" },
        new Matter { Piece = 1, Count = 1.0f, Size = 0.15f, Speed = 3.0f, Gravity = 0.11f, Life = 2.4f, Turn = 300f, Lit = true, Soot = 0.35f, Sound = "paper" },
        new Matter { Piece = 4, Count = 1.3f, Size = 0.055f, Speed = 6.0f, Gravity = 1.9f, Life = 0.9f, Turn = 0f, Stretch = 1.6f, Lit = true, Soot = 0.7f, Sound = "slag" },
        new Matter { Piece = 0, Count = 1.0f, Size = 0.12f, Speed = 5.4f, Gravity = 0.9f, Life = 0.9f, Turn = 260f, Lit = true, Soot = 0.1f, Sound = "ice" },
        new Matter { Piece = 2, Count = 1.1f, Size = 0.10f, Speed = -4.0f, Gravity = 0f, Life = 0.8f, Turn = 200f, Soot = 0.5f, Sound = "pull" },
        new Matter { Piece = 0, Count = 1.1f, Size = 0.11f, Speed = 6.2f, Gravity = 0.8f, Life = 1.0f, Turn = 320f, Soot = 0.5f, Sound = "night" },
        new Matter { Piece = 4, Count = 1.0f, Size = 0.035f, Speed = 8.0f, Gravity = 1.1f, Life = 0.4f, Turn = 0f, Stretch = 2.4f, Lit = true, Soot = 0.05f, Sound = "arc" }
    };

    // ---------------------------------------------------------------- How far a power has grown

    private const int Ordinary = 3;

    /// <summary>1: a small thing in the hand. 5: the street stands in it. Whoever casts sets it, for as long as the casting takes.</summary>
    public static int Rank { get; private set; } = Ordinary;

    public static Growth Grown(int rank)
    {
        Growth before = new Growth(Rank);
        Rank = Mathf.Clamp(rank, 1, PowerMastery.Highest);
        return before;
    }

    public readonly struct Growth : System.IDisposable
    {
        private readonly int before;
        public Growth(int rank) => before = rank;
        public void Dispose() => Rank = before;
    }

    /// <summary>How many loose pieces, for a weaker card (GraphicsChoice). The large things stay as they are.</summary>
    public static float Plenty = 1f;

    private static float By(float one, float two, float three, float four, float five) => Rank == 1 ? one : Rank == 2 ? two : Rank == 3 ? three : Rank == 4 ? four : five;

    /// <summary>The night has no colour of its own. Black, and an edge so thin that only the light behind it shows where it is.</summary>
    private static FxStyle Look(FxStyle style) => style.Element != ForgeElement.Night ? style
        : new FxStyle(new Color(0.002f, 0.002f, 0.003f), new Color(0.15f, 0.17f, 0.21f), new Color(0.80f, 0.88f, 1f), style.Motion, style.Speed, ForgeElement.Night);

    private static readonly int Kind = Shader.PropertyToID("_Kind"), ShapeId = Shader.PropertyToID("_Shape"), Life = Shader.PropertyToID("_Life"), Seed = Shader.PropertyToID("_Seed"),
        Deep = Shader.PropertyToID("_Deep"), Bright = Shader.PropertyToID("_Bright"), Accent = Shader.PropertyToID("_Accent"), Power = Shader.PropertyToID("_Power"), Stretch = Shader.PropertyToID("_Stretch");

    /// <summary>One drawn thing. It is used again and again.</summary>
    private sealed class Piece
    {
        public GameObject Root;
        public MeshFilter Filter;
        public MeshRenderer View;
        public Mesh Own;                          // Lines have a mesh of their own.
        public Material Paint;
        public float Age, Long, Size, Grow, Force;
        public Transform Rides;
        public Light Lamp;                        // What flies lights up what it passes.
        public Vector3 Offset;
        public Vector3 Home;                      // Solid things come up out of the ground to here...
        public float High, Floats;                // ...from this far below, and some never stop rising.
        public bool Free = true;
    }

    private static Elements instance;
    private readonly List<Piece> pieces = new List<Piece>();
    private readonly List<Object> owned = new List<Object>();
    private readonly ParticleSystem[] litBits = new ParticleSystem[6], darkBits = new ParticleSystem[6];
    private ParticleSystem soot;
    private Light[] lamps;
    private float[] lampPower, lampHold;
    private int nextLamp;
    private Shader shader;
    private Mesh quad, flat, ball;
    private Shader solid;
    private readonly List<Piece> spires = new List<Piece>();
    private readonly Mesh[][] stones = new Mesh[3][];          // Crystal, horn, slab; four of each.
    private ParticleSystem rubble;

    /// <summary>What comes a moment later, so that a power runs outward instead of being there all at once.</summary>
    private struct Due
    {
        public float At, Half, Tall, Seconds;
        public FxStyle Style;
        public Vector3 Spot, Out;
        public bool Solid;
    }

    private readonly List<Due> due = new List<Due>();

    private static Elements Kit
    {
        get
        {
            if (instance == null) instance = new GameObject("Elements").AddComponent<Elements>();
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        Rank = Ordinary;
    }

    private static readonly int Sheet = Shader.PropertyToID("_Sheet"), Under = Shader.PropertyToID("_Under"), Sheeted = Shader.PropertyToID("_Sheeted");
    private Texture2D[] towers, pours;
    private Texture2D flame, blast;           // Simulated in Tools/fire: 64 frames each.

    private void Awake()
    {
        shader = Resources.Load<Shader>("LampElement");
        if (shader == null) shader = Shader.Find("Lamplit/Element");
        towers = new[] { Resources.Load<Texture2D>("Fire/tower1"), Resources.Load<Texture2D>("Fire/tower2") };
        pours = new[] { Resources.Load<Texture2D>("Fire/pour1"), Resources.Load<Texture2D>("Fire/pour2") };
        flame = Resources.Load<Texture2D>("Fire/loop1");
        blast = Resources.Load<Texture2D>("Fire/blast1");
        quad = Plane(false);
        flat = Plane(true);
        ball = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        for (int i = 0; i < 6; i++)
        {
            Texture2D picture = Picture(i);
            litBits[i] = Bits("Lit " + i, picture, true);
            darkBits[i] = Bits("Dark " + i, picture, false);
        }

        soot = Bits("Soot", Picture(5), false);
        ParticleSystem.SizeOverLifetimeModule grow = soot.sizeOverLifetime;
        grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 1f));
        solid = Resources.Load<Shader>("LampSpire");
        for (int kind = 0; kind < 3; kind++)
        {
            stones[kind] = new Mesh[4];
            for (int i = 0; i < 4; i++) stones[kind][i] = SpireMeshes.Make(kind, i, owned);
        }

        rubble = Rubble();
        lamps = new Light[8];
        lampPower = new float[lamps.Length];
        lampHold = new float[lamps.Length];
        for (int i = 0; i < lamps.Length; i++)
        {
            lamps[i] = new GameObject("Element Light").AddComponent<Light>();
            lamps[i].transform.SetParent(transform, false);
            lamps[i].type = LightType.Point;
            lamps[i].shadows = LightShadows.None;
            lamps[i].enabled = false;
        }
    }

    /// <summary>Everything is drawn once, too small to see, before anyone throws anything: the first blow should not wait for its shader.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Warm() => Kit.warm = 90;

    private int warm;

    private void Rehearse()
    {
        if (warm-- <= 0 || Camera.main == null) return;
        Transform eye = Camera.main.transform;
        foreach (Piece piece in rehearsal) piece.Root.transform.SetPositionAndRotation(eye.position + eye.forward * 3f, eye.rotation);
        if (rehearsal.Count == 0)
        {
            // The loose pieces too: the card builds each way of drawing at first sight, and that once stopped a fight for a fifth of a second.
            ParticleSystem.EmitParams speck = new ParticleSystem.EmitParams { position = eye.position + eye.forward * 3f, startSize = 0.002f, startLifetime = 0.4f, velocity = Vector3.zero };
            foreach (ParticleSystem bits in litBits) bits.Emit(speck, 1);
            foreach (ParticleSystem bits in darkBits) bits.Emit(speck, 1);
            soot.Emit(speck, 1);
            rubble.Emit(speck, 1);
            CombatVfxKit.Rehearse(speck);
            for (int i = 0; i < 8; i++)
            {
                Piece piece = i == 7 ? Solid(UIFormStyles.For("flicker"), 0) : Take(UIFormStyles.For("flicker"), (Shape)i, i == 3 ? ball : quad);
                if (piece == null) return;
                piece.Long = float.PositiveInfinity;
                piece.Root.transform.localScale = Vector3.one * 0.002f;
                rehearsal.Add(piece);
            }
        }
        else if (warm <= 0)
        {
            foreach (Piece piece in rehearsal) piece.Free = Hide(piece);
        }
    }

    private readonly List<Piece> rehearsal = new List<Piece>();

    private void OnDestroy()
    {
        foreach (Object item in owned) Destroy(item);
        foreach (Piece piece in pieces)
        {
            if (piece.Own != null) Destroy(piece.Own);
            Destroy(piece.Paint);
        }

        foreach (Piece piece in spires) Destroy(piece.Paint);
    }

    // ---------------------------------------------------------------- What the abilities call

    /// <summary>It leaves the hand.</summary>
    public static void Throw(FxStyle style, Vector3 from, Vector3 way, float size)
    {
        style = Look(style);
        Elements kit = Kit;
        size *= By(0.7f, 0.85f, 1f, 1.15f, 1.4f);
        kit.Scatter(style, from, way * 7f, 0.3f * size, Mathf.RoundToInt(By(9f, 16f, 24f, 28f, 36f) * size), 0.9f);
        kit.Smoke(style, from, 0.7f * size, Rank + 1);
        kit.Shine(style, from, By(1.6f, 2.4f, 3f, 3.4f, 4.4f) * size, By(5f, 7f, 8f, 9f, 12f));
        if (Rank == 1) return;

        kit.Bend(style, from + way * 0.4f, 1.5f * size, 0.22f);
        if (size < 0.6f || !kit.Ground(from, 2.6f, out Vector3 floor, out Vector3 normal)) return;

        // The road feels it too: it opens behind him and to both sides, never between him and what he aims at.
        kit.Mark(style, floor, normal, By(0f, 1.0f, 1.4f, 1.7f, 2.3f) * size, 1.6f);
        float back = Mathf.Atan2(-way.x, -way.z);
        int most = Rank - 2;
        for (int i = -most; i <= most; i++)
        {
            float angle = back + i * 0.62f + Random.Range(-0.15f, 0.15f);
            Vector3 out_ = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            kit.Later(style, floor + out_ * (1.15f * size), out_, Random.Range(1.3f, 2.1f) * size, 0.6f, Mathf.Abs(i) * 0.03f, false);
            if (Rank >= 3 && i % 2 != 0) kit.Later(style, floor + out_ * (1.35f * size), out_, Random.Range(0.7f, 1.2f) * size, 1.1f, 0.04f, true);
        }

        if (Rank >= 3) kit.Break(floor, 1.2f * size, 3 + Rank);
        Kick(from, 0.05f * size, 0.18f);
    }

    /// <summary>Dresses something that flies. It lies along the forward of what it rides on. Call Drop when it is over.</summary>
    public static object Fly(FxStyle style, Transform rides, float size)
    {
        style = Look(style);
        Piece piece = Kit.Take(style, Shape.Flying, Kit.quad);
        if (piece == null) return null;
        if (rides != null) size *= By(1.5f, 1.9f, 2.3f, 2.8f, 3.6f) * (style.Element == ForgeElement.Flame ? 1.25f : 1f);          // Seen larger than it strikes. A letter in the air keeps its size.
        piece.Rides = rides;
        piece.Long = float.PositiveInfinity;
        piece.Size = size;
        piece.Paint.SetFloat(Stretch, style.Element == ForgeElement.Pull || style.Element == ForgeElement.Night ? 1.1f : style.Element == ForgeElement.Slag ? 1.2f : 1.9f);
        piece.Root.transform.localScale = Vector3.one * size;
        if (piece.Lamp == null)
        {
            piece.Lamp = new GameObject("Glow").AddComponent<Light>();
            piece.Lamp.transform.SetParent(piece.Root.transform, false);
            piece.Lamp.type = LightType.Point;
            piece.Lamp.shadows = LightShadows.None;
        }

        piece.Lamp.enabled = true;
        piece.Lamp.color = Color.Lerp(style.Bright, style.Accent, 0.25f);
        piece.Lamp.range = 5f + size * 3.5f;
        piece.Lamp.intensity = style.Element == ForgeElement.Night ? 0.25f : By(1.4f, 1.9f, 2.4f, 2.8f, 3.6f);
        return piece;
    }

    public static void Drop(object flying)
    {
        if (flying is Piece piece) piece.Free = Hide(piece);
    }

    /// <summary>What a flying thing sheds behind it, called every frame. The ground it passes over breaks open after it.</summary>
    public static void Shed(FxStyle style, Vector3 at, Vector3 speed, float size, float delta, ref float owed)
    {
        style = Look(style);
        float Stride = By(99f, 99f, 2.6f, 1.6f, 1.25f), high = By(0f, 0f, 0.8f, 1.1f, 1.55f);
        Vector3 along = speed.normalized;
        float here = Vector3.Dot(at, along) / Stride, step = Mathf.Floor(here);
        if (Rank >= 3 && speed.sqrMagnitude > 9f && step != Mathf.Floor(here - speed.magnitude * delta / Stride) && Kit.Ground(at, 3.2f, out Vector3 floor, out Vector3 _))
        {
            float side = (int)step % 2 == 0 ? 1f : -1f;
            Vector3 out_ = Vector3.Cross(Vector3.up, along).normalized * side;
            Kit.Later(style, floor + out_ * Random.Range(0.25f, 0.8f), out_, Random.Range(1.2f, 2.3f) * high, 0.75f, 0.05f, false);
            Kit.Later(style, floor - out_ * Random.Range(0.4f, 0.9f), -out_, Random.Range(0.5f, 1.1f) * high, 1.2f, 0.07f, true);
            if (side > 0f) Kit.Break(floor, 0.6f, 3);
        }

        owed += delta * By(35f, 60f, 85f, 95f, 125f);
        for (; owed >= 1f; owed -= 1f)
        {
            Vector3 spot = at - speed * (delta * Random.value) + Random.insideUnitSphere * (0.5f * size);
            if (Random.value < 0.55f * Of[(int)style.Element].Soot) Kit.Smoke(style, spot, 0.8f * size, 1);
            else Kit.Scatter(style, spot, speed * 0.12f, 0.1f * size, 1, 0.5f);
        }
    }

    /// <summary>It lands: pieces, a push of air, a light that dies, a mark on the ground, and its own sound.</summary>
    public static void Burst(FxStyle style, Vector3 point, Vector3 way, float radius, bool quiet = false)
    {
        style = Look(style);
        Elements kit = Kit;
        Matter matter = Of[(int)style.Element];
        float size = Mathf.Clamp(radius * By(0.75f, 0.9f, 1f, 1.15f, 1.45f), 0.35f, 9f), force = Mathf.Sqrt(size);
        kit.Scatter(style, point, way * 2.5f + Vector3.up * 2f, 0.3f * size, Mathf.RoundToInt(Mathf.Lerp(46f, 150f, size / 8f) * By(0.4f, 0.7f, 1f, 1.1f, 1.4f)), force * 1.35f);
        kit.Smoke(style, point, 1.2f * size, Mathf.RoundToInt((5 + 4 * size) * By(0.4f, 0.7f, 1f, 1f, 1.3f)));
        kit.Shine(style, point + Vector3.up * 0.6f, (3.4f + 1.6f * force) * By(0.5f, 0.7f, 0.9f, 1f, 1.3f), 7f + 2f * size);
        if (style.Element == ForgeElement.Flame || style.Element == ForgeElement.Slag) kit.Explode(style, point, size * By(1.1f, 1.6f, 2.1f, 2.5f, 3.2f));
        if (Rank > 1) kit.Bend(style, point, 1.2f + size * 1.3f, 0.34f);
        if (kit.Ground(point, 2.4f, out Vector3 floor, out Vector3 normal))
        {
            kit.Mark(style, floor, normal, size * By(0.9f, 1.1f, 1.25f, 1.35f, 1.6f), 1.8f + 0.5f * size);
            float tall = (1.7f + 1.4f * size) * By(0f, 0.7f, 0.85f, 1f, 1.3f);
            if (Rank > 1) kit.Later(style, floor, Vector3.zero, tall, 0.75f + 0.12f * size, 0f, false);
            int round = Rank < 3 ? 0 : Mathf.RoundToInt((size < 0.8f ? 2 : 3 + size * 1.6f) * By(0f, 0f, 0.7f, 1f, 1.5f));
            for (int i = 0; i < round; i++)
            {
                float angle = (i + Random.value * 0.6f) / round * Mathf.PI * 2f, reach = size * Random.Range(0.45f, 1f);
                Vector3 out_ = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                kit.Later(style, floor + out_ * reach, out_, tall * Random.Range(0.4f, 0.75f), 0.7f, 0.03f + 0.05f * reach, false);
                kit.Later(style, floor + out_ * (reach * 0.8f), out_, tall * Random.Range(0.28f, 0.5f), 1.3f, 0.02f + 0.04f * reach, true);
            }

            if (Rank >= 3) kit.Break(floor, size, Mathf.RoundToInt(5 + 6 * size));
        }

        Kick(point, (0.05f + 0.045f * size) * By(0.3f, 0.6f, 0.85f, 1f, 1.2f), 0.22f + 0.03f * size);
        if (!quiet) WorldSound.At("burst_" + matter.Sound, point, Mathf.Clamp(0.45f + 0.12f * size, 0.4f, 1f), Mathf.Clamp(1.12f - 0.05f * size, 0.75f, 1.1f));
    }

    /// <summary>A ball of real fire, in the air.</summary>
    private void Explode(FxStyle style, Vector3 at, float size)
    {
        Piece ball_ = Take(style, Shape.Blast, quad);
        if (ball_ == null) return;
        ball_.Root.transform.position = at + Vector3.up * (size * 0.12f);
        ball_.Root.transform.localScale = Vector3.one * size;
        ball_.Long = 0.75f + 0.14f * size;
    }

    /// <summary>From here to there, at once: a beam, a thread, a chain.</summary>
    public static void Line(FxStyle style, Vector3 from, Vector3 to, float width, float seconds)
    {
        style = Look(style);
        Elements kit = Kit;
        Piece piece = kit.Take(style, Shape.Line, null);
        if (piece == null) return;
        bool slack = style.Element == ForgeElement.Silk || style.Element == ForgeElement.Slag;
        float plain = width;
        width *= By(1.2f, 1.7f, 2.1f, 2.5f, 3.4f);
        float wide = width * (style.Element == ForgeElement.Night ? 1.7f : style.Element == ForgeElement.Lamp ? 2.6f : 1.9f);
        kit.Weave(piece, from, to, wide, slack ? Vector3.Distance(from, to) * 0.05f : 0f);
        piece.Long = seconds * 1.8f;
        float far = Vector3.Distance(from, to);
        for (float at = 0f; at < far; at += 0.7f) kit.Scatter(style, Vector3.Lerp(from, to, at / far), Vector3.zero, width, 1, 0.4f);
        kit.Shine(style, to, 4f, 10f);
        kit.Shine(style, Vector3.Lerp(from, to, 0.3f), 2.8f, 11f);
        kit.Scatter(style, to, (from - to).normalized * 3f, 0.3f, Mathf.RoundToInt(By(12f, 24f, 40f, 44f, 60f)), 1.2f);
        kit.Smoke(style, to, 1.1f, 1 + Rank);
        if (Rank < 3 || plain < 0.15f || far < 3f) return;

        // The ground under it does not stay whole.
        Vector3 along = (to - from).normalized, across = Vector3.Cross(Vector3.up, along).normalized;
        int side = 1;
        float grown = By(0f, 0f, 0.7f, 1f, 1.45f);
        for (float at = 1.8f; at < far; at += Mathf.Max(1.7f, far / 11f) * By(1f, 1f, 1.5f, 1f, 0.75f))
        {
            side = -side;
            if (!kit.Ground(Vector3.Lerp(from, to, at / far), 3f, out Vector3 floor, out Vector3 _)) continue;

            Vector3 out_ = across * (side * Random.Range(0.35f, 1.1f));
            kit.Later(style, floor + out_, out_, Random.Range(1.5f, 2.9f) * grown, 0.75f, at / 55f, false);
            kit.Later(style, floor - out_ * 0.8f, -out_, Random.Range(0.7f, 1.4f) * grown, 1.2f, at / 55f, true);
            if (side > 0) kit.Break(floor, 0.8f, 3);
        }

        // Where a thread or a splinter ends, it opens.
        if (Rank >= 4 && kit.Ground(to, 3f, out Vector3 end, out Vector3 up))
        {
            kit.Mark(style, end, up, 1.9f, 1.6f);
            for (int i = 0; i < 4; i++)
            {
                float angle = (i + Random.value * 0.5f) * Mathf.PI * 0.5f;
                Vector3 out_ = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                kit.Later(style, end + out_ * 0.9f, out_, Random.Range(2.2f, 3.3f) * grown, 0.9f, far / 55f + i * 0.02f, false);
                kit.Later(style, end + out_ * 1.1f, out_, Random.Range(1f, 1.9f) * grown, 1.4f, far / 55f + i * 0.02f, true);
            }

            kit.Break(end, 1.2f, 8);
        }

        Kick(from, 0.13f, 0.3f);
    }

    /// <summary>Out from him over the ground, in every direction or only ahead.</summary>
    public static void Wave(FxStyle style, Vector3 centre, float radius, Vector3 ahead = default, float halfAngle = 180f)
    {
        style = Look(style);
        Elements kit = Kit;
        int count = Mathf.RoundToInt(Mathf.Clamp(Mathf.RoundToInt(radius * 20f * halfAngle / 180f), 30, 220) * By(0.35f, 0.6f, 0.85f, 1f, 1.25f));
        float first = ahead.sqrMagnitude > 0.01f ? Mathf.Atan2(ahead.x, ahead.z) : 0f;
        for (int i = 0; i < count; i++)
        {
            float angle = first + ((i + Random.value) / count * 2f - 1f) * halfAngle * Mathf.Deg2Rad;
            Vector3 out_ = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            float reach = Random.Range(0.15f, 1f) * radius;
            kit.Scatter(style, centre + out_ * (reach * 0.4f) + Vector3.up * 0.15f, out_ * (reach * 1.3f) + Vector3.up * Random.Range(1.5f, 8f), 0.2f, 1, 0.7f);
            if (i % 3 == 0) kit.Smoke(style, centre + out_ * (reach * 0.7f) + Vector3.up * Random.value, 1.5f, 1);
        }

        kit.Eruption(style, centre, radius, first, halfAngle);
        Kick(centre, Mathf.Clamp(0.10f + 0.022f * radius, 0.12f, 0.34f) * By(0.3f, 0.6f, 0.85f, 1f, 1.25f), 0.45f);
        if (Rank >= 2 && (style.Element == ForgeElement.Flame || style.Element == ForgeElement.Slag) && halfAngle >= 180f) kit.Explode(style, centre + Vector3.up * 1.1f, radius * By(0f, 0.4f, 0.55f, 0.7f, 0.95f));
        if (halfAngle < 180f)
        {
            // Ahead: a fan of lines that open as they go.
            int fan = Mathf.Min(2, Rank - 1);
            for (int i = -fan; i <= fan; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * halfAngle * 0.4f + Random.Range(-4f, 4f), 0f) * ahead;
                Line(style, centre + way * 0.6f + Vector3.up * 0.9f, centre + way * (radius * Random.Range(0.8f, 1f)) + Vector3.up * Random.Range(0.3f, 1.2f), 0.22f, 0.3f);
            }

            return;
        }

        kit.Shine(style, centre + Vector3.up * 1.6f, (6f + 0.6f * radius) * By(0.4f, 0.6f, 0.85f, 1f, 1.3f) * (Burns(style) ? 1.7f : 1f), 6f + radius * 2.2f, Burns(style) ? By(0.6f, 0.8f, 1.1f, 1.4f, 1.8f) : 0.25f);
        if (Rank > 1) kit.Bend(style, centre + Vector3.up * 0.8f, radius * 1.35f, 0.5f);
        if (kit.Ground(centre + Vector3.up * 0.5f, 3f, out Vector3 floor, out Vector3 normal)) kit.Mark(style, floor, normal, radius * 1.15f, 2.8f + 0.15f * radius);
    }

    /// <summary>What keeps moving inside a shell while it stands.</summary>
    public static void Stir(FxStyle style, Vector3 centre, float radius)
    {
        style = Look(style);
        for (int i = 0; i < 9; i++)
        {
            Vector2 spot = Random.insideUnitCircle * radius;
            Vector3 at = centre + new Vector3(spot.x, Random.Range(0.1f, 1.6f), spot.y), round = Vector3.Cross(Vector3.up, at - centre).normalized;
            Kit.Scatter(style, at, round * 2.2f + Vector3.up * 0.7f, 0.1f, 1, 0.25f);
            if (i % 3 == 0) Kit.Smoke(style, at, 0.8f, 1);
        }
    }

    /// <summary>A shell that stands for a while, over a place or around a body.</summary>
    public static GameObject Shell(FxStyle style, Transform rides, Vector3 offset, float radius, float seconds)
    {
        style = Look(style);
        Elements kit = Kit;
        Piece piece = kit.Take(style, Shape.Shell, kit.ball);
        if (piece == null) return null;
        piece.Rides = rides;
        piece.Offset = offset;
        piece.Long = seconds;
        piece.Size = radius * 2f;
        piece.Grow = 0.22f;
        if (Rank == 1 || rides == null || !kit.Ground(rides.position + offset, radius + 2f, out Vector3 floor, out Vector3 _)) return piece.Root;

        bool worn = radius < 2f;                  // Round a body the ring stands wider and higher than the shell.
        float ring = worn ? radius * 1.45f : radius * 0.98f;
        float up = By(0f, 0.55f, 0.8f, 1f, 1.35f);
        int round = worn ? 9 : Mathf.Clamp(Mathf.RoundToInt(radius * 2.6f), 5, 16);
        for (int i = 0; i < round; i++)
        {
            float angle = (i + Random.value * 0.5f) / round * Mathf.PI * 2f;
            Vector3 out_ = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            kit.Later(style, floor + out_ * ring, out_, up * (worn ? Random.Range(1.7f, 2.9f) : Mathf.Clamp(radius * Random.Range(0.6f, 0.95f), 1f, 5f)), 1.1f, i * 0.018f, false);
            if (Rank >= 3 && (worn || i % 2 == 0)) kit.Later(style, floor + out_ * (ring * 1.06f), out_, up * (worn ? Random.Range(0.8f, 1.7f) : Mathf.Clamp(radius * 0.35f, 0.5f, 2.2f)), Mathf.Min(seconds, 6f), i * 0.018f, true);
        }

        if (worn && Rank >= 3) kit.Break(floor, ring, 12);
        return piece.Root;
    }

    /// <summary>Whoever stands there, once more, in plain black: the pose of this moment and the edge of the light behind it.</summary>
    public static GameObject Twin(Transform whom, Vector3 at, Quaternion turn, float seconds)
    {
        GameObject twin = new GameObject("Twin");
        twin.AddComponent<Shade>().Begin(whom, Kit.solid, seconds);
        twin.transform.SetPositionAndRotation(at, turn);
        return twin;
    }

    /// <summary>A sign written in the air.</summary>
    public static object Letter(FxStyle style, Vector3 at, float size)
    {
        style = Look(style);
        object made = Fly(style, null, size);
        if (made is Piece piece)
        {
            piece.Root.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.up));
            Kit.Scatter(style, at, Vector3.zero, 0.12f, 5, 0.3f);
        }

        return made;
    }

    // ---------------------------------------------------------------- How it is done

    private Piece Take(FxStyle style, Shape shape, Mesh mesh)
    {
        if (shader == null) return null;
        Piece piece = pieces.Find(p => p.Free);
        if (piece == null)
        {
            if (pieces.Count > 340) return null;
            piece = Blank("Element", shader, pieces);
        }

        piece.Free = false;
        piece.Age = 0f;
        piece.Grow = 0f;
        piece.Force = 1f;
        piece.Rides = null;
        piece.Offset = Vector3.zero;
        piece.Filter.sharedMesh = mesh;
        piece.Root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        piece.Root.transform.localScale = Vector3.one;
        Material paint = piece.Paint;
        paint.SetFloat(Kind, (int)style.Element);
        paint.SetFloat(ShapeId, (int)shape);
        paint.SetFloat(Life, 0f);
        paint.SetFloat(Seed, Random.Range(0f, 40f));
        paint.SetFloat(Power, shape == Shape.Ground ? 2.1f : shape == Shape.Shell ? 1.9f : shape == Shape.Tall ? (style.Element == ForgeElement.Flame ? 1.55f : 2.1f) : 2.6f);
        paint.SetColor(Deep, style.Deep);
        paint.SetColor(Bright, style.Bright);
        paint.SetColor(Accent, style.Accent);
        bool iron = style.Element == ForgeElement.Slag, burns = iron || style.Element == ForgeElement.Flame;
        Texture2D film = !burns ? null : shape == Shape.Blast ? blast : shape == Shape.Tall ? (iron ? pours : towers)[Random.Range(0, 2)] : shape == Shape.Flying && !iron ? flame : null;
        paint.SetFloat(Sheeted, film == null ? 0f : iron && shape == Shape.Tall ? 2f : 1f);
        if (film != null)
        {
            paint.SetTexture(Sheet, film);
            paint.SetTexture(Under, towers[Random.Range(0, 2)]);
        }

        if (style.Element == ForgeElement.Night) paint.SetFloat(Power, 1.5f);
        paint.renderQueue = (int)RenderQueue.Transparent + (shape == Shape.Ground ? 5 : shape == Shape.Lens ? 40 : 20);
        piece.Root.SetActive(true);
        return piece;
    }

    private Piece Blank(string title, Shader look, List<Piece> shelf)
    {
        GameObject root = new GameObject(title, typeof(MeshFilter), typeof(MeshRenderer));
        root.transform.SetParent(transform, false);
        Piece piece = new Piece { Root = root, Filter = root.GetComponent<MeshFilter>(), View = root.GetComponent<MeshRenderer>(), Paint = new Material(look) { hideFlags = HideFlags.HideAndDontSave } };
        piece.View.sharedMaterial = piece.Paint;
        piece.View.shadowCastingMode = ShadowCastingMode.Off;
        piece.View.receiveShadows = false;
        shelf.Add(piece);
        return piece;
    }

    /// <summary>One a frame while nothing happens, so that a great power never waits for a hundred of them.</summary>
    private void Stock()
    {
        if (shader != null && pieces.Count < 170) Blank("Element", shader, pieces).Root.SetActive(false);
        else if (solid != null && spires.Count < 80) Blank("Spire", solid, spires).Root.SetActive(false);
    }

    private static bool Hide(Piece piece)
    {
        if (piece.Root != null) piece.Root.SetActive(false);
        piece.Rides = null;
        if (piece.Lamp != null) piece.Lamp.enabled = false;
        return true;
    }

    private void LateUpdate()
    {
        float delta = Time.deltaTime;
        Stock();
        Rehearse();
        foreach (Piece piece in pieces)
        {
            if (piece.Free || piece.Root == null) continue;
            piece.Age += delta;
            float t = float.IsInfinity(piece.Long) ? 0f : piece.Age / piece.Long;
            if (t >= 1f || piece.Offset != Vector3.zero && piece.Rides == null && piece.Grow > 0f)
            {
                piece.Free = Hide(piece);
                continue;
            }

            if (!float.IsInfinity(piece.Long)) piece.Paint.SetFloat(Life, t);
            if (piece.Rides != null) piece.Root.transform.SetPositionAndRotation(piece.Rides.position + piece.Offset, piece.Rides.rotation);
            if (piece.Grow > 0f) piece.Root.transform.localScale = Vector3.one * (piece.Size * (1f - Mathf.Pow(1f - Mathf.Clamp01(piece.Age / piece.Grow), 3f)));
        }

        Erupt(delta);
        for (int i = 0; i < lamps.Length; i++)
        {
            lampHold[i] -= delta;                                    // A fire goes on lighting the street for as long as it burns.
            lampPower[i] = Mathf.MoveTowards(lampPower[i], 0f, delta * (lampHold[i] > 0f ? lampPower[i] * 0.25f : 2f + lampPower[i] * 3.6f));
            lamps[i].enabled = lampPower[i] > 0.03f;
            lamps[i].intensity = lampPower[i] * (0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 21f, i));
        }
    }

    // ---------------------------------------------------------------- What stands up out of the ground

    private static void Kick(Vector3 at, float strength, float seconds)
    {
        if (Camera.main == null) return;
        float near = Mathf.Clamp01(1.25f - Vector3.Distance(Camera.main.transform.position, at) / 28f);
        if (near > 0.05f) CombatUtility.Shake(strength * near, seconds);
    }

    /// <summary>Ring after ring, each a moment later and a little further out, highest near the middle. Where the camera stands it stays low.</summary>
    private void Eruption(FxStyle style, Vector3 centre, float radius, float first, float halfAngle)
    {
        if (!Ground(centre + Vector3.up * 0.5f, 3f, out Vector3 floor, out Vector3 _)) return;

        Vector3 toEye = Camera.main != null ? Camera.main.transform.position - centre : Vector3.back;
        toEye.y = 0f;
        toEye.Normalize();
        float part = halfAngle / 180f, high = Mathf.Clamp(1.6f + radius * 0.55f, 2.2f, 6.5f) * By(0f, 0.6f, 0.8f, 1f, 1.3f);
        if (Rank == 1) return;

        int rings = Rank == 2 ? 1 : Rank == 3 ? 2 : Rank == 4 ? 3 : 4;          // At the last rank the ground answers once more, further out.
        for (int ring = 0; ring < rings; ring++)
        {
            float far = Rank == 2 ? 0.7f : ring == 0 ? 0.36f : ring == 1 ? (Rank == 3 ? 0.85f : 0.66f) : ring == 2 ? 0.95f : 1.25f;
            float reach = radius * far, delay = reach / 24f + (ring == 3 ? 0.42f : 0f);
            int count = Mathf.Max(part < 1f ? 2 : 4, Mathf.RoundToInt(Mathf.Lerp(4f, 6f + 4.5f * Mathf.Min(ring, 2), Mathf.InverseLerp(2f, 9f, radius)) * Mathf.Max(part, 0.3f)));
            for (int i = 0; i < count; i++)
            {
                float angle = first + (part < 1f ? ((i + 0.5f) / count * 2f - 1f) * halfAngle * Mathf.Deg2Rad : (i + ring * 0.5f + Random.Range(-0.25f, 0.25f)) / count * Mathf.PI * 2f);
                Vector3 out_ = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                float open = Mathf.Lerp(1f, 0.34f, Mathf.InverseLerp(0.1f, 0.8f, Vector3.Dot(out_, toEye)));
                if (style.Element == ForgeElement.Silk && (i + ring) % 2 == 1) continue;       // Sails are large. Half as many say more.
                float tall = high * (ring == 0 ? 0.95f : ring == 1 ? 1.1f : 0.8f) * Random.Range(0.75f, 1.2f) * open;
                Later(style, floor + out_ * (reach * Random.Range(0.93f, 1.07f)), out_, tall, Random.Range(0.95f, 1.35f), delay + Random.value * 0.05f, false);
                if (Rank >= 3 && (i + ring) % 2 == 0) Later(style, floor + out_ * (reach * 1.08f), out_, tall * Random.Range(0.35f, 0.62f), Random.Range(1.6f, 2.3f), delay, true);
            }
        }

        if (Rank == 5 && part >= 1f) Later(style, floor, Vector3.zero, high * 1.9f, 1.7f, 0.10f, false);       // And one in the middle, higher than the lamps.
        if (Rank >= 3)
        Break(floor, radius * 0.6f, Mathf.RoundToInt(14 + radius * 5f));
    }

    private void Later(FxStyle style, Vector3 spot, Vector3 out_, float tall, float seconds, float delay, bool stone)
    {
        if (stone && Of[(int)style.Element].Piece == 1 || stone && (style.Element == ForgeElement.Silk || style.Element == ForgeElement.Lamp)) return;       // Paper, cloth and sparks break nothing.
        due.Add(new Due { At = Time.time + delay, Style = style, Spot = spot, Out = out_, Tall = tall, Seconds = seconds, Solid = stone });
    }

    private void Erupt(float delta)
    {
        for (int i = due.Count - 1; i >= 0; i--)
        {
            Due next = due[i];
            if (Time.time < next.At) continue;

            due.RemoveAt(i);
            if (next.Solid) Raise(next);
            else Stand(next);
        }

        foreach (Piece spire in spires)
        {
            if (spire.Free || float.IsInfinity(spire.Long)) continue;

            spire.Age += delta;
            float t = spire.Age / spire.Long;
            if (t >= 1f)
            {
                spire.Free = Hide(spire);
                continue;
            }

            // Out in a tenth of a second, a little too far, and back.
            float u = Mathf.Clamp01(spire.Age / 0.15f) - 1f, risen = 1f + 2.1f * u * u * u + 1.1f * u * u;
            spire.Root.transform.position = spire.Home + Vector3.up * ((risen - 1f) * spire.High + spire.Floats * spire.Age * spire.Age);
            if (spire.Floats > 0f) spire.Root.transform.Rotate(spire.Offset * delta, Space.World);
            spire.Paint.SetFloat(Life, t);
        }
    }

    private void Stand(Due it)
    {
        Piece piece = Take(it.Style, Shape.Tall, quad);
        if (piece == null) return;

        ForgeElement of = it.Style.Element;
        // How broad for its height: fire is a wall, a bolt is a line.
        float slim = of == ForgeElement.Flame ? 4.3f : of == ForgeElement.Slag ? 4.1f : of == ForgeElement.Night ? 2.9f : of == ForgeElement.Pull || of == ForgeElement.Silk || of == ForgeElement.Paper ? 3.6f : of == ForgeElement.Lamp ? 6f : 4.4f;
        float tall = of == ForgeElement.Lamp ? it.Tall * 2.2f : of == ForgeElement.Flame ? Mathf.Max(2.1f, it.Tall * 2.15f) : of == ForgeElement.Slag ? Mathf.Max(1.9f, it.Tall * 1.75f) : it.Tall;
        piece.Root.transform.position = it.Spot - Vector3.up * 0.06f;
        piece.Root.transform.localScale = Vector3.one * (tall / slim);
        piece.Paint.SetFloat(Stretch, slim);
        piece.Long = it.Seconds * (of == ForgeElement.Lamp ? 0.5f : of == ForgeElement.Flame ? 1.55f : of == ForgeElement.Slag ? 1.6f : of == ForgeElement.Night || of == ForgeElement.Pull ? 1.35f : 1f);
        Scatter(it.Style, it.Spot + Vector3.up * 0.2f, Vector3.up * (tall * 1.5f), 0.35f, 5, 0.7f);
        if (it.Tall > 2f) Smoke(it.Style, it.Spot + Vector3.up * (tall * 0.75f), tall * 0.42f, 2);
        if (it.Tall > 2.4f && Random.value < 0.4f) Shine(it.Style, it.Spot + Vector3.up * Mathf.Min(1.6f, tall * 0.4f), Burns(it.Style) ? 6f : 3.2f, 4f + tall * 1.8f, Burns(it.Style) ? 1.0f : 0.15f);
    }

    /// <summary>A real thing with a shape: crystal, horn or a plate of the road, driven up out of the ground.</summary>
    private void Raise(Due it)
    {
        ForgeElement of = it.Style.Element;
        Piece spire = Solid(it.Style, of == ForgeElement.Ice ? 0 : of == ForgeElement.Coral || of == ForgeElement.Night ? 1 : 2);
        if (spire == null) return;

        bool slab = of == ForgeElement.Flame || of == ForgeElement.Slag || of == ForgeElement.Pull;
        float tall = Mathf.Max(0.35f, it.Tall * (slab ? 0.55f : of == ForgeElement.Night ? 1.25f : 1.45f));
        // Horns of the night close inward, like a hand. Everything else is thrown outward.
        Vector3 out_ = it.Out.sqrMagnitude > 0.01f ? it.Out.normalized : Random.insideUnitSphere;
        Quaternion facing = Quaternion.LookRotation(of == ForgeElement.Night ? -out_ : out_, Vector3.up);
        spire.Root.transform.rotation = facing * Quaternion.Euler(Random.Range(8f, slab ? 38f : 24f), Random.Range(-25f, 25f), Random.Range(-10f, 10f));
        spire.Root.transform.localScale = new Vector3(Random.Range(0.8f, 1.2f), 1f, Random.Range(0.8f, 1.2f)) * tall;
        spire.Home = it.Spot - Vector3.up * (tall * 0.06f);
        spire.High = tall * 1.1f;
        spire.Floats = of == ForgeElement.Pull ? Random.Range(1.2f, 3.4f) : 0f;
        spire.Offset = Random.insideUnitSphere * 90f;
        spire.Long = it.Seconds;
        spire.Root.transform.position = spire.Home - Vector3.up * spire.High;
        CombatVfxKit.Dust(it.Spot + Vector3.up * 0.1f, 0.5f + tall * 0.3f, 3);
    }

    private Piece Solid(FxStyle style, int shape)
    {
        if (solid == null) return null;

        Piece spire = spires.Find(p => p.Free);
        if (spire == null)
        {
            if (spires.Count > 130) return null;
            spire = Blank("Spire", solid, spires);
        }

        spire.Free = false;
        spire.Age = 0f;
        spire.Filter.sharedMesh = stones[shape][Random.Range(0, 4)];
        spire.Paint.SetFloat(Kind, (int)style.Element);
        spire.Paint.SetFloat(Seed, Random.Range(0f, 40f));
        spire.Paint.SetFloat(Life, 0f);
        spire.Paint.SetColor(Deep, style.Deep);
        spire.Paint.SetColor(Bright, style.Bright);
        spire.Paint.SetColor(Accent, style.Accent);
        spire.Root.SetActive(true);
        return spire;
    }

    /// <summary>Pieces of the road, thrown up. They fall, bounce and lie for a moment.</summary>
    private void Break(Vector3 at, float reach, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 spot = Random.insideUnitCircle * reach;
            Vector3 out_ = new Vector3(spot.x, 0f, spot.y).normalized;
            float small = Random.value;
            rubble.Emit(new ParticleSystem.EmitParams
            {
                position = at + new Vector3(spot.x, 0.1f, spot.y), velocity = out_ * Random.Range(0.5f, 3.6f) + Vector3.up * Random.Range(3f, 9.5f), startSize = Mathf.Lerp(0.06f, 0.36f, small * small),
                startLifetime = Random.Range(1.2f, 2.4f), startColor = Color.white * Random.Range(0.6f, 1f) + Color.black, rotation3D = Random.insideUnitSphere * 360f, angularVelocity3D = Random.insideUnitSphere * 520f
            }, 1);
        }
    }

    private ParticleSystem Rubble()
    {
        GameObject root = new GameObject("Rubble");
        root.transform.SetParent(transform, false);
        ParticleSystem system = root.AddComponent<ParticleSystem>();
        system.Stop();
        ParticleSystem.MainModule main = system.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 260;
        main.playOnAwake = false;
        main.startRotation3D = true;
        main.gravityModifier = 1.9f;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = false;
        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
        ParticleSystem.CollisionModule bounce = system.collision;
        bounce.enabled = true;
        bounce.type = ParticleSystemCollisionType.World;
        bounce.quality = ParticleSystemCollisionQuality.Low;
        bounce.collidesWith = 1;
        bounce.bounce = 0.32f;
        bounce.dampen = 0.4f;
        ParticleSystemRenderer view = root.GetComponent<ParticleSystemRenderer>();
        view.renderMode = ParticleSystemRenderMode.Mesh;
        view.mesh = SpireMeshes.Chunk(owned);
        Material stone = Prims.NewLit("Rubble", new Color(0.075f, 0.072f, 0.072f), 0f, 0.18f);
        owned.Add(stone);
        view.sharedMaterial = stone;
        view.shadowCastingMode = ShadowCastingMode.Off;
        return system;
    }

    private static bool Burns(FxStyle style) => style.Element == ForgeElement.Flame || style.Element == ForgeElement.Slag;

    private void Shine(FxStyle style, Vector3 at, float power, float range, float hold = 0f)
    {
        Light lamp = lamps[nextLamp];
        lampHold[nextLamp] = hold;
        lampPower[nextLamp] = style.Element == ForgeElement.Night ? power * 0.25f : power;
        nextLamp = (nextLamp + 1) % lamps.Length;
        lamp.transform.position = at;
        lamp.color = Color.Lerp(style.Bright, style.Accent, 0.35f);
        lamp.range = range;
    }

    private void Bend(FxStyle style, Vector3 at, float size, float seconds)
    {
        Piece lens = Take(style, Shape.Lens, quad);
        if (lens == null) return;
        lens.Root.transform.position = at;
        lens.Root.transform.localScale = Vector3.one * size;
        lens.Long = seconds;
    }

    private void Mark(FxStyle style, Vector3 at, Vector3 normal, float radius, float seconds)
    {
        Piece mark = Take(style, Shape.Ground, flat);
        if (mark == null) return;
        mark.Root.transform.SetPositionAndRotation(at + normal * 0.03f, Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        mark.Root.transform.localScale = Vector3.one * radius;
        mark.Long = seconds;
        mark.Paint.SetFloat(Stretch, Mathf.Clamp(radius / 3.2f, 1f, 4f));       // A larger mark has more cracks, not larger ones.
    }

    private bool Ground(Vector3 from, float reach, out Vector3 at, out Vector3 normal)
    {
        bool found = Physics.Raycast(from + Vector3.up * 0.4f, Vector3.down, out RaycastHit hit, reach + 0.4f, 1, QueryTriggerInteraction.Ignore);
        at = hit.point;
        normal = hit.normal;
        return found && hit.normal.y > 0.6f;
    }

    private void Scatter(FxStyle style, Vector3 at, Vector3 push, float spread, int count, float force)
    {
        Matter matter = Of[(int)style.Element];
        count = Mathf.Max(1, Mathf.RoundToInt(count * matter.Count * Plenty));
        for (int i = 0; i < count; i++)
        {
            Vector3 way = Random.onUnitSphere;
            if (way.y < -0.2f) way.y = -way.y;
            float small = Random.value, life = matter.Life * Random.Range(0.5f, 1.2f), size = matter.Size * Mathf.Lerp(0.4f, 1.7f, small * small);
            Vector3 spot = at + way * (spread * (matter.Speed < 0f ? 2.4f : Random.value)), speed = way * (matter.Speed * force * Random.Range(0.35f, 1.2f)) + push * Random.Range(0.4f, 1f);
            bool lit = matter.Lit || Random.value < (style.Element == ForgeElement.Night ? 0.10f : 0.35f);
            ParticleSystem system = (lit ? litBits : darkBits)[lit && !matter.Lit ? 4 : matter.Piece];
            system.Emit(new ParticleSystem.EmitParams
            {
                position = spot,
                velocity = speed + Vector3.up * (matter.Gravity > 0.5f ? Random.Range(0.5f, 2.6f) * force : 0f),
                startColor = lit ? Color.Lerp(style.Bright, style.Accent, Random.value * 0.7f) * (matter.Lit ? 1f : 0.9f) : Color.Lerp(style.Deep * 0.3f, style.Deep, Random.value) + new Color(0f, 0f, 0f, 1f),
                startSize = lit && !matter.Lit ? size * 0.35f : size,
                startLifetime = life,
                rotation = Random.Range(0f, 360f),
                angularVelocity = Random.Range(-1f, 1f) * matter.Turn,
                randomSeed = (uint)Random.Range(1, int.MaxValue)
            }, 1);
        }
    }

    private void Smoke(FxStyle style, Vector3 at, float size, int count)
    {
        float much = Of[(int)style.Element].Soot;
        for (int i = 0; i < count; i++)
        {
            if (Random.value > much) continue;
            Color dark = style.Deep * 0.22f;
            dark.a = Random.Range(0.25f, 0.6f);
            soot.Emit(new ParticleSystem.EmitParams
            {
                position = at + Random.insideUnitSphere * (0.4f * size), velocity = Random.insideUnitSphere * (0.5f * size) + Vector3.up * Random.Range(0.1f, 0.8f), startColor = dark,
                startSize = size * Random.Range(0.8f, 1.9f), startLifetime = Random.Range(0.6f, 1.7f), rotation = Random.Range(0f, 360f), angularVelocity = Random.Range(-40f, 40f)
            }, 1);
        }
    }

    /// <summary>A strip that faces the eye all along, with its length written in widths so nothing on it is ever stretched.</summary>
    private void Weave(Piece piece, Vector3 from, Vector3 to, float width, float sag)
    {
        const int Steps = 20;
        if (piece.Own == null)
        {
            piece.Own = new Mesh { name = "Element Line" };
            piece.Own.MarkDynamic();
        }

        Vector3 eye = Camera.main != null ? Camera.main.transform.position : from + Vector3.back * 5f;
        Vector3[] spots = new Vector3[(Steps + 1) * 2], normals = new Vector3[spots.Length];
        Vector2[] uv = new Vector2[spots.Length];
        Color[] colors = new Color[spots.Length];
        int[] faces = new int[Steps * 6];
        float far = Vector3.Distance(from, to);
        for (int i = 0; i <= Steps; i++)
        {
            float t = i / (float)Steps;
            Vector3 at = Vector3.Lerp(from, to, t) + Vector3.down * (sag * 4f * t * (1f - t));
            Vector3 side = Vector3.Cross(to - from, eye - at).normalized * (width * 0.5f * Mathf.Lerp(0.55f, 1f, Mathf.Min(1f, t * 5f)));
            spots[i * 2] = at - side;
            spots[i * 2 + 1] = at + side;
            uv[i * 2] = new Vector2(0f, t * far / Mathf.Max(0.05f, width) * 2f);
            uv[i * 2 + 1] = new Vector2(1f, uv[i * 2].y);
            colors[i * 2] = colors[i * 2 + 1] = new Color(1f, 1f, 1f, Mathf.Min(1f, (1f - t) * 14f) * Mathf.Min(1f, t * 14f));
            normals[i * 2] = normals[i * 2 + 1] = Vector3.up;
            if (i == Steps) break;
            int v = i * 2, k = i * 6;
            faces[k] = v; faces[k + 1] = v + 1; faces[k + 2] = v + 2; faces[k + 3] = v + 1; faces[k + 4] = v + 3; faces[k + 5] = v + 2;
        }

        Mesh mesh = piece.Own;
        mesh.Clear();
        mesh.vertices = spots;
        mesh.normals = normals;
        mesh.uv = uv;
        mesh.colors = colors;
        mesh.triangles = faces;
        mesh.RecalculateBounds();
        piece.Filter.sharedMesh = mesh;
    }

    private Mesh Plane(bool lying)
    {
        Mesh mesh = new Mesh { name = lying ? "Element Ground" : "Element Card" };
        Vector3 P(float x, float y) => lying ? new Vector3(x, 0f, y) : new Vector3(x, y, 0f);
        mesh.vertices = new[] { P(-1f, -1f), P(1f, -1f), P(-1f, 1f), P(1f, 1f) };
        mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
        mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 5f);
        owned.Add(mesh);
        return mesh;
    }

    private ParticleSystem Bits(string bitName, Texture2D picture, bool lit)
    {
        GameObject root = new GameObject(bitName);
        root.transform.SetParent(transform, false);
        ParticleSystem system = root.AddComponent<ParticleSystem>();
        system.Stop();
        Matter matter = System.Array.Find(Of, m => root.name.EndsWith(m.Piece.ToString()));
        ParticleSystem.MainModule main = system.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 1500;
        main.playOnAwake = false;
        main.gravityModifier = bitName == "Soot" ? -0.03f : matter.Gravity;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = false;
        ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
        fade.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(lit ? new Color(0.55f, 0.42f, 0.36f) : Color.white, 1f) },
            new[] { new GradientAlphaKey(bitName == "Soot" ? 0f : 1f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0.35f)));
        ParticleSystem.NoiseModule drift = system.noise;
        drift.enabled = matter.Gravity < 0.5f || bitName == "Soot";
        drift.strength = 0.7f;
        drift.frequency = 0.6f;
        if (matter.Gravity > 0.5f && bitName != "Soot")
        {
            ParticleSystem.CollisionModule bounce = system.collision;
            bounce.enabled = true;
            bounce.type = ParticleSystemCollisionType.World;
            bounce.quality = ParticleSystemCollisionQuality.Low;
            bounce.collidesWith = 1;
            bounce.bounce = 0.3f;
            bounce.dampen = 0.35f;
            bounce.lifetimeLoss = 0.1f;
        }

        ParticleSystemRenderer view = root.GetComponent<ParticleSystemRenderer>();
        view.sharedMaterial = CombatVfxKit.Blend(owned, "Element " + bitName, picture, lit, lit ? 2.4f : 1f);
        view.shadowCastingMode = ShadowCastingMode.Off;
        if (matter.Stretch > 0f && bitName != "Soot")
        {
            view.renderMode = ParticleSystemRenderMode.Stretch;
            view.velocityScale = 0.035f;
            view.lengthScale = matter.Stretch;
        }

        return system;
    }

    /// <summary>Small silhouettes: splinter, burnt scrap, chip, thread, drop, puff.</summary>
    private Texture2D Picture(int kind)
    {
        const int Size = 64;
        Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        Color32[] pixels = new Color32[Size * Size];
        for (int i = 0; i < pixels.Length; i++)
        {
            float x = (i % Size + 0.5f) / Size * 2f - 1f, y = (i / Size + 0.5f) / Size * 2f - 1f, r = Mathf.Sqrt(x * x + y * y), a, shade = 1f;
            float n = Mathf.PerlinNoise(x * 3f + 9f, y * 3f + 4f), fine = Mathf.PerlinNoise(x * 9f + 2f, y * 9f + 7f);
            switch (kind)
            {
                case 0: a = Mathf.Clamp01((0.9f - Mathf.Abs(x) * 5.2f - Mathf.Abs(y)) * 14f); shade = x > 0.03f * Mathf.Sin(y * 6f) ? 1f : 0.45f; break;
                case 1: float edge = Mathf.Max(Mathf.Abs(x * 1.25f), Mathf.Abs(y)) + (fine - 0.5f) * 0.55f + (n - 0.5f) * 0.4f; a = Mathf.Clamp01((0.68f - edge) * 14f); shade = Mathf.Lerp(0.10f, 1f, Mathf.InverseLerp(0.40f, 0.66f, edge)); break;
                case 2: float side = Mathf.Max(Mathf.Abs(x * 0.9f + y * 0.35f), Mathf.Abs(y - x * 0.4f), Mathf.Abs(x + y) * 0.72f) + (n - 0.5f) * 0.3f; a = Mathf.Clamp01((0.62f - side) * 14f); shade = 0.6f + 0.4f * (x + y > 0f ? 1f : 0f); break;
                case 3: a = Mathf.Clamp01(1f - Mathf.Abs(y - 0.34f * Mathf.Sin(x * 4.2f)) * 13f) * Mathf.Clamp01((1f - Mathf.Abs(x)) * 3f); break;
                case 4: a = Mathf.Pow(Mathf.Clamp01(1f - r), 1.6f) * 0.6f + Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.12f, 0.34f, r)); break;
                default: a = Mathf.Pow(Mathf.Clamp01(1f - r + (n - 0.5f) * 0.5f + (fine - 0.5f) * 0.25f), 1.4f) * Mathf.Clamp01((1f - r) * 3f); break;
            }

            pixels[i] = new Color(shade, shade, shade, Mathf.Clamp01(a));
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        owned.Add(texture);
        return texture;
    }
}

/// <summary>The solid shapes: all about one metre high with the foot at zero, scaled when they are used.</summary>
public static class SpireMeshes
{
    public static Mesh Make(int kind, int variant, List<Object> owned)
    {
        System.Random dice = new System.Random(kind * 31 + variant * 7 + 5);
        float Range(float low, float high) => low + (high - low) * (float)dice.NextDouble();
        List<Vector3> spots = new List<Vector3>(), normals = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> faces = new List<int>();
        int many = kind == 0 ? 5 : kind == 1 ? 3 : 1;
        for (int i = 0; i < many; i++)
        {
            float turn = Range(0f, 360f), size = i == 0 ? 1f : Range(0.35f, 0.72f);
            Quaternion tilt = Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(i == 0 ? 0f : Range(16f, 44f), 0f, 0f);
            Vector3 foot = i == 0 ? Vector3.zero : Quaternion.Euler(0f, turn, 0f) * Vector3.forward * Range(0.04f, 0.13f);
            if (kind == 0) Crystal(Range(0.075f, 0.12f) * (0.6f + 0.4f * size), size, Range(0.55f, 0.8f), Range(-0.05f, 0.05f));
            else if (kind == 1) Horn(Range(0.10f, 0.14f) * (0.55f + 0.45f * size), size, Range(24f, 62f), i == 0 ? 0f : Range(0f, 360f));
            else Slab();

            void Point(Vector3 at, Vector3 normal, float across, float up)
            {
                spots.Add(foot + tilt * at);
                normals.Add(tilt * normal);
                uv.Add(new Vector2(across, up));
            }

            void Flat(Vector3 a, Vector3 b, Vector3 c, float ua, float ub, float high)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                faces.Add(spots.Count); faces.Add(spots.Count + 1); faces.Add(spots.Count + 2);
                Point(a, normal, ua, a.y / high); Point(b, normal, ub, b.y / high); Point(c, normal, (ua + ub) * 0.5f, c.y / high);
            }

            void Crystal(float wide, float high, float shoulder, float lean)
            {
                Vector3 P(int k, float y, float r) { float a = k * Mathf.PI / 3f + 0.3f; return new Vector3(Mathf.Sin(a) * r * (k % 2 == 0 ? 1f : 0.78f) + lean * y, y, Mathf.Cos(a) * r); }
                Vector3 tip = new Vector3(lean * high + wide * 0.25f, high, 0f);
                for (int k = 0; k < 6; k++)
                {
                    Vector3 a = P(k, -0.15f, wide * 0.8f), b = P(k + 1, -0.15f, wide * 0.8f), c = P(k, high * shoulder, wide), d = P(k + 1, high * shoulder, wide);
                    float u = k / 6f, v = (k + 1) / 6f;
                    Flat(a, b, c, u, v, high);
                    Flat(b, d, c, v, v, high);
                    Flat(c, d, tip, u, v, high);
                }
            }

            void Horn(float wide, float high, float curl, float around)
            {
                const int Rings = 12, Sides = 8;
                Vector3 at = new Vector3(0f, -0.12f, 0f);
                int first = spots.Count;
                Quaternion spin = Quaternion.Euler(0f, around, 0f);
                for (int r = 0; r <= Rings; r++)
                {
                    float t = r / (float)Rings;
                    Quaternion way = spin * Quaternion.Euler(curl * t * t, 0f, 0f);
                    float thick = wide * Mathf.Pow(1f - t, 0.8f) * (1f + 0.10f * Mathf.Sin(r * 2.4f)) + 0.002f;
                    for (int k = 0; k <= Sides; k++)
                    {
                        float a = k * Mathf.PI * 2f / Sides;
                        Vector3 round = way * new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                        Point(at + round * (thick * (1f + 0.16f * Mathf.Sin(a * 3f + r))), round, k / (float)Sides, t);
                    }

                    at += way * Vector3.up * ((high + 0.12f) / Rings);
                }

                for (int r = 0; r < Rings; r++)
                {
                    for (int k = 0; k < Sides; k++)
                    {
                        int v = first + r * (Sides + 1) + k, w = v + Sides + 1;
                        faces.Add(v); faces.Add(w); faces.Add(v + 1); faces.Add(v + 1); faces.Add(w); faces.Add(w + 1);
                    }
                }
            }

            void Slab()
            {
                // A broken plate standing on its edge.
                int corners = 7;
                float thick = Range(0.07f, 0.12f);
                Vector3[] face = new Vector3[corners];
                for (int k = 0; k < corners; k++)
                {
                    float a = (k + Range(-0.3f, 0.3f)) / corners * Mathf.PI * 2f, r = Range(0.40f, 0.62f);
                    face[k] = new Vector3(Mathf.Sin(a) * r * 1.1f, 0.40f + Mathf.Cos(a) * r, 0f);
                }

                Vector3 mid = new Vector3(0f, 0.4f, 0f), back = Vector3.forward * thick;
                for (int k = 0; k < corners; k++)
                {
                    Vector3 a = face[k], b = face[(k + 1) % corners];
                    float u = k / (float)corners, v = (k + 1) / (float)corners;
                    Flat(mid - back, b - back, a - back, u, v, 1f);
                    Flat(mid + back, a + back, b + back, u, v, 1f);
                    Flat(a - back, b - back, a + back, u, v, 1f);
                    Flat(b - back, b + back, a + back, v, v, 1f);
                }
            }
        }

        return Finish("Spire " + kind + variant, spots, normals, uv, faces, owned);
    }

    /// <summary>One lump of broken road.</summary>
    public static Mesh Chunk(List<Object> owned)
    {
        List<Vector3> spots = new List<Vector3>(), normals = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> faces = new List<int>();
        Vector3[] p =
        {
            new Vector3(-0.5f, -0.28f, -0.42f), new Vector3(0.46f, -0.32f, -0.36f), new Vector3(0.52f, -0.24f, 0.44f), new Vector3(-0.38f, -0.3f, 0.5f),
            new Vector3(-0.40f, 0.24f, -0.30f), new Vector3(0.34f, 0.34f, -0.42f), new Vector3(0.40f, 0.18f, 0.30f), new Vector3(-0.46f, 0.32f, 0.34f)
        };
        int[] sides = { 0, 4, 5, 1, 1, 5, 6, 2, 2, 6, 7, 3, 3, 7, 4, 0, 4, 7, 6, 5, 0, 1, 2, 3 };
        for (int i = 0; i < sides.Length; i += 4)
        {
            for (int half = 0; half < 2; half++)
            {
                Vector3 a = p[sides[i]], b = p[sides[i + 1 + half]], c = p[sides[i + 2 + half]], normal = Vector3.Cross(b - a, c - a).normalized;
                foreach (Vector3 at in new[] { a, b, c })
                {
                    faces.Add(spots.Count);
                    spots.Add(at);
                    normals.Add(normal);
                    uv.Add(new Vector2(at.x, at.z));
                }
            }
        }

        return Finish("Rubble", spots, normals, uv, faces, owned);
    }

    private static Mesh Finish(string name, List<Vector3> spots, List<Vector3> normals, List<Vector2> uv, List<int> faces, List<Object> owned)
    {
        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(spots);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(faces, 0);
        mesh.RecalculateBounds();
        owned.Add(mesh);
        return mesh;
    }
}

/// <summary>A still, black copy of a body. It comes apart by itself at the end.</summary>
public sealed class Shade : MonoBehaviour
{
    private static readonly int Life = Shader.PropertyToID("_Life");
    private readonly List<Mesh> shapes = new List<Mesh>();
    private Material black;
    private float age, seconds;

    public void Begin(Transform whom, Shader shader, float howLong)
    {
        seconds = Mathf.Max(0.5f, howLong);
        if (shader == null) return;

        black = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        black.SetFloat("_Kind", (int)ForgeElement.Night);
        black.SetFloat("_Seed", Random.Range(0f, 40f));
        black.SetFloat("_Power", 1.6f);
        black.SetColor("_Deep", Color.black);
        black.SetColor("_Bright", new Color(0.15f, 0.17f, 0.21f));
        black.SetColor("_Accent", new Color(0.80f, 0.88f, 1f));
        foreach (Renderer part in whom.GetComponentsInChildren<Renderer>())
        {
            if (!part.enabled || part.name.Contains("Cards") || part.name.Contains("Lash") || part is ParticleSystemRenderer || part is LineRenderer || part is TrailRenderer) continue;

            Mesh shape;
            if (part is SkinnedMeshRenderer skin)
            {
                shape = new Mesh { name = "Shade" };
                skin.BakeMesh(shape, true);
                shapes.Add(shape);
            }
            else if (part.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null) shape = filter.sharedMesh;
            else continue;

            GameObject copy = new GameObject(part.name, typeof(MeshFilter), typeof(MeshRenderer));
            copy.transform.SetParent(transform, false);
            copy.transform.localPosition = Quaternion.Inverse(whom.rotation) * (part.transform.position - whom.position);
            copy.transform.localRotation = Quaternion.Inverse(whom.rotation) * part.transform.rotation;
            copy.transform.localScale = part.transform.lossyScale;
            copy.GetComponent<MeshFilter>().sharedMesh = shape;
            Material[] all = new Material[Mathf.Max(1, shape.subMeshCount)];
            for (int i = 0; i < all.Length; i++) all[i] = black;
            MeshRenderer view = copy.GetComponent<MeshRenderer>();
            view.sharedMaterials = all;
            view.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (black == null) return;

        // Put together out of pieces, and at the end taken apart again.
        float come = 1f - Mathf.Clamp01(age / 0.25f), go = Mathf.Clamp01((age - seconds + 0.7f) / 0.7f);
        black.SetFloat(Life, Mathf.Lerp(0.3f, 1f, Mathf.Max(come, go)));
    }

    private void OnDestroy()
    {
        foreach (Mesh shape in shapes) Destroy(shape);
        Destroy(black);
    }
}
