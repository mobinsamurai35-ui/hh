using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// What every being's power is made of: soot and flame, sailcloth thread, reef, burnt pages, metal that has not cooled, clear splinters,
/// falling moons, the dark itself, and the arc lamp's spark. Each has its own thing that flies, line, mark on the ground, pieces that
/// come off it and weight in the air. LampElement.shader draws them; here they are placed, moved and let go.
/// </summary>
public sealed class Elements : MonoBehaviour
{
    private enum Shape { Flying, Line, Ground, Shell, Lens }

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
        new Matter { Piece = 5, Count = 1.2f, Size = 0.20f, Speed = 2.0f, Gravity = -0.05f, Life = 1.6f, Turn = 40f, Soot = 1.4f, Sound = "night" },
        new Matter { Piece = 4, Count = 1.0f, Size = 0.035f, Speed = 8.0f, Gravity = 1.1f, Life = 0.4f, Turn = 0f, Stretch = 2.4f, Lit = true, Soot = 0.05f, Sound = "arc" }
    };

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
        public bool Free = true;
    }

    private static Elements instance;
    private readonly List<Piece> pieces = new List<Piece>();
    private readonly List<Object> owned = new List<Object>();
    private readonly ParticleSystem[] litBits = new ParticleSystem[6], darkBits = new ParticleSystem[6];
    private ParticleSystem soot;
    private Light[] lamps;
    private float[] lampPower;
    private int nextLamp;
    private Shader shader;
    private Mesh quad, flat, ball;

    private static Elements Kit
    {
        get
        {
            if (instance == null) instance = new GameObject("Elements").AddComponent<Elements>();
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    private void Awake()
    {
        shader = Resources.Load<Shader>("LampElement");
        if (shader == null) shader = Shader.Find("Lamplit/Element");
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
        lamps = new Light[4];
        lampPower = new float[lamps.Length];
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
            for (int i = 0; i < 5; i++)
            {
                Piece piece = Take(UIFormStyles.For("flicker"), (Shape)i, i == 3 ? ball : quad);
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
    }

    // ---------------------------------------------------------------- What the abilities call

    /// <summary>It leaves the hand.</summary>
    public static void Throw(FxStyle style, Vector3 from, Vector3 way, float size)
    {
        Elements kit = Kit;
        kit.Scatter(style, from, way * 3f, 0.25f * size, Mathf.RoundToInt(8 * size), 0.5f);
        kit.Smoke(style, from, 0.4f * size, 2);
        kit.Shine(style, from, 1.3f * size, 5f);
    }

    /// <summary>Dresses something that flies. It lies along the forward of what it rides on. Call Drop when it is over.</summary>
    public static object Fly(FxStyle style, Transform rides, float size)
    {
        Piece piece = Kit.Take(style, Shape.Flying, Kit.quad);
        if (piece == null) return null;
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
        piece.Lamp.range = 3.5f + size * 3f;
        piece.Lamp.intensity = style.Element == ForgeElement.Night ? 0.5f : 1.5f;
        return piece;
    }

    public static void Drop(object flying)
    {
        if (flying is Piece piece) piece.Free = Hide(piece);
    }

    /// <summary>What a flying thing sheds behind it, called every frame.</summary>
    public static void Shed(FxStyle style, Vector3 at, Vector3 speed, float size, float delta, ref float owed)
    {
        owed += delta * 46f;
        for (; owed >= 1f; owed -= 1f)
        {
            Vector3 spot = at - speed * (delta * Random.value) + Random.insideUnitSphere * (0.35f * size);
            if (Random.value < 0.55f * Of[(int)style.Element].Soot) Kit.Smoke(style, spot, 0.45f * size, 1);
            else Kit.Scatter(style, spot, speed * 0.12f, 0.1f * size, 1, 0.35f);
        }
    }

    /// <summary>It lands: pieces, a push of air, a light that dies, a mark on the ground, and its own sound.</summary>
    public static void Burst(FxStyle style, Vector3 point, Vector3 way, float radius, bool quiet = false)
    {
        Elements kit = Kit;
        Matter matter = Of[(int)style.Element];
        float size = Mathf.Clamp(radius, 0.35f, 9f), force = Mathf.Sqrt(size);
        kit.Scatter(style, point, way * 1.5f, 0.3f * size, Mathf.RoundToInt(Mathf.Lerp(16f, 70f, size / 8f)), force);
        kit.Smoke(style, point, 0.8f * size, Mathf.RoundToInt(3 + 3 * size));
        kit.Shine(style, point + Vector3.up * 0.4f, 1.6f + 0.9f * force, 3.5f + size);
        if (size > 1.2f) kit.Bend(style, point, size * 1.15f, 0.34f);
        if (kit.Ground(point, 2.4f, out Vector3 floor, out Vector3 normal)) kit.Mark(style, floor, normal, size * 1.15f, 1.6f + 0.5f * size);
        if (!quiet) WorldSound.At("burst_" + matter.Sound, point, Mathf.Clamp(0.45f + 0.12f * size, 0.4f, 1f), Mathf.Clamp(1.12f - 0.05f * size, 0.75f, 1.1f));
    }

    /// <summary>From here to there, at once: a beam, a thread, a chain.</summary>
    public static void Line(FxStyle style, Vector3 from, Vector3 to, float width, float seconds)
    {
        Elements kit = Kit;
        Piece piece = kit.Take(style, Shape.Line, null);
        if (piece == null) return;
        bool slack = style.Element == ForgeElement.Silk || style.Element == ForgeElement.Slag;
        width *= 1.35f;
        float wide = width * (style.Element == ForgeElement.Night ? 1.7f : style.Element == ForgeElement.Lamp ? 2.6f : 1.9f);
        kit.Weave(piece, from, to, wide, slack ? Vector3.Distance(from, to) * 0.05f : 0f);
        piece.Long = seconds * 1.8f;
        float far = Vector3.Distance(from, to);
        for (float at = 0f; at < far; at += 0.7f) kit.Scatter(style, Vector3.Lerp(from, to, at / far), Vector3.zero, width, 1, 0.4f);
        kit.Shine(style, to, 1.8f, 5f);
        kit.Shine(style, Vector3.Lerp(from, to, 0.3f), 1.2f, 6f);
        kit.Scatter(style, to, (from - to).normalized * 2f, 0.2f, 14, 0.8f);
    }

    /// <summary>Out from him over the ground, in every direction or only ahead.</summary>
    public static void Wave(FxStyle style, Vector3 centre, float radius, Vector3 ahead = default, float halfAngle = 180f)
    {
        Elements kit = Kit;
        int count = Mathf.Clamp(Mathf.RoundToInt(radius * 9f * halfAngle / 180f), 14, 110);
        float first = ahead.sqrMagnitude > 0.01f ? Mathf.Atan2(ahead.x, ahead.z) : 0f;
        for (int i = 0; i < count; i++)
        {
            float angle = first + ((i + Random.value) / count * 2f - 1f) * halfAngle * Mathf.Deg2Rad;
            Vector3 out_ = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            float reach = Random.Range(0.15f, 1f) * radius;
            kit.Scatter(style, centre + out_ * (reach * 0.4f) + Vector3.up * 0.15f, out_ * (reach * 1.3f) + Vector3.up * Random.Range(0.5f, 3.2f), 0.2f, 1, 0.5f);
            if (i % 3 == 0) kit.Smoke(style, centre + out_ * (reach * 0.7f), 0.9f, 1);
        }

        if (halfAngle < 180f)
        {
            // Ahead: a fan of lines that open as they go.
            for (int i = -2; i <= 2; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * halfAngle * 0.4f + Random.Range(-4f, 4f), 0f) * ahead;
                Line(style, centre + way * 0.6f + Vector3.up * 0.9f, centre + way * (radius * Random.Range(0.8f, 1f)) + Vector3.up * Random.Range(0.3f, 1.2f), 0.22f, 0.3f);
            }

            return;
        }

        kit.Shine(style, centre + Vector3.up, 3f + 0.3f * radius, radius * 1.4f);
        kit.Bend(style, centre + Vector3.up * 0.8f, radius * 1.1f, 0.42f);
        if (kit.Ground(centre + Vector3.up * 0.5f, 3f, out Vector3 floor, out Vector3 normal)) kit.Mark(style, floor, normal, radius * 1.05f, 2.6f + 0.15f * radius);
    }

    /// <summary>What keeps moving inside a shell while it stands.</summary>
    public static void Stir(FxStyle style, Vector3 centre, float radius)
    {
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
        Elements kit = Kit;
        Piece piece = kit.Take(style, Shape.Shell, kit.ball);
        if (piece == null) return null;
        piece.Rides = rides;
        piece.Offset = offset;
        piece.Long = seconds;
        piece.Size = radius * 2f;
        piece.Grow = 0.22f;
        return piece.Root;
    }

    /// <summary>A sign written in the air.</summary>
    public static object Letter(FxStyle style, Vector3 at, float size)
    {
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
            if (pieces.Count > 90) return null;
            GameObject root = new GameObject("Element", typeof(MeshFilter), typeof(MeshRenderer));
            root.transform.SetParent(transform, false);
            piece = new Piece { Root = root, Filter = root.GetComponent<MeshFilter>(), View = root.GetComponent<MeshRenderer>(), Paint = new Material(shader) { hideFlags = HideFlags.HideAndDontSave } };
            piece.View.sharedMaterial = piece.Paint;
            piece.View.shadowCastingMode = ShadowCastingMode.Off;
            piece.View.receiveShadows = false;
            pieces.Add(piece);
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
        paint.SetFloat(Power, shape == Shape.Ground ? 2.1f : shape == Shape.Shell ? 1.4f : 2.6f);
        paint.SetColor(Deep, style.Deep);
        paint.SetColor(Bright, style.Bright);
        paint.SetColor(Accent, style.Accent);
        paint.renderQueue = (int)RenderQueue.Transparent + (shape == Shape.Ground ? 5 : shape == Shape.Lens ? 40 : 20);
        piece.Root.SetActive(true);
        return piece;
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

        for (int i = 0; i < lamps.Length; i++)
        {
            lampPower[i] = Mathf.MoveTowards(lampPower[i], 0f, delta * (3f + lampPower[i] * 7f));
            lamps[i].enabled = lampPower[i] > 0.03f;
            lamps[i].intensity = lampPower[i] * (0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 21f, i));
        }
    }

    private void Shine(FxStyle style, Vector3 at, float power, float range)
    {
        Light lamp = lamps[nextLamp];
        lampPower[nextLamp] = power;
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
        count = Mathf.Max(1, Mathf.RoundToInt(count * matter.Count));
        for (int i = 0; i < count; i++)
        {
            Vector3 way = Random.onUnitSphere;
            if (way.y < -0.2f) way.y = -way.y;
            float small = Random.value, life = matter.Life * Random.Range(0.5f, 1.2f), size = matter.Size * Mathf.Lerp(0.4f, 1.7f, small * small);
            Vector3 spot = at + way * (spread * (matter.Speed < 0f ? 2.4f : Random.value)), speed = way * (matter.Speed * force * Random.Range(0.35f, 1.2f)) + push * Random.Range(0.4f, 1f);
            bool lit = matter.Lit || Random.value < 0.35f;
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
        main.maxParticles = 700;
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
