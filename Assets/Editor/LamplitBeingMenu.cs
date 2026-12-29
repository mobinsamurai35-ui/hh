using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>Builds materials and a prefab for the sculpted beings, and links them to the game.</summary>
public static class LamplitBeingMenu
{
    private const string Folder = "Assets/Models/Tollwarden/";
    private const string LibraryPath = "Assets/Resources/CharacterModels.asset";
    private const float HitMoment = 0.42f;   // Where every blow lands inside its clip.
    private const float WalkSpeed = 1.35f;   // Metres per second the clips were made for, at the sculpt's size.
    private const float RunSpeed = 3.9f;
    private static readonly string[] Looping = { "Idle", "Walk", "Run", "Guard" };

    private const float FormHeight = 1.8f;   // Forms scale up from the hero's own height.

    [MenuItem("Lamplit/Set Up Tollwarden")]
    private static void SetUpTollwarden()
    {
        ModelImporter model = AssetImporter.GetAtPath(Folder + "Tollwarden.fbx") as ModelImporter;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (model == null || lit == null)
        {
            EditorUtility.DisplayDialog("Set Up Tollwarden", model == null
                ? Folder + "Tollwarden.fbx is missing." : "The Universal Render Pipeline is not active.", "OK");
            return;
        }

        Import("Tollwarden_Normal.png", true, false);
        Import("Tollwarden_MetallicSmoothness.png", false, false);
        Import("Tollwarden_BaseColor.png", false, true);
        Import("Tollwarden_Glow.png", false, true);
        Import("Tollwarden_Iris.png", false, true);

        Material body = Make(lit, "Body", Color.white, 0f, 1f, Color.white * 2.2f);
        body.SetTexture("_BaseMap", Picture("Tollwarden_BaseColor.png"));
        body.SetTexture("_BumpMap", Picture("Tollwarden_Normal.png"));
        body.EnableKeyword("_NORMALMAP");
        body.SetTexture("_MetallicGlossMap", Picture("Tollwarden_MetallicSmoothness.png"));
        body.EnableKeyword("_METALLICSPECGLOSSMAP");
        body.SetTexture("_EmissionMap", Picture("Tollwarden_Glow.png"));

        Material eye = Make(lit, "Living Eye", new Color(0.03f, 0.021f, 0.018f), 0f, 0.96f, Color.white * 2.6f);
        eye.SetTexture("_EmissionMap", Picture("Tollwarden_Iris.png"));

        Dictionary<string, Material> materials = new Dictionary<string, Material>
        {
            { "Tollwarden Body", body }, { "Tollwarden Living Eye", eye },
            { "Tollwarden Iron", Make(lit, "Iron", new Color(0.24f, 0.2f, 0.16f), 0.95f, 0.58f, Color.black) },
            { "Tollwarden Lids", Make(lit, "Lids", new Color(0.115f, 0.105f, 0.11f), 0f, 0.54f, Color.black) },
            { "Tollwarden Heart", Make(lit, "Heart", new Color(0.27f, 0.17f, 0.11f), 0f, 0.4f, new Color(1f, 0.42f, 0.12f) * 5f) },
            { "Tollwarden Hollow Eye", Make(lit, "Hollow Eye", new Color(0.15f, 0.1f, 0.07f), 0f, 0.5f, new Color(1f, 0.6f, 0.28f) * 2.5f) }
        };

        foreach (KeyValuePair<string, Material> pair in materials)
        {
            model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), pair.Value);
        }

        model.animationType = ModelImporterAnimationType.Generic;
        model.importAnimation = true;
        model.animationCompression = ModelImporterAnimationCompression.Off;
        ModelImporterClipAnimation[] clips = model.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            clip.name = clip.takeName.Split('|').Last();
            clip.loopTime = Looping.Contains(clip.name);
        }

        model.clipAnimations = clips;
        model.SaveAndReimport();
        RuntimeAnimatorController moves = BuildController();

        // The prefab stands as tall as the hero; the form's own scale makes it a giant.
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "Tollwarden.fbx");
        GameObject root = new GameObject("Tollwarden");
        GameObject figure = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
        Bounds bounds = new Bounds();
        bool first = true;
        foreach (Renderer part in figure.GetComponentsInChildren<Renderer>())
        {
            if (first) bounds = part.bounds;
            else bounds.Encapsulate(part.bounds);
            first = false;
        }

        float scale = FormHeight / Mathf.Max(0.1f, bounds.size.y);
        figure.transform.localScale *= scale;
        figure.transform.localPosition = Vector3.up * (-bounds.min.y * scale);
        Animator animator = figure.TryGetComponent(out Animator found) ? found : figure.AddComponent<Animator>();
        animator.runtimeAnimatorController = moves;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        StrideSync stride = root.AddComponent<StrideSync>();
        stride.walkSpeed = WalkSpeed;
        stride.runSpeed = RunSpeed;
        stride.figure = figure.transform;
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "Tollwarden.prefab");
        Object.DestroyImmediate(root);

        Link("tollwarden", prefab, moves);
        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        Debug.Log("Tollwarden is ready: " + bounds.size.y.ToString("0.00") + " m before scaling. Call it with C, or wear it with Tab.");
    }

    /// <summary>One state per clip, named as CombatMotion asks for them. It picks and times the states itself.</summary>
    private static RuntimeAnimatorController BuildController()
    {
        string path = Folder + "Tollwarden.controller";
        AssetDatabase.DeleteAsset(path);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        int count = 0;
        foreach (AnimationClip clip in AssetDatabase.LoadAllAssetsAtPath(Folder + "Tollwarden.fbx").OfType<AnimationClip>())
        {
            if (clip.name.StartsWith("__preview")) continue;

            AnimatorState state = machine.AddState(clip.name);
            state.motion = clip;
            if (clip.name == "Idle") machine.defaultState = state;
            count++;
        }

        Debug.Log("Tollwarden: " + count + " of 11 clips linked.");
        return controller;
    }

    private static void Link(string id, GameObject prefab, RuntimeAnimatorController controller)
    {
        CharacterModelLibrary library = AssetDatabase.LoadAssetAtPath<CharacterModelLibrary>(LibraryPath);
        if (library == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            library = ScriptableObject.CreateInstance<CharacterModelLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
        }

        CharacterModel entry = library.models.Find(m => m.id == id);
        if (entry == null) library.models.Add(entry = new CharacterModel { id = id });
        entry.prefab = prefab;
        entry.controller = controller;
        entry.hitMoment = HitMoment;
        EditorUtility.SetDirty(library);
    }

    private static Texture2D Picture(string file) => AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + file);

    private static void Import(string file, bool normal, bool color)
    {
        if (!(AssetImporter.GetAtPath(Folder + file) is TextureImporter picture)) return;

        picture.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        picture.sRGBTexture = color;
        picture.maxTextureSize = 2048;
        picture.SaveAndReimport();
    }

    private static Material Make(Shader lit, string name, Color color, float metallic, float smoothness, Color glow)
    {
        string path = Folder + "Tollwarden " + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(lit);
            AssetDatabase.CreateAsset(material, path);
        }

        material.shader = lit;
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        if (glow != Color.black)
        {
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            material.SetColor("_EmissionColor", glow);
        }

        EditorUtility.SetDirty(material);
        return material;
    }
}
