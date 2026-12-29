using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Put this on an empty GameObject to build the park strip (about 4 x 25 m along +Z).
/// It exists because Unity only lets you add a component whose name matches its file.
/// </summary>
public sealed class DestructibleAndActivities : MonoBehaviour
{
    private void Awake()
    {
        if (GetComponent<ParkActivities>() == null)
        {
            gameObject.AddComponent<ParkActivities>();
        }
    }
}

public enum PropKind { Crate, TrashCan, AppleCart }

/// <summary>Breakable prop on the Enemy layer, so existing attacks and car ramming can hit it.</summary>
public sealed class DestructibleProp : MonoBehaviour, IDamageable, IHealthBarSource
{
    private const float RespawnDelay = 30f;

    private readonly List<Renderer> renderers = new List<Renderer>();
    private BoxCollider box;
    private PropKind kind;
    private float maxHealth = 1f;
    private float health = 1f;
    private bool broken;

    public float HealthNormalized => broken ? 0f : health / maxHealth;
    public Vector3 HealthBarAnchor => transform.position + Vector3.up * 1.6f;

    public static DestructibleProp Create(PropKind propKind, Transform parent, Vector3 localPosition)
    {
        GameObject go = new GameObject(propKind.ToString());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        DestructibleProp prop = go.AddComponent<DestructibleProp>();
        prop.Build(propKind);
        return prop;
    }

    private void Build(PropKind propKind)
    {
        kind = propKind;
        int layer = LayerMask.NameToLayer("Enemy");
        if (layer >= 0)
        {
            gameObject.layer = layer;
        }

        box = gameObject.AddComponent<BoxCollider>();
        Color wood = new Color(0.34f, 0.22f, 0.11f);

        switch (kind)
        {
            case PropKind.Crate:
                maxHealth = 20f;
                box.size = Vector3.one * 0.9f;
                box.center = Vector3.up * 0.45f;
                BellwoodPrims.Part(transform, "Cube", box.center, box.size, wood);
                break;

            case PropKind.TrashCan:
                maxHealth = 12f;
                box.size = new Vector3(0.7f, 1f, 0.7f);
                box.center = Vector3.up * 0.5f;
                BellwoodPrims.Part(transform, "Cylinder", box.center, new Vector3(0.7f, 0.5f, 0.7f),
                    new Color(0.3f, 0.34f, 0.36f));
                break;

            default:
                maxHealth = 30f;
                box.size = new Vector3(1.8f, 1.2f, 1f);
                box.center = Vector3.up * 0.6f;
                BellwoodPrims.Part(transform, "Cube", new Vector3(0f, 0.65f, 0f),
                    new Vector3(1.8f, 0.4f, 1f), wood);
                for (int i = 0; i < 10; i++)
                {
                    Vector3 spot = new Vector3(-0.64f + i % 5 * 0.32f, 0.95f, i < 5 ? -0.2f : 0.2f);
                    BellwoodPrims.Part(transform, "Sphere", spot, Vector3.one * 0.25f,
                        new Color(0.8f, 0.05f, 0.05f));
                }

                foreach (float x in new[] { -0.65f, 0.65f })
                {
                    BellwoodPrims.Part(transform, "Sphere", new Vector3(x, 0.25f, 0f),
                        new Vector3(0.5f, 0.5f, 1.15f), new Color(0.05f, 0.05f, 0.05f));
                }

                break;
        }

        health = maxHealth;
        renderers.AddRange(GetComponentsInChildren<Renderer>());
    }

    public bool TakeDamage(DamageInfo info)
    {
        if (broken || info.Damage <= 0f)
        {
            return false;
        }

        health -= info.Damage;
        if (health <= 0f)
        {
            Break(info);
        }

        return true;
    }

    private void Break(DamageInfo info)
    {
        broken = true;
        SetIntact(false);
        SpawnDebris(info.Direction);

        // Only Ben (on foot or driving) gets blamed, not bosses or allies.
        bool byBen = info.Source != null && info.Source.GetComponentInParent<ActionPlayerController>() != null;
        if (kind == PropKind.AppleCart && byBen)
        {
            BellwoodBridge.BaumannApplesBroken = true;
            BellwoodBridge.ChangeBond("baumann", -20);
            BellwoodBridge.Notify("Baumann bond -20");
            CitizenAndNPCSpawner spawner = FindAnyObjectByType<CitizenAndNPCSpawner>();
            if (spawner != null)
            {
                spawner.Say(NpcRole.Baumann, "MY APPLES!!! TENNYSOOOON!");
            }

            CombatUtility.Shake(0.25f, 0.4f);
        }

        StartCoroutine(Restore());
    }

    private void SpawnDebris(Vector3 direction)
    {
        bool apples = kind == PropKind.AppleCart;
        Color color = apples ? new Color(0.8f, 0.05f, 0.05f) : new Color(0.34f, 0.22f, 0.11f);
        if (kind == PropKind.TrashCan)
        {
            color = new Color(0.3f, 0.34f, 0.36f);
        }

        for (int i = 0; i < (apples ? 14 : 6); i++)
        {
            GameObject piece = BellwoodPrims.Part(null, apples ? "Sphere" : "Cube",
                transform.position + Vector3.up * 0.7f + Random.insideUnitSphere * 0.4f,
                Vector3.one * (apples ? 0.22f : 0.25f), color);
            if (apples)
            {
                piece.AddComponent<SphereCollider>();
            }
            else
            {
                piece.AddComponent<BoxCollider>();
            }

            piece.AddComponent<Rigidbody>().linearVelocity =
                direction * 3f + Random.insideUnitSphere * 2f + Vector3.up * 3f;
            Destroy(piece, 4f);
        }
    }

    private IEnumerator Restore()
    {
        yield return new WaitForSeconds(RespawnDelay);
        while (Physics.CheckSphere(transform.position + Vector3.up * 0.6f, 1f, LayerMask.GetMask("Player"),
                   QueryTriggerInteraction.Ignore))
        {
            yield return new WaitForSeconds(1f);
        }

        health = maxHealth;
        broken = false;
        SetIntact(true);
    }

    private void SetIntact(bool intact)
    {
        box.enabled = intact;
        foreach (Renderer item in renderers)
        {
            item.enabled = intact;
        }
    }
}

/// <summary>A prompt and an action, for simple park interactions.</summary>
public sealed class ActivitySpot : MonoBehaviour, IInteractable
{
    private Func<string> prompt;
    private Action<GameObject> use;

    public string PromptText => prompt != null ? prompt() : string.Empty;
    public Transform Transform => transform;

    public void Initialise(Func<string> promptText, Action<GameObject> action)
    {
        prompt = promptText;
        use = action;
    }

    public void Interact(GameObject actor)
    {
        use?.Invoke(actor);
    }
}

/// <summary>Fountain wishes, basketball, soccer and bench rest. Jimmy's photos live in QuestAndStoryManager.</summary>
public sealed class ParkActivities : MonoBehaviour
{
    public event Action<int> BasketScored;           // total baskets

    private ActionPlayerController player;
    private UltimatrixFormManager forms;
    private MinimalUltimatrixHUD hud;
    private PhysicsMaterial bouncy;
    private Transform rim;
    private float nextShot;
    private float nextRest;
    private int baskets;

    private void Start()
    {
        player = FindAnyObjectByType<ActionPlayerController>();
        forms = FindAnyObjectByType<UltimatrixFormManager>();
        hud = FindAnyObjectByType<MinimalUltimatrixHUD>();

        bouncy = new PhysicsMaterial("ParkBall")
        {
            bounciness = 0.65f,
            bounceCombine = PhysicsMaterialCombine.Maximum
        };

        BuildFountain(Vector3.zero);
        BuildBench(new Vector3(0f, 0f, 4.5f));
        BuildHoop(new Vector3(0f, 0f, 8f), new Vector3(0f, 2.6f, 13f));
        BuildSoccerBall(new Vector3(0f, 0.25f, 16.5f));
        DestructibleProp.Create(PropKind.TrashCan, transform, new Vector3(1.4f, 0f, 2.5f));
        DestructibleProp.Create(PropKind.Crate, transform, new Vector3(-0.9f, 0f, 19f));
        DestructibleProp.Create(PropKind.Crate, transform, new Vector3(0.2f, 0f, 19.2f));
        DestructibleProp.Create(PropKind.AppleCart, transform, new Vector3(0f, 0f, 22f));
    }

    private void OnDestroy()
    {
        Destroy(bouncy);
    }

    // ---------------------------------------------------------------- Construction

    private Transform Spot(string spotName, Vector3 position, Vector3 size, Func<string> prompt,
        Action<GameObject> action)
    {
        GameObject go = new GameObject(spotName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = position;
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = size;
        box.center = Vector3.up * (size.y * 0.5f);
        go.AddComponent<ActivitySpot>().Initialise(prompt, action);
        return go.transform;
    }

    private void Solid(string mesh, Vector3 position, Vector3 scale, Vector3 colliderSize, Color color)
    {
        BellwoodPrims.Part(transform, mesh, position, scale, color);
        GameObject go = new GameObject("Blocker");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = position;
        go.AddComponent<BoxCollider>().size = colliderSize;
    }

    private Transform BuildFountain(Vector3 at)
    {
        Color stone = new Color(0.55f, 0.55f, 0.58f);
        Solid("Cylinder", at + Vector3.up * 0.25f, new Vector3(2.2f, 0.25f, 2.2f),
            new Vector3(1.9f, 0.5f, 1.9f), stone);
        BellwoodPrims.Part(transform, "Cylinder", at + Vector3.up * 0.52f, new Vector3(1.9f, 0.02f, 1.9f),
            new Color(0.15f, 0.55f, 0.9f), 0.5f);
        Solid("Cylinder", at + Vector3.up * 0.9f, new Vector3(0.3f, 0.45f, 0.3f),
            new Vector3(0.3f, 0.9f, 0.3f), stone);
        return Spot("Fountain", at, new Vector3(2.6f, 1.4f, 2.6f), () => "Make a wish ($2)", Wish);
    }

    private void BuildBench(Vector3 at)
    {
        Color wood = new Color(0.34f, 0.22f, 0.11f);
        Solid("Cube", at + new Vector3(-0.9f, 0.3f, 0f), new Vector3(0.6f, 0.6f, 2f),
            new Vector3(0.6f, 0.6f, 2f), wood);
        BellwoodPrims.Part(transform, "Cube", at + new Vector3(-1.2f, 0.85f, 0f), new Vector3(0.12f, 0.6f, 2f), wood);
        Spot("Bench", at + Vector3.right * -0.6f, new Vector3(1.4f, 1.2f, 2f), () => "Rest (+2 hours)", Rest);
    }

    private void BuildHoop(Vector3 shootingSpot, Vector3 rimPosition)
    {
        Color metal = new Color(0.25f, 0.27f, 0.3f);
        Color orange = new Color(1f, 0.4f, 0.05f);
        Solid("Cube", new Vector3(rimPosition.x, 1.5f, rimPosition.z + 0.55f), new Vector3(0.15f, 3f, 0.15f),
            new Vector3(0.15f, 3f, 0.15f), metal);
        Solid("Cube", rimPosition + new Vector3(0f, 0.35f, 0.38f), new Vector3(1.4f, 0.9f, 0.08f),
            new Vector3(1.4f, 0.9f, 0.08f), Color.white);

        for (int i = 0; i < 16; i++)
        {
            float angle = i * Mathf.PI / 8f;
            BellwoodPrims.Part(transform, "Sphere",
                rimPosition + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.27f,
                Vector3.one * 0.07f, orange);
        }

        rim = new GameObject("Rim").transform;
        rim.SetParent(transform, false);
        rim.localPosition = rimPosition;

        BellwoodPrims.Part(transform, "Cylinder", shootingSpot + Vector3.up * 0.02f,
            new Vector3(1f, 0.01f, 1f), orange);
        Spot("ShootingSpot", shootingSpot, new Vector3(1.2f, 1.2f, 1.2f), () => "Shoot hoops", Shoot);
    }

    private void BuildSoccerBall(Vector3 at)
    {
        GameObject go = new GameObject("SoccerBall");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = at;
        BellwoodPrims.Part(go.transform, "Sphere", Vector3.zero, Vector3.one * 0.44f, Color.white);
        BellwoodPrims.Part(go.transform, "Cube", new Vector3(0f, 0f, 0.2f), Vector3.one * 0.12f, Color.black);

        SphereCollider sphere = go.AddComponent<SphereCollider>();
        sphere.radius = 0.22f;
        sphere.sharedMaterial = bouncy;

        Rigidbody body = go.AddComponent<Rigidbody>();
        body.mass = 0.45f;
        body.linearDamping = 0.4f;
        body.angularDamping = 0.6f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        go.AddComponent<SoccerBall>().Initialise(player);
    }

    // ---------------------------------------------------------------- Activities

    private void Wish(GameObject actor)
    {
        if (!BellwoodBridge.TrySpendCash(2))
        {
            BellwoodBridge.Notify("You need $2 to make a wish");
            return;
        }

        float roll = Random.value;
        if (roll < 0.45f)
        {
            BellwoodBridge.Notify("Splash. Nothing happens... yet.");
        }
        else if (roll < 0.65f)
        {
            if (player != null)
            {
                player.Heal(35f);
            }

            BellwoodBridge.Notify("Wish: you feel better");
        }
        else if (roll < 0.8f)
        {
            BellwoodBridge.Reward(0, 8);
            BellwoodBridge.Notify("Wish: you found $8!");
        }
        else if (roll < 0.92f)
        {
            if (forms != null)
            {
                forms.AddEnergy(50f);
            }

            BellwoodBridge.Notify("Wish: the Ultimatrix hums");
        }
        else if (roll < 0.99f)
        {
            BellwoodBridge.Reward(15, 0);
            BellwoodBridge.Notify("Wish: +15 Fame");
        }
        else
        {
            BellwoodBridge.Reward(50, 25);
            BellwoodBridge.Notify("JACKPOT WISH! +50 Fame, +$25");
        }
    }

    private void Rest(GameObject actor)
    {
        if (Time.time < nextRest)
        {
            BellwoodBridge.Notify("You're already rested");
            return;
        }

        nextRest = Time.time + 10f;
        BellwoodClock.Advance(2f);
        if (player != null)
        {
            player.Heal(10000f);   // Clamped to max by the controller.
        }

        if (forms != null)
        {
            forms.AddEnergy(10000f);
        }

        if (hud != null)
        {
            hud.ShowTransformFlash(Color.black, 1.2f);
        }

        BellwoodBridge.Notify($"Rested. It's now {Mathf.FloorToInt(BellwoodClock.Hour):00}:00");
    }

    private void Shoot(GameObject actor)
    {
        if (Time.time < nextShot || rim == null)
        {
            return;
        }

        nextShot = Time.time + 1.5f;
        Vector3 toRim = rim.position - actor.transform.position;
        toRim.y = 0f;
        Vector3 start = actor.transform.position + Vector3.up * 1.8f + toRim.normalized * 0.6f;
        float spread = 0.1f + 0.05f * toRim.magnitude;   // Further away, less accurate.
        Vector2 miss = Random.insideUnitCircle * spread;
        Vector3 target = rim.position + new Vector3(miss.x, 0f, miss.y);

        const float flight = 1.05f;
        // The extra time step cancels the drop added by the physics integrator.
        Vector3 velocity = (target - start) / flight - Physics.gravity * (0.5f * (flight + Time.fixedDeltaTime));

        GameObject ball = new GameObject("Basketball");
        ball.transform.position = start;
        BellwoodPrims.Part(ball.transform, "Sphere", Vector3.zero, Vector3.one * 0.26f,
            new Color(0.85f, 0.35f, 0.05f));
        SphereCollider sphere = ball.AddComponent<SphereCollider>();
        sphere.radius = 0.13f;
        sphere.sharedMaterial = bouncy;
        if (actor.TryGetComponent(out CharacterController body))
        {
            Physics.IgnoreCollision(sphere, body);
        }

        Rigidbody rigid = ball.AddComponent<Rigidbody>();
        rigid.mass = 0.6f;
        rigid.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rigid.linearVelocity = velocity;
        ball.AddComponent<BasketballShot>().Initialise(this, rim.position);
        Destroy(ball, 5f);
    }

    internal void Score()
    {
        baskets++;
        BellwoodBridge.Reward(5, 0);
        BellwoodBridge.Notify($"SWISH! Baskets: {baskets} (+5 Fame)");
        BasketScored?.Invoke(baskets);
    }
}

/// <summary>Counts a basket when the ball drops through the rim.</summary>
public sealed class BasketballShot : MonoBehaviour
{
    private ParkActivities park;
    private Rigidbody body;
    private Vector3 rim;
    private Vector3 previous;
    private bool scored;

    public void Initialise(ParkActivities owner, Vector3 rimPosition)
    {
        park = owner;
        rim = rimPosition;
        body = GetComponent<Rigidbody>();
        previous = body.position;
    }

    private void FixedUpdate()
    {
        Vector3 now = body.position;
        if (!scored && previous.y > rim.y && now.y <= rim.y)
        {
            Vector3 crossing = Vector3.Lerp(previous, now, (previous.y - rim.y) / (previous.y - now.y));
            if (Vector2.Distance(new Vector2(crossing.x, crossing.z), new Vector2(rim.x, rim.z)) < 0.25f)
            {
                scored = true;
                park.Score();
            }
        }

        previous = now;
    }
}

/// <summary>Dribbles when walked into, kicks hard with the interact key, returns home if lost.</summary>
public sealed class SoccerBall : MonoBehaviour, IInteractable
{
    private ActionPlayerController player;
    private Rigidbody body;
    private Vector3 home;
    private Vector3 lastPlayerPosition;

    public string PromptText => "Kick ball";
    public Transform Transform => transform;

    public void Initialise(ActionPlayerController target)
    {
        player = target;
        body = GetComponent<Rigidbody>();
        home = transform.position;
    }

    public void Interact(GameObject actor)
    {
        Camera view = Camera.main;
        Vector3 aim = view != null ? view.transform.forward : actor.transform.forward;
        aim.y = 0f;
        body.linearVelocity = aim.normalized * 13f + Vector3.up * 4f;
    }

    private void FixedUpdate()
    {
        if (body.position.y < home.y - 5f || (body.position - home).sqrMagnitude > 900f)
        {
            body.position = home;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        if (player == null || !player.enabled)
        {
            return;
        }

        Vector3 now = player.transform.position;
        Vector3 moved = (now - lastPlayerPosition) / Time.fixedDeltaTime;
        lastPlayerPosition = now;
        moved.y = 0f;

        Vector3 offset = body.position - now;
        float height = offset.y;
        offset.y = 0f;
        float speed = moved.magnitude;

        // The upper bound ignores the jump in position after a respawn.
        if (speed > 1f && speed < 30f && height < 1f && offset.magnitude < 0.75f &&
            Vector3.Dot(moved, offset) > 0f)
        {
            body.linearVelocity = offset.normalized * (speed * 1.2f) + Vector3.up * 0.5f;
        }
    }
}
