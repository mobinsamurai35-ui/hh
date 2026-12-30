using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Downloads the free store packs the owner of the game chose and has added to his own account, the same way the Package Manager's
/// Download button does. Nothing is imported here: a list of what is inside each pack is written to TestPictures/store.txt first.
/// </summary>
public static class LamplitStorePacks
{
    private static readonly Dictionary<long, string> Chosen = new Dictionary<long, string>
    {
        { 142076, "Conifers BOTD" }, { 138810, "Grass Flowers Pack Free" }, { 305629, "Customizable Rocks and Cliffs PBR Sample" },
        { 229716, "European Forests Realistic Trees" }, { 294699, "Blocky Cliff Formations" }
    };

    private static readonly BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;
    private static string Report => Path.Combine(Directory.GetCurrentDirectory(), "TestPictures", "store.txt");
    private static object downloads, cache;
    private static double next;

    private static object Service(string name)
    {
        Assembly editor = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetType("UnityEditor.PackageManager.UI.Internal.ServicesContainer") != null);
        Type box = editor.GetType("UnityEditor.PackageManager.UI.Internal.ServicesContainer");
        object container = null;
        for (Type t = box; t != null && container == null; t = t.BaseType) container = t.GetProperty("instance", Any)?.GetValue(null);
        MethodInfo resolve = box.GetMethods(Any).First(m => m.Name == "Resolve" && m.IsGenericMethod);
        return resolve.MakeGenericMethod(editor.GetType("UnityEditor.PackageManager.UI.Internal." + name)).Invoke(container, null);
    }

    private static object Ask(object on, string method, long id) =>
        on.GetType().GetMethods(Any).First(m => m.Name == method && m.GetParameters().Length == 1).Invoke(on, new object[] { id });

    private static string Text(object on, string field)
    {
        if (on == null) return "";
        Type type = on.GetType();
        return (type.GetField(field, Any)?.GetValue(on) ?? type.GetProperty(field, Any)?.GetValue(on))?.ToString() ?? "";
    }

    [MenuItem("Lamplit/Download Chosen Store Packs")]
    private static void Download()
    {
        downloads = Service("IAssetStoreDownloadManager");
        cache = Service("IAssetStoreCache");
        List<long> owned = Chosen.Keys.Where(id => Ask(cache, "GetPurchaseInfo", id) != null).ToList();
        List<long> wanted = owned.Where(id => !File.Exists(Text(Ask(cache, "GetLocalInfo", id), "packagePath"))).ToList();
        if (wanted.Count > 0)
        {
            MethodInfo start = downloads.GetType().GetMethods(Any).First(m => m.Name == "Download" && m.ReturnType == typeof(bool) && m.GetParameters().Length == 1);
            start.Invoke(downloads, new object[] { wanted });
        }

        EditorApplication.update -= Watch;
        EditorApplication.update += Watch;
        next = 0;
    }

    private static void Watch()
    {
        if (EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + 4;

        StringBuilder text = new StringBuilder();
        bool busy = false;
        foreach (KeyValuePair<long, string> pack in Chosen)
        {
            object purchase = Ask(cache, "GetPurchaseInfo", pack.Key);
            object going = Ask(downloads, "GetDownloadOperation", pack.Key);
            string path = Text(Ask(cache, "GetLocalInfo", pack.Key), "packagePath");
            bool here = File.Exists(path);
            bool working = going != null && Text(going, "isInProgress") == "True";
            busy |= working;
            text.AppendLine(pack.Key + " " + pack.Value + ": " + (purchase == null ? "NOT IN MY ASSETS" : here && !working ? "READY " + path
                : going == null ? "waiting" : Text(going, "state") + " " + (100f * float.Parse(Text(going, "progressPercentage"))).ToString("0") + "% " + Text(going, "errorMessage")));
        }

        text.AppendLine(busy ? "WORKING" : "END");
        File.WriteAllText(Report, text.ToString());
        if (!busy && EditorApplication.timeSinceStartup > 30) EditorApplication.update -= Watch;
    }

    /// <summary>What is in the packs that have come: every script or library by name, and how many of everything else.</summary>
    [MenuItem("Lamplit/List Chosen Store Packs")]
    private static void Contents()
    {
        cache = Service("IAssetStoreCache");
        StringBuilder text = new StringBuilder();
        foreach (KeyValuePair<long, string> pack in Chosen)
        {
            string path = Text(Ask(cache, "GetLocalInfo", pack.Key), "packagePath");
            if (!File.Exists(path)) continue;

            List<string> names = Names(path);
            text.AppendLine("== " + pack.Value + ", " + names.Count + " files, " + new FileInfo(path).Length / 1048576 + " MB");
            foreach (IGrouping<string, string> kind in names.GroupBy(n => Path.GetExtension(n).ToLowerInvariant()).OrderByDescending(g => g.Count()))
            {
                text.AppendLine("   " + kind.Key + " x " + kind.Count());
            }

            foreach (string code in names.Where(n => n.EndsWith(".cs") || n.EndsWith(".dll") || n.EndsWith(".asmdef") || n.EndsWith(".unitypackage"))) text.AppendLine("   CODE " + code);
            foreach (string thing in names.Where(n => n.EndsWith(".prefab"))) text.AppendLine("   " + thing);
        }

        text.AppendLine("END");
        File.WriteAllText(Report.Replace("store.txt", "store_contents.txt"), text.ToString());
    }

    // Code from strangers never enters the project, nor what is made for another renderer, nor demo scenes.
    private static readonly string[] Unwanted = { ".cs", ".dll", ".asmdef", ".asmref", ".js", ".unitypackage", ".unity", ".html", ".pdf", ".txt", ".md" };
    private static readonly string[] Elsewhere = { "/hdrp", "/standard/", "built-in", "builtin", "/demo", "_hdrp", "hdrp_" };

    private static bool Welcome(string path)
    {
        string low = path.ToLowerInvariant();
        return !Unwanted.Any(low.EndsWith) && !Elsewhere.Any(low.Contains);
    }

    /// <summary>Copies the wanted part of every pack that has come into a package of its own and imports that.</summary>
    [MenuItem("Lamplit/Import Chosen Store Packs")]
    private static void Import()
    {
        cache = Service("IAssetStoreCache");
        string done = Report.Replace("store.txt", "store_imported.txt");
        string already = File.Exists(done) ? File.ReadAllText(done) : "";
        foreach (KeyValuePair<long, string> pack in Chosen)
        {
            string path = Text(Ask(cache, "GetLocalInfo", pack.Key), "packagePath");
            if (!File.Exists(path) || already.Contains(pack.Key.ToString())) continue;

            string kept = Path.Combine(Directory.GetCurrentDirectory(), "Temp", pack.Key + ".unitypackage");
            int count = Filter(path, kept);
            AssetDatabase.ImportPackage(kept, false);
            File.AppendAllText(done, pack.Key + " " + pack.Value + ", " + count + " assets\n");
        }
    }

    private static int Filter(string from, string to)
    {
        Dictionary<string, string> paths = new Dictionary<string, string>();
        Walk(from, (name, size, body) =>
        {
            if (name.EndsWith("/pathname")) paths[Folder(name)] = Encoding.UTF8.GetString(body(), 0, (int)size).Split('\n')[0];
        });
        using GZipStream tape = new GZipStream(File.Create(to), System.IO.Compression.CompressionLevel.Fastest);
        Walk(from, (name, size, body) =>
        {
            if (!paths.TryGetValue(Folder(name), out string path) || !Welcome(path)) return;
            byte[] data = body();
            tape.Write(lastHead, 0, 512);
            tape.Write(data, 0, data.Length);
        });
        tape.Write(new byte[1024], 0, 1024);
        return paths.Values.Count(Welcome);
    }

    private static readonly byte[] lastHead = new byte[512];

    private static string Folder(string name)
    {
        string trimmed = name.StartsWith("./") ? name.Substring(2) : name;
        int cut = trimmed.IndexOf('/');
        return cut < 0 ? trimmed : trimmed.Substring(0, cut);
    }

    private static void Walk(string package, Action<string, long, Func<byte[]>> each)
    {
        using GZipStream tape = new GZipStream(File.OpenRead(package), CompressionMode.Decompress);
        while (Fill(tape, lastHead, 512))
        {
            string name = Encoding.ASCII.GetString(lastHead, 0, 100).TrimEnd('\0');
            if (name.Length == 0) return;
            long size = Convert.ToInt64(Encoding.ASCII.GetString(lastHead, 124, 12).Trim('\0', ' ').PadLeft(1, '0'), 8);
            byte[] data = null;
            byte[] Body()
            {
                if (data != null) return data;
                data = new byte[(size + 511) / 512 * 512];
                Fill(tape, data, data.Length);
                return data;
            }

            each(name, size, Body);
            Body();
        }
    }

    /// <summary>A package is a zipped tape: a folder for each asset, with its real path in a small file called pathname.</summary>
    private static List<string> Names(string package)
    {
        List<string> names = new List<string>();
        using GZipStream tape = new GZipStream(File.OpenRead(package), CompressionMode.Decompress);
        byte[] head = new byte[512];
        byte[] skip = new byte[1 << 20];
        while (Fill(tape, head, 512))
        {
            string name = Encoding.ASCII.GetString(head, 0, 100).TrimEnd('\0');
            if (name.Length == 0) break;
            long size = Convert.ToInt64(Encoding.ASCII.GetString(head, 124, 12).Trim('\0', ' ').PadLeft(1, '0'), 8);
            long left = (size + 511) / 512 * 512;
            if (name.EndsWith("/pathname") && size < 4096)
            {
                byte[] body = new byte[left];
                Fill(tape, body, (int)left);
                names.Add(Encoding.UTF8.GetString(body, 0, (int)size).Split('\n')[0]);
                continue;
            }

            while (left > 0)
            {
                int read = tape.Read(skip, 0, (int)Math.Min(left, skip.Length));
                if (read <= 0) return names;
                left -= read;
            }
        }

        return names;
    }

    private static bool Fill(Stream from, byte[] into, int count)
    {
        int at = 0;
        while (at < count)
        {
            int read = from.Read(into, at, count - at);
            if (read <= 0) return false;
            at += read;
        }

        return true;
    }
}
