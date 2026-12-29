using System;
using System.Collections.Generic;
using UnityEngine;

public enum CharacterArtStyle
{
    Authored = 0,
    Ultimate = 1,
    Enemy = 2,
}

[Serializable]
public sealed class CharacterArtSlot
{
    public int index;
    public string albedo;
    public string normal;
    public string emission;
    public float[] base_rgb;
    public float[] emission_rgb;
    public bool is_emissive;
    public float emission_strength;
    public float metallic;
    public float smoothness;
}

[Serializable]
public sealed class CharacterArtInfo
{
    public string id;
    public string group;
    public string fbx;
    public string credit;
    public string mode;
    public float height;
    public float width;
    public int tris;
    public int tintSlot = -1;
    public CharacterArtSlot[] slots;
}

[Serializable]
public sealed class CharacterArtManifest
{
    public int version;
    public string artStyle;
    public CharacterArtInfo[] characters;
}

/// <summary>
/// Runtime art library for the Ben 10 vertical slice. Loads the unify-pass FBX models and graded textures from
/// Resources/Characters, builds glossy URP/Lit materials (obsidian chitin, gold trim, emerald/ember emission)
/// and exposes small helpers that player, enemies and NPCs use to swap placeholder capsules for real models.
/// Everything here is data-driven from Resources/Characters/manifest.json, so dropping in a new character only
/// needs a folder plus a manifest entry.
/// </summary>
public static class CharacterArtLibrary
{
    public const string ResourceRoot = "Characters/";
    public const string ManifestPath = ResourceRoot + "manifest";

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
    private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
    private const string NormalMapKeyword = "_NORMALMAP";
    private const string EmissionKeyword = "_EMISSION";
    private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");

    private static readonly Color Obsidian = new Color(0.035f, 0.032f, 0.055f, 1f);
    private static readonly Color DefaultUltimateTint = new Color(1.0f, 0.34f, 0.08f, 1f);

    private static readonly Dictionary<string, CharacterArtInfo> Infos = new Dictionary<string, CharacterArtInfo>();
    private static readonly Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>();
    private static bool manifestTried;
    private static Shader litShader;
    private static Shader unlitShader;

    public static readonly string[] CitizenModelIds = { "citizen_m_a", "citizen_f_a", "citizen_m_b", "citizen_f_b" };

    private static readonly Dictionary<string, string> NpcModels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "Gwen", "npc_gwen" },
        { "Kevin", "npc_kevin" },
        { "Max", "npc_max" },
        { "Julie", "npc_julie" },
        { "Ship", "npc_ship" },
        { "Baumann", "npc_baumann" },
        { "Cashier", "npc_cashier" },
        { "Jimmy", "npc_jimmy" },
        { "Rex", "npc_rex" },
        { "Survivalist A", "npc_survivalist_a" },
        { "Survivalist B", "npc_survivalist_b" },
        { "Survivalist C", "npc_survivalist_c" },
        { "Survivalist D", "npc_survivalist_d" },
    };

    /// <summary>Survivalist street NPCs (Slayver "Survivalist character" pack, Unity Asset Store #181470).</summary>
    public static readonly string[] SurvivalistModelIds =
    {
        "npc_survivalist_a", "npc_survivalist_b", "npc_survivalist_c", "npc_survivalist_d"
    };

    private static readonly Dictionary<string, string> FormModels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "human", "hero_ben" },
        { "four_arms", "alien_four_arms" },
        { "big_chill", "alien_big_chill" },
        { "echo_echo", "alien_echo_echo" },
        { "upgrade", "alien_upgrade" },
    };

    private static readonly Dictionary<string, string> EnemyModels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "Enemy Grunt A", "enemy_grunt_a" },
        { "Enemy Grunt B", "enemy_grunt_b" },
        { "Aggregor Scout", "enemy_boss" },
    };

    /// <summary>Optional per-form hue for the Ultimate variant (emission tint, aura ring and aura light).</summary>
    private static readonly Dictionary<string, Color> UltimateTints = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
    {
        { "humungousaur", new Color(1.0f, 0.34f, 0.06f) },
        { "swampfire", new Color(0.20f, 0.62f, 1.0f) },
        { "big_chill", new Color(0.45f, 0.85f, 1.0f) },
        { "jetray", new Color(0.72f, 0.30f, 1.0f) },
        { "chromastone", new Color(1.0f, 0.82f, 0.45f) },
        { "brainstorm", new Color(1.0f, 0.16f, 0.20f) },
        { "rath", new Color(1.0f, 0.40f, 0.06f) },
        { "cannonbolt", new Color(1.0f, 0.62f, 0.12f) },
        { "echo_echo", new Color(0.30f, 0.82f, 1.0f) },
        { "spidermonkey", new Color(0.70f, 0.32f, 1.0f) },
        { "upgrade", new Color(0.45f, 1.0f, 0.28f) },
    };

    public static Shader LitShader
    {
        get
        {
            if (litShader == null)
            {
                litShader = Shader.Find("Universal Render Pipeline/Lit");
            }
            return litShader;
        }
    }

    public static Shader UnlitShader
    {
        get
        {
            if (unlitShader == null)
            {
                unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
                if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");
            }
            return unlitShader;
        }
    }

    // ------------------------------------------------------------------ manifest / lookup

    private static void EnsureManifest()
    {
        if (manifestTried) return;
        manifestTried = true;
        TextAsset json = Resources.Load<TextAsset>(ManifestPath);
        if (json == null)
        {
            Debug.LogWarning("[CharacterArt] Missing Resources/" + ManifestPath + ".json; capsule fallbacks stay in use.");
            return;
        }
        CharacterArtManifest manifest = JsonUtility.FromJson<CharacterArtManifest>(json.text);
        if (manifest == null || manifest.characters == null) return;
        foreach (CharacterArtInfo info in manifest.characters)
        {
            if (info != null && !string.IsNullOrEmpty(info.id)) Infos[info.id] = info;
        }
    }

    public static bool HasModel(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        EnsureManifest();
        return Infos.ContainsKey(id) && LoadPrefab(id) != null;
    }

    public static CharacterArtInfo Info(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        EnsureManifest();
        CharacterArtInfo info;
        return Infos.TryGetValue(id, out info) ? info : null;
    }

    public static IEnumerable<CharacterArtInfo> AllCharacters()
    {
        EnsureManifest();
        return Infos.Values;
    }

    private static GameObject LoadPrefab(string id)
    {
        GameObject prefab;
        if (Prefabs.TryGetValue(id, out prefab)) return prefab;
        prefab = Resources.Load<GameObject>(ResourceRoot + id + "/" + id);
        Prefabs[id] = prefab;
        if (prefab == null)
        {
            Debug.LogWarning("[CharacterArt] Resources/" + ResourceRoot + id + "/" + id + " not found (or has no model).");
        }
        return prefab;
    }

    public static string ModelForForm(string formId)
    {
        if (string.IsNullOrEmpty(formId)) return null;
        string mapped;
        if (FormModels.TryGetValue(formId, out mapped)) return mapped;
        return "alien_" + formId;
    }

    public static Color UltimateTintFor(string formId)
    {
        Color tint;
        if (!string.IsNullOrEmpty(formId) && UltimateTints.TryGetValue(formId, out tint)) return tint;
        return DefaultUltimateTint;
    }

    public static string NpcModelFor(string personName)
    {
        string id;
        return !string.IsNullOrEmpty(personName) && NpcModels.TryGetValue(personName, out id) ? id : null;
    }

    public static string EnemyModelFor(string enemyName, bool isBoss)
    {
        string id;
        if (!string.IsNullOrEmpty(enemyName) && EnemyModels.TryGetValue(enemyName, out id)) return id;
        return isBoss ? "enemy_boss" : null;
    }

    // ------------------------------------------------------------------ instance creation

    /// <summary>Builds the URP/Lit material for one slot of a character, applying style and optional tint.</summary>
    public static Material CreateMaterial(string id, CharacterArtSlot slot, CharacterArtStyle style, Color? tint, Color ultimateTint)
    {
        Shader shader = LitShader;
        if (shader == null)
        {
            Debug.LogWarning("[CharacterArt] Universal Render Pipeline/Lit shader not found.");
            return null;
        }
        Material material = new Material(shader);
        material.name = "Art_" + id + "_slot" + slot.index + (style == CharacterArtStyle.Ultimate ? "_Ult" : string.Empty);

        Texture2D albedo = LoadTexture(id, slot.albedo);
        Texture2D normal = LoadTexture(id, slot.normal);
        Texture2D emission = LoadTexture(id, slot.emission);

        Color baseColor;
        if (albedo != null)
        {
            material.SetTexture(BaseMapId, albedo);
            baseColor = Color.white;
        }
        else
        {
            baseColor = ToColor(slot.base_rgb, new Color(0.5f, 0.5f, 0.5f, 1f));
        }

        float metallic = Mathf.Clamp01(slot.metallic);
        float smoothness = Mathf.Clamp01(slot.smoothness);
        float bumpScale = 0.85f;

        material.SetFloat("_WorkflowMode", 1f);
        material.SetFloat("_Surface", 0f);
        material.SetFloat("_ReceiveShadows", 1f);
        material.SetFloat("_SpecularHighlights", 1f);
        material.SetFloat("_EnvironmentReflections", 1f);

        if (normal != null)
        {
            material.SetTexture(BumpMapId, normal);
            material.SetFloat(BumpScaleId, bumpScale);
            material.EnableKeyword(NormalMapKeyword);
        }

        // Emission: textured slots multiply the map by an HDR colour; solid slots colour directly.
        Color emissionColor = Color.black;
        float strength = Mathf.Max(0f, slot.emission_strength);
        bool emissive = emission != null || (slot.is_emissive && strength > 0f);
        if (emission != null)
        {
            Color tintRgb = ToColor(slot.emission_rgb, Color.white);
            float s = strength > 0f ? strength : 1.5f;
            emissionColor = tintRgb * s;
        }
        else if (slot.is_emissive && strength > 0f)
        {
            emissionColor = ToColor(slot.emission_rgb, Color.white) * strength;
        }

        // Citizen / jacket tint (sRGB pick from the spawner converted to linear).
        int tintSlot = Info(id) != null ? Info(id).tintSlot : -1;
        if (tint.HasValue && slot.index == tintSlot)
        {
            Color linearTint = tint.Value.linear;
            baseColor = new Color(linearTint.r * 0.92f, linearTint.g * 0.92f, linearTint.b * 0.92f, 1f);
            metallic = 0.48f;
            smoothness = 0.80f;
            // Tinting only looks right on solid slots; keep the texture path unused.
            material.SetTexture(BaseMapId, null);
        }

        if (style == CharacterArtStyle.Enemy)
        {
            // Hostile silhouettes: darker, harder, glossier chitin.
            if (albedo != null) baseColor = new Color(0.90f, 0.88f, 0.90f, 1f);
            else baseColor *= 0.94f;
            metallic = Mathf.Max(metallic, 0.80f);
            smoothness = Mathf.Max(smoothness, 0.84f);
            if (emissive) emissionColor *= 1.12f;
        }
        else if (style == CharacterArtStyle.Ultimate)
        {
            // Ultimate forms: obsidian skin, mirror gloss, hotter emission in the form's signature hue.
            if (albedo != null)
            {
                baseColor = new Color(0.72f, 0.68f, 0.74f, 1f);
            }
            else
            {
                baseColor = Color.Lerp(baseColor, Obsidian, 0.5f) * 0.9f;
                baseColor.a = 1f;
            }
            metallic = Mathf.Max(metallic, 0.88f);
            smoothness = Mathf.Clamp01(smoothness + 0.06f);
            if (emissive)
            {
                Color shifted = emission != null ? Color.Lerp(ultimateTint, Color.white, 0.25f) : ultimateTint;
                emissionColor = shifted * Mathf.Max(1.8f, strength * 2.2f);
            }
            else
            {
                // Thin ember seams so ultimate silhouettes glow even on untextured parts.
                emissionColor = ultimateTint * 0.22f;
                emissive = true;
            }
        }

        material.SetColor(BaseColorId, baseColor);
        material.SetFloat(MetallicId, metallic);
        material.SetFloat(SmoothnessId, smoothness);

        if (emission != null)
        {
            material.SetTexture(EmissionMapId, emission);
        }
        if (emissive)
        {
            material.SetColor(EmissionColorId, emissionColor);
            material.EnableKeyword(EmissionKeyword);
        }
        else
        {
            material.SetColor(EmissionColorId, Color.black);
            material.DisableKeyword(EmissionKeyword);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        }

        return material;
    }

    /// <summary>
    /// Instantiates a character model with styled URP materials. Returns null when the model is unavailable
    /// so callers can keep their capsule fallback.
    /// </summary>
    public static GameObject CreateInstance(string id, CharacterArtStyle style = CharacterArtStyle.Authored,
        Color? tint = null, Color? ultimateTint = null, int layer = -1)
    {
        if (string.IsNullOrEmpty(id)) return null;
        EnsureManifest();
        GameObject prefab = LoadPrefab(id);
        if (prefab == null) return null;
        CharacterArtInfo info = Info(id);

        GameObject instance = UnityEngine.Object.Instantiate(prefab);
        instance.name = "Art_" + id;
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;

        Color ult = ultimateTint ?? DefaultUltimateTint;
        Material fallback = null;
        int materialised = 0;

        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer renderer in renderers)
        {
            // Models are visual only: drop stray colliders if an FBX ever carries one.
            Collider[] stray = renderer.GetComponents<Collider>();
            for (int c = 0; c < stray.Length; c++) UnityEngine.Object.Destroy(stray[c]);

            int slotCount = info != null && info.slots != null ? info.slots.Length : 0;
            int current = renderer.sharedMaterials.Length;
            int count = Mathf.Max(current, slotCount);
            Material[] materials = new Material[count];
            for (int i = 0; i < count; i++)
            {
                CharacterArtSlot slot = slotCount > 0 ? info.slots[Mathf.Min(i, slotCount - 1)] : null;
                Material material;
                if (slot != null)
                {
                    material = CreateMaterial(id, slot, style, tint, ult);
                }
                else
                {
                    if (fallback == null)
                    {
                        fallback = new Material(LitShader);
                        fallback.SetColor(BaseColorId, Color.white);
                    }
                    material = fallback;
                }
                materials[i] = material;
                if (material != null) materialised++;
            }
            renderer.sharedMaterials = materials;
            if (layer >= 0) renderer.gameObject.layer = layer;
        }

        if (info == null || info.slots == null || materialised == 0)
        {
            Debug.LogWarning("[CharacterArt] " + id + " imported with no material slots; showing imported materials.");
        }

        if (layer >= 0) SetLayer(instance, layer);
        return instance;
    }

    private static Texture2D LoadTexture(string id, string fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return null;
        string path = ResourceRoot + id + "/" + fileName;
        int dot = path.LastIndexOf('.');
        if (dot > path.LastIndexOf('/')) path = path.Substring(0, dot);
        return Resources.Load<Texture2D>(path);
    }

    private static Color ToColor(float[] rgb, Color fallback)
    {
        if (rgb == null || rgb.Length < 3) return fallback;
        return new Color(rgb[0], rgb[1], rgb[2], 1f);
    }

    public static void SetLayer(GameObject root, int layer)
    {
        root.layer = layer;
        foreach (Transform child in root.transform) SetLayer(child.gameObject, layer);
    }

    // ------------------------------------------------------------------ spawner helpers

    /// <summary>
    /// Replaces the placeholder capsule + sphere for a story NPC or citizen with the proper model.
    /// Returns null when the requested NPC has no authored model.
    /// </summary>
    public static GameObject AttachNpcModel(Transform parent, string personName, Color color, float size)
    {
        string id;
        bool citizen = string.Equals(personName, "Citizen", StringComparison.OrdinalIgnoreCase);
        if (citizen)
        {
            id = CitizenModelIds[UnityEngine.Random.Range(0, CitizenModelIds.Length)];
        }
        else
        {
            id = NpcModelFor(personName);
        }
        if (string.IsNullOrEmpty(id) || !HasModel(id)) return null;

        GameObject model = CreateInstance(id, CharacterArtStyle.Authored, citizen ? (Color?)color : null);
        if (model == null) return null;
        model.transform.SetParent(parent, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        // NPC roles keep their authored heights; citizens use the caller's size for street variety.
        model.transform.localScale = citizen ? Vector3.one * Mathf.Max(0.6f, size) : Vector3.one;
        return model;
    }

    /// <summary>Builds an enemy visual under a fresh "Visual" holder; returns null when no model exists.</summary>
    public static GameObject AttachEnemyModel(Transform parent, string enemyName, float size, bool isBoss, int layer, out Transform holder)
    {
        holder = null;
        string id = EnemyModelFor(enemyName, isBoss);
        if (string.IsNullOrEmpty(id) || !HasModel(id)) return null;

        holder = new GameObject("Visual").transform;
        holder.SetParent(parent, false);
        holder.localPosition = Vector3.zero;
        holder.localRotation = Quaternion.identity;
        holder.localScale = Vector3.one;

        GameObject model = CreateInstance(id, CharacterArtStyle.Enemy, null, null, layer);
        if (model == null)
        {
            UnityEngine.Object.Destroy(holder.gameObject);
            holder = null;
            return null;
        }
        model.transform.SetParent(holder, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one * Mathf.Max(0.1f, size);
        return model;
    }
}
