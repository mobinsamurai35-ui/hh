using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Profiling;

/// <summary>
/// Play-mode smoke test + performance report for the vertical slice.
/// MANUAL / BATCH ONLY. It never auto-starts and NEVER stops or exits an interactive Play session.
///   - In the Editor: press Play, then use "Ben10 > Validate Play Mode". It measures for ~8.5 s,
///     writes the report, and leaves the game running until you stop it yourself. If you stop Play
///     before it finishes, the run is cancelled quietly and nothing is left hooked.
///   - Headless: Unity.exe -batchmode -projectPath ... -executeMethod Ben10Validation.RunFromBatch
///     (do NOT pass -quit; the batch run enters Play Mode, measures, writes the report and exits by itself).
/// Writes %TEMP%/opencode/ben10_validation.txt (and Assets/Data/validation_report.txt).
/// </summary>
public static class Ben10Validation
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private static readonly List<string> Errors = new List<string>();
    private static readonly List<string> Warnings = new List<string>();

    // Enter Play Mode Options have domain reload disabled in this project, so statics/events survive
    // between Play sessions. Only an explicit RunFromMenu/RunFromBatch call arms a validation session.
    private static bool sessionActive;
    private static bool batchSession;
    private static int framesStart;
    private static double timeStart;
    private static float minFps = 999f;
    private static float maxFps;
    private static readonly List<float> FrameTimes = new List<float>();
    private static bool logged;
    private static bool finished;
    private static double nextStage;
    private static int stage;
    private static ProfilerRecorder drawCallsRec, setPassRec, trisRec;
    private static long maxDrawCalls, maxSetPass, maxRenderedTris;

    [MenuItem("Ben10/Validate Play Mode", true)]
    private static bool CanRunFromMenu()
    {
        // Available both in and out of Play Mode; RunFromMenu only measures an already-running game
        // and never changes the Play Mode state.
        return !sessionActive && !Application.isBatchMode;
    }

    [MenuItem("Ben10/Validate Play Mode")]
    public static void RunFromMenu()
    {
        if (sessionActive || Application.isBatchMode)
        {
            return;
        }

        if (!EditorApplication.isPlaying)
        {
            Debug.LogWarning("[VALIDATION] Press Play first, then run Ben10 > Validate Play Mode. " +
                             "It only measures the running game and will not start or stop Play Mode.");
            return;
        }

        try
        {
            Begin(false);
        }
        catch (Exception e)
        {
            Cancel("Failed to start validation: " + e.Message);
        }
    }

    public static void RunFromBatch()
    {
        if (!Application.isBatchMode || sessionActive)
        {
            Debug.LogWarning("[VALIDATION] RunFromBatch is only for -batchmode runs.");
            return;
        }

        try
        {
            Begin(true);
        }
        catch (Exception e)
        {
            WriteReport("VALIDATION FAILED TO START: " + e);
            EditorApplication.Exit(1);
        }
    }

    private static string ReportPath()
    {
        return Path.Combine(Path.Combine(Path.GetTempPath(), "opencode"), "ben10_validation.txt");
    }

    private static void Begin(bool batch)
    {
        if (sessionActive) return;

        Errors.Clear();
        Warnings.Clear();
        FrameTimes.Clear();
        finished = false;
        logged = false;
        stage = 0;
        minFps = 999f;
        maxFps = 0f;
        batchSession = batch;
        sessionActive = true;

        try
        {
            Application.logMessageReceived += OnLog;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            if (batch)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            maxDrawCalls = maxSetPass = maxRenderedTris = 0;
            DisposeRecorders();
            drawCallsRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            setPassRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            trisRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;

            // Only the headless batch run starts Play Mode; the menu item never does.
            if (batch)
            {
                EditorApplication.EnterPlaymode();
            }
        }
        catch
        {
            // Never leave an armed update callback behind if starting the run failed.
            Cancel("Failed to start validation.");
            throw;
        }
    }

    /// <summary>
    /// If Play Mode is stopped before an interactive run finishes, unhook everything and disarm.
    /// Without this the update callback would survive (domain reload is disabled) and could fire
    /// during a later normal Play session.
    /// </summary>
    private static void OnPlayModeStateChanged(PlayModeStateChange change)
    {
        if (!sessionActive) return;
        if (change == PlayModeStateChange.ExitingPlayMode)
        {
            Cancel("Play Mode stopped before validation finished; no report written.");
        }
    }

    private static void Cancel(string reason)
    {
        if (!sessionActive) return;
        sessionActive = false;
        batchSession = false;
        finished = true;
        stage = 0;
        Unhook();
        Debug.Log("[VALIDATION] Cancelled: " + reason);
    }

    private static void Unhook()
    {
        Application.logMessageReceived -= OnLog;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.update -= Tick;
        DisposeRecorders();
    }

    private static void DisposeRecorders()
    {
        if (drawCallsRec.Valid) drawCallsRec.Dispose();
        if (setPassRec.Valid) setPassRec.Dispose();
        if (trisRec.Valid) trisRec.Dispose();
    }

    private static void OnLog(string condition, string stackTrace, LogType type)
    {
        if (type == LogType.Exception || type == LogType.Error)
        {
            if (!Errors.Contains(condition)) Errors.Add(condition);
        }
        else if (type == LogType.Warning && Warnings.Count < 40)
        {
            if (!Warnings.Contains(condition)) Warnings.Add(condition);
        }
    }

    private static void Tick()
    {
        if (finished || !sessionActive) return;
        double now = EditorApplication.timeSinceStartup;

        if (!EditorApplication.isPlaying)
        {
            if (!batchSession)
            {
                Cancel("Play Mode is not running; no report written.");
            }
            return;
        }

        if (stage == 0)
        {
            stage = 1;
            nextStage = now + 2.5;   // Let Awake/Start, probes and the first frames settle.
            return;
        }
        if (stage == 1)
        {
            if (now < nextStage) return;
            stage = 2;
            framesStart = Time.frameCount;
            timeStart = Time.realtimeSinceStartupAsDouble;
            nextStage = now + 6.0;
            return;
        }
        if (stage == 2)
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0f)
            {
                FrameTimes.Add(dt);
                float fps = 1f / dt;
                if (fps < minFps) minFps = fps;
                if (fps > maxFps) maxFps = fps;
            }
            if (drawCallsRec.Valid) maxDrawCalls = Math.Max(maxDrawCalls, drawCallsRec.LastValue);
            if (setPassRec.Valid) maxSetPass = Math.Max(maxSetPass, setPassRec.LastValue);
            if (trisRec.Valid) maxRenderedTris = Math.Max(maxRenderedTris, trisRec.LastValue);
            if (now < nextStage) return;
            Collect();
            // Write the report and disarm. Interactive Play Mode keeps running; only the headless
            // batch editor exits (from Finish).
            Finish();
            return;
        }
    }

    private static void Collect()
    {
        if (logged) return;
        logged = true;
        double elapsed = Math.Max(0.0001, Time.realtimeSinceStartupAsDouble - timeStart);
        int frames = Math.Max(0, Time.frameCount - framesStart);
        float avgFps = (float)(frames / elapsed);
        FrameTimes.Sort();
        float p95 = FrameTimes.Count > 0 ? FrameTimes[Mathf.Clamp(Mathf.CeilToInt(FrameTimes.Count * 0.95f) - 1, 0, FrameTimes.Count - 1)] : 0f;
        float p99 = FrameTimes.Count > 0 ? FrameTimes[Mathf.Clamp(Mathf.CeilToInt(FrameTimes.Count * 0.99f) - 1, 0, FrameTimes.Count - 1)] : 0f;

        Renderer[] all = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        int activeRenderers = 0;
        long tris = 0, verts = 0;
        HashSet<Material> mats = new HashSet<Material>();
        HashSet<Mesh> meshes = new HashSet<Mesh>();
        Dictionary<string, long> trisBySource = new Dictionary<string, long>();
        int skinned = 0, particle = 0, lights = 0, probes = 0, colliders = 0, missingMesh = 0;
        long mainPassDraws = 0, shadowPassDraws = 0;
        int shadowCasters = 0;
        Dictionary<string, int> nonMeshKinds = new Dictionary<string, int>();

        foreach (Renderer r in all)
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            activeRenderers++;
            Mesh mesh = null;
            string src = "procedural/batch";
            SkinnedMeshRenderer smr = r as SkinnedMeshRenderer;
            if (smr != null) { skinned++; mesh = smr.sharedMesh; src = "skinned:" + r.name; }
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) mesh = mf.sharedMesh;
            if (r is ParticleSystemRenderer) particle++;

            if (mesh != null && meshes.Add(mesh))
            {
                verts += mesh.vertexCount;
            }
            if (mesh != null)
            {
                long mt = 0;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    if (sub < mesh.subMeshCount) mt += (long)(mesh.GetIndexCount(sub) / 3);
                }
                tris += mt;
            }
            else if (!(r is ParticleSystemRenderer))
            {
                missingMesh++;
                string kind = r.GetType().Name;
                if (r.GetComponent<TextMesh>() != null) kind += "+TextMesh";
                if (r.GetComponent<LineRenderer>() != null) kind += "+Line";
                if (r.GetComponent<TrailRenderer>() != null) kind += "+Trail";
                if (r.GetComponent<ParticleSystem>() != null) kind += "+PS";
                if (!nonMeshKinds.ContainsKey(kind)) nonMeshKinds[kind] = 0;
                nonMeshKinds[kind]++;
            }

            // Attribute prefab triangles by walking up to the prefab-like root (child of City / root objects).
            Transform top = r.transform;
            while (top.parent != null && top.parent.name != "City" && top.parent.parent != null) top = top.parent;
            string key = top == null ? "?" : top.name;
            if (!trisBySource.ContainsKey(key)) trisBySource[key] = 0;
            if (mesh != null)
            {
                for (int sub = 0; sub < mesh.subMeshCount; sub++) trisBySource[key] += (long)(mesh.GetIndexCount(sub) / 3);
            }

            // Draw-call model: one draw per active renderer submesh (SRP Batcher does not merge draw calls);
            // shadow casters are drawn once more into the directional light's shadow map.
            int subDraws = mesh != null ? Mathf.Max(1, mesh.subMeshCount) : 1;
            mainPassDraws += subDraws;
            if (r.shadowCastingMode != ShadowCastingMode.Off)
            {
                shadowCasters++;
                shadowPassDraws += subDraws;
            }

            foreach (Material m in r.sharedMaterials)
            {
                if (m != null) mats.Add(m);
            }
        }

        foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (l.enabled) lights++;
        foreach (ReflectionProbe p in UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (p.enabled) probes++;
        foreach (Collider c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (c.enabled) colliders++;

        // Material health: every material referenced by an active renderer plus every catalog material.
        List<Material> allMats = new List<Material>(mats);
        CityArtCatalog catalog = Resources.Load<CityArtCatalog>("Generated/CityArtCatalog");
        if (catalog != null && catalog.materials != null)
        {
            foreach (Material m in catalog.materials) if (m != null && !allMats.Contains(m)) allMats.Add(m);
        }
        List<string> pink = new List<string>();
        List<string> shaderList = new List<string>();
        foreach (Material m in allMats)
        {
            if (m == null) continue;
            Shader s = m.shader;
            bool bad = s == null || s.name == "Hidden/InternalErrorShader" || !s.isSupported || s.name.Contains("InternalError");
            if (!bad)
            {
                // URP 17 leaves the shader on the error shader in the editor when the URP asset failed to compile variants.
                if (m.GetTag("RenderType", false, "") == "" && s.name == "Standard") bad = true;
            }
            if (bad) pink.Add(m.name + " [" + (s == null ? "null shader" : s.name) + "]");
            if (!shaderList.Contains(s == null ? "null" : s.name)) shaderList.Add(s == null ? "null" : s.name);
        }

        Shader skyShader = RenderSettings.skybox != null ? RenderSettings.skybox.shader : null;
        string skyName = skyShader != null ? skyShader.name : "none";
        string skyboxLabel = RenderSettings.skybox != null ? RenderSettings.skybox.name : "none";

        // Missing script check (scene-wide + systems).
        int missingScripts = 0;
        foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
        }

        float fixedStep = Time.fixedDeltaTime;
        int targetFps = Application.targetFrameRate;
        int screenW = Screen.width, screenH = Screen.height;
        string renderPath = "-";
        RenderPipelineAsset rp = QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline;
        if (rp != null) renderPath = rp.GetType().Name + "/" + rp.name;

        // Systems presence.
        string[] required = { "ActionPlayerController", "TrafficSystem", "CitizenAndNPCSpawner", "ParkActivities", "RexEventAndAllyAI", "AtmosphereAndWeather", "GameDirector", "BellwoodWorldUI", "FullMenusUI", "MinimalUltimatrixHUD" };
        List<string> present = new List<string>(), absent = new List<string>();
        foreach (string name in required)
        {
            bool found = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(mb => mb != null && mb.GetType().Name == name);
            if (found) present.Add(name); else absent.Add(name);
        }

        CityArtCatalog cat = catalog;
        int catMats = cat != null && cat.materials != null ? cat.materials.Length : 0;
        int catPrefabs = cat != null && cat.prefabs != null ? cat.prefabs.Length : 0;
        int catSkies = cat != null && cat.skies != null ? cat.skies.Length : 0;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("=== Ben10 Vertical Slice Play-mode validation ===");
        sb.AppendLine("timestamp: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("unity: " + Application.unityVersion + "  batchmode: " + Application.isBatchMode + "  screen: " + screenW + "x" + screenH + "  gfx: " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + ")");
        sb.AppendLine("pipeline: " + renderPath);
        sb.AppendLine();
        sb.AppendLine("-- Performance (measured over " + frames + " frames / " + elapsed.ToString("F2") + " s realtime, 6 s window) --");
        sb.AppendLine("avg FPS: " + avgFps.ToString("F1"));
        sb.AppendLine("min FPS (single frame): " + minFps.ToString("F1") + "  max FPS: " + maxFps.ToString("F1"));
        sb.AppendLine("1% low FPS: " + (p99 > 0 ? (1f / p99).ToString("F1") : "-") + "   5% low FPS: " + (p95 > 0 ? (1f / p95).ToString("F1") : "-"));
        sb.AppendLine("targetFrameRate: " + targetFps + "  vSyncCount: " + QualitySettings.vSyncCount + "  fixedDeltaTime: " + fixedStep.ToString("F4"));
        sb.AppendLine("UnityStats snapshot: drawCalls=" + UnityStats.drawCalls + "  setPassCalls=" + UnityStats.setPassCalls + "  triangles=" + UnityStats.triangles + "   (Editor snapshot only; in batchmode there is no Game View window, so UnityStats/ProfilerRecorder render counters read 0/partial - do not use)");
        sb.AppendLine("draw-call model: main pass " + mainPassDraws + " (1 per active renderer submesh) + shadow pass " + shadowPassDraws + " (" + shadowCasters + " shadow casters, 1 directional light) + 1 skybox + post/UI  => about " + (mainPassDraws + shadowPassDraws + 1) + " draw calls per frame (+post/UI)");
        sb.AppendLine();
        sb.AppendLine("-- Geometry and renderers --");
        sb.AppendLine("active renderers: " + activeRenderers + " (skinned " + skinned + ", particle " + particle + ", non-mesh " + missingMesh + ")");
        sb.AppendLine("non-mesh renderer kinds: " + (nonMeshKinds.Count == 0 ? "none" : string.Join(", ", nonMeshKinds.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + " x" + kv.Value))));
        sb.AppendLine("unique meshes: " + meshes.Count + "  unique active materials: " + mats.Count + "  all checked materials: " + allMats.Count);
        sb.AppendLine("scene triangles (active renderers): " + tris);
        sb.AppendLine("scene vertices: " + verts + "  colliders: " + colliders);
        sb.AppendLine("lights (enabled): " + lights + "  reflection probes: " + probes);
        sb.AppendLine("catalog: materials=" + catMats + " prefabs=" + catPrefabs + " skies=" + catSkies);
        sb.AppendLine();
        sb.AppendLine("-- Top triangle contributors --");
        foreach (KeyValuePair<string, long> kv in trisBySource.OrderByDescending(k => k.Value).Take(25))
        {
            sb.AppendLine("  " + kv.Value.ToString().PadLeft(9) + "  " + kv.Key);
        }
        sb.AppendLine();
        sb.AppendLine("-- Materials --");
        sb.AppendLine("PINK / missing / unsupported materials: " + (pink.Count == 0 ? "NONE" : pink.Count.ToString()));
        foreach (string p in pink) sb.AppendLine("   PINK: " + p);
        sb.AppendLine("shaders in use: " + string.Join(", ", shaderList));
        sb.AppendLine("skybox: " + skyboxLabel + "  shader=" + skyName);
        sb.AppendLine("missing script components: " + missingScripts);
        sb.AppendLine();
        sb.AppendLine("-- Gameplay systems --");
        sb.AppendLine("present: " + string.Join(", ", present));
        sb.AppendLine("ABSENT: " + (absent.Count == 0 ? "none" : string.Join(", ", absent)));
        sb.AppendLine();
        sb.AppendLine("-- Console --");
        sb.AppendLine("errors/exceptions during validation: " + Errors.Count);
        foreach (string e in Errors.Take(40)) sb.AppendLine("   ERROR: " + e);
        sb.AppendLine("warnings: " + Warnings.Count);
        foreach (string w in Warnings.Take(25)) sb.AppendLine("   WARN: " + w);

        report = sb.ToString();
    }

    private static string report = "";

    private static bool WriteReport(string text)
    {
        string path = ReportPath();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
            try
            {
                Directory.CreateDirectory("Assets/Data");
                File.WriteAllText("Assets/Data/validation_report.txt", text);
            }
            catch (Exception) { }
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("[VALIDATION] Could not write report: " + e.Message);
            return false;
        }
    }

    private static void Finish()
    {
        if (!sessionActive) return;
        finished = true;
        bool wasBatch = batchSession;
        sessionActive = false;
        batchSession = false;
        Unhook();
        WriteReport(report);
        Debug.Log("[VALIDATION] report written to " + ReportPath() + (wasBatch ? "" : " (Play Mode left running)"));
        // Only the headless batch editor exits here. Interactive Play Mode is never stopped or exited.
        if (wasBatch) EditorApplication.Exit(0);
    }
}
