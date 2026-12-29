using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public enum NpcRole { Gwen, Kevin, Max, Julie, Ship, Baumann, Cashier, Jimmy }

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
    [SerializeField] private int citizenCount = 14;
    [SerializeField] private Walkway[] walkways =
    {
        new Walkway(new Vector3(8.4f, 0.15f, -60f), new Vector3(8.4f, 0.15f, 60f)),
        new Walkway(new Vector3(-8.4f, 0.15f, 2f), new Vector3(-8.4f, 0.15f, 60f))
    };

    [Header("Story NPCs")]
    // Contacts stand just behind their BellwoodWorldUI markers, so each person appears once.
    [SerializeField] private Placement[] npcs =
    {
        new Placement(NpcRole.Gwen, 9.4f, -44f),
        new Placement(NpcRole.Kevin, -9.4f, -46f),
        new Placement(NpcRole.Max, 9.4f, -14f),
        new Placement(NpcRole.Julie, -9.4f, 4f),
        new Placement(NpcRole.Ship, -9.4f, 5.4f),
        new Placement(NpcRole.Cashier, 10.6f, -35f),
        new Placement(NpcRole.Baumann, -9.4f, 22f),
        new Placement(NpcRole.Jimmy, 9.4f, 40f)
    };

    [Header("Fan selfie")]
    [SerializeField] private float selfieCooldown = 25f;

    public event Action<Transform, string> SpeechRequested;
    public event Action<NpcRole, GameObject> NpcInteracted;
    public event Action<Vector3> CameraFlash;

    public ActionPlayerController Player { get; private set; }
    public UltimatrixFormManager Forms { get; private set; }
    public float SelfieSecondsLeft => Mathf.Max(0f, selfieReadyAt - Time.time);

    private readonly Dictionary<NpcRole, NpcActor> actors = new Dictionary<NpcRole, NpcActor>();
    private MinimalUltimatrixHUD hud;
    private float selfieReadyAt;
    private RelationshipSystem bonds;

    /// <summary>These talk through BellwoodWorldUI ([F] talk, [H] gift), which also draws their names.</summary>
    internal static bool IsContact(NpcRole role)
    {
        return role != NpcRole.Ship && role != NpcRole.Cashier;
    }

    private void Start()
    {
        Player = FindAnyObjectByType<ActionPlayerController>();
        Forms = FindAnyObjectByType<UltimatrixFormManager>();
        hud = FindAnyObjectByType<MinimalUltimatrixHUD>();

        for (int i = 0; i < citizenCount && walkways.Length > 0; i++)
        {
            Walkway way = walkways[i % walkways.Length];
            Color shirt = Color.HSVToRGB(Random.value, 0.55f, 0.75f);
            GameObject go = CreatePerson("Citizen", Vector3.Lerp(way.From, way.To, Random.value), shirt,
                Random.Range(0.9f, 1.05f));
            go.AddComponent<CitizenWalker>().Initialise(this, transform.TransformPoint(way.From),
                transform.TransformPoint(way.To), Random.Range(1f, 1.8f));
        }

        foreach (Placement placement in npcs)
        {
            float size = placement.Role == NpcRole.Ship ? 0.5f : placement.Role == NpcRole.Jimmy ? 0.7f : 1f;
            GameObject go = CreatePerson(placement.Role.ToString(), placement.Position,
                RoleColor(placement.Role), size);
            if (!IsContact(placement.Role))
            {
                BellwoodPrims.Label(go.transform, new Vector3(0f, 2f * size + 0.1f, 0f), placement.Role.ToString(),
                    new Color(1f, 0.85f, 0.3f));
            }

            NpcActor actor = go.AddComponent<NpcActor>();
            actor.Initialise(this, placement.Role);
            actors[placement.Role] = actor;
        }

        // Survivalist NPCs (Slayver "Survivalist character" pack): four outfit variants keeping watch on the sidewalks.
        SpawnSurvivalist("Survivalist A", "npc_survivalist_a", new Vector3(10.9f, 0.15f, -22f), -90f, "Scout");
        SpawnSurvivalist("Survivalist B", "npc_survivalist_b", new Vector3(-10.9f, 0.15f, -30f), 90f, "Armored");
        SpawnSurvivalist("Survivalist C", "npc_survivalist_c", new Vector3(10.9f, 0.15f, 14f), -90f, "Ranger");
        SpawnSurvivalist("Survivalist D", "npc_survivalist_d", new Vector3(-10.9f, 0.15f, 32f), 90f, "Heavy");

        bonds = FindAnyObjectByType<RelationshipSystem>();
        if (bonds != null)
        {
            bonds.Chatted += OnChatted;
        }
    }

    private void SpawnSurvivalist(string personName, string modelId, Vector3 localPosition, float facingY, string role)
    {
        GameObject model = CharacterArtLibrary.CreateInstance(modelId);
        if (model == null) return;

        GameObject go = new GameObject(personName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.Euler(0f, facingY, 0f);
        model.transform.SetParent(go.transform, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        BellwoodPrims.Label(go.transform, new Vector3(0f, 2.08f, 0f), "Survivalist " + role, new Color(1f, 0.85f, 0.3f));

        // Trigger only: findable by the scanner without blocking the player or cars.
        CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
        capsule.isTrigger = true;
        capsule.radius = 0.35f;
        capsule.height = 2f;
        capsule.center = new Vector3(0f, 1f, 0f);
        go.AddComponent<Rigidbody>().isKinematic = true;
    }

    private void OnDestroy()
    {
        if (bonds != null)
        {
            bonds.Chatted -= OnChatted;
        }
    }

    /// <summary>The body turns to Ben, and an unfriendly Baumann says so.</summary>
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

            // Relationship points clamp at 0..500, so use the one-shot apple-cart flag instead of bond.
            if (pair.Key == NpcRole.Baumann && BellwoodBridge.BaumannApplesBroken)
            {
                pair.Value.SayOwnLine();   // NpcActor.Line() consumes and clears the flag.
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

    internal bool TrySelfie(Vector3 at)
    {
        if (Time.time < selfieReadyAt)
        {
            return false;
        }

        selfieReadyAt = Time.time + selfieCooldown;
        float scale = 1f + 0.25f * Mathf.Clamp(BellwoodBridge.Bond("jimmy"), 0, 10);
        int fame = Mathf.RoundToInt(10f * scale);
        int cash = Mathf.RoundToInt(5f * scale);
        BellwoodBridge.Reward(fame, cash);
        BellwoodBridge.Notify($"Fan selfie! +{fame} Fame, +${cash}");

        CameraFlash?.Invoke(at);
        if (hud != null)
        {
            hud.ShowTransformFlash(Color.white, 0.25f);
        }

        return true;
    }

    private GameObject CreatePerson(string personName, Vector3 localPosition, Color color, float size)
    {
        GameObject go = new GameObject(personName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPosition;

        // Art-overhaul NPC model; the two placeholders stay as fallback when a model is missing.
        GameObject model = CharacterArtLibrary.AttachNpcModel(go.transform, personName, color, size);
        if (model == null)
        {
            BellwoodPrims.Part(go.transform, "Capsule", new Vector3(0f, 0.75f, 0f) * size,
                new Vector3(0.6f, 0.75f, 0.45f) * size, color);
            BellwoodPrims.Part(go.transform, "Sphere", new Vector3(0f, 1.68f, 0f) * size,
                Vector3.one * (0.4f * size), new Color(0.85f, 0.65f, 0.5f));
        }
        else if (string.Equals(personName, "Ship", StringComparison.OrdinalIgnoreCase))
        {
            // Ship is a hovering Galvanic Mechamorph: add a soft hover bob + sway to the model only.
            ArtIdleMotion hover = model.AddComponent<ArtIdleMotion>();
            hover.bobAmplitude = 0.065f;
            hover.bobFrequency = 0.5f;
            hover.swayDegrees = 4.5f;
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
            case NpcRole.Gwen: return new Color(0.2f, 0.25f, 0.6f);
            case NpcRole.Kevin: return new Color(0.08f, 0.08f, 0.08f);
            case NpcRole.Max: return new Color(0.75f, 0.15f, 0.1f);
            case NpcRole.Julie: return new Color(0.9f, 0.4f, 0.55f);
            case NpcRole.Ship: return new Color(0.1f, 0.9f, 0.3f);
            case NpcRole.Baumann: return new Color(0.5f, 0.35f, 0.2f);
            case NpcRole.Cashier: return new Color(0.1f, 0.7f, 0.65f);
            default: return new Color(0.9f, 0.7f, 0.1f);
        }
    }
}

/// <summary>Walks back and forth, reacts to Ben's form and offers fan selfies.</summary>
public sealed class CitizenWalker : MonoBehaviour, IInteractable
{
    private const float ReactRadius = 8f;

    private CitizenAndNPCSpawner spawner;
    private BillboardText bubble;
    private Vector3 from;
    private Vector3 to;
    private Vector3 target;
    private string seenForm = "Ben";
    private float speed;
    private float fleeUntil;
    private float nextReactAt;

    public Transform Transform => transform;

    public string PromptText => spawner == null ? string.Empty
        : spawner.SelfieSecondsLeft > 0f
            ? $"Fan selfie (ready in {Mathf.CeilToInt(spawner.SelfieSecondsLeft)}s)"
            : "Fan selfie";

    public void Initialise(CitizenAndNPCSpawner owner, Vector3 start, Vector3 end, float walkSpeed)
    {
        spawner = owner;
        from = start;
        to = end;
        target = Random.value < 0.5f ? from : to;
        speed = walkSpeed;
        bubble = BellwoodPrims.Label(transform, new Vector3(0f, 2.2f, 0f), string.Empty, Color.white);
    }

    public void Interact(GameObject actor)
    {
        Face(actor.transform.position - transform.position);
        Say(spawner.TrySelfie(transform.position) ? "CHEESE! This is SO going online!" : "Phone's still saving!");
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
            Face(player.transform.position - transform.position);   // Stop so a selfie is easy.
            return;
        }

        Face(target - transform.position);
        transform.position = Vector3.MoveTowards(transform.position, target,
            speed * (fleeing ? 2.5f : 1f) * Time.deltaTime);
        if ((transform.position - target).sqrMagnitude < 0.04f)
        {
            target = (target - from).sqrMagnitude < 0.04f ? to : from;
        }
    }

    private void React(string form, Vector3 threat)
    {
        bool huge = form.Contains("Way Big") || form.Contains("Humungousaur") || form.Contains("Rath");
        if (huge)
        {
            fleeUntil = Time.time + 4f;
            target = (from - threat).sqrMagnitude > (to - threat).sqrMagnitude ? from : to;
        }

        Say(Pick(form, huge));
    }

    private static string Pick(string form, bool huge)
    {
        string[] lines;
        if (form == "Ben")
        {
            lines = new[] { "Hey, that's Ben Tennyson!", "Saw you on the news!", "Can I see the watch?" };
        }
        else if (huge)
        {
            lines = new[] { "Watch where you step!", "RUN!", "My car is parked there!" };
        }
        else if (form.Contains("Heatblast") || form.Contains("Swampfire"))
        {
            lines = new[] { "Is it hot out here?", "Careful with the fire!" };
        }
        else if (form.Contains("Big Chill"))
        {
            lines = new[] { "Brr! Who turned on the AC?", "It's... a giant moth?" };
        }
        else if (form.Contains("XLR8"))
        {
            lines = new[] { "Slow down, speedster!", "Did you see that blur?" };
        }
        else if (form.StartsWith("Ultimate "))
        {
            lines = new[] { "Whoa, the ULTIMATE version!", "He got an upgrade!" };
        }
        else
        {
            lines = new[] { "No way, a real alien!", "It's one of Ben's heroes!" };
        }

        return lines[Random.Range(0, lines.Length)];
    }

    private void Say(string line)
    {
        bubble.Show(line, 2.5f);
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

            return role == NpcRole.Ship ? "Pet Ship" : "Say hi to the cashier";
        }
    }

    public void Initialise(CitizenAndNPCSpawner owner, NpcRole npcRole)
    {
        spawner = owner;
        role = npcRole;
        bubble = BellwoodPrims.Label(transform, new Vector3(0f, 3.35f, 0f), string.Empty, Color.white);
    }

    public void Say(string line)
    {
        bubble.Show(line, 3.5f);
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
            case NpcRole.Gwen: return "Try not to transform in the middle of traffic, dweeb.";
            case NpcRole.Kevin: return "Scratch the paint and you're walking.";
            case NpcRole.Max: return "Stay sharp, Ben. Plumbers are picking up odd readings.";
            case NpcRole.Julie: return "You're still coming to my match, right?";
            case NpcRole.Ship: return "Ship! Ship ship!";
            case NpcRole.Cashier: return "Welcome to Mr. Smoothy. What'll it be?";
            case NpcRole.Jimmy: return "Get me alien shots at three landmarks!";   // Tracked by QuestAndStoryManager.
            default:
                if (BellwoodBridge.BaumannApplesBroken)
                {
                    BellwoodBridge.BaumannApplesBroken = false;   // Yells once per broken cart.
                    return "MY APPLES!!! TENNYSOOOON! Stay AWAY from my cart!";
                }

                return "Fresh apples! Look, don't smash.";
        }
    }
}
