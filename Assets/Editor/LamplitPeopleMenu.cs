using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>Turns the bodies in Assets/Models into prefabs with materials and moves, and hands them to the game.</summary>
public static class LamplitPeopleMenu
{
    private const string LibraryPath = "Assets/Resources/CharacterModels.asset";
    private const float HitMoment = 0.42f;   // Every attack clip lands here.
    private static readonly string[] Looping = { "Idle", "Walk", "Run", "Sprint", "Guard", "Cower", "Talk", "Stance", "WalkArmed", "RunArmed", "Grieve", "Slumped", "Rock", "Beg", "Lying", "OnBack", "Lean", "Shiver", "Proud", "Courtly", "Bow", "Sip", "Laugh", "Greet", "Bask", "Dance" };       // Idle2 to 4 end where they began and are played once.

    private sealed class Figure
    {
        public string Id, Folder, File, Skin;     // Skin: the main material, also the start of its picture names.
        public string NormalType = "png";
        public float Walk = 1.45f, Run = 5f, Sprint;      // Metres per second the clips were made for. Sprint 0: it has none.
        public Color Light = Color.black;         // The one light every being carries.
    }

    private static readonly Figure[] Figures =
    {
        new Figure { Id = "human", Folder = "Kian", File = "Kian", Skin = "Kian Cloth", Walk = 1.75f, Run = 4.6f, Sprint = 7.4f },
        new Figure { Id = "latch_raider", Folder = "Husks", File = "Raider", Skin = "Raider Body", Run = 4.6f, Light = new Color(1f, 0.38f, 0.08f) },
        new Figure { Id = "kiln_brute", Folder = "Husks", File = "Brute", Skin = "Brute Body", Walk = 1.25f, Run = 3.6f, Light = new Color(1f, 0.3f, 0.05f) },
        new Figure { Id = "needle_warden", Folder = "Husks", File = "Needle", Skin = "Needle Body", Run = 5.2f, Light = new Color(0.5f, 0.74f, 1f) },
        new Figure { Id = "flicker", Folder = "Beings", File = "Flicker", Skin = "Flicker Body", NormalType = "jpg", Walk = 0.74f, Run = 4.9f, Light = new Color(1f, 0.42f, 0.1f) },
        new Figure { Id = "kitewright", Folder = "Beings", File = "Kitewright", Skin = "Kitewright Body", NormalType = "jpg", Walk = 0.87f, Run = 5.8f, Light = new Color(0.55f, 0.66f, 1f) },
        new Figure { Id = "reefbound", Folder = "Beings", File = "Reefbound", Skin = "Reefbound Body", NormalType = "jpg", Walk = 0.62f, Run = 4.1f, Light = new Color(0.2f, 0.95f, 0.8f) },
        new Figure { Id = "palimpsest", Folder = "Beings", File = "Palimpsest", Skin = "Palimpsest Body", NormalType = "jpg", Walk = 0.8f, Run = 5.3f, Light = new Color(1f, 0.55f, 0.18f) },
        new Figure { Id = "stillheron", Folder = "Beings", File = "Stillheron", Skin = "Stillheron Body", NormalType = "jpg", Walk = 0.94f, Run = 6.2f, Light = new Color(0.4f, 0.68f, 1f) },
        new Figure { Id = "orrery", Folder = "Beings", File = "Orrery", Skin = "Orrery Body", NormalType = "jpg", Walk = 1.5f, Run = 5.0f, Light = new Color(0.5f, 0.32f, 1f) },
        new Figure { Id = "oldnight", Folder = "Beings", File = "Oldnight", Skin = "Oldnight Body", NormalType = "jpg", Walk = 1.5f, Run = 4.5f, Light = new Color(1f, 0.1f, 0.12f) },
        new Figure { Id = "citizen_man", Folder = "People", File = "Citizen_Man", Skin = "Citizen Man", NormalType = "jpg", Run = 4f },
        new Figure { Id = "citizen_woman", Folder = "People", File = "Citizen_Woman", Skin = "Citizen Woman", NormalType = "jpg", Run = 4f },
        new Figure { Id = "citizen_elder", Folder = "People", File = "Citizen_Elder", Skin = "Citizen Elder", NormalType = "jpg", Run = 4f },
        new Figure { Id = "citizen_worker", Folder = "People", File = "Citizen_Worker", Skin = "Citizen Worker", NormalType = "jpg", Run = 4f },
        new Figure { Id = "court_lord", Folder = "People", File = "Citizen_Lord", Skin = "Citizen Lord", NormalType = "jpg", Run = 4f },
        new Figure { Id = "court_lady", Folder = "People", File = "Citizen_Lady", Skin = "Citizen Lady", NormalType = "jpg", Run = 4f }
    };

    [MenuItem("Lamplit/Set Up People")]
    private static void SetUpPeople()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null)
        {
            EditorUtility.DisplayDialog("Set Up People", "The Universal Render Pipeline is not active.", "OK");
            return;
        }

        List<string> done = new List<string>();
        List<string> missing = new List<string>();
        try
        {
            for (int i = 0; i < Figures.Length; i++)
            {
                EditorUtility.DisplayProgressBar("Set Up People", Figures[i].File, i / (float)Figures.Length);
                (Build(Figures[i], lit) ? done : missing).Add(Figures[i].File);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            AssetDatabase.SaveAssets();
            foreach (Figure figure in Figures) AssetDatabase.ImportAsset("Assets/Models/" + figure.Folder + "/" + figure.File + ".prefab", ImportAssetOptions.ForceUpdate);
        }

        Debug.Log("People ready: " + string.Join(", ", done) + (missing.Count > 0 ? ". Missing: " + string.Join(", ", missing) : "."));
    }

    private static bool Build(Figure figure, Shader lit)
    {
        string folder = "Assets/Models/" + figure.Folder + "/";
        string file = folder + figure.File + ".fbx";
        if (!(AssetImporter.GetAtPath(file) is ModelImporter model)) return false;

        Dictionary<string, Material> materials = Materials(figure, folder, lit);
        foreach (KeyValuePair<string, Material> pair in materials)
        {
            model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), pair.Value);
        }

        model.animationType = ModelImporterAnimationType.Generic;
        model.importAnimation = true;
        // Keys that say nothing new are left out: a twentieth of a degree cannot be seen, and the moves take a fraction of the memory.
        model.animationCompression = ModelImporterAnimationCompression.Optimal;
        model.animationRotationError = 0.05f;
        model.animationPositionError = 0.05f;
        model.animationScaleError = 0.2f;
        if (figure.Id != "human") model.generateMeshLods = true;      // A crowd at the end of the street needs few triangles. The hero is always near.
        ModelImporterClipAnimation[] clips = model.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            clip.name = clip.takeName.Split('|').Last();
            clip.loopTime = Looping.Any(l => clip.name.EndsWith(l));
        }

        model.clipAnimations = clips;
        model.SaveAndReimport();

        RuntimeAnimatorController moves = Controller(folder, figure.File, file);
        GameObject root = new GameObject(figure.File);
        GameObject body = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(file), root.transform);
        body.transform.localPosition = Vector3.zero;   // Feet on the floor and real size, as modelled.
        Animator animator = body.TryGetComponent(out Animator found) ? found : body.AddComponent<Animator>();
        animator.runtimeAnimatorController = moves;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        foreach (SkinnedMeshRenderer skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            skin.updateWhenOffscreen = figure.Id == "human";   // The hero is always near; the others keep it cheap.
        }

        StrideSync stride = root.AddComponent<StrideSync>();
        stride.walkSpeed = figure.Walk;
        stride.runSpeed = figure.Run;
        stride.sprintSpeed = figure.Sprint;
        stride.figure = body.transform;
        stride.blows = Paths(folder + figure.File + "_Travel.json");
        if (figure.Id == "human") 
        {
            root.AddComponent<BeltLantern>();
            root.AddComponent<KianArms>();
        }

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, folder + figure.File + ".prefab");
        Object.DestroyImmediate(root);
        Link(figure.Id, prefab, moves);
        return true;
    }

    /// <summary>The path file is written beside the moves: { "Attack1": [0, 0.01, ...], ... }</summary>
    private static StrideSync.Travel[] Paths(string file)
    {
        if (!System.IO.File.Exists(file)) return new StrideSync.Travel[0];

        List<StrideSync.Travel> paths = new List<StrideSync.Travel>();
        foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(System.IO.File.ReadAllText(file), "\"(\\w+)\"\\s*:\\s*\\[([^\\]]*)\\]"))
        {
            paths.Add(new StrideSync.Travel
            {
                clip = match.Groups[1].Value,
                metres = match.Groups[2].Value.Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray()
            });
        }

        return paths.ToArray();
    }

    private static Dictionary<string, Material> Materials(Figure figure, string folder, Shader lit)
    {
        Dictionary<string, Material> made = new Dictionary<string, Material>
        {
            { figure.Skin, Painted(folder, figure.Id == "human" ? "Kian_Cloth" : figure.File, figure.Skin, figure.NormalType, lit) }
        };

        if (figure.Light != Color.black)
        {
            Material light = Plain(folder, figure.File + " Light", lit, figure.Light * 0.2f, 0.5f);
            light.EnableKeyword("_EMISSION");
            light.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            light.SetColor("_EmissionColor", figure.Light * 6f);
            made.Add(figure.File + " Light", light);
        }

        if (figure.Id != "human") return made;

        Material steel = Plain(folder, "Weapon Steel", lit, new Color(0.030f, 0.030f, 0.036f), 0.74f);
        steel.SetFloat("_Metallic", 0.7f);
        Material brass = Plain(folder, "Weapon Brass", lit, new Color(0.30f, 0.185f, 0.08f), 0.55f);
        brass.SetFloat("_Metallic", 0.9f);
        made.Add("Weapon Steel", steel);
        made.Add("Weapon Brass", brass);
        made.Add("Weapon Grip", Plain(folder, "Weapon Grip", lit, new Color(0.055f, 0.038f, 0.03f), 0.16f));
        made.Add("Weapon Light", Plain(folder, "Weapon Light", lit, Color.black, 0.3f));
        made.Add("Kian Skin", Painted(folder, "Kian_Skin", "Kian Skin", "png", lit));
        made.Add("Kian Lash", Plain(folder, "Kian Lash", lit, new Color(0.11f, 0.09f, 0.08f), 0.4f));

        Picture(folder + "Kian_Eye_Color.jpg", false, true);
        Material eye = Plain(folder, "Kian Eye", lit, Color.white, 0.94f);
        eye.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "Kian_Eye_Color.jpg"));
        made.Add("Kian Eye", eye);

        Picture(folder + "Kian_Hair.png", false, true);
        Material hair = Plain(folder, "Kian Hair", lit, Color.white, 0.42f);
        hair.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "Kian_Hair.png"));
        hair.SetFloat("_AlphaClip", 1f);
        hair.SetFloat("_WorkflowMode", 0f);                  // Its own highlight colour: none. Flat strips mirror the whole sky otherwise, and he turns grey.
        hair.SetColor("_SpecColor", Color.black);
        hair.EnableKeyword("_SPECULAR_SETUP");
        hair.SetColor("_BaseColor", new Color(0.55f, 0.55f, 0.6f));
        hair.SetFloat("_Cutoff", 0.45f);
        hair.EnableKeyword("_ALPHATEST_ON");
        hair.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        made.Add("Kian Hair", hair);
        return made;
    }

    private static Material Painted(string folder, string pictures, string name, string normalType, Shader lit)
    {
        Picture(folder + pictures + "_Color.jpg", false, true);
        Picture(folder + pictures + "_Normal." + normalType, true, false);
        Picture(folder + pictures + "_Mask.png", false, false);
        Texture2D mask = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + pictures + "_Mask.png");
        Material material = Plain(folder, name, lit, Color.white, 1f);
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(folder + pictures + "_Color.jpg"));
        material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(folder + pictures + "_Normal." + normalType));
        material.EnableKeyword("_NORMALMAP");
        material.SetTexture("_MetallicGlossMap", mask);      // Red is metal, alpha is smoothness...
        material.EnableKeyword("_METALLICSPECGLOSSMAP");
        material.SetTexture("_OcclusionMap", mask);          // ...and green is occlusion.
        material.EnableKeyword("_OCCLUSIONMAP");
        return material;
    }

    private static Material Plain(string folder, string name, Shader lit, Color color, float smoothness)
    {
        string path = folder + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(lit);
            AssetDatabase.CreateAsset(material, path);
        }

        material.shader = lit;
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Cull", 0f);                      // Coats and hoods are seen from inside too.
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void Picture(string path, bool normal, bool color)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter picture)) return;

        picture.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        picture.sRGBTexture = color;
        picture.maxTextureSize = 2048;
        picture.SaveAndReimport();
    }

    private static RuntimeAnimatorController Controller(string folder, string name, string file)
    {
        string path = folder + name + ".controller";
        // The same file is filled again, never deleted: whatever points at it would lose it.
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (ChildAnimatorState old in machine.states) machine.RemoveState(old.state);
        foreach (AnimationClip clip in AssetDatabase.LoadAllAssetsAtPath(file).OfType<AnimationClip>())
        {
            if (clip.name.StartsWith("__preview")) continue;

            AnimatorState state = machine.AddState(clip.name);
            state.motion = clip;
            if (clip.name == "Idle") machine.defaultState = state;
        }

        AboveTheHips(controller, folder, name, file);
        EditorUtility.SetDirty(controller);
        return controller;
    }

    /// <summary>A second layer with only the casting move, from the spine up, so he can throw a power on the run.</summary>
    private static void AboveTheHips(AnimatorController controller, string folder, string name, string file)
    {
        while (controller.layers.Length > 1) controller.RemoveLayer(controller.layers.Length - 1);
        AnimationClip cast = AssetDatabase.LoadAllAssetsAtPath(file).OfType<AnimationClip>().FirstOrDefault(c => c.name == "Cast");
        if (cast == null) return;

        string path = folder + name + " Above.mask";
        AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
        if (mask == null)
        {
            mask = new AvatarMask();
            AssetDatabase.CreateAsset(mask, path);
        }

        Transform top = AssetDatabase.LoadAssetAtPath<GameObject>(file).transform;
        Transform[] parts = top.GetComponentsInChildren<Transform>(true);
        mask.transformCount = parts.Length;
        for (int i = 0; i < parts.Length; i++)
        {
            bool above = false;
            for (Transform at = parts[i]; at != null && !above; at = at.parent) above = at.name == "Spine";
            mask.SetTransformPath(i, AnimationUtility.CalculateTransformPath(parts[i], top));
            mask.SetTransformActive(i, above);
        }

        EditorUtility.SetDirty(mask);
        controller.AddLayer("Above");
        AnimatorControllerLayer[] layers = controller.layers;
        layers[1].avatarMask = mask;
        layers[1].defaultWeight = 0f;
        layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
        layers[1].stateMachine.AddState("Cast").motion = cast;
        controller.layers = layers;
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
}
