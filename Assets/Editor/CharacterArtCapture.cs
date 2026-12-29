using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Batch-mode screenshot harness for the art overhaul (does not touch Ben10Validation.cs).
///   Unity.exe -batchmode -projectPath ... -executeMethod CharacterArtCapture.RunFromBatch -logFile ...
/// Opens the slice scene, enters Play Mode, captures in-world shots of the player, NPCs and enemies with the
/// real camera setup, then renders every character (plus Ultimate variants and the boss aura) in a small studio
/// rig far above the city. PNGs + report.txt go to Assets/Data/art_shots and the editor exits when done.
/// </summary>
public static class CharacterArtCapture
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string OutDir = "Assets/Data/art_shots";
    private const int StudioW = 800;
    private const int StudioH = 1000;
    private const int WorldW = 1280;
    private const int WorldH = 720;
    private const float StudioFov = 26f;

    private sealed class Shot
    {
        public string name;
        public string modelId;
        public CharacterArtStyle style;
        public Color? tint;
        public Color? ultimate;
        public bool aura;
        public bool hostileAura;
        public float auraRadius = 0.62f;
        public bool world;
        public Vector3 camPos;
        public Vector3 lookAt;
        public float fov = 45f;
    }

    private static readonly List<Shot> shots = new List<Shot>();
    private static readonly StringBuilder report = new StringBuilder();
    private static IEnumerator runner;
    private static Vector3 studioPos = new Vector3(0f, 400f, 0f);
    private static Transform studioRoot;
    private static Camera studioCam;
    private static Camera worldCam;
    private static GameObject currentModel;
    private static readonly List<Light> studioLights = new List<Light>();
    private static Light sceneSun;
    private static bool sceneSunWasEnabled;
    private static bool finished;

    public static void RunFromBatch()
    {
        if (!Application.isBatchMode)
        {
            Debug.LogWarning("[ArtCapture] RunFromBatch is for -batchmode runs only.");
            return;
        }
        try
        {
            Directory.CreateDirectory(OutDir);
            BuildShots();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            finished = false;
            runner = Run();
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }
        catch (Exception e)
        {
            Debug.LogError("[ArtCapture] Failed to start: " + e);
            EditorApplication.Exit(1);
        }
    }

    // ------------------------------------------------------------------ shot list

    private static void AddWorld(string name, Vector3 camPos, Vector3 lookAt, float fov = 45f)
    {
        shots.Add(new Shot { name = "world_" + name, world = true, camPos = camPos, lookAt = lookAt, fov = fov });
    }

    private static void AddChar(string modelId, CharacterArtStyle style = CharacterArtStyle.Authored, Color? tint = null,
        string nameOverride = null, bool aura = false, Color? ultimate = null, bool hostileAura = false, float auraRadius = 0.62f)
    {
        shots.Add(new Shot
        {
            name = nameOverride ?? ("char_" + modelId), modelId = modelId, style = style, tint = tint,
            aura = aura, ultimate = ultimate, hostileAura = hostileAura, auraRadius = auraRadius,
        });
    }

    private static void BuildShots()
    {
        shots.Clear();
        // --- in-world gameplay camera checks (player at (0,0.1,-54), NPC placements are world-space offsets from origin)
        AddWorld("ben_street", new Vector3(2.4f, 1.55f, -50.4f), new Vector3(0f, 1.05f, -54f));
        AddWorld("gwen", new Vector3(11.4f, 1.55f, -40.4f), new Vector3(9.4f, 1.2f, -44f));
        AddWorld("kevin", new Vector3(-7.4f, 1.6f, -42.4f), new Vector3(-9.4f, 1.25f, -46f));
        AddWorld("max", new Vector3(11.4f, 1.65f, -10.4f), new Vector3(9.4f, 1.25f, -14f));
        AddWorld("julie_ship", new Vector3(-6.2f, 1.55f, 8.6f), new Vector3(-9.4f, 1.0f, 4.8f));
        AddWorld("baumann", new Vector3(-7.4f, 1.6f, 25.8f), new Vector3(-9.4f, 1.3f, 22f));
        AddWorld("jimmy", new Vector3(6.2f, 1.35f, 42.6f), new Vector3(9.4f, 1.0f, 40f));
        AddWorld("cashier", new Vector3(12.9f, 1.6f, -31.4f), new Vector3(10.6f, 1.3f, -35f));
        AddWorld("grunt_a", new Vector3(-2.2f, 1.8f, -26.0f), new Vector3(-5.2f, 1.35f, -30f));
        AddWorld("grunt_b", new Vector3(8.0f, 1.8f, -2.1f), new Vector3(5.2f, 1.35f, -6f));
        AddWorld("boss", new Vector3(3.2f, 2.7f, 39.8f), new Vector3(0f, 2.0f, 34f));

        // --- studio renders of every manifest character
        List<CharacterArtInfo> all = new List<CharacterArtInfo>(CharacterArtLibrary.AllCharacters());
        all.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
        foreach (CharacterArtInfo info in all)
        {
            switch (info.id)
            {
                case "citizen_m_a": AddChar(info.id, CharacterArtStyle.Authored, Color.HSVToRGB(0.58f, 0.55f, 0.78f)); break;
                case "citizen_f_a": AddChar(info.id, CharacterArtStyle.Authored, Color.HSVToRGB(0.93f, 0.5f, 0.8f)); break;
                case "citizen_m_b": AddChar(info.id, CharacterArtStyle.Authored, Color.HSVToRGB(0.09f, 0.6f, 0.8f)); break;
                case "citizen_f_b": AddChar(info.id, CharacterArtStyle.Authored, Color.HSVToRGB(0.42f, 0.5f, 0.7f)); break;
                case "enemy_boss":
                    AddChar(info.id, CharacterArtStyle.Enemy, null, null, true, new Color(1f, 0.2f, 0.55f), true, 0.74f);
                    break;
                case "enemy_grunt_a":
                case "enemy_grunt_b":
                    AddChar(info.id, CharacterArtStyle.Enemy);
                    break;
                default:
                    AddChar(info.id);
                    break;
            }
        }

        // --- Ultimate variants (styled mesh + form-tinted emission + aura ring/light)
        string[] ultimates =
        {
            "humungousaur", "swampfire", "big_chill", "jetray", "chromastone",
            "brainstorm", "rath", "cannonbolt", "echo_echo", "spidermonkey",
        };
        foreach (string form in ultimates)
        {
            string modelId = CharacterArtLibrary.ModelForForm(form);
            Color tint = CharacterArtLibrary.UltimateTintFor(form);
            shots.Add(new Shot
            {
                name = "ult_" + form, modelId = modelId, style = CharacterArtStyle.Ultimate,
                ultimate = tint, aura = true, auraRadius = 0.62f,
            });
        }
    }

    // ------------------------------------------------------------------ runner

    private static void Tick()
    {
        if (finished) return;
        try
        {
            if (runner != null && runner.MoveNext()) return;
            Finish(0);
        }
        catch (Exception e)
        {
            report.AppendLine("EXCEPTION: " + e);
            Debug.LogError("[ArtCapture] " + e);
            Finish(1);
        }
    }

    private static void Finish(int code)
    {
        if (finished) return;
        finished = true;
        EditorApplication.update -= Tick;
        try
        {
            if (sceneSun != null) sceneSun.enabled = sceneSunWasEnabled;
        }
        catch (Exception)
        {
        }
        try
        {
            report.AppendLine("exit code: " + code);
            File.WriteAllText(Path.Combine(OutDir, "report.txt"), report.ToString(), Encoding.UTF8);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[ArtCapture] Could not write report: " + e.Message);
        }
        Debug.Log("[ArtCapture] finished code=" + code + "\n" + report);
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    private static IEnumerator Run()
    {
        while (!EditorApplication.isPlaying) yield return null;
        double until = EditorApplication.timeSinceStartup + 3.5;
        while (EditorApplication.timeSinceStartup < until) yield return null;

        report.AppendLine("CharacterArtCapture  unity=" + Application.unityVersion + "  shots=" + shots.Count);
        report.AppendLine("artStyle=" + "Lodestar-inspired glossy obsidian / gold / emerald glow");
        report.AppendLine("--------------------------------------------------------------------------------------------------");

        // ---------------- world shots (real cameras, real lighting, post-processing on)
        GameObject wc = new GameObject("ArtCaptureWorldCamera");
        worldCam = wc.AddComponent<Camera>();
        worldCam.enabled = false;
        worldCam.nearClipPlane = 0.08f;
        worldCam.farClipPlane = 500f;
        worldCam.allowHDR = true;
        UniversalAdditionalCameraData wdata = worldCam.GetUniversalAdditionalCameraData();
        wdata.renderPostProcessing = true;
        wdata.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        wdata.antialiasingQuality = AntialiasingQuality.High;
        wdata.renderShadows = true;

        foreach (Shot shot in shots)
        {
            if (!shot.world) continue;
            worldCam.transform.position = shot.camPos;
            worldCam.transform.rotation = Quaternion.LookRotation((shot.lookAt - shot.camPos).normalized, Vector3.up);
            worldCam.fieldOfView = shot.fov;
            worldCam.enabled = true;
            yield return null;
            IEnumerator worldCap = Capture(worldCam, WorldW, WorldH, shot.name);
            while (worldCap.MoveNext()) yield return worldCap.Current;
            worldCam.enabled = false;
            report.AppendLine("shot " + shot.name + " (in-world)");
        }

        // ---------------- studio
        studioPos = new Vector3(0f, 400f, 0f);
        studioRoot = new GameObject("ArtCaptureStudio").transform;
        studioRoot.position = studioPos;

        sceneSun = RenderSettings.sun;
        if (sceneSun != null)
        {
            sceneSunWasEnabled = sceneSun.enabled;
            sceneSun.enabled = false;
        }

        GameObject sc = new GameObject("ArtCaptureStudioCamera");
        sc.transform.position = studioPos + new Vector3(0f, 1.2f, 4.5f);
        studioCam = sc.AddComponent<Camera>();
        studioCam.enabled = false;
        studioCam.clearFlags = CameraClearFlags.SolidColor;
        studioCam.backgroundColor = new Color(0.075f, 0.085f, 0.125f, 1f);
        studioCam.nearClipPlane = 0.05f;
        studioCam.farClipPlane = 80f;
        studioCam.cullingMask = ~0;
        studioCam.fieldOfView = StudioFov;
        studioCam.allowHDR = true;
        UniversalAdditionalCameraData sdata = studioCam.GetUniversalAdditionalCameraData();
        sdata.renderPostProcessing = true;
        sdata.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        sdata.antialiasingQuality = AntialiasingQuality.High;
        sdata.renderShadows = true;

        AddStudioLight("KeyLight", new Color(1f, 0.93f, 0.84f), 1.55f, new Vector3(36f, 205f, 0f), true);
        AddStudioLight("FillLight", new Color(0.62f, 0.76f, 1f), 0.65f, new Vector3(18f, 140f, 0f), false);
        AddStudioLight("RimEmerald", new Color(0.5f, 0.95f, 0.8f), 1.5f, new Vector3(25f, 12f, 0f), false);
        AddStudioLight("RimEmber", new Color(1f, 0.4f, 0.5f), 0.85f, new Vector3(20f, -60f, 0f), false);

        foreach (Shot shot in shots)
        {
            if (shot.world) continue;
            if (currentModel != null)
            {
                UnityEngine.Object.Destroy(currentModel);
                currentModel = null;
                yield return null;
            }
            Color ult = shot.ultimate ?? CharacterArtLibrary.UltimateTintFor(shot.modelId);
            GameObject model = CharacterArtLibrary.CreateInstance(shot.modelId, shot.style, shot.tint, ult, 0);
            if (model == null)
            {
                report.AppendLine("MISSING model=" + shot.modelId + " shot=" + shot.name);
                continue;
            }
            currentModel = model;
            model.transform.SetParent(studioRoot, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            Bounds b = ComputeBounds(model);
            float height = Mathf.Max(0.5f, b.size.y);
            if (shot.aura)
            {
                CharacterArtAura.Attach(model, ult, shot.auraRadius, height, shot.hostileAura);
            }

            float width = Mathf.Max(0.5f, Mathf.Max(b.size.x, b.size.z));
            float aspect = (float)StudioW / StudioH;
            float tan = Mathf.Tan(StudioFov * 0.5f * Mathf.Deg2Rad);
            float distH = (height * 0.5f * 1.2f) / tan;
            float distW = (width * 0.5f * 1.25f) / (tan * aspect);
            float dist = Mathf.Max(distH, distW) + b.extents.z + 0.15f;
            float yaw = 27f * Mathf.Deg2Rad;
            // Renderer bounds are already world-space (model sits at studioPos).
            Vector3 center = b.center;
            Vector3 camPos = center + new Vector3(Mathf.Sin(yaw) * dist, 0.07f * height, Mathf.Cos(yaw) * dist);
            studioCam.transform.position = camPos;
            studioCam.transform.rotation = Quaternion.LookRotation((center - camPos).normalized, Vector3.up);
            studioCam.enabled = true;
            yield return null;
            yield return null;
            report.AppendLine(Describe(shot, model, b));
            IEnumerator studioCap = Capture(studioCam, StudioW, StudioH, shot.name);
            while (studioCap.MoveNext()) yield return studioCap.Current;
            studioCam.enabled = false;
        }

        if (currentModel != null)
        {
            UnityEngine.Object.Destroy(currentModel);
            currentModel = null;
        }
        yield return null;
    }

    private static void AddStudioLight(string lightName, Color color, float intensity, Vector3 euler, bool shadows)
    {
        GameObject go = new GameObject("ArtCapture_" + lightName);
        go.transform.position = studioPos;
        go.transform.rotation = Quaternion.Euler(euler);
        Light light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
        light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        light.shadowStrength = 0.75f;
        studioLights.Add(light);
    }

    private static IEnumerator Capture(Camera cam, int w, int h, string shotName)
    {
        RenderTexture target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        target.name = "ArtCapture_" + shotName;
        target.antiAliasing = 1;
        target.Create();
        cam.targetTexture = target;
        yield return null;
        yield return null;
        yield return null;

        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = target;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        Color corner = tex.GetPixel(3, 3);
        Color middle = tex.GetPixel(w / 2, h / 2);
        report.AppendLine("    capture " + shotName + " rt=" + w + "x" + h + " corner=" + corner + " center=" + middle + " camPos=" + cam.transform.position + " fov=" + cam.fieldOfView);
        RenderTexture.active = previous;
        cam.targetTexture = null;
        byte[] png = tex.EncodeToPNG();
        File.WriteAllBytes(Path.Combine(OutDir, shotName + ".png"), png);
        UnityEngine.Object.Destroy(tex);
        target.Release();
        UnityEngine.Object.Destroy(target);
    }

    // ------------------------------------------------------------------ helpers

    private static Bounds ComputeBounds(GameObject model)
    {
        Bounds bounds = new Bounds(model.transform.position, Vector3.zero);
        bool has = false;
        foreach (MeshRenderer mr in model.GetComponentsInChildren<MeshRenderer>())
        {
            if (mr == null || !mr.enabled) continue;
            if (!has)
            {
                bounds = mr.bounds;
                has = true;
            }
            else
            {
                bounds.Encapsulate(mr.bounds);
            }
        }
        return bounds;
    }

    private static string Describe(Shot shot, GameObject model, Bounds b)
    {
        int renderers = 0, submeshes = 0, pink = 0, emissive = 0, materials = 0;
        HashSet<string> shaders = new HashSet<string>();
        foreach (MeshRenderer mr in model.GetComponentsInChildren<MeshRenderer>())
        {
            renderers++;
            MeshFilter mf = mr.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            submeshes += mesh != null ? mesh.subMeshCount : 0;
            foreach (Material m in mr.sharedMaterials)
            {
                if (m == null)
                {
                    pink++;
                    continue;
                }
                materials++;
                string shaderName = m.shader != null ? m.shader.name : "null";
                shaders.Add(shaderName);
                if (m.shader == null || shaderName.Contains("InternalError")) pink++;
                if (m.IsKeywordEnabled("_EMISSION")) emissive++;
            }
        }
        CharacterArtInfo info = CharacterArtLibrary.Info(shot.modelId);
        int slotCount = info != null && info.slots != null ? info.slots.Length : -1;
        return string.Format(
            "shot {0,-22} model={1,-20} style={2,-8} renderers={3} submeshes={4} mats={5} (emissive {6}) slots={7} pink={8} h={9:F2} manifestH={10:F2} feetDz={11:F3} tris={12} shaders=[{13}]",
            shot.name, shot.modelId, shot.style, renderers, submeshes, materials, emissive, slotCount, pink,
            b.size.y, info != null ? info.height : -1f, b.min.y - studioPos.y, info != null ? info.tris : -1,
            string.Join(",", shaders));
    }
}
