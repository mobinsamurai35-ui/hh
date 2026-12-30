using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Those who live well. On the square before the bridge, at the pool behind the gate and on the last stretch of the main street the King's
/// people stand in silk and talk, drink and bow to each other, while two petitioners kneel at the edge and nobody looks. When the King has
/// fallen they are gone.
/// </summary>
public sealed class RoyalCourt : MonoBehaviour
{
    private const float Seen = 190f;

    private readonly struct Part
    {
        public readonly float X, North, Turn;
        public readonly string Body, Pose;

        public Part(float x, float north, float turn, string body, string pose)
        {
            X = x;
            North = north;
            Turn = turn;
            Body = body;
            Pose = pose;
        }
    }

    private const string Lord = "court_lord", Lady = "court_lady";

    // North is counted from the city's edge. Groups face inward; the angles are where each one looks.
    private static readonly Part[] Parts =
    {
        // Three on the square, one of them telling a story.
        new Part(4.6f, 13.0f, 75f, Lord, "Courtly"), new Part(6.3f, 12.6f, -70f, Lady, "Sip"), new Part(5.7f, 14.4f, 185f, Lord, "Proud"),
        // Two across the way: a bow, and how it is received.
        new Part(-5.2f, 22.0f, -90f, Lord, "Bow"), new Part(-7.0f, 22.0f, 90f, Lady, "Proud"),
        // Those who came to ask. They have been here a while.
        new Part(3.4f, 30.5f, 0f, "citizen_elder", "Beg"), new Part(-3.6f, 31.5f, 0f, "citizen_woman", "Grieve"),
        // One watches them from beside the bridge.
        new Part(6.4f, 33.5f, 215f, Lord, "Proud"),
        // The court of columns, on the dark strip beside the water. The pool is 15 metres wide.
        new Part(-10.6f, 98.0f, 40f, Lady, "Courtly"), new Part(-9.5f, 99.5f, 220f, Lord, "Sip"),
        new Part(11.6f, 104f, -90f, Lord, "Proud"), new Part(9.8f, 104.2f, 90f, Lord, "Courtly"), new Part(10.6f, 105.7f, 180f, Lady, "Sip"),
        new Part(-10.4f, 124f, 10f, Lord, "Bow"), new Part(-10.0f, 126f, 190f, Lady, "Proud")
    };

    // And some walk, as people walk who are expected nowhere.
    private static readonly (float x, float from, float to, string body)[] Walks =
    {
        (8.6f, -74f, -8f, Lord), (9.9f, -76f, -10f, Lady), (-9.2f, -58f, -6f, Lord), (0.9f, 8f, 60f, Lady), (14.4f, 86f, 158f, Lord)
    };

    private readonly List<GameObject> people = new List<GameObject>();
    private CitizenAndNPCSpawner owner;
    private QuestAndStoryManager story;
    private float nextLook;
    private bool gathered, ready, shown;

    public void Initialise(CitizenAndNPCSpawner spawner)
    {
        owner = spawner;
        transform.SetParent(spawner.transform, false);
    }

    private static Vector3 At(float x, float north) => new Vector3(x, 0.15f, CityMap.Extent + north);

    private void Update()
    {
        if (owner == null || owner.Player == null || Time.time < nextLook) return;

        nextLook = Time.time + 0.5f;
        Vector3 hero = owner.Player.transform.position;
        float away = Mathf.Max(0f, CityMap.Extent - 80f - hero.z) + Mathf.Max(0f, Mathf.Abs(hero.x) - 60f);
        if (story == null) story = FindAnyObjectByType<QuestAndStoryManager>();
        bool want = away < Seen && (story == null || !story.KingFallen);
        if (want && !gathered)
        {
            StartCoroutine(Gather());
            return;
        }

        if (!ready || want == shown) return;

        shown = want;
        foreach (GameObject person in people) person.SetActive(want);
    }

    /// <summary>One a frame: twenty bodies at once would be felt.</summary>
    private System.Collections.IEnumerator Gather()
    {
        gathered = true;
        shown = true;
        foreach (Part part in Parts)
        {
            GameObject person = Person(part.Body, part.X, part.North);
            bool low = part.Pose == "Beg" || part.Pose == "Grieve";
            person.AddComponent<Courtier>().Stand(CitizenAndNPCSpawner.Floor(At(part.X, part.North) + Vector3.up * 1.5f), Quaternion.Euler(0f, part.Turn, 0f), part.Pose, low);
            yield return null;
        }

        foreach ((float x, float from, float to, string body) in Walks)
        {
            Person(body, x, from).AddComponent<Courtier>().Stroll(At(x, from), At(x, to), Random.Range(0.8f, 1.0f));
            yield return null;
        }

        ready = true;
    }

    private GameObject Person(string body, float x, float north)
    {
        GameObject person = owner.CreatePerson(body.StartsWith("court") ? "Courtier" : "Petitioner", Vector3.zero, new Color(0.2f, 0.05f, 0.07f), Random.Range(0.97f, 1.04f), body);
        person.transform.SetParent(transform, true);
        person.transform.position = At(x, north);
        people.Add(person);
        return person;
    }
}

/// <summary>Stands in his place or walks up and down it. He notices the hero late, and with one eyebrow.</summary>
public sealed class Courtier : MonoBehaviour
{
    private static readonly string[] Lines = { "Does it have an appointment?", "Mind the hem.", "Careful. It smells of lamp oil.", "How... light he looks." };

    private Vector3 from, to, target;
    private float speed, spokeAt = -60f;
    private bool strolls, poor;
    private CrowdBody body;
    private BillboardText bubble;
    private Transform hero;

    private void Awake()
    {
        body = GetComponent<CrowdBody>();
        bubble = Prims.Label(transform, new Vector3(0f, 2.35f, 0f), string.Empty, Color.white);
    }

    public void Stand(Vector3 at, Quaternion facing, string pose, bool low)
    {
        transform.SetPositionAndRotation(at, facing);
        poor = low;
        if (body != null) body.Settle(pose, low);
    }

    public void Stroll(Vector3 start, Vector3 end, float pace)
    {
        from = start;
        to = end;
        target = end;
        speed = pace;
        strolls = true;
        transform.position = Vector3.Lerp(start, end, Random.value);
        if (body != null) body.Gait("ProudWalk", 1.0f);
    }

    private void Update()
    {
        if (hero == null)
        {
            ActionPlayerController player = FindAnyObjectByType<ActionPlayerController>();
            if (player == null) return;
            hero = player.transform;
        }

        float near = (hero.position - transform.position).sqrMagnitude;
        if (!poor && near < 14f && Time.time > spokeAt + 40f)
        {
            spokeAt = Time.time;
            string line = Lines[Random.Range(0, Lines.Length)];
            bubble.Show(line, 3f);
        }

        if (!strolls) return;

        Vector3 way = target - transform.position;
        way.y = 0f;
        if (way.sqrMagnitude < 0.05f)
        {
            target = target == to ? from : to;
            return;
        }

        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), 130f * Time.deltaTime);
        if (near < 2.6f) return;          // He waits for others to step aside.

        Vector3 next = transform.position + transform.forward * (speed * Time.deltaTime);
        next.y = Mathf.MoveTowards(transform.position.y, CitizenAndNPCSpawner.Floor(next).y, Time.deltaTime);
        transform.position = next;
    }
}
