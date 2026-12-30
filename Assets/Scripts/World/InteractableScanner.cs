using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>Anything the player can use. Needs a collider (trigger or solid) to be found.</summary>
public interface IInteractable
{
    string PromptText { get; }
    void Interact(GameObject actor);
    Transform Transform { get; }
}

/// <summary>
/// Finds the best interactable near the player and triggers it. Put it on the Player.
/// Also advances the shared CityClock when no AtmosphereAndWeather is driving it.
/// </summary>
[DefaultExecutionOrder(150)]
[DisallowMultipleComponent]
public sealed class InteractableScanner : MonoBehaviour
{
    [SerializeField] private ActionPlayerController player;
    [SerializeField] private GuestManager formManager;

    [Header("Scan")]
    [SerializeField] private Key interactKey = Key.F;
    [SerializeField] private float radius = 2.6f;
    [SerializeField] private float facingWeight = 1.5f;
    [SerializeField] private LayerMask scanMask = ~0;
    [SerializeField] private LayerMask wallMask = 1;

    [Header("Misc")]
    [Tooltip("Draws prompts and messages with IMGUI. WorldUI and FullMenusUI show them by default.")]
    [SerializeField] private bool drawFallbackHud = false;
    [SerializeField] private float dayLengthMinutes = 24f;

    public event Action<string> PromptChanged;
    public IInteractable Current { get; private set; }

    private readonly Collider[] found = new Collider[64];
    private IInteractable pinned;
    private string prompt = string.Empty;
    private string message = string.Empty;
    private float messageUntil;
    private Camera view;
    private WorldUI worldUI;

    /// <summary>Forces one target (e.g. the car being driven), even while input is blocked.</summary>
    public void Pin(IInteractable target)
    {
        pinned = target;
    }

    public void Unpin(IInteractable target)
    {
        if (pinned == target)
        {
            pinned = null;
        }
    }

    private void Awake()
    {
        if (player == null)
        {
            player = GetComponent<ActionPlayerController>();
        }

        if (player == null)
        {
            player = FindAnyObjectByType<ActionPlayerController>();
        }

        if (formManager == null && player != null)
        {
            formManager = player.GetComponent<GuestManager>();
        }

        if (drawFallbackHud) gameObject.AddComponent<PlainPrompt>().Scanner = this;
    }

    private void OnEnable()
    {
        GameBridge.Message += ShowMessage;
    }

    private void OnDisable()
    {
        GameBridge.Message -= ShowMessage;
        Current = null;
        SetPrompt(string.Empty);
    }

    private void Update()
    {
        if (!CityClock.DrivenExternally)
        {
            CityClock.Advance(Time.deltaTime * 24f / (Mathf.Max(1f, dayLengthMinutes) * 60f));
        }

        if (pinned is UnityEngine.Object unityObject && unityObject == null)
        {
            pinned = null;
        }

        Current = CanInteract() ? pinned ?? FindBest() : null;
        SetPrompt(Current != null ? "[" + interactKey + "] " + Current.PromptText : string.Empty);

        Keyboard keys = Keyboard.current;
        if (Current != null && keys != null && interactKey != Key.None && keys[interactKey].wasPressedThisFrame &&
            !WorldUiTakesInteract())
        {
            Current.Interact(player.gameObject);
        }
    }

    /// <summary>
    /// WorldUI handles contacts, shops and the arcade with the same F key. When its nearby spot
    /// is active, this scanner stays quiet so a single press never fires both systems.
    /// </summary>
    private bool WorldUiTakesInteract()
    {
        if (interactKey != Key.F) return false;
        if (worldUI == null) worldUI = FindAnyObjectByType<WorldUI>();
        return worldUI != null && worldUI.HasNearbySpot;
    }

    private bool CanInteract()
    {
        // CapturesInput also covers the frame the dial closes, so F never confirms AND interacts.
        return player != null && !player.IsDead && Time.timeScale > 0f &&
               (formManager == null || !formManager.CapturesInput) &&
               (pinned != null || !player.InputBlocked);
    }

    private IInteractable FindBest()
    {
        if (view == null)
        {
            view = Camera.main;
        }

        Vector3 origin = player.transform.position + Vector3.up;
        Vector3 facing = player.transform.forward;
        if (view != null)
        {
            facing += view.transform.forward * 2f;
        }

        facing.y = 0f;
        facing.Normalize();

        IInteractable best = null;
        float bestScore = float.MinValue;
        int count = Physics.OverlapSphereNonAlloc(origin, radius, found, scanMask, QueryTriggerInteraction.Collide);

        for (int i = 0; i < count; i++)
        {
            Collider other = found[i];
            IInteractable candidate = other.GetComponentInParent<IInteractable>();
            if (candidate == null || (candidate is Behaviour behaviour && !behaviour.isActiveAndEnabled) ||
                string.IsNullOrEmpty(candidate.PromptText))
            {
                continue;
            }

            Vector3 toTarget = other.bounds.center - origin;
            toTarget.y = 0f;
            Vector3 nearest = other.ClosestPointOnBounds(origin);
            float distance = Vector3.Distance(origin, nearest);
            float facingDot = toTarget.sqrMagnitude > 0.01f ? Vector3.Dot(facing, toTarget.normalized) : 1f;
            if (facingDot < -0.5f && distance > 1f)
            {
                continue;
            }

            float score = facingDot * facingWeight - distance / radius;
            if (score <= bestScore)
            {
                continue;
            }

            if (Physics.Linecast(origin, nearest, out RaycastHit hit, wallMask,
                    QueryTriggerInteraction.Ignore) &&
                !hit.transform.IsChildOf(player.transform) &&
                hit.collider.GetComponentInParent<IInteractable>() != candidate)
            {
                continue;
            }

            best = candidate;
            bestScore = score;
        }

        return best;
    }

    internal void DrawPlain(ref GUIStyle style)
    {
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = Color.white;
        }

        style.fontSize = Mathf.RoundToInt(Screen.height / 45f);
        float width = Screen.width * 0.4f;
        float height = style.fontSize * 2f;
        float x = (Screen.width - width) * 0.5f;

        if (prompt.Length > 0)
        {
            GUI.Box(new Rect(x, Screen.height * 0.72f, width, height), prompt, style);
        }

        if (Time.unscaledTime < messageUntil)
        {
            GUI.Box(new Rect(x, Screen.height * 0.14f, width, height), message, style);
        }
    }

    private void SetPrompt(string value)
    {
        if (value == prompt)
        {
            return;
        }

        prompt = value;
        PromptChanged?.Invoke(prompt);
    }

    private void ShowMessage(string text)
    {
        message = text;
        messageUntil = Time.unscaledTime + 3f;
    }
}

/// <summary>Plain text on screen for a scene without the real interface. A component of its own: one that is not there costs nothing.</summary>
public sealed class PlainPrompt : MonoBehaviour
{
    public InteractableScanner Scanner;
    private GUIStyle style;

    private void OnGUI()
    {
        if (Scanner != null) Scanner.DrawPlain(ref style);
    }
}

/// <summary>
/// The one place to connect RelationshipSystem, LevelSystem and your wallet.
/// Until you assign the delegates, an in-memory fallback is used (not saved).
/// </summary>
public static class GameBridge
{
    public static Func<string, int> BondProvider;      // name -> bond level
    public static Action<string, int> BondChanger;     // (name, delta)
    public static Func<int, bool> CashSpender;         // false if too poor
    public static Action<int, int> Rewarder;           // (hope, cash)
    public static event Action<string> Message;

    /// <summary>
    /// True from the moment the hero wrecks the lantern cart until he makes it right. It is its own flag because
    /// bond points stop at 0, where a stranger and an enemy look the same. Saved by RelationshipSystem.
    /// </summary>
    public static bool YunCartBroken { get; set; }

    public static int Hope { get; private set; }
    public static int Cash { get; private set; } = 50;

    private static readonly Dictionary<string, int> Bonds = new Dictionary<string, int>();

    public static int Bond(string name)
    {
        if (BondProvider != null)
        {
            return BondProvider(name);
        }

        return Bonds.TryGetValue(name, out int level) ? level : 1;
    }

    public static void ChangeBond(string name, int delta)
    {
        if (BondChanger != null)
        {
            BondChanger(name, delta);
            return;
        }

        Bonds[name] = Bond(name) + delta;
    }

    public static bool TrySpendCash(int amount)
    {
        if (CashSpender != null)
        {
            return CashSpender(amount);
        }

        if (amount > Cash)
        {
            return false;
        }

        Cash -= amount;
        return true;
    }

    public static void Reward(int hope, int cash)
    {
        if (Rewarder != null)
        {
            Rewarder(hope, cash);
            return;
        }

        Hope += hope;
        Cash += cash;
    }

    public static void Notify(string text)
    {
        Message?.Invoke(text);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        BondProvider = null;
        BondChanger = null;
        CashSpender = null;
        Rewarder = null;
        Message = null;
        YunCartBroken = false;
        Hope = 0;
        Cash = 50;
        Bonds.Clear();
    }
}

/// <summary>Minimal game clock. Read Hour to drive your own sky and lighting.</summary>
public static class CityClock
{
    public static float Hour { get; private set; } = 17.5f;
    /// <summary>Lamps are lit while the sun is going down, not half an hour after: it is under the horizon at 18.</summary>
    public static bool IsNight => Hour >= 17.8f || Hour < 6.2f;

    /// <summary>True while another component (AtmosphereAndWeather) advances time.</summary>
    public static bool DrivenExternally { get; set; }

    public static void SetHour(float hour)
    {
        Hour = Mathf.Repeat(hour, 24f);
    }

    public static void Advance(float hours)
    {
        Hour = Mathf.Repeat(Hour + hours, 24f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        Hour = 17.5f;
        DrivenExternally = false;
    }
}

/// <summary>Procedural stand-in art, so nothing depends on imported assets.</summary>
public static class Prims
{
    private static readonly Dictionary<(Color, float), Material> Materials =
        new Dictionary<(Color, float), Material>();

    public static Material Mat(Color color, float glow = 0f)
    {
        if (Materials.TryGetValue((color, glow), out Material material) && material != null)
        {
            return material;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = GraphicsSettings.currentRenderPipeline.defaultShader;
        }

        material = new Material(shader);
        material.SetColor("_BaseColor", color);
        if (glow > 0f)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * glow);
        }

        Materials[(color, glow)] = material;
        return material;
    }

    /// <summary>A new URP Lit material that the caller owns.</summary>
    public static Material NewLit(string name, Color color, float metallic, float smoothness, float glow = 0f)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = GraphicsSettings.currentRenderPipeline.defaultShader;
        }

        Material material = new Material(shader) { name = name };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        if (glow > 0f)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * glow);
        }

        return material;
    }

    /// <param name="mesh">Cube, Sphere, Cylinder or Capsule. No collider is added.</param>
    public static GameObject Part(Transform parent, string mesh, Vector3 position, Vector3 scale,
        Color color, float glow = 0f)
    {
        GameObject go = new GameObject(mesh, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>(mesh + ".fbx");
        go.GetComponent<MeshRenderer>().sharedMaterial = Mat(color, glow);
        return go;
    }

    public static BillboardText Label(Transform parent, Vector3 position, string text, Color color)
    {
        GameObject go = new GameObject("Label", typeof(MeshRenderer), typeof(TextMesh));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        TextMesh mesh = go.GetComponent<TextMesh>();
        mesh.font = font;
        mesh.text = text;
        mesh.color = color;
        mesh.anchor = TextAnchor.LowerCenter;
        mesh.fontSize = 64;
        mesh.characterSize = 0.035f;
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        return go.AddComponent<BillboardText>();
    }
}

/// <summary>World text that faces the camera and can hide itself after a while.</summary>
[DefaultExecutionOrder(300)]
public sealed class BillboardText : MonoBehaviour
{
    private float hideAt = float.PositiveInfinity;

    public void Show(string text, float seconds)
    {
        GetComponent<TextMesh>().text = text;
        GetComponent<MeshRenderer>().enabled = true;
        hideAt = Time.time + seconds;
    }

    private void LateUpdate()
    {
        if (Time.time >= hideAt)
        {
            GetComponent<MeshRenderer>().enabled = false;
            hideAt = float.PositiveInfinity;
        }

        Camera view = Camera.main;
        if (view != null)
        {
            transform.rotation = view.transform.rotation;
        }
    }
}
