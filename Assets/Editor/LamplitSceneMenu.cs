using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LamplitSceneMenu
{
    [MenuItem("Lamplit/Build Vertical Slice Scene")]
    private static void BuildScene()
    {
        if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        EnsureTagsAndLayers();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Selection.activeGameObject =
            new GameObject("CityBuilder", typeof(CityBuilder));
        if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), Place);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Place, true) };
    }

    private const string Place = "Assets/Scenes/Lamplit.unity";

    /// <summary>When Unity opens on an empty page, the game's scene is put there. A scene the owner has open is left alone.</summary>
    [InitializeOnLoadMethod]
    private static void OpenWithTheEditor()
    {
        if (Application.isBatchMode || SessionState.GetBool("Lamplit.Opened", false)) return;

        SessionState.SetBool("Lamplit.Opened", true);
        EditorApplication.delayCall += () =>
        {
            UnityEngine.SceneManagement.Scene open = EditorSceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || !string.IsNullOrEmpty(open.path) || open.isDirty || Object.FindAnyObjectByType<CityBuilder>() != null) return;

            if (System.IO.File.Exists(Place)) EditorSceneManager.OpenScene(Place);
            else BuildScene();
        };
    }

    private static void EnsureTagsAndLayers()
    {
        SerializedObject settings = new SerializedObject(
            AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);

        SerializedProperty tags = settings.FindProperty("tags");
        if (!Contains(tags, "Enemy"))
        {
            tags.InsertArrayElementAtIndex(tags.arraySize);
            tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = "Enemy";
        }

        SerializedProperty layers = settings.FindProperty("layers");
        foreach (string layerName in new[] { "Player", "Enemy" })
        {
            if (Contains(layers, layerName))
            {
                continue;
            }

            for (int i = 6; i < layers.arraySize; i++)
            {
                SerializedProperty slot = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(slot.stringValue))
                {
                    slot.stringValue = layerName;
                    break;
                }
            }
        }

        settings.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
    }

    private static bool Contains(SerializedProperty array, string value)
    {
        for (int i = 0; i < array.arraySize; i++)
        {
            if (array.GetArrayElementAtIndex(i).stringValue == value)
            {
                return true;
            }
        }

        return false;
    }
}
