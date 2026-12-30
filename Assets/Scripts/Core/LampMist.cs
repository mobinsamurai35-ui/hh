using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Mist that light can hang in. It finds the flames nearest to the camera, gives them to the shader and adds its two small passes to
/// the picture by itself, so no renderer asset has to be changed. Costs the same wherever he stands.
/// </summary>
[DisallowMultipleComponent]
public sealed class LampMist : MonoBehaviour
{
    private const int Flames = 24;

    /// <summary>1 is normal. Weather and districts may thicken it.</summary>
    public static float Thickness { get; set; } = 1f;

    private readonly List<Light> near = new List<Light>();
    private readonly Vector4[] places = new Vector4[Flames];
    private readonly Vector4[] colors = new Vector4[Flames];
    private Material material;
    private Pass pass;
    private float nextLook;

    private void OnEnable()
    {
        Shader shader = Resources.Load<Shader>("LampMist");
        if (shader == null || !shader.isSupported)
        {
            enabled = false;
            return;
        }

        material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        pass = new Pass(material);
        RenderPipelineManager.beginCameraRendering += Add;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= Add;
        if (material != null) Destroy(material);
    }

    private void Add(ScriptableRenderContext context, Camera view)
    {
        if (view.cameraType != CameraType.Game || view != Camera.main) return;
        view.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
    }

    private void LateUpdate()
    {
        Camera view = Camera.main;
        if (view == null) return;

        Vector3 eye = view.transform.position;
        if (Time.unscaledTime >= nextLook)
        {
            nextLook = Time.unscaledTime + 0.35f;
            near.Clear();
            foreach (Light light in FindObjectsByType<Light>())
            {
                if (light.type == LightType.Point && light.enabled && light.intensity > 0.05f && (light.transform.position - eye).sqrMagnitude < 130f * 130f) near.Add(light);
            }

            near.Sort((a, b) => (a.transform.position - eye).sqrMagnitude.CompareTo((b.transform.position - eye).sqrMagnitude));
        }

        int count = 0;
        foreach (Light light in near)
        {
            if (light == null || !light.enabled) continue;
            Vector3 at = light.transform.position;
            float reach = Mathf.Clamp(light.range * 0.62f, 1.5f, 11f);
            places[count] = new Vector4(at.x, at.y, at.z, reach);
            Color color = light.color.linear * (Mathf.Sqrt(light.intensity) * 0.03f * Thickness);
            colors[count] = new Vector4(color.r, color.g, color.b, 1f);
            if (++count == Flames) break;
        }

        Color sky = RenderSettings.fogColor.linear;
        material.SetVectorArray("_MistFlame", places);
        material.SetVectorArray("_MistColor", colors);
        material.SetInt("_MistCount", count);
        material.SetVector("_MistAir", new Vector4(0.0115f * Thickness, 7f, 0f, 1f));
        material.SetVector("_MistTint", new Vector4(sky.r, sky.g, sky.b, 1f) * 1.15f);
    }

    private sealed class Pass : ScriptableRenderPass
    {
        private readonly Material material;

        public Pass(Material material)
        {
            this.material = material;
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            UniversalResourceData made = frame.Get<UniversalResourceData>();
            if (made.isActiveTargetBackBuffer) return;

            TextureDesc small = graph.GetTextureDesc(made.activeColorTexture);
            small.name = "Lamp Mist";
            small.width = Mathf.Max(1, small.width / 2);
            small.height = Mathf.Max(1, small.height / 2);
            small.colorFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat;
            small.depthBufferBits = DepthBits.None;
            small.msaaSamples = MSAASamples.None;
            small.clearBuffer = false;
            small.filterMode = FilterMode.Bilinear;
            TextureHandle mist = graph.CreateTexture(small);
            material.SetVector("_MistSize", new Vector4(1f / small.width, 1f / small.height, small.width, small.height));

            UnityEngine.Rendering.RenderGraphModule.Util.RenderGraphUtils.BlitMaterialParameters walk = new UnityEngine.Rendering.RenderGraphModule.Util.RenderGraphUtils.BlitMaterialParameters(TextureHandle.nullHandle, mist, material, 0);
            using (IBaseRenderGraphBuilder builder = graph.AddBlitPass(walk, "Lamp Mist", returnBuilder: true))
            {
                builder.UseTexture(made.cameraDepthTexture);
                if (made.mainShadowsTexture.IsValid()) builder.UseTexture(made.mainShadowsTexture);
            }

            UnityEngine.Rendering.RenderGraphModule.Util.RenderGraphUtils.BlitMaterialParameters lay = new UnityEngine.Rendering.RenderGraphModule.Util.RenderGraphUtils.BlitMaterialParameters(mist, made.activeColorTexture, material, 1);
            using (IBaseRenderGraphBuilder builder = graph.AddBlitPass(lay, "Lamp Mist, laid over", returnBuilder: true))
            {
                builder.UseTexture(made.cameraDepthTexture);
            }
        }
    }
}
