using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public enum NpcRole { Tara, Ilse, Adaeze, Mina, Wick, Yun, Cashier, Pim }

/// <summary>Spawns walking citizens and the story NPCs. Positions are relative to this object.</summary>
public sealed class CitizenAndNPCSpawner : MonoBehaviour
{
    [Serializable]
    private struct Walkway
    {
        public Vector3 From;
        public Vector3 To;

        public Walkway(Vector3 from, Vector3 to)
        {
            From = from;
            To = to;
        }
    }

    [Serializable]
    private struct Placement
    {
        public NpcRole Role;
        public Vector3 Position;

        public Placement(NpcRole role, float x, float z)
        {
            Role = role;
            Position = new Vector3(x, 0.15f, z);
        }
    }

    [Header("Citizens")]
    [Tooltip("In a street that is free.")]
    [SerializeField] private int citizenCount = 18;
    [Tooltip("In a street the Court still holds. Most of these do not walk anywhere any more.")]
    [SerializeField] private int citizensInTheDark = 5;
    [SerializeField] private int citizensOnTheLastStreet = 6;
    [Tooltip("Citizens further away than this move to a pavement near the player.")]
    [SerializeField] private float citizenRadius = 95f;
    [SerializeField] private Walkway[] walkways =
    {
        new Walkway(new Vector3(9f, 0.15f, -60f), new Vector3(9f, 0.15f, 60f)),
        new Walkway(new Vector3(-9f, 0.15f, 2f), new Vector3(-9f, 0.15f, 60f))
    };

    [Header("Story NPCs")]
    // Contacts stand just behind their WorldUI markers, so each person appears once.
    [SerializeField] private Placement[] npcs =
    {
        new Placement(NpcRole.Tara, 9.4f, -44f),
        new Placement(NpcRole.Ilse, -9.4f, -46f),
        new Placement(NpcRole.Adaeze, 9.4f, -14f),
        new Placement(NpcRole.Mina, -9.4f, 4f),
        new Placement(NpcRole.Wick, -9.4f, 5.4f),
        new Placement(NpcRole.Cashier, 10.6f, -35f),
        new Placement(NpcRole.Yun, -9.4f, 22f),
        new Placement(NpcRole.Pim, 9.4f, 40f)
    };

    [Header("Lighting a stranger's lamp")]
    [SerializeField] private float kindleCooldown = 25f;

    public event Action<Transform, string> SpeechRequested;
    public event Action<NpcRole, GameObject> NpcInteracted;
    public event Action<Vector3> CameraFlash;

    public ActionPlayerController Player { get; private set; }
    public GuestManager Forms { get; private set; }
    public float KindleSecondsLeft => Mathf.Max(0f, kindleReadyAt - Time.time);

    private readonly Dictionary<NpcRole, NpcActor> actors = new Dictionary<NpcRole, NpcActor>();
    private LampHUD hud;
    private float kindleReadyAt;
    private float nextStream;
    private readonly List<CitizenWalker> walkers = new List<CitizenWalker>();
    private RelationshipSystem bonds;

    /// <summary>These talk through WorldUI ([I] talk, [H] gift), which also draws their names.</summary>
    internal static bool IsContact(NpcRole role)
    {
        return role != NpcRole.Wick && role != NpcRole.Cashier;
    }

    private void Start()
    {
        Player = FindAnyObjectByType<ActionPlayerController>();
        Forms = FindAnyObjectByType<GuestManager>();
        hud = FindAnyObjectByType<LampHUD>();

        for (int i = 0; i < citizenCount && walkways.Length > 0; i++)
        {
            Walkway way = walkways[i % walkways.Length];
            Color shirt = Color.HSVToRGB(Random.value, 0.55f, 0.75f);
            GameObject go = CreatePerson("Citizen", Vector3.Lerp(way.From, way.To, Random.value), shirt,
                Random.Range(0.9f, 1.05f));
            CitizenWalker walker = go.AddComponent<CitizenWalker>();
            walker.Initialise(this, transform.TransformPoint(way.From), transform.TransformPoint(way.To),
                Random.Range(1f, 1.8f));
            walkers.Add(walker);
            if (i >= citizensOnTheLastStreet) go.SetActive(false);
            else if (i % 3 == 2) walker.Rest(i % 2 == 0 ? "Lean" : "Shiver", go.transform.position, Quaternion.LookRotation(way.From.x > 0f ? Vector3.left : Vector3.right), false);
        }

        new GameObject("RoyalCourt").AddComponent<RoyalCourt>().Initialise(this);

        foreach (Placement placement in npcs)
        {
            float size = placement.Role == NpcRole.Wick ? 0.5f : placement.Role == NpcRole.Pim ? 0.7f : 1f;
            GameObject go = CreatePerson(placement.Role.ToString(), placement.Position,
                RoleColor(placement.Role), size);
            if (!IsContact(placement.Role))
            {
                Prims.Label(go.transform, new Vector3(0f, 2f * size + 0.1f, 0f), placement.Role.ToString(),
                    new Color(1f, 0.85f, 0.3f));
            }

            NpcActor actor = go.AddComponent<NpcActor>();
            actor.Initialise(this, placement.Role);
            actors[placement.Role] = actor;
        }

        bonds = FindAnyObjectByType<RelationshipSystem>();
        if (bonds != null)
        {
            bonds.Chatted += OnChatted;
        }
    }

    private void OnDestroy()
    {
        if (bonds != null)
        {
            bonds.Chatted -= OnChatted;
        }
    }

    /// <summary>The crowd follows the player across the city, always arriving out of sight, and always in the state the place has put it in.</summary>
    private void Update()
    {
        if (Player == null || Time.time < nextStream) return;

        nextStream = Time.time + 0.25f;
        Vector3 centre = Player.transform.position;
        CityDistrict district = CityMap.DistrictAt(centre);
        bool alive = DistrictLife.IsAlive(district);
        int wanted = district == CityDistrict.Core ? citizensOnTheLastStreet : alive ? citizenCount : citizensInTheDark;
        for (int i = 0; i < walkers.Count; i++)
        {
            CitizenWalker walker = walkers[i];
            bool present = walker.gameObject.activeSelf;
            float away = (walker.transform.position - centre).sqrMagnitude;
            if (present && (walker.Broken || walker.Weary) && DistrictLife.Instance != null && DistrictLife.IsAlive(CityMap.DistrictAt(walker.transform.position)) && DistrictLife.Instance.LampStrength(walker.transform.position) > 0.9f)
            {
                walker.Rise();        // The light has just come back to where he lay.
            }

            if (i >= wanted)
            {
                if (present && away > 1600f) walker.gameObject.SetActive(false);
                continue;
            }

            if (present && away < citizenRadius * citizenRadius * 1.3f) continue;

            if (CityMap.TryFindSidewalk(centre, 30f, citizenRadius, out Vector3 from, out Vector3 to))
            {
                Vector3 spot = Vector3.Lerp(from, to, Random.value);
                if ((spot - centre).sqrMagnitude > 1200f)
                {
                    walker.gameObject.SetActive(true);
                    Place(walker, i, from, to, spot);
                }
            }

            return;   // One per tick keeps the cost flat.
        }
    }

    // What is left of people where the Court has taken the light. Most have stopped going anywhere.
    private static readonly string[] Broken = { "Slumped", "Grieve", "Lying", "Rock", "Slumped", "Beg", "OnBack", "Grieve" };
    private static readonly string[] Lively = { "Bask", "Greet", "Laugh", "Dance", "Bask" };

    private void Place(CitizenWalker walker, int index, Vector3 from, Vector3 to, Vector3 spot)
    {
        CityDistrict district = CityMap.DistrictAt(spot);
        if (district == CityDistrict.Core)
        {
            // The last street: alive, but tired.
            if (index % 3 == 2) walker.Rest(index % 2 == 0 ? "Lean" : "Shiver", spot, Quaternion.LookRotation(spot.x > 0f ? Vector3.left : Vector3.right), false);
            else walker.MoveTo(from, to, spot, "Walk", 1.45f, Random.Range(1f, 1.4f));
            return;
        }

        if (!DistrictLife.IsAlive(district))
        {
            if (index % 5 < 2)
            {
                walker.MoveTo(from, to, spot, "SadWalk", 0.62f, Random.Range(0.42f, 0.62f));
                return;
            }

            string pose = Broken[Random.Range(0, Broken.Length)];
            Vector3 inward = CityMap.Block(CityMap.CellIndex(spot.x), CityMap.CellIndex(spot.z)).center.ToGround() - spot;
            inward.y = 0f;
            Vector3 along = (to - from).normalized;
            inward -= along * Vector3.Dot(inward, along);
            inward.Normalize();
            // Against a wall if there is one: a back needs something to lean on.
            if (Physics.Raycast(spot + Vector3.up * 0.6f, inward, out RaycastHit wall, 9f, 1, QueryTriggerInteraction.Ignore) && wall.normal.y < 0.3f)
            {
                Vector3 back = wall.normal;
                back.y = 0f;
                back.Normalize();
                walker.Rest(pose, Floor(wall.point + back * (pose == "Slumped" ? 0.42f : pose == "Lying" || pose == "OnBack" ? 1.1f : 0.62f)),
                    Quaternion.LookRotation(back) * Quaternion.Euler(0f, pose == "Slumped" ? Random.Range(-8f, 8f) : pose == "Lying" || pose == "OnBack" ? Random.Range(50f, 130f) : Random.Range(-35f, 35f), 0f), true);
            }
            else walker.Rest(pose == "Slumped" ? "Grieve" : pose, Floor(spot), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), true);
            return;
        }

        // Free: people stop to talk, wave to each other, turn their faces up. The rest have somewhere to go.
        int part = index % 6;
        if (part == 1 && index > 0 && walkers[index - 1].gameObject.activeSelf && walkers[index - 1].Standing && DistrictLife.IsAlive(CityMap.DistrictAt(walkers[index - 1].transform.position)))
        {
            Transform friend = walkers[index - 1].transform;
            Vector3 beside = friend.position + friend.forward * 1.25f;
            walker.Rest(Random.value < 0.5f ? "Laugh" : "Talk", Floor(beside), Quaternion.LookRotation(-friend.forward), false);
        }
        else if (part == 0) walker.Rest(Random.value < 0.6f ? "Talk" : "Laugh", Floor(spot), Quaternion.LookRotation(to - from), false);
        else if (part == 2) walker.Rest(Lively[Random.Range(0, Lively.Length)], Floor(spot), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), false);
        else walker.MoveTo(from, to, spot, "HappyWalk", 1.45f, Random.Range(1.2f, 1.7f));
    }

    internal static Vector3 Floor(Vector3 at) =>
        Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 3f, 1, QueryTriggerInteraction.Ignore) ? hit.point : at;

    /// <summary>The body turns to the hero, and Yun complains while his cart is still unpaid for.</summary>
    private void OnChatted(string id, string line)
    {
        foreach (KeyValuePair<NpcRole, NpcActor> pair in actors)
        {
            if (pair.Key.ToString().ToLowerInvariant() != id)
            {
                continue;
            }

            if (Player != null)
            {
                pair.Value.Face(Player.transform.position);
            }

            if (pair.Key == NpcRole.Yun && GameBridge.YunCartBroken)
            {
                pair.Value.SayOwnLine();
            }
        }
    }

    public void Say(NpcRole role, string line)
    {
        if (actors.TryGetValue(role, out NpcActor actor))
        {
            actor.Say(line);
        }
    }

    internal void RaiseSpeech(Transform speaker, string line)
    {
        SpeechRequested?.Invoke(speaker, line);
    }

    internal void RaiseNpc(NpcRole role, GameObject actor)
    {
        NpcInteracted?.Invoke(role, actor);
    }

    internal bool TryKindle(Vector3 at)
    {
        if (Time.time < kindleReadyAt)
        {
            return false;
        }

        kindleReadyAt = Time.time + kindleCooldown;
        float scale = 1f + 0.25f * Mathf.Clamp(GameBridge.Bond("pim"), 0, 10);
        int hope = Mathf.RoundToInt(10f * scale);
        int cash = Mathf.RoundToInt(5f * scale);
        GameBridge.Reward(hope, cash);
        GameBridge.Notify($"Lamp lit. +{hope} Hope, +${cash}");

        CameraFlash?.Invoke(at);
        if (hud != null)
        {
            hud.ShowTransformFlash(Color.white, 0.25f);
        }

        return true;
    }

    private int dressed;

    internal GameObject CreatePerson(string personName, Vector3 localPosition, Color color, float size, string bodyId = null)
    {
        GameObject go = new GameObject(personName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPosition;

        if (size < 0.6f || (bodyId != null ? CrowdBody.Dress(go, bodyId, size) : CrowdBody.Dress(go, size, ++dressed)) == null)   // Wick is a flame, not a man.
        {
            // Stand-in until Lamplit > Set Up People has been run.
            Prims.Part(go.transform, "Capsule", new Vector3(0f, 0.75f, 0f) * size,
                new Vector3(0.6f, 0.75f, 0.45f) * size, color);
            Prims.Part(go.transform, "Sphere", new Vector3(0f, 1.68f, 0f) * size,
                Vector3.one * (0.4f * size), new Color(0.85f, 0.65f, 0.5f));
        }

        // Trigger only: findable by the scanner without blocking the player or cars.
        CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
        capsule.isTrigger = true;
        capsule.radius = 0.35f;
        capsule.height = 2f * size;
        capsule.center = new Vector3(0f, size, 0f);
        go.AddComponent<Rigidbody>().isKinematic = true;
        return go;
    }

    private static Color RoleColor(NpcRole role)
    {
        switch (role)
        {
            case NpcRole.Tara: return new Color(0.2f, 0.25f, 0.6f);
            case NpcRole.Ilse: return new Color(0.08f, 0.08f, 0.08f);
            case NpcRole.Adaeze: return new Color(0.75f, 0.15f, 0.1f);
            case NpcRole.Mina: return new Color(0.9f, 0.4f, 0.55f);
            case NpcRole.Wick: return new Color(1f, 0.62f, 0.26f);
            case NpcRole.Yun: return new Color(0.5f, 0.35f, 0.2f);
            case NpcRole.Cashier: return new Color(0.1f, 0.7f, 0.65f);
            default: return new Color(0.9f, 0.7f, 0.1f);
        }
    }
}

/// <summary>Walks back and forth, reacts to the being it sees, and carries an unlit lamp.</summary>
public sealed class CitizenWalker : MonoBehaviour, IInteractable
{
    private const float ReactRadius = 8f;

    private CitizenAndNPCSpawner spawner;
    private BillboardText bubble;
    private Vector3 from;
    private Vector3 to;
    private Vector3 target;
    private string seenForm = "Kian";
    private float speed;
    private float fleeUntil;
    private float nextReactAt;

    public Transform Transform => transform;

    public string PromptText => spawner == null ? string.Empty
        : spawner.KindleSecondsLeft > 0f
            ? $"Light their lamp (ready in {Mathf.CeilToInt(spawner.KindleSecondsLeft)}s)"
            : "Light their lamp";

    public void Initialise(CitizenAndNPCSpawner owner, Vector3 start, Vector3 end, float walkSpeed)
    {
        spawner = owner;
        from = start;
        to = end;
        target = Random.value < 0.5f ? from : to;
        speed = walkSpeed;
        bubble = Prims.Label(transform, new Vector3(0f, 2.2f, 0f), string.Empty, Color.white);
    }

    private bool resting, ground;
    private string doing = string.Empty;
    private float standUntil;

    /// <summary>He has given up: he sits or lies there.</summary>
    public bool Broken => resting && ground;
    public bool Standing => resting && !ground;

    /// <summary>He still walks, but only just.</summary>
    public bool Weary { get; private set; }

    public void MoveTo(Vector3 start, Vector3 end, Vector3 at, string walk = "Walk", float madeFor = 1.45f, float pace = 0f)
    {
        from = start;
        to = end;
        target = Random.value < 0.5f ? from : to;
        fleeUntil = 0f;
        resting = false;
        Weary = walk == "SadWalk";
        if (pace > 0f) speed = pace;
        transform.position = at;
        Face(target - at);
        if (!TryGetComponent(out CrowdBody body)) return;

        body.Settle(null);
        body.Gait(walk, madeFor);
    }

    /// <summary>He stays where he is and does one thing.</summary>
    public void Rest(string pose, Vector3 at, Quaternion facing, bool onTheGround)
    {
        resting = true;
        Weary = false;
        ground = onTheGround;
        doing = pose;
        standUntil = 0f;
        transform.SetPositionAndRotation(at, facing);
        if (TryGetComponent(out CrowdBody body)) body.Settle(pose, onTheGround);
    }

    /// <summary>Up from the ground, face to the light, and then back among people.</summary>
    public void Rise()
    {
        if (Weary)
        {
            // He was on his feet. His back straightens and he goes on, faster.
            Weary = false;
            speed = Random.Range(1.25f, 1.6f);
            if (TryGetComponent(out CrowdBody walks)) walks.Gait("HappyWalk", 1.45f);
            return;
        }

        ground = false;
        doing = "Bask";
        standUntil = 0f;
        if (TryGetComponent(out CrowdBody body)) body.Settle("Bask");
    }

    public void Interact(GameObject actor)
    {
        bool lit = spawner.TryKindle(transform.position);
        if (Broken)
        {
            if (lit)
            {
                // One small light, and for a while he can stand.
                standUntil = Time.time + 14f;
                if (TryGetComponent(out CrowdBody body)) body.Settle("Bask");
            }

            Say(lit ? "Oh. It's warm. I forgot it was warm." : "Leave me. Please.");
            return;
        }

        if (!resting) Face(actor.transform.position - transform.position);
        Say(lit ? "Oh. It's warm. I forgot it was warm." : "Not yet. Rest your hands.");
    }

    private void Update()
    {
        ActionPlayerController player = spawner.Player;
        float distance = player != null ? Vector3.Distance(player.transform.position, transform.position) : 999f;

        if (player != null && distance < ReactRadius && player.FormName != seenForm && Time.time >= nextReactAt)
        {
            seenForm = player.FormName;
            nextReactAt = Time.time + 5f;
            React(seenForm, player.transform.position);
        }

        if (resting)
        {
            if (standUntil > 0f && Time.time > standUntil)
            {
                standUntil = 0f;
                if (TryGetComponent(out CrowdBody body)) body.Settle(doing, ground);      // The warmth goes, and he with it.
            }

            return;
        }

        bool fleeing = Time.time < fleeUntil;
        if (!fleeing && distance < 2.2f)
        {
            Face(player.transform.position - transform.position);   // Stop so the lamp is easy to reach.
            return;
        }

        Face(target - transform.position);
        transform.position = Vector3.MoveTowards(transform.position, target, (fleeing ? Mathf.Max(2.8f, speed * 2.5f) : speed) * Time.deltaTime);
        if ((transform.position - target).sqrMagnitude < 0.04f)
        {
            target = (target - from).sqrMagnitude < 0.04f ? to : from;
        }
    }

    private void React(string form, Vector3 threat)
    {
        bool huge = form.Contains("Old Night") || form.Contains("Tollwarden") || form.Contains("Orrery");
        if (huge && !Broken)          // Who has given up does not run, either.
        {
            if (resting)
            {
                resting = false;
                from = transform.position;
                to = from + (from - threat).normalized * 14f;
                if (TryGetComponent(out CrowdBody body)) body.Settle(null);
            }

            fleeUntil = Time.time + 4f;
            target = (from - threat).sqrMagnitude > (to - threat).sqrMagnitude ? from : to;
        }

        Say(Pick(form, huge));
    }

    private string Pick(string form, bool huge)
    {
        string[] lines;
        CityDistrict district = CityMap.DistrictAt(transform.position);
        if (form == "Kian" && !DistrictLife.IsAlive(district))
        {
            lines = new[] { "The trees stopped first. Then the crows.", "I sleep all day and wake up tired.", "They took something. I can't say what. I just miss it." };
        }
        else if (form == "Kian" && district != CityDistrict.Core)
        {
            lines = new[] { "Listen. Birds!", "My tree has leaves again. You did that?", "I walked to work. I WALKED!" };
        }
        else if (form == "Kian")
        {
            lines = new[] { "That's the boy who weighs nothing.", "You fixed the lamp on my street!", "Is it true they talk to you?" };
        }
        else if (huge)
        {
            lines = new[] { "Oh, it blocks out the sky.", "RUN!", "Is that one on our side?" };
        }
        else if (form.Contains("Flicker"))
        {
            lines = new[] { "Careful with the soot!", "It's just a little flame. Hello!" };
        }
        else if (form.Contains("Kitewright"))
        {
            lines = new[] { "Black sails, and no ship.", "Mind the washing lines!" };
        }
        else if (form.Contains("Stillheron"))
        {
            lines = new[] { "My watch stopped.", "Don't move. It isn't moving." };
        }
        else if (form.StartsWith("Awakened "))
        {
            lines = new[] { "It's wide awake now.", "Even the Court would kneel to that." };
        }
        else
        {
            lines = new[] { "It's darker than the street.", "It helped my sister. Leave it be." };
        }

        return lines[Random.Range(0, lines.Length)];
    }

    private void Say(string line)
    {
        bubble.Show(line, 2.5f);
        if (TryGetComponent(out CrowdBody body)) body.Speak(2.5f);
        spawner.RaiseSpeech(transform, line);
    }

    private void Face(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(direction);
        }
    }
}

/// <summary>A story NPC. Game systems hook CitizenAndNPCSpawner.NpcInteracted.</summary>
public sealed class NpcActor : MonoBehaviour, IInteractable
{
    private CitizenAndNPCSpawner spawner;
    private BillboardText bubble;
    private NpcRole role;

    public NpcRole Role => role;
    public Transform Transform => transform;

    public string PromptText
    {
        get
        {
            // An empty prompt makes InteractableScanner skip the actor.
            if (CitizenAndNPCSpawner.IsContact(role))
            {
                return string.Empty;
            }

            return role == NpcRole.Wick ? "Warm your hands at Wick" : "Say hi to the cashier";
        }
    }

    public void Initialise(CitizenAndNPCSpawner owner, NpcRole npcRole)
    {
        spawner = owner;
        role = npcRole;
        bubble = Prims.Label(transform, new Vector3(0f, 3.35f, 0f), string.Empty, Color.white);
    }

    public void Say(string line)
    {
        bubble.Show(line, 3.5f);
        if (TryGetComponent(out CrowdBody body)) body.Speak(3.5f);
        spawner.RaiseSpeech(transform, line);
    }

    public void Face(Vector3 point)
    {
        Vector3 look = point - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(look);
        }
    }

    public void SayOwnLine()
    {
        Say(Line());
    }

    public void Interact(GameObject actor)
    {
        Face(actor.transform.position);
        SayOwnLine();
        spawner.RaiseNpc(role, actor);
    }

    private string Line()
    {
        switch (role)
        {
            case NpcRole.Tara: return "You look pale. Paler. Did you eat?";
            case NpcRole.Ilse: return "Sit still when I open you up and we stay friends.";
            case NpcRole.Adaeze: return "The scale says you weigh nothing. The scale is terrified of you.";
            case NpcRole.Mina: return "Wick likes you. He burned the last boy.";
            case NpcRole.Wick: return "Fff-tik. Tik!";
            case NpcRole.Cashier: return "Welcome to Cloud Cup. What'll it be?";
            case NpcRole.Pim: return "Wake a being at three landmarks and I can hear it on the radio!";   // Tracked by QuestAndStoryManager.
            default:
                return GameBridge.YunCartBroken
                    ? "My lanterns! Stay AWAY from my lanterns!"
                    : "Tea first. Saving the city second.";
        }
    }
}
