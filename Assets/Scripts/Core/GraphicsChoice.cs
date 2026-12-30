using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// How much of the picture the card has to draw. Four whole looks and the single settings behind them, saved for each player. The light,
/// the colours and the size of the effects are the same in all of them: a weaker card gets a softer picture, never a poorer game.
/// Auto starts from the name and the memory of the card. "Hold" then lets go of a little sharpness when the frame takes too long.
/// </summary>
public sealed class GraphicsChoice : MonoBehaviour
{
    public enum Look { Low, Medium, High, Ultra }
    public enum Edge { None, Fast, Smooth, Film }

    private const string Prefix = "lamplit.picture.";
    public static readonly string[] Looks = { "Low", "Medium", "High", "Ultra" };
    public static readonly string[] Sharpness = { "50 %", "60 %", "70 %", "80 %", "90 %", "100 %" };
    public static readonly string[] Shadows = { "Near", "Medium", "Far", "Farthest" };
    public static readonly string[] Mirrors = { "Off", "Rough", "Clear", "Finest" };
    public static readonly string[] Edges = { "Off", "Fast", "Smooth", "Film" };
    public static readonly string[] Details = { "Low", "Medium", "High", "Highest" };
    public static readonly string[] Caps = { "30", "60", "120", "165", "240", "None" };
    private static readonly int[] CapValues = { 30, 60, 120, 165, 240, -1 };

    public static GraphicsChoice Instance { get; private set; }
    public static event Action Changed;

    public int Preset { get; private set; }          // -1: put together by hand.
    public int Scale { get; private set; }
    public int Shadow { get; private set; }
    public int Mirror { get; private set; }
    public int Smoothing { get; private set; }
    public int Detail { get; private set; }
    public int Cap { get; private set; }
    public bool Blur { get; private set; }
    public bool Sync { get; private set; }
    public bool Hold { get; private set; }

    /// <summary>Sharpness after "Hold" has let go of some of it.</summary>
    public float ScaleNow { get; private set; } = 1f;

    private RenderPipelineAsset before;
    private UniversalRenderPipelineAsset picture;
    private Volume grading;
    private Camera eye;
    private float nextLook, slow;
    private int beforeSync, beforeMips;
    private float beforeBias, beforeMesh;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        Changed = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        if (Instance == null) new GameObject("Graphics Choice").AddComponent<GraphicsChoice>();
    }

    private void Awake()
    {
        Instance = this;
        before = QualitySettings.renderPipeline;
        beforeSync = QualitySettings.vSyncCount;
        beforeMips = QualitySettings.globalTextureMipmapLimit;
        beforeBias = QualitySettings.lodBias;
        beforeMesh = QualitySettings.meshLodThreshold;
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
        {
            picture = Instantiate(asset);            // The project's own file stays as it is.
            picture.name = "Picture";
            QualitySettings.renderPipeline = picture;
        }

        Load();
        Apply();
    }

    private void OnDestroy()
    {
        QualitySettings.renderPipeline = before;
        QualitySettings.vSyncCount = beforeSync;
        QualitySettings.globalTextureMipmapLimit = beforeMips;
        QualitySettings.lodBias = beforeBias;
        QualitySettings.meshLodThreshold = beforeMesh;
        Application.targetFrameRate = -1;
        if (picture != null) Destroy(picture);
        if (Instance == this) Instance = null;
    }

    /// <summary>What this machine should start with.</summary>
    public static Look Suggest()
    {
        string name = SystemInfo.graphicsDeviceName.ToUpperInvariant();
        int memory = SystemInfo.graphicsMemorySize;
        if (memory < 5000 || name.Contains("INTEL") && !name.Contains("ARC")) return Look.Low;
        foreach (string old in new[] { "RX 4", "RX 5", "GTX", "RX 6400", "RX 6500", "RTX 2050", "RTX 3050" })
        {
            if (name.Contains(old)) return Look.Medium;
        }

        return memory > 11000 ? Look.Ultra : Look.High;
    }

    private void Load()
    {
        Preset = PlayerPrefs.GetInt(Prefix + "preset", (int)Suggest());
        Take((Look)Mathf.Clamp(Preset, 0, 3));
        Cap = PlayerPrefs.GetInt(Prefix + "cap", 5);
        Sync = PlayerPrefs.GetInt(Prefix + "sync", 0) == 1;
        Hold = PlayerPrefs.GetInt(Prefix + "hold", (int)Suggest() < (int)Look.High ? 1 : 0) == 1;
        if (Preset >= 0) return;

        Scale = PlayerPrefs.GetInt(Prefix + "scale", Scale);
        Shadow = PlayerPrefs.GetInt(Prefix + "shadow", Shadow);
        Mirror = PlayerPrefs.GetInt(Prefix + "mirror", Mirror);
        Smoothing = PlayerPrefs.GetInt(Prefix + "edges", Smoothing);
        Detail = PlayerPrefs.GetInt(Prefix + "detail", Detail);
        Blur = PlayerPrefs.GetInt(Prefix + "blur", Blur ? 1 : 0) == 1;
    }

    private void Take(Look look)
    {
        int l = (int)look;
        Scale = l == 0 ? 2 : l == 1 ? 4 : 5;
        Shadow = l;
        Mirror = l;
        Smoothing = l == 0 ? (int)Edge.Fast : l == 1 ? (int)Edge.Smooth : (int)Edge.Film;
        Detail = l;
        Blur = l > 0;
    }

    public void SetPreset(int look)
    {
        Preset = Mathf.Clamp(look, 0, 3);
        Take((Look)Preset);
        Save();
    }

    public void SetScale(int value) { Scale = Mathf.Clamp(value, 0, 5); ByHand(); }
    public void SetShadow(int value) { Shadow = Mathf.Clamp(value, 0, 3); ByHand(); }
    public void SetMirror(int value) { Mirror = Mathf.Clamp(value, 0, 3); ByHand(); }
    public void SetEdges(int value) { Smoothing = Mathf.Clamp(value, 0, 3); ByHand(); }
    public void SetDetail(int value) { Detail = Mathf.Clamp(value, 0, 3); ByHand(); }
    public void SetBlur(bool value) { Blur = value; ByHand(); }
    public void SetCap(int value) { Cap = Mathf.Clamp(value, 0, Caps.Length - 1); Save(); }
    public void SetSync(bool value) { Sync = value; Save(); }
    public void SetHold(bool value) { Hold = value; Save(); }

    private void ByHand()
    {
        Preset = -1;
        Save();
    }

    private void Save()
    {
        PlayerPrefs.SetInt(Prefix + "preset", Preset);
        PlayerPrefs.SetInt(Prefix + "scale", Scale);
        PlayerPrefs.SetInt(Prefix + "shadow", Shadow);
        PlayerPrefs.SetInt(Prefix + "mirror", Mirror);
        PlayerPrefs.SetInt(Prefix + "edges", Smoothing);
        PlayerPrefs.SetInt(Prefix + "detail", Detail);
        PlayerPrefs.SetInt(Prefix + "blur", Blur ? 1 : 0);
        PlayerPrefs.SetInt(Prefix + "cap", Cap);
        PlayerPrefs.SetInt(Prefix + "sync", Sync ? 1 : 0);
        PlayerPrefs.SetInt(Prefix + "hold", Hold ? 1 : 0);
        PlayerPrefs.Save();
        Apply();
        Changed?.Invoke();
    }

    private void Apply()
    {
        ScaleNow = 0.5f + 0.1f * Scale;
        QualitySettings.vSyncCount = Sync ? 1 : 0;
        Application.targetFrameRate = Sync ? -1 : CapValues[Mathf.Clamp(Cap, 0, CapValues.Length - 1)];
        QualitySettings.lodBias = Detail == 0 ? 1f : Detail == 1 ? 1.5f : Detail == 2 ? 2f : 2.6f;
        QualitySettings.meshLodThreshold = Detail == 0 ? 3f : Detail == 1 ? 2f : 1f;
        QualitySettings.globalTextureMipmapLimit = Detail == 0 ? 1 : 0;
        if (picture != null)
        {
            picture.mainLightShadowmapResolution = Shadow == 0 ? 1024 : Shadow == 3 ? 4096 : 2048;
            picture.upscalingFilter = UpscalingFilterSelection.FSR;
            picture.renderScale = ScaleNow;
        }

        Elements.Plenty = Detail == 0 ? 0.55f : Detail == 1 ? 0.8f : 1f;
        grading = null;                 // Set again at the next look.
        eye = null;
        nextLook = 0f;
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextLook)
        {
            nextLook = Time.unscaledTime + 0.5f;
            if (grading == null) Grade();
            if (eye == null) See();
        }

        if (Hold) Ease();
    }

    private void See()
    {
        eye = Camera.main;
        if (eye == null) return;

        UniversalAdditionalCameraData data = eye.GetUniversalAdditionalCameraData();
        Edge edge = (Edge)Smoothing;
        data.antialiasing = edge == Edge.None ? AntialiasingMode.None : edge == Edge.Fast ? AntialiasingMode.FastApproximateAntialiasing
            : edge == Edge.Smooth ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.TemporalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;
        data.taaSettings.quality = TemporalAAQuality.High;
        data.taaSettings.contrastAdaptiveSharpening = 0.35f;
    }

    private void Grade()
    {
        GameObject found = GameObject.Find("PostProcess");
        if (found == null || !found.TryGetComponent(out grading) || grading.sharedProfile == null) return;

        VolumeProfile profile = grading.sharedProfile;
        if (profile.TryGet(out MotionBlur blur)) blur.active = Blur;
#if UNITY_7000_0_OR_NEWER
        if (profile.TryGet(out ShadowsVolumeOverride shadows))
        {
            shadows.maxShadowDistance.Override(Shadow == 0 ? 45f : Shadow == 1 ? 65f : Shadow == 2 ? 95f : 130f);
            shadows.cascadeCount.Override(Shadow == 0 ? 2 : Shadow == 1 ? 3 : 4);
        }

        if (profile.TryGet(out ScreenSpaceReflectionVolumeSettings mirror))
        {
            mirror.mode.Override(Mirror == 0 ? ScreenSpaceReflectionVolumeSettings.ReflectionMode.Disabled : ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesOnly);
            mirror.resolution.Override(Mirror == 1 ? ScreenSpaceReflectionVolumeSettings.Resolution.Quarter : Mirror == 2 ? ScreenSpaceReflectionVolumeSettings.Resolution.Half
                : ScreenSpaceReflectionVolumeSettings.Resolution.Full);
        }
#endif
    }

    /// <summary>Holds the chosen rate: when frames have been long for a while the picture gives a tenth of its sharpness, and takes it back when there is room.</summary>
    private void Ease()
    {
        if (picture == null || Time.timeScale <= 0f || !Application.isFocused) return;

        int cap = CapValues[Mathf.Clamp(Cap, 0, CapValues.Length - 1)];
        float goal = 1f / (cap <= 0 ? 60f : cap), took = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        // Up quickly, down slowly: one long frame is no reason.
        slow = Mathf.Lerp(slow, took > goal * 1.06f ? 1f : took < goal * 0.80f || cap > 0 && took < goal * 1.02f ? -1f : 0f, Time.unscaledDeltaTime * (took > goal * 1.06f ? 0.9f : 0.25f));
        float most = 0.5f + 0.1f * Scale;
        if (slow > 0.6f && ScaleNow > 0.55f) Shift(-0.1f, most);
        else if (slow < -0.8f && ScaleNow < most - 0.01f) Shift(0.1f, most);
    }

    private void Shift(float step, float most)
    {
        slow = 0f;
        ScaleNow = Mathf.Clamp(ScaleNow + step, 0.5f, most);
        picture.renderScale = ScaleNow;
    }
}
