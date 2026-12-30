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
    [SerializeField] private int citizenCount = 12;
    [Tooltip("In a street the Court still holds. The few who must go out keep to the lamps.")]
    [SerializeField] private int citizensInTheDark = 2;
    [SerializeField] private int citizensOnTheLastStreet = 5;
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
        }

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

    /// <summary>The crowd follows the player across the city, always arriving out of sight.</summary>
    private void Update()
    {
        if (Player == null || Time.time < nextStream) return;

        nextStream = Time.time + 0.25f;
        Vector3 centre = Player.transform.position;
        CityDistrict district = CityMap.DistrictAt(centre);
        int wanted = district == CityDistrict.Core ? citizensOnTheLastStreet : DistrictLife.IsAlive(district) ? citizenCount : citizensInTheDark;
        for (int i = 0; i < walkers.Count; i++)
        {
            CitizenWalker walker = walkers[i];
            bool present = walker.gameObject.activeSelf;
            if (i >= wanted)
            {
                if (present && (walker.transform.position - centre).sqrMagnitude > 1600f) walker.gameObject.SetActive(false);
                continue;
            }

            if (!present)
            {
                walker.gameObject.SetActive(true);
                walker.transform.position = centre + Vector3.up * 500f;     // Far away: the next lines find it a pavement.
            }

            if ((walker.transform.position - centre).sqrMagnitude < citizenRadius * citizenRadius * 1.3f) continue;

            if (CityMap.TryFindSidewalk(centre, 30f, citizenRadius, out Vector3 from, out Vector3 to))
            {
                Vector3 spot = Vector3.Lerp(from, to, Random.value);
                if ((spot - centre).sqrMagnitude > 1200f) walker.MoveTo(from, to, spot);
            }

            return;   // One per tick keeps the cost flat.
        }
    }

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

    private GameObject CreatePerson(string personName, Vector3 localPosition, Color color, float size)
    {
        GameObject go = new GameObject(personName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPosition;

        if (size < 0.6f || CrowdBody.Dress(go, size, ++dressed) == null)   // Wick is a flame, not a man.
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
            case NpcRole.Wick: return new Color(0.1f, 0.9f, 0.3f);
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

    public void MoveTo(Vector3 start, Vector3 end, Vector3 at)
    {
        from = start;
        to = end;
        target = Random.value < 0.5f ? from : to;
        fleeUntil = 0f;
        transform.position = at;
    }

    public void Interact(GameObject actor)
    {
        Face(actor.transform.position - transform.position);
        Say(spawner.TryKindle(transform.position) ? "Oh. It's warm. I forgot it was warm." : "Not yet. Rest your hands.");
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

        bool fleeing = Time.time < fleeUntil;
        if (!fleeing && distance < 2.2f)
        {
            Face(player.transform.position - transform.position);   // Stop so the lamp is easy to reach.
            return;
        }

        Face(target - transform.position);
        transform.position = Vector3.MoveTowards(transform.position, target,
            speed * (fleeing ? 2.5f : DistrictLife.IsAlive(CityMap.DistrictAt(transform.position)) ? 1f : 0.55f) * Time.deltaTime);
        if ((transform.position - target).sqrMagnitude < 0.04f)
        {
            target = (target - from).sqrMagnitude < 0.04f ? to : from;
        }
    }

    private void React(string form, Vector3 threat)
    {
        bool huge = form.Contains("Old Night") || form.Contains("Tollwarden") || form.Contains("Orrery");
        if (huge)
        {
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
