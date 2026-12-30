using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;

/// <summary>
/// Where the time goes. At a place it writes the frame rate, the time of the main thread, render thread and graphics card,
/// the costliest scripts and engine jobs, the memory thrown away every frame, and the meshes that weigh most in the picture.
/// </summary>
public static class LamplitSpeed
{
    private sealed class Cost
    {
        public float Self, Total, Waste;
        public int Calls;
    }

    public static IEnumerator At(string where, StringBuilder report)
    {
        ProfilerDriver.enabled = false;
        yield return 1.5f;

        List<float> frames = new List<float>();
        FrameTiming[] timing = new FrameTiming[1];
        double main = 0, render = 0, card = 0;
        int timed = 0, last = Time.frameCount;
        double until = EditorApplication.timeSinceStartup + 2.5;
        while (EditorApplication.timeSinceStartup < until)
        {
            FrameTimingManager.CaptureFrameTimings();
            if (Time.frameCount != last)
            {
                last = Time.frameCount;
                frames.Add(Time.unscaledDeltaTime * 1000f);
                if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
                {
                    main += timing[0].cpuMainThreadFrameTime;
                    render += timing[0].cpuRenderThreadFrameTime;
                    card += timing[0].gpuFrameTime;
                    timed++;
                }
            }

            yield return null;
        }

        timed = Mathf.Max(1, timed);
        report.AppendLine();
        report.AppendLine("=== " + where + ": " + Spread(frames) + "   main " + (main / timed).ToString("0.00") + "  render " + (render / timed).ToString("0.00") + "  card " + (card / timed).ToString("0.00") + " ms");
        report.AppendLine("draws " + UnityStats.drawCalls + "  setpass " + UnityStats.setPassCalls + "  shadow casters " + UnityStats.shadowCasters +
            "  triangles " + (UnityStats.triangles / 1000) + "k  textures in use " + (UnityStats.usedTextureMemorySize >> 20) + " MB");

        ProfilerDriver.ClearAllFrames();
        ProfilerDriver.profileEditor = false;
        ProfilerDriver.enabled = true;
        yield return 0.8f;
        ProfilerDriver.enabled = false;
        yield return null;
        Read(report);
        Meshes(report);
    }

    public static string Spread(List<float> frames)
    {
        if (frames.Count < 3) return "no frames";

        List<float> sorted = frames.OrderBy(f => f).ToList();
        float At(float part) => sorted[Mathf.Min(sorted.Count - 1, (int)(part * sorted.Count))];
        return (1000f / frames.Average()).ToString("0") + " fps, middle " + At(0.5f).ToString("0.0") + " ms, 95% " + At(0.95f).ToString("0.0") + ", 99% " + At(0.99f).ToString("0.0") +
               ", worst " + sorted[sorted.Count - 1].ToString("0.0") + " of " + frames.Count;
    }

    private static void Read(StringBuilder report)
    {
        Dictionary<string, Cost> costs = new Dictionary<string, Cost>();
        int from = Mathf.Max(ProfilerDriver.firstFrameIndex + 2, ProfilerDriver.lastFrameIndex - 40), to = ProfilerDriver.lastFrameIndex - 1, read = 0;
        List<int> children = new List<int>();
        for (int frame = from; frame <= to; frame++)
        {
            using (HierarchyFrameDataView data = ProfilerDriver.GetHierarchyFrameDataView(frame, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnDontSort, false))
            {
                if (data == null || !data.valid) continue;

                read++;
                Stack<int> open = new Stack<int>();
                open.Push(data.GetRootItemID());
                while (open.Count > 0)
                {
                    int item = open.Pop();
                    string name = data.GetItemName(item);
                    if (name == "EditorLoop" || name.StartsWith("Profiler.")) continue;

                    if (!costs.TryGetValue(name, out Cost cost)) costs[name] = cost = new Cost();
                    cost.Self += data.GetItemColumnDataAsSingle(item, HierarchyFrameDataView.columnSelfTime);
                    cost.Total += data.GetItemColumnDataAsSingle(item, HierarchyFrameDataView.columnTotalTime);
                    cost.Waste += data.GetItemColumnDataAsSingle(item, HierarchyFrameDataView.columnGcMemory);
                    cost.Calls += (int)data.GetItemColumnDataAsSingle(item, HierarchyFrameDataView.columnCalls);
                    if (!data.HasItemChildren(item)) continue;

                    children.Clear();
                    data.GetItemChildren(item, children);
                    foreach (int child in children) open.Push(child);
                }
            }
        }

        if (read == 0)
        {
            report.AppendLine("the profiler gave no frames");
            return;
        }

        string Line(KeyValuePair<string, Cost> c) => "   " + (c.Value.Total / read).ToString("0.000") + " ms  self " + (c.Value.Self / read).ToString("0.000") + "  waste " + (c.Value.Waste / read).ToString("0") + " B  x" +
            (c.Value.Calls / (float)read).ToString("0.#") + "  " + c.Key;
        bool Ours(string name) => name.Contains("()") && !name.StartsWith("UnityEngine.") && !name.StartsWith("UnityEditor");
        report.AppendLine("engine, by its own time (" + read + " frames):");
        foreach (KeyValuePair<string, Cost> c in costs.Where(c => !Ours(c.Key)).OrderByDescending(c => c.Value.Self).Take(22)) report.AppendLine(Line(c));
        report.AppendLine("scripts:");
        foreach (KeyValuePair<string, Cost> c in costs.Where(c => Ours(c.Key)).OrderByDescending(c => c.Value.Total).Take(24)) report.AppendLine(Line(c));
        report.AppendLine("waste each frame:");
        foreach (KeyValuePair<string, Cost> c in costs.Where(c => c.Value.Waste / read > 40f).OrderByDescending(c => c.Value.Waste).Take(14)) report.AppendLine(Line(c));
    }

    /// <summary>Starts keeping frames. Slowest then says what the long ones were busy with.</summary>
    public static void Keep()
    {
        // The editor keeps 300 frames; three times as many are wanted here. The setting has no public door.
        System.Type settings = typeof(ProfilerDriver).Assembly.GetTypes().FirstOrDefault(t => t.Name == "ProfilerUserSettings");
        settings?.GetProperty("frameCount", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)?.SetValue(null, 2000);
        ProfilerDriver.ClearAllFrames();
        ProfilerDriver.profileEditor = false;
        ProfilerDriver.enabled = true;
    }

    public static void Slowest(string where, StringBuilder report, int most = 7)
    {
        ProfilerDriver.enabled = false;
        List<(int frame, float time)> frames = new List<(int, float)>();
        for (int frame = ProfilerDriver.firstFrameIndex + 1; frame < ProfilerDriver.lastFrameIndex; frame++)
        {
            using (HierarchyFrameDataView data = ProfilerDriver.GetHierarchyFrameDataView(frame, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnDontSort, false))
            {
                if (data == null || !data.valid) continue;

                List<int> top = new List<int>();
                data.GetItemChildren(data.GetRootItemID(), top);
                frames.Add((frame, top.Where(i => data.GetItemName(i) != "EditorLoop").Sum(i => data.GetItemColumnDataAsSingle(i, HierarchyFrameDataView.columnTotalTime))));
            }
        }

        report.AppendLine();
        report.AppendLine("=== long frames, " + where + ": " + frames.Count(f => f.time > 16f) + " above 16 ms of " + frames.Count);
        foreach ((int frame, float time) in frames.OrderByDescending(f => f.time).Take(most))
        {
            report.AppendLine(" frame " + (frame - ProfilerDriver.firstFrameIndex) + ": " + time.ToString("0.0") + " ms");
            using (HierarchyFrameDataView data = ProfilerDriver.GetHierarchyFrameDataView(frame, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnTotalTime, false))
            {
                List<(string name, float self, float total, float waste)> all = new List<(string, float, float, float)>();
                Stack<int> open = new Stack<int>();
                open.Push(data.GetRootItemID());
                List<int> children = new List<int>();
                while (open.Count > 0)
                {
                    int item = open.Pop();
                    string name = data.GetItemName(item);
                    if (name == "EditorLoop") continue;

                    all.Add((name, data.GetItemColumnDataAsSingle(item, HierarchyFrameDataView.columnSelfTime), data.GetItemColumnDataAsSingle(item, HierarchyFrameDataView.columnTotalTime), data.GetItemColumnDataAsSingle(item, HierarchyFrameDataView.columnGcMemory)));
                    if (!data.HasItemChildren(item)) continue;

                    children.Clear();
                    data.GetItemChildren(item, children);
                    foreach (int child in children) open.Push(child);
                }

                foreach ((string name, float self, float total, float waste) in all.OrderByDescending(a => a.self).Take(7)) report.AppendLine("     self " + self.ToString("0.0") + "  " + name);
                foreach ((string name, float self, float total, float waste) in all.Where(a => a.name.Contains("()") && a.total > 2f).OrderByDescending(a => a.total).Take(6)) report.AppendLine("     in " + total.ToString("0.0") + "  waste " + (waste / 1024f).ToString("0") + " KB  " + name);
            }
        }
    }

    private static void Meshes(StringBuilder report)
    {
        Dictionary<string, (long triangles, int count, int shadows)> seen = new Dictionary<string, (long, int, int)>();
        long all = 0;
        int renderers = 0;
        foreach (Renderer part in Object.FindObjectsByType<Renderer>())
        {
            if (!part.enabled || !part.isVisible) continue;

            Mesh mesh = part is SkinnedMeshRenderer skin ? skin.sharedMesh : part.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (mesh == null) continue;

            long triangles = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) triangles += mesh.GetIndexCount(i) / 3;
            all += triangles;
            renderers++;
            string name = (part is SkinnedMeshRenderer ? "skin " : "") + mesh.name;
            seen.TryGetValue(name, out (long triangles, int count, int shadows) sum);
            seen[name] = (sum.triangles + triangles, sum.count + 1, sum.shadows + (part.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off ? 0 : 1));
        }

        report.AppendLine("in the picture: " + renderers + " renderers, " + all / 1000 + "k triangles before shadows");
        foreach (KeyValuePair<string, (long triangles, int count, int shadows)> s in seen.OrderByDescending(s => s.Value.triangles).Take(16))
        {
            report.AppendLine("   " + s.Value.triangles / 1000 + "k  x" + s.Value.count + "  shadows " + s.Value.shadows + "  " + s.Key);
        }

        Light[] lights = Object.FindObjectsByType<Light>();
        report.AppendLine("lights on " + lights.Count(l => l.isActiveAndEnabled && l.intensity > 0f) + ", with shadows " + lights.Count(l => l.isActiveAndEnabled && l.shadows != LightShadows.None) +
            "; animators " + Object.FindObjectsByType<Animator>().Count(a => a.isActiveAndEnabled) + "; particle systems " + Object.FindObjectsByType<ParticleSystem>().Count(p => p.IsAlive()) +
            "; objects " + Object.FindObjectsByType<Transform>().Length + "; colliders " + Object.FindObjectsByType<Collider>().Length + "; sounds playing " + Object.FindObjectsByType<AudioSource>().Count(a => a.isPlaying));
    }

    public static void Memory(StringBuilder report)
    {
        report.AppendLine();
        report.AppendLine("=== memory: used " + (Profiler.GetTotalAllocatedMemoryLong() >> 20) + " MB, graphics " + (Profiler.GetAllocatedMemoryForGraphicsDriver() >> 20) + " MB, scripts " + (Profiler.GetMonoUsedSizeLong() >> 20) + " MB");
        Weigh<Texture>("textures", report);
        Weigh<Mesh>("meshes", report);
        Weigh<AudioClip>("sounds", report);
        Weigh<AnimationClip>("moves", report);
    }

    private static void Weigh<T>(string name, StringBuilder report) where T : Object
    {
        List<(string name, long size)> things = Resources.FindObjectsOfTypeAll<T>()
            .Where(t => { string path = AssetDatabase.GetAssetPath(t); return path == "" ? (t.hideFlags & HideFlags.HideAndDontSave) != HideFlags.HideAndDontSave : path.StartsWith("Assets/"); })
            .Select(t => (t.name + (t is Texture p ? " " + p.width + "x" + p.height : "") + (AssetDatabase.GetAssetPath(t) == "" ? " (made)" : ""), Profiler.GetRuntimeMemorySizeLong(t))).ToList();
        report.AppendLine(name + ": " + things.Count + ", " + (things.Sum(t => t.size) >> 20) + " MB");
        foreach ((string thing, long size) in things.OrderByDescending(t => t.size).Take(14)) report.AppendLine("   " + (size / 1048576f).ToString("0.0") + " MB  " + thing);
    }
}
