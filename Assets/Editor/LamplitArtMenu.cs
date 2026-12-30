using System.IO;
using UnityEditor;
using UnityEngine;

/// Copies the free material and prop library from the older project next door. It only reads there; nothing is moved or changed.
public static class LamplitArtMenu
{
    [MenuItem("Lamplit/Connect Art From Old Project")]
    private static void Connect()
    {
        string here = Path.GetFullPath(Path.Combine(Application.dataPath, "Art"));
        string old = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "My project", "Assets", "Art"));
        if (!Directory.Exists(old))
        {
            old = EditorUtility.OpenFolderPanel("Choose the Assets/Art folder of the older project", "", "Art");
            if (string.IsNullOrEmpty(old) || !Directory.Exists(old))
            {
                return;
            }
        }

        string[] files = Directory.GetFiles(old, "*", SearchOption.AllDirectories);
        long bytes = 0;
        foreach (string file in files)
        {
            bytes += new FileInfo(file).Length;
        }

        if (!EditorUtility.DisplayDialog("Lamplit", $"Copy {files.Length} files ({bytes / 1048576} MB) from\n{old}\n\nThe older project is not changed.", "Copy", "Cancel"))
        {
            return;
        }

        int copied = 0;
        try
        {
            for (int i = 0; i < files.Length; i++)
            {
                string to = Path.Combine(here, Path.GetRelativePath(old, files[i]));
                if (EditorUtility.DisplayCancelableProgressBar("Lamplit", Path.GetFileName(files[i]), i / (float)files.Length))
                {
                    break;
                }

                if (File.Exists(to))
                {
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Copy(files[i], to);
                copied++;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            AssetDatabase.Refresh();
        }

        Debug.Log($"Lamplit: {copied} art files copied, {files.Length - copied} were here already or skipped.");
    }
}
