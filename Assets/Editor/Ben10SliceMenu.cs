using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Ben10SliceMenu
{
    [MenuItem("Ben10/Build Vertical Slice Scene")]
    private static void BuildScene()
    {
        if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        EnsureTagsAndLayers();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Selection.activeGameObject =
            new GameObject("DenseVerticalSliceBuilder", typeof(DenseVerticalSliceBuilder));
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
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
