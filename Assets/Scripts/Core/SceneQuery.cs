using UnityEngine;

/// <summary>Finds active scene objects without the sort argument that newer Unity versions deprecate.</summary>
public static class SceneQuery
{
    public static T[] All<T>() where T : UnityEngine.Object
    {
#if UNITY_6000_4_OR_NEWER
        return UnityEngine.Object.FindObjectsByType<T>();
#else
        return UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
#endif
    }
}
