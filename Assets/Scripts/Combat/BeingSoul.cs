using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// How much of itself a being shows. A stranger has empty, even eyes and a heart that barely burns.
/// From trust 2 its real eyes open: they find the hero, wander, and come back to him. The heart warms with every rank.
/// Models take part by naming: parts called "Hollow_..." and "Awake_..." swap, "..._Eye..." turns, "Heart" glows.
/// </summary>
[DefaultExecutionOrder(200)]
[DisallowMultipleComponent]
public sealed class BeingSoul : MonoBehaviour
{
    public const int AwakeRank = 2;
    private const float MaxTurn = 24f;

    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");

    private readonly List<GameObject> hollow = new List<GameObject>();
    private readonly List<GameObject> awake = new List<GameObject>();
    private readonly List<(Transform Eye, Quaternion Still)> eyes = new List<(Transform, Quaternion)>();
    private readonly List<(Renderer Part, Color Light)> hearts = new List<(Renderer, Color)>();
    private MaterialPropertyBlock paint;
    private string id;
    private int shown = -1;
    private readonly List<Material> owned = new List<Material>();
    private Light lamp;
    private float lampPower;
    private float glanceAt;
    private Vector2 glance;
    private Vector2 gaze;

    /// <summary>Reads the parts of a freshly dressed being. Null clears it.</summary>
    public static void Bind(Transform root, string being)
    {
        if (root == null) return;

        if (!root.TryGetComponent(out BeingSoul soul))
        {
            if (being == null) return;
            soul = root.gameObject.AddComponent<BeingSoul>();
        }

        soul.Read(being);
    }

    private void Read(string being)
    {
        id = being;
        shown = -1;
        hollow.Clear();
        awake.Clear();
        eyes.Clear();
        hearts.Clear();
        ClearLamp();
        paint ??= new MaterialPropertyBlock();
        if (being == null) return;

        foreach (Transform part in GetComponentsInChildren<Transform>(true))
        {
            if (part.name.StartsWith("Hollow_")) hollow.Add(part.gameObject);
            if (part.name.StartsWith("Awake_")) awake.Add(part.gameObject);
            if (part.name.StartsWith("Awake_Eye")) eyes.Add((part, part.localRotation));
            if (part.name.StartsWith("Heart") && part.TryGetComponent(out Renderer heart) && heart.sharedMaterial != null &&
                heart.sharedMaterial.HasProperty(Emission)) hearts.Add((heart, heart.sharedMaterial.GetColor(Emission)));
        }

        Kindle();
        Show();
    }

    /// <summary>The one light in the body really shines: on its own dark skin, on the ground, and on whoever stands near.</summary>
    private void Kindle()
    {
        Color color = UIFormStyles.For(id).Bright;
        foreach (SkinnedMeshRenderer part in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (part.sharedMaterial == null || !part.sharedMaterial.name.EndsWith(" Light")) continue;

            Material fire = new Material(part.sharedMaterial) { globalIlluminationFlags = MaterialGlobalIlluminationFlags.None };
            fire.EnableKeyword("_EMISSION");
            fire.SetColor(Emission, color * 7f);
            fire.SetColor("_BaseColor", Color.black);
            owned.Add(fire);
            part.sharedMaterial = fire;
            hearts.Add((part, color * 7f));
            if (lamp != null) continue;

            float size = Mathf.Max(0.5f, transform.lossyScale.y);
            lamp = new GameObject("Soul Light").AddComponent<Light>();
            Transform bone = part.bones.Length > 0 && part.bones[0] != null ? part.bones[0] : part.transform;
            lamp.transform.SetParent(bone, true);
            lamp.transform.position = part.bounds.center + transform.forward * 0.22f;
            lamp.type = LightType.Point;
            lamp.color = Color.Lerp(color, Color.white, 0.12f);
            lamp.range = 6.5f * size;
            lamp.shadows = LightShadows.None;
            lampPower = 3.4f * size;
            lamp.intensity = lampPower;
        }
    }

    private void ClearLamp()
    {
        if (lamp != null) Destroy(lamp.gameObject);
        lamp = null;
        foreach (Material material in owned) Destroy(material);
        owned.Clear();
    }

    private void OnDestroy() => ClearLamp();

    private void Show()
    {
        int rank = MassProgression.Instance != null ? MassProgression.Instance.Rank(id) : 0;
        if (rank == shown) return;

        bool opening = shown >= 0 && shown < AwakeRank && rank >= AwakeRank;
        shown = rank;
        foreach (GameObject part in hollow) part.SetActive(rank < AwakeRank);
        foreach (GameObject part in awake) part.SetActive(rank >= AwakeRank);
        foreach ((Renderer part, Color light) in hearts)
        {
            paint.Clear();
            paint.SetColor(Emission, light * Mathf.Lerp(0.4f, 1.15f, rank / (float)MassProgression.MaxRank));
            part.SetPropertyBlock(paint);
        }

        if (opening) CombatVfxKit.Embers(transform.position + Vector3.up * 2f, 1f, UIFormStyles.For(id).Bright, 30);
    }

    private void LateUpdate()
    {
        if (id == null) return;

        Show();
        if (lamp != null) lamp.intensity = lampPower * (0.82f + 0.16f * Mathf.PerlinNoise(Time.time * 3.3f, 1f) + 0.10f * Mathf.PerlinNoise(2f, Time.time * 0.9f));
        if (shown < AwakeRank || eyes.Count == 0) return;

        // Mostly it looks at whoever is watching. Now and then its eyes slip away for a moment, as eyes do.
        if (Time.time >= glanceAt)
        {
            bool away = glance == Vector2.zero && Random.value < 0.45f;
            glance = away ? new Vector2(Random.Range(-16f, 16f), Random.Range(-7f, 5f)) : Vector2.zero;
            glanceAt = Time.time + (away ? Random.Range(0.35f, 0.9f) : Random.Range(1.4f, 4f));
        }

        Camera view = Camera.main;
        Vector2 wanted = glance;
        if (view != null)
        {
            Vector3 to = transform.InverseTransformDirection(view.transform.position - eyes[0].Eye.position).normalized;
            if (to.z > 0.25f) wanted += new Vector2(Mathf.Atan2(to.x, to.z), -Mathf.Asin(to.y)) * Mathf.Rad2Deg;
        }

        wanted.x = Mathf.Clamp(wanted.x, -MaxTurn, MaxTurn);
        wanted.y = Mathf.Clamp(wanted.y, -MaxTurn * 0.6f, MaxTurn * 0.6f);
        gaze = Vector2.Lerp(gaze, wanted, 1f - Mathf.Exp(-18f * Time.deltaTime));   // Quick to arrive, then still.
        Quaternion turn = transform.rotation * Quaternion.Euler(gaze.y, gaze.x, 0f) * Quaternion.Inverse(transform.rotation);
        foreach ((Transform eye, Quaternion still) in eyes)
        {
            if (eye != null) eye.rotation = turn * (eye.parent.rotation * still);
        }
    }
}
