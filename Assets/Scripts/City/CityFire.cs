using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Fires that stand still and never stop: bowls, braziers. The same simulated fire as the powers, in a loop.</summary>
public static class CityFire
{
    private static Material paint;
    private static Mesh sheet;

    /// <summary>A fire with its foot here. Wide is half its breadth in metres.</summary>
    public static void Burn(Transform parent, Vector3 foot, float wide, float tallness = 3f)
    {
        if (paint == null) Make();
        if (paint == null) return;
        GameObject fire = new GameObject("Fire", typeof(MeshFilter), typeof(MeshRenderer));
        fire.transform.SetParent(parent, false);
        fire.transform.localPosition = foot;
        fire.transform.localScale = Vector3.one * wide;
        fire.GetComponent<MeshFilter>().sharedMesh = sheet;
        MeshRenderer view = fire.GetComponent<MeshRenderer>();
        view.sharedMaterial = paint;
        view.shadowCastingMode = ShadowCastingMode.Off;
        view.receiveShadows = false;
        view.lightProbeUsage = LightProbeUsage.Off;
        view.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private static void Make()
    {
        Shader look = Resources.Load<Shader>("LampElement");
        Texture2D film = Resources.Load<Texture2D>("Fire/loop1");
        if (look == null || film == null) return;

        FxStyle style = UIFormStyles.For("flicker");
        paint = new Material(look) { name = "City Fire", hideFlags = HideFlags.DontSave, renderQueue = (int)RenderQueue.Transparent + 10 };
        paint.SetFloat("_Kind", (int)style.Element);
        paint.SetFloat("_Shape", 5f);
        paint.SetFloat("_Sheeted", 3f);
        paint.SetFloat("_Stretch", 3f);
        paint.SetFloat("_Power", 1.7f);
        paint.SetColor("_Deep", style.Deep);
        paint.SetColor("_Bright", style.Bright);
        paint.SetColor("_Accent", style.Accent);
        paint.SetTexture("_Sheet", film);
        paint.SetTexture("_Under", film);
        sheet = new Mesh { name = "Fire Sheet", hideFlags = HideFlags.DontSave };
        sheet.SetVertices(new[] { new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(1f, 3f, 0f), new Vector3(-1f, 3f, 0f) });
        sheet.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
        sheet.SetColors(new[] { Color.white, Color.white, Color.white, Color.white });
        sheet.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
        sheet.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
        sheet.bounds = new Bounds(new Vector3(0f, 1.5f, 0f), new Vector3(2.6f, 3.4f, 2.6f));        // It turns to the eye in the shader.
    }
}
