using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Puts the asset packs you already own to work: finds their characters, builds an animator for each
/// from the clips in the same pack, and links them to the game's enemies. Pack files are never changed.
/// </summary>
public static class LamplitPackMenu
{
    private const string LibraryPath = "Assets/Resources/CharacterModels.asset";
    private const string Output = "Assets/Generated/Animators";

    // Role, then words to look for in the asset path, best first. Bosses keep their own names in the story.
    private static readonly (string Role, string[] Words)[] Roles =
    {
        ("latch_raider", new[] { "bounty hunter", "bountyhunter", "mercenary", "spikarian" }),
        ("kiln_brute", new[] { "war veteran", "warveteran", "lacertarian", "infantry trooper" }),
        ("needle_warden", new[] { "alien warrior", "alienwarrior", "arkhrin" }),
        ("auctioneer", new[] { "special forces psych", "psych" }),
        ("latch", new[] { "infantry trooper", "infantrytrooper", "mercenary" }),
        ("appraiser", new[] { "lacertarian", "war veteran", "enemy pack" }),
        ("king", new[] { "war veteran", "lacertarian", "enemy pack" })
    };

    private static readonly (string State, string[] Yes, string[] No)[] States =
    {
        ("Idle", new[] { "idle" }, new[] { "death", "hit", "crouch" }),
        ("Walk", new[] { "walk" }, new[] { "back", "left", "right", "strafe", "crouch" }),
        ("Run", new[] { "run", "sprint", "jog" }, new[] { "back", "left", "right", "strafe" }),
        ("Attack1", new[] { "attack", "slash", "melee", "punch", "swing", "strike" }, new[] { "heavy", "jump", "power" }),
        ("Attack2", new[] { "attack", "slash", "melee", "kick", "swing", "strike" }, new[] { "heavy", "jump", "power" }),
        ("Attack3", new[] { "attack", "slash", "melee", "combo", "swing", "strike" }, new[] { "heavy", "jump", "power" }),
        ("Heavy", new[] { "heavy", "power", "smash", "jumpattack", "jump attack" }, new[] { "idle", "hit" }),
        ("Dodge", new[] { "dodge", "roll", "evade" }, new string[0]),
        ("Guard", new[] { "block", "guard", "shield" }, new string[0]),
        ("Hit", new[] { "gethit", "get hit", "hitreact", "hit", "damage", "stagger" }, new[] { "death" }),
        ("Death", new[] { "death", "die", "dying" }, new string[0])
    };

    [MenuItem("Lamplit/Link Character Packs")]
    private static void LinkCharacters()
    {
        Directory.CreateDirectory("Assets/Resources");
        Directory.CreateDirectory(Output);
        AssetDatabase.Refresh();

        CharacterModelLibrary library = AssetDatabase.LoadAssetAtPath<CharacterModelLibrary>(LibraryPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<CharacterModelLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
        }

        List<(string Path, GameObject Prefab)> characters = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => !path.StartsWith("Assets/Generated"))
            .Select(path => (path, AssetDatabase.LoadAssetAtPath<GameObject>(path)))
            .Where(item => item.Item2 != null && item.Item2.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
            .ToList();

        HashSet<string> used = new HashSet<string>();
        int linked = 0;
        foreach ((string role, string[] words) in Roles)
        {
            if (library.models.Any(m => m.id == role && m.prefab != null)) continue;   // Your own choice stays.

            (string Path, GameObject Prefab) pick = words
                .Select(word => characters.FirstOrDefault(c => !used.Contains(c.Path) &&
                    Plain(c.Path).Contains(word)))
                .FirstOrDefault(c => c.Prefab != null);
            if (pick.Prefab == null)
            {
                Debug.LogWarning("Character packs: nothing found for " + role + ". The stand-in stays.");
                continue;
            }

            used.Add(pick.Path);
            library.models.RemoveAll(m => m.id == role);
            library.models.Add(new CharacterModel
            {
                id = role, prefab = pick.Prefab, controller = BuildAnimator(role, pick.Path)
            });
            linked++;
            Debug.Log("Character packs: " + role + " <- " + pick.Path, pick.Prefab);
        }

        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
        Selection.activeObject = library;
        Debug.Log("Character packs: " + linked + " linked. Check the choices in the Inspector and swap any you like.");
    }

    private static string Plain(string text) => text.ToLowerInvariant().Replace('_', ' ').Replace('-', ' ');

    private static RuntimeAnimatorController BuildAnimator(string role, string prefabPath)
    {
        // Assets/Vendor/Pack is where a pack keeps its clips. One level up is enough for most layouts.
        string folder = Path.GetDirectoryName(prefabPath).Replace('\\', '/');
        List<AnimationClip> clips = Clips(folder);
        for (int i = 0; i < 2 && clips.Count < 4 && folder.Count(c => c == '/') > 1; i++)
        {
            folder = Path.GetDirectoryName(folder).Replace('\\', '/');
            clips = Clips(folder);
        }

        AnimatorController controller =
            AnimatorController.CreateAnimatorControllerAtPath(Output + "/" + role + ".controller");
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        HashSet<AnimationClip> taken = new HashSet<AnimationClip>();
        foreach ((string state, string[] yes, string[] no) in States)
        {
            // Shorter names are usually the plain version: "attack1" before "attack1 root motion left".
            AnimationClip clip = clips
                .Where(c => !taken.Contains(c) && yes.Any(w => Plain(c.name).Contains(w)) &&
                            !no.Any(w => Plain(c.name).Contains(w)))
                .OrderBy(c => Plain(c.name).Contains("root") ? 1 : 0)
                .ThenBy(c => c.name.Length)
                .FirstOrDefault();
            if (clip == null) continue;

            taken.Add(clip);
            AnimatorState added = machine.AddState(state);
            added.motion = clip;
            if (state == "Idle") machine.defaultState = added;
        }

        Debug.Log(role + ": " + taken.Count + " of " + States.Length + " states filled from " + folder);
        return controller;
    }

    private static List<AnimationClip> Clips(string folder)
    {
        return AssetDatabase.FindAssets("t:AnimationClip", new[] { folder })
            .Select(AssetDatabase.GUIDToAssetPath).Distinct()
            .SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<AnimationClip>()
            .Where(clip => !clip.name.StartsWith("__preview")).Distinct().ToList();
    }

    /// <summary>
    /// Select folders or prefabs from a city pack in the Project window first. They are sorted by size:
    /// towers, street buildings and houses. The generated city then uses them wherever they fit.
    /// </summary>
    [MenuItem("Lamplit/Link Selected City Buildings")]
    private static void LinkBuildings()
    {
        const string path = "Assets/Resources/CityBuildings.asset";
        Directory.CreateDirectory("Assets/Resources");
        CityBuildingLibrary library = AssetDatabase.LoadAssetAtPath<CityBuildingLibrary>(path);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<CityBuildingLibrary>();
            AssetDatabase.CreateAsset(library, path);
        }

        int added = 0;
        foreach (GameObject prefab in Selection.GetFiltered<GameObject>(SelectionMode.DeepAssets))
        {
            if (library.buildings.Any(b => b.prefab == prefab)) continue;

            GameObject copy = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                Renderer[] parts = copy.GetComponentsInChildren<Renderer>();
                if (parts.Length == 0) continue;

                Bounds bounds = parts[0].bounds;
                foreach (Renderer part in parts) bounds.Encapsulate(part.bounds);
                Vector3 size = bounds.size;
                bool building = size.y > 3f && Mathf.Min(size.x, size.z) > 4f && Mathf.Max(size.x, size.z) < 45f;
                if (!building) continue;

                library.buildings.Add(new CityBuilding
                {
                    prefab = prefab, size = size,
                    pivot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z),
                    kind = size.y > 34f ? CityBuildingKind.Tower : size.y > 9f ? CityBuildingKind.Street : CityBuildingKind.House
                });
                added++;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(copy);
            }
        }

        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
        Selection.activeObject = library;
        Debug.Log(added > 0
            ? "City buildings: " + added + " added."
            : "City buildings: nothing suitable in the selection. Select the pack's prefab folder first.");
    }
}
