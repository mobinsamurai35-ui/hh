using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Street animals around the player: crows and cats. In a drained district they are grey, hunched and barely move.
/// When it is freed they lift their heads, get their gloss back, and behave like animals again.
/// </summary>
[DisallowMultipleComponent]
public sealed class Wildlife : MonoBehaviour
{
    private const int Count = 14;
    private const float Radius = 55f;

    private sealed class Animal
    {
        public Transform Root;
        public Transform Body;
        public Transform Head;
        public Transform[] Wings;
        public Renderer[] Coat;
        public bool IsBird;
        public Vector3 Home;
        public Vector3 Goal;
        public Vector3 Fleeing;      // Direction of flight, zero on the ground.
        public float Health;         // Follows the district, 0 to 1.
        public float NextMove;
        public float Seed;
    }

    private readonly List<Animal> animals = new List<Animal>();
    private MaterialPropertyBlock paint;
    private Transform player;
    private float nextStream;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    private void Start()
    {
        paint = new MaterialPropertyBlock();
        for (int i = 0; i < Count; i++) animals.Add(Build(i % 3 != 2, i * 7.13f));
    }

    private Animal Build(bool bird, float seed)
    {
        Animal a = new Animal { IsBird = bird, Seed = seed, Root = new GameObject(bird ? "Crow" : "Cat").transform };
        a.Root.SetParent(transform, false);
        a.Root.gameObject.SetActive(false);
        Color black = new Color(0.03f, 0.03f, 0.04f);
        Color eye = new Color(1f, 0.75f, 0.3f);
        a.Body = new GameObject("Body").transform;
        a.Body.SetParent(a.Root, false);
        a.Head = new GameObject("Head").transform;
        a.Head.SetParent(a.Body, false);

        List<Renderer> coat = new List<Renderer>();
        void Fur(Transform parent, Mesh shape)
        {
            GameObject part = new GameObject(shape.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.GetComponent<MeshFilter>().sharedMesh = shape;
            MeshRenderer view = part.GetComponent<MeshRenderer>();
            view.sharedMaterial = Prims.Mat(black);
            coat.Add(view);
        }

        if (bird)
        {
            Fur(a.Body, AnimalShapes.CrowBody);
            a.Head.localPosition = new Vector3(0f, 0.262f, 0.135f);
            Fur(a.Head, AnimalShapes.CrowHead);
            a.Wings = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Transform wing = a.Wings[i] = new GameObject("Wing").transform;
                wing.SetParent(a.Body, false);
                wing.localPosition = new Vector3(side * 0.052f, 0.215f, 0.065f);
                Fur(wing, side < 0f ? AnimalShapes.WingLeft : AnimalShapes.WingRight);
            }
        }
        else
        {
            Fur(a.Body, AnimalShapes.CatBody);
            a.Head.localPosition = new Vector3(0f, 0.325f, 0.235f);
            Fur(a.Head, AnimalShapes.CatHead);
        }

        float gap = bird ? 0.031f : 0.027f;
        float front = bird ? 0.014f : 0.042f;
        foreach (float x in new[] { -gap, gap }) Prims.Part(a.Head, "Sphere", new Vector3(x, 0.015f, front), Vector3.one * (bird ? 0.009f : 0.013f), eye, 2f);
        a.Coat = coat.ToArray();
        return a;
    }

    private void Update()
    {
        if (player == null)
        {
            ActionPlayerController hero = FindAnyObjectByType<ActionPlayerController>();
            if (hero == null) return;

            player = hero.transform;
        }

        if (Time.time >= nextStream)
        {
            nextStream = Time.time + 0.4f;
            Stream();
        }

        foreach (Animal animal in animals) if (animal.Root.gameObject.activeSelf) Live(animal);
    }

    /// <summary>Moves one animal at a time to fresh pavement near the player, out of sight.</summary>
    private void Stream()
    {
        foreach (Animal a in animals)
        {
            bool active = a.Root.gameObject.activeSelf;
            if (active && (a.Root.position - player.position).sqrMagnitude < Radius * Radius * 1.4f) continue;
            if (!CityMap.TryFindSidewalk(player.position, active ? 30f : 10f, Radius, out Vector3 from, out Vector3 to)) return;

            a.Home = Vector3.Lerp(from, to, Random.value);
            a.Home.y = CityMap.SidewalkTop;
            a.Goal = a.Home;
            a.Fleeing = Vector3.zero;
            a.Health = DistrictLife.IsAlive(CityMap.DistrictAt(a.Home)) ? 1f : 0f;
            a.Root.SetPositionAndRotation(a.Home, Quaternion.Euler(0f, Random.value * 360f, 0f));
            a.Root.gameObject.SetActive(true);
            Paint(a);
            return;
        }
    }

    private void Live(Animal a)
    {
        float wanted = DistrictLife.IsAlive(CityMap.DistrictAt(a.Home)) ? 1f : 0f;
        if (!Mathf.Approximately(a.Health, wanted))
        {
            a.Health = Mathf.MoveTowards(a.Health, wanted, Time.deltaTime / 4f);
            Paint(a);
        }

        float well = a.Health;
        float beat = Time.time + a.Seed;
        Vector3 threat = a.Root.position - player.position;
        threat.y = 0f;

        if (a.Fleeing != Vector3.zero)
        {
            a.Root.position += a.Fleeing * (9f * Time.deltaTime);
            a.Root.rotation = Quaternion.LookRotation(new Vector3(a.Fleeing.x, 0f, a.Fleeing.z));
            Flap(a, Mathf.Sin(beat * 26f) * 55f, 0f);
            return;   // Gone for good. Stream() finds it a new street once it is far away.
        }

        if (well > 0.6f && threat.magnitude < (a.IsBird ? 5f : 3f))
        {
            if (a.IsBird)
            {
                a.Fleeing = (threat.normalized + Vector3.up * 0.7f).normalized;
                return;
            }

            a.Goal = a.Root.position + threat.normalized * 5f;
            a.NextMove = Time.time + 2f;
        }
        else if (Time.time >= a.NextMove)
        {
            // A sick animal hardly leaves its spot.
            a.NextMove = Time.time + Mathf.Lerp(9f, 2.5f, well) * Random.Range(0.6f, 1.4f);
            Vector2 step = Random.insideUnitCircle * Mathf.Lerp(0.25f, 3f, well);
            a.Goal = a.Home + new Vector3(step.x, 0f, step.y);
        }

        Vector3 go = a.Goal - a.Root.position;
        go.y = 0f;
        bool moving = go.magnitude > 0.08f;
        if (moving)
        {
            float speed = Mathf.Lerp(0.15f, a.IsBird ? 1.4f : 2.2f, well);
            a.Root.position += go.normalized * Mathf.Min(speed * Time.deltaTime, go.magnitude);
            a.Root.rotation = Quaternion.RotateTowards(a.Root.rotation, Quaternion.LookRotation(go), 300f * well * Time.deltaTime + 0.3f);
        }

        // Sick: low, tilted, head down, a slow shiver. Well: upright, hopping or padding along.
        float hop = moving && well > 0.5f ? Mathf.Abs(Mathf.Sin(beat * (a.IsBird ? 11f : 8f))) * (a.IsBird ? 0.05f : 0.015f) : 0f;
        float shiver = (1f - well) * Mathf.Sin(beat * 31f) * 0.6f * Mathf.Max(0f, Mathf.Sin(beat * 0.7f));
        a.Body.localPosition = Vector3.up * (hop - (1f - well) * (a.IsBird ? 0.05f : 0.09f));
        a.Body.localRotation = Quaternion.Euler(shiver, 0f, (1f - well) * 9f + shiver);
        float peck = a.IsBird && !moving && well > 0.5f && Mathf.Sin(beat * 0.9f) > 0.6f ? Mathf.Abs(Mathf.Sin(beat * 7f)) * 55f : 0f;
        a.Head.localRotation = Quaternion.Euler(Mathf.Lerp(48f, 0f, well) + peck, well * Mathf.Sin(beat * 0.8f) * 35f, 0f);
        Flap(a, 0f, 1f);
    }

    /// <summary>fold: 0 is spread, 1 lies along the back with the tips over the tail.</summary>
    private static void Flap(Animal a, float angle, float fold)
    {
        if (a.Wings == null) return;

        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            Quaternion open = Quaternion.Euler(0f, 0f, side * angle), shut = Quaternion.Euler(-7f, side * -4f, side * -58f) * Quaternion.Euler(0f, side * 84f, 0f);
            a.Wings[i].localRotation = Quaternion.Slerp(open, shut, fold);
            a.Wings[i].localScale = new Vector3(1f, 1f, Mathf.Lerp(1f, 0.4f, fold));      // The feathers slide over one another.
        }
    }

    private void Paint(Animal a)
    {
        paint.Clear();
        paint.SetColor(BaseColor, Color.Lerp(new Color(0.21f, 0.2f, 0.2f), new Color(0.02f, 0.02f, 0.03f), a.Health));
        foreach (Renderer part in a.Coat) part.SetPropertyBlock(paint);
    }
}

/// <summary>Bodies for the street animals, drawn as skins over a few rings. Made once.</summary>
public static class AnimalShapes
{
    private static readonly Dictionary<string, Mesh> Made = new Dictionary<string, Mesh>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Made.Clear();

    public static Mesh CrowBody => Get("Crow", s =>
    {
        Skin(s, R(0f, 0.105f, -0.355f, 0.036f, 0.004f), R(0f, 0.122f, -0.25f, 0.040f, 0.011f), R(0f, 0.148f, -0.145f, 0.040f, 0.034f), R(0f, 0.162f, -0.06f, 0.060f, 0.060f), R(0f, 0.176f, 0.02f, 0.066f, 0.068f),
            R(0f, 0.200f, 0.085f, 0.055f, 0.057f), R(0f, 0.234f, 0.122f, 0.037f, 0.038f), R(0f, 0.262f, 0.135f, 0.026f, 0.026f));
        foreach (float x in new[] { -0.026f, 0.026f })
        {
            Skin(s, R(x, 0.135f, -0.012f, 0.019f, 0.021f), R(x, 0.075f, -0.004f, 0.007f, 0.008f), R(x, 0.008f, 0.010f, 0.005f, 0.005f));
            foreach (float toe in new[] { -0.022f, 0f, 0.022f }) Skin(s, R(x, 0.007f, 0.008f, 0.005f, 0.005f), R(x + toe, 0.004f, 0.055f, 0.002f, 0.002f));
            Skin(s, R(x, 0.007f, 0.010f, 0.005f, 0.005f), R(x, 0.004f, -0.026f, 0.002f, 0.002f));
        }
    });

    public static Mesh CrowHead => Get("Crow head", s => Skin(s, R(0f, -0.022f, -0.032f, 0.020f, 0.022f), R(0f, 0.002f, -0.012f, 0.033f, 0.033f), R(0f, 0.004f, 0.016f, 0.029f, 0.028f), R(0f, -0.002f, 0.038f, 0.015f, 0.016f),
        R(0f, -0.003f, 0.056f, 0.0095f, 0.012f), R(0f, -0.007f, 0.078f, 0.007f, 0.009f), R(0f, -0.018f, 0.098f, 0.0015f, 0.0015f)));

    public static Mesh WingRight => Get("Wing R", s => Wing(s, 1f));
    public static Mesh WingLeft => Get("Wing L", s => Wing(s, -1f));

    public static Mesh CatBody => Get("Cat", s =>
    {
        Skin(s, R(0f, 0.262f, -0.225f, 0.030f, 0.034f), R(0f, 0.252f, -0.18f, 0.056f, 0.068f), R(0f, 0.246f, -0.09f, 0.062f, 0.078f), R(0f, 0.238f, 0.02f, 0.058f, 0.074f), R(0f, 0.246f, 0.12f, 0.058f, 0.076f), R(0f, 0.276f, 0.185f, 0.044f, 0.052f),
            R(0f, 0.312f, 0.225f, 0.036f, 0.038f));
        foreach (float x in new[] { -0.036f, 0.036f })
        {
            Skin(s, R(x, 0.235f, -0.165f, 0.034f, 0.050f), R(x * 1.1f, 0.155f, -0.150f, 0.025f, 0.034f), R(x * 1.1f, 0.090f, -0.195f, 0.014f, 0.017f), R(x * 1.1f, 0.022f, -0.175f, 0.012f, 0.014f), R(x * 1.1f, 0.010f, -0.140f, 0.014f, 0.010f));
            Skin(s, R(x, 0.225f, 0.140f, 0.027f, 0.036f), R(x, 0.125f, 0.135f, 0.016f, 0.020f), R(x, 0.022f, 0.140f, 0.012f, 0.013f), R(x, 0.010f, 0.166f, 0.014f, 0.010f));
        }

        Skin(s, R(0f, 0.270f, -0.215f, 0.020f, 0.020f), R(0f, 0.255f, -0.285f, 0.017f, 0.017f), R(0f, 0.275f, -0.350f, 0.016f, 0.016f), R(0f, 0.340f, -0.390f, 0.016f, 0.016f), R(0f, 0.415f, -0.395f, 0.015f, 0.015f), R(0f, 0.470f, -0.365f, 0.008f, 0.008f));
    });

    public static Mesh CatHead => Get("Cat head", s =>
    {
        Skin(s, R(0f, -0.010f, -0.048f, 0.036f, 0.036f), R(0f, 0.008f, -0.018f, 0.054f, 0.047f), R(0f, 0.006f, 0.018f, 0.051f, 0.042f), R(0f, -0.006f, 0.046f, 0.032f, 0.026f), R(0f, -0.013f, 0.062f, 0.018f, 0.015f), R(0f, -0.012f, 0.070f, 0.004f, 0.004f));
        foreach (float x in new[] { -1f, 1f }) Skin(s, R(x * 0.031f, 0.034f, -0.008f, 0.020f, 0.011f), R(x * 0.038f, 0.062f, -0.010f, 0.012f, 0.006f), R(x * 0.042f, 0.086f, -0.012f, 0.002f, 0.002f));
    });

    private sealed class Sketch
    {
        public readonly List<Vector3> Spots = new List<Vector3>();
        public readonly List<int> Faces = new List<int>();
    }

    private readonly struct Ring
    {
        public readonly Vector3 At;
        public readonly float Wide, High;

        public Ring(Vector3 at, float wide, float high)
        {
            At = at;
            Wide = wide;
            High = high;
        }
    }

    private static Ring R(float x, float y, float z, float wide, float high) => new Ring(new Vector3(x, y, z), wide, high);

    private static Mesh Get(string name, System.Action<Sketch> draw)
    {
        if (Made.TryGetValue(name, out Mesh mesh) && mesh != null) return mesh;

        Sketch sketch = new Sketch();
        draw(sketch);
        mesh = new Mesh { name = name };
        mesh.SetVertices(sketch.Spots);
        mesh.SetTriangles(sketch.Faces, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return Made[name] = mesh;
    }

    /// <summary>A closed skin through rings that stand across the line between them.</summary>
    private static void Skin(Sketch sketch, params Ring[] rings)
    {
        const int Sides = 10;
        int first = sketch.Spots.Count;
        for (int i = 0; i < rings.Length; i++)
        {
            Vector3 way = (rings[Mathf.Min(i + 1, rings.Length - 1)].At - rings[Mathf.Max(i - 1, 0)].At).normalized;
            Vector3 side = Vector3.Cross(Mathf.Abs(way.y) > 0.9f ? Vector3.forward : Vector3.up, way).normalized, up = Vector3.Cross(way, side);
            for (int k = 0; k < Sides; k++)
            {
                float a = k * Mathf.PI * 2f / Sides;
                sketch.Spots.Add(rings[i].At + side * (Mathf.Cos(a) * rings[i].Wide) + up * (Mathf.Sin(a) * rings[i].High));
            }
        }

        for (int i = 0; i < rings.Length - 1; i++)
        {
            for (int k = 0; k < Sides; k++)
            {
                int a = first + i * Sides + k, b = first + i * Sides + (k + 1) % Sides;
                Face(sketch, a, b, a + Sides);
                Face(sketch, b, b + Sides, a + Sides);
            }
        }

        foreach (int end in new[] { 0, rings.Length - 1 })
        {
            int centre = sketch.Spots.Count, start = first + end * Sides;
            sketch.Spots.Add(rings[end].At);
            for (int k = 0; k < Sides; k++)
            {
                if (end == 0) Face(sketch, centre, start + (k + 1) % Sides, start + k);
                else Face(sketch, centre, start + k, start + (k + 1) % Sides);
            }
        }
    }

    /// <summary>Spread to the side: an arm, a hand, and seven long feathers with gaps at the end.</summary>
    private static void Wing(Sketch sketch, float side)
    {
        void Blade(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int v = sketch.Spots.Count;
            Vector3 thick = Vector3.up * 0.004f;
            foreach (Vector3 lift in new[] { thick, -thick }) foreach (Vector3 spot in new[] { a, b, c, d }) sketch.Spots.Add(new Vector3(spot.x * side, spot.y, spot.z) + lift);
            int[] top = { 0, 1, 2, 0, 2, 3 };
            for (int i = 0; i < 6; i += 3)
            {
                int x = v + top[i], y = v + top[i + 1], z = v + top[i + 2];
                if (side > 0f) { Face(sketch, x, y, z); Face(sketch, x + 4, z + 4, y + 4); }
                else { Face(sketch, x, z, y); Face(sketch, x + 4, y + 4, z + 4); }
            }
        }

        Blade(new Vector3(0f, 0f, 0.030f), new Vector3(0.15f, 0.012f, 0.052f), new Vector3(0.16f, 0.004f, -0.085f), new Vector3(0f, -0.004f, -0.105f));
        for (int i = 0; i < 7; i++)
        {
            float t = i / 6f, angle = Mathf.Lerp(8f, 78f, t) * Mathf.Deg2Rad, reach = Mathf.Lerp(0.20f, 0.13f, t);
            Vector3 root = new Vector3(Mathf.Lerp(0.150f, 0.120f, t), 0.008f - 0.001f * i, Mathf.Lerp(0.045f, -0.060f, t)), way = new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle)), across = new Vector3(way.z, 0f, -way.x) * -0.015f;
            Blade(root + across, root + way * reach + across * 0.5f, root + way * reach - across * 0.5f, root - across);
        }
    }

    private static void Face(Sketch sketch, int a, int b, int c)
    {
        sketch.Faces.Add(a);
        sketch.Faces.Add(b);
        sketch.Faces.Add(c);
    }
}
