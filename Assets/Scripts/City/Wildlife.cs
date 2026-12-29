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
        void Fur(Transform parent, string mesh, Vector3 at, Vector3 size, Vector3 turn = default)
        {
            GameObject part = Prims.Part(parent, mesh, at, size, black);
            part.transform.localRotation = Quaternion.Euler(turn);
            coat.Add(part.GetComponent<Renderer>());
        }

        if (bird)
        {
            Fur(a.Body, "Sphere", new Vector3(0f, 0.17f, 0f), new Vector3(0.15f, 0.15f, 0.27f), new Vector3(-18f, 0f, 0f));
            Fur(a.Body, "Cube", new Vector3(0f, 0.12f, -0.2f), new Vector3(0.09f, 0.015f, 0.16f), new Vector3(-12f, 0f, 0f));
            a.Head.localPosition = new Vector3(0f, 0.27f, 0.12f);
            Fur(a.Head, "Sphere", Vector3.zero, Vector3.one * 0.1f);
            Fur(a.Head, "Cube", new Vector3(0f, -0.01f, 0.075f), new Vector3(0.022f, 0.022f, 0.08f));
            a.Wings = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Transform wing = a.Wings[i] = new GameObject("Wing").transform;
                wing.SetParent(a.Body, false);
                wing.localPosition = new Vector3(side * 0.06f, 0.2f, 0f);
                Fur(wing, "Cube", new Vector3(side * 0.14f, 0f, -0.03f), new Vector3(0.28f, 0.012f, 0.15f));
            }
        }
        else
        {
            Fur(a.Body, "Capsule", new Vector3(0f, 0.24f, 0f), new Vector3(0.16f, 0.22f, 0.16f), new Vector3(90f, 0f, 0f));
            foreach (float x in new[] { -0.05f, 0.05f })
            {
                foreach (float z in new[] { -0.14f, 0.14f }) Fur(a.Body, "Cylinder", new Vector3(x, 0.1f, z), new Vector3(0.035f, 0.1f, 0.035f));
            }

            Fur(a.Body, "Capsule", new Vector3(0f, 0.36f, -0.24f), new Vector3(0.035f, 0.15f, 0.035f), new Vector3(-25f, 0f, 0f));
            a.Head.localPosition = new Vector3(0f, 0.34f, 0.22f);
            Fur(a.Head, "Sphere", Vector3.zero, new Vector3(0.14f, 0.12f, 0.13f));
            foreach (float x in new[] { -0.04f, 0.04f }) Fur(a.Head, "Cube", new Vector3(x, 0.07f, 0f), new Vector3(0.035f, 0.06f, 0.015f), new Vector3(0f, 0f, x * -300f));
        }

        float gap = bird ? 0.032f : 0.03f;
        float front = bird ? 0.036f : 0.056f;
        foreach (float x in new[] { -gap, gap }) Prims.Part(a.Head, "Sphere", new Vector3(x, 0.015f, front), Vector3.one * 0.016f, eye, 2f);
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
            Flap(a, Mathf.Sin(beat * 26f) * 55f);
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
        Flap(a, Mathf.Lerp(-62f, -78f, well));
    }

    private static void Flap(Animal a, float angle)
    {
        if (a.Wings == null) return;

        a.Wings[0].localRotation = Quaternion.Euler(0f, 0f, -angle);
        a.Wings[1].localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void Paint(Animal a)
    {
        paint.Clear();
        paint.SetColor(BaseColor, Color.Lerp(new Color(0.21f, 0.2f, 0.2f), new Color(0.02f, 0.02f, 0.03f), a.Health));
        foreach (Renderer part in a.Coat) part.SetPropertyBlock(paint);
    }
}
