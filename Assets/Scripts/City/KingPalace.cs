using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The King's palace: seen from every street, larger than the city, its stair wide enough for an army and empty.
/// While he reigns it is black and thorned, and by night thin threads of darkness rise from the roofs of the city and lean
/// towards it. That is what the Court takes, and the player can watch it happen. When he falls, light climbs the stair, burns
/// the darkness off, and the house old Iran would have known is standing under it.
/// It brings its own light and haze, because fog at this distance would hide it.
/// </summary>
public sealed class KingPalace : MonoBehaviour
{
    private const int Threads = 18;
    private const int Knots = 22;
    private const float Dawn = 16f;          // Seconds the light needs from the foot to the last thorn.
    private const float Tallest = 560f;

    public static readonly Vector3 Foot = new Vector3(0f, 0f, 800f);

    private readonly List<Object> owned = new List<Object>();
    private readonly LineRenderer[] threads = new LineRenderer[Threads];
    private readonly Vector3[] roofs = new Vector3[Threads];
    private readonly Vector3[] line = new Vector3[Knots];
    private Material his, freed, thread, glare;
    private MeshRenderer hisHouse, freedHouse;
    private QuestAndStoryManager story;
    private float nextLook;
    private float fall = -1f;                // -1 he reigns, 0 to 1 the light is climbing, 1 it is over.
    private bool looked;

    private void Start()
    {
        Shader landmark = Resources.Load<Shader>("Landmark");
        if (landmark == null) landmark = Shader.Find("Universal Render Pipeline/Unlit");
        Shader plain = Shader.Find("Sprites/Default");   // Unlit, blended, no fog.
        his = New(landmark, "Palace, his");
        freed = New(landmark, "Palace, freed");
        thread = New(plain, "Palace Thread");
        thread.renderQueue = (int)RenderQueue.Transparent - 40;
        glare = New(plain, "Palace Glare");
        glare.renderQueue = (int)RenderQueue.Geometry + 390;   // Behind the palace, in front of the sky.
        glare.mainTexture = Soft();

        hisHouse = House("Palace, his", PalaceMesh.Build(true), his);
        Mesh free = PalaceMesh.Build(false);
        freedHouse = House("Palace, freed", free, freed);
        Relief(free);
        PalaceStairs(transform);

        // A dull red sky behind him, so that the shape is never lost in the night.
        GameObject back = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(back.GetComponent<Collider>());
        back.name = "Glare";
        back.transform.SetParent(transform, false);
        back.transform.position = Foot + new Vector3(0f, 250f, 285f);
        back.transform.localScale = new Vector3(1150f, 900f, 1f);
        MeshRenderer sky = back.GetComponent<MeshRenderer>();
        sky.sharedMaterial = glare;
        sky.shadowCastingMode = ShadowCastingMode.Off;

        System.Random random = new System.Random(9);
        for (int i = 0; i < Threads; i++)
        {
            float x = (float)(random.NextDouble() * 2.0 - 1.0) * CityMap.Extent * 0.9f;
            float z = (float)(random.NextDouble() * 2.0 - 1.0) * CityMap.Extent * 0.8f;
            roofs[i] = new Vector3(x, 26f + 22f * (float)random.NextDouble(), z);
            LineRenderer view = new GameObject("Thread").AddComponent<LineRenderer>();
            view.transform.SetParent(transform, false);
            view.sharedMaterial = thread;
            view.positionCount = Knots;
            view.textureMode = LineTextureMode.Stretch;
            view.widthCurve = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.15f, 0.7f), new Keyframe(1f, 3f));
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.receiveShadows = false;
            threads[i] = view;
        }
    }

    /// <summary>Gives both houses the map their shadows are read from.</summary>
    private void Relief(Mesh free)
    {
        const int size = 512;
        float[] heights = PalaceMesh.Heights(free, size, out Vector3 rect);
        Texture2D map = new Texture2D(size, size, TextureFormat.RFloat, false, true) { name = "Palace Heights", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        map.SetPixelData(heights, 0);
        map.Apply(false, true);
        owned.Add(map);
        foreach (Material house in new[] { his, freed })
        {
            house.SetTexture("_Heights", map);
            house.SetVector("_Ground", new Vector4(rect.x, rect.y, rect.z, 1f));
            house.SetVector("_Foot", Foot);
        }
    }

    private static void Light(MeshRenderer house, bool burning)
    {
        GameObject fires = house.transform.GetChild(0).gameObject;
        if (fires.activeSelf != burning) fires.SetActive(burning);
    }

    private MeshRenderer House(string label, Mesh mesh, Material material)
    {
        owned.Add(mesh);
        GameObject part = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(transform, false);
        part.transform.position = Foot;
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        GameObject fires = new GameObject("Fires");
        fires.transform.SetParent(part.transform, false);
        foreach (Vector4 fire in PalaceMesh.Fires) CityFire.Burn(fires.transform, fire, fire.w);
        MeshRenderer view = part.GetComponent<MeshRenderer>();
        view.sharedMaterial = material;
        view.shadowCastingMode = ShadowCastingMode.Off;
        view.receiveShadows = false;
        return view;
    }

    /// <summary>A round patch of light with no edge.</summary>
    private Texture2D Soft()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Palace Glare", wrapMode = TextureWrapMode.Clamp };
        Color[] pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            float x = (i % size + 0.5f) / size * 2f - 1f;
            float y = (i / size + 0.5f) / size * 2f - 1f;
            float edge = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y));
            pixels[i] = new Color(1f, 1f, 1f, edge * edge * (3f - 2f * edge));
        }

        texture.SetPixels(pixels);
        texture.Apply();
        owned.Add(texture);
        return texture;
    }

    private void OnDestroy()
    {
        foreach (Object item in owned) Destroy(item);
    }

    private Material New(Shader shader, string materialName)
    {
        Material material = new Material(shader) { name = materialName };
        owned.Add(material);
        return material;
    }

    /// <summary>Follows the story. A save made after the King's death opens on the free palace, with no show.</summary>
    private void Follow()
    {
        if (story == null) story = FindAnyObjectByType<QuestAndStoryManager>();
        bool fallen = story != null && story.KingFallen;
        if (!fallen) fall = -1f;
        else if (!looked) fall = 1f;
        else if (fall < 0f) fall = 0f;
        looked |= story != null && Time.timeSinceLevelLoad > 2f;   // By then a save has been read.
    }

    private void Update()
    {
        if (fall >= 0f && fall < 1f) fall = Mathf.Min(1f, fall + Time.deltaTime / Dawn);
        else if (Time.time < nextLook) return;

        nextLook = Time.time + 0.05f;
        Follow();
        bool climbing = fall >= 0f && fall < 1f;
        hisHouse.enabled = fall < 1f;
        freedHouse.enabled = fall >= 0f;
        Light(hisHouse, fall < 0.15f);
        Light(freedHouse, fall > 0.85f);
        float cut = Foot.y - 12f + Tallest * fall;
        his.SetVector("_Cut", new Vector4(cut, climbing ? 1f : 0f, 0f, 0f));
        freed.SetVector("_Cut", new Vector4(cut, climbing ? -1f : 0f, 0f, 0f));

        float elevation = Mathf.Sin((CityClock.Hour - 6f) / 12f * Mathf.PI);
        float night = 1f - Mathf.Clamp01(elevation * 2.5f + 0.25f);
        float low = Mathf.Clamp01(1f - Mathf.Abs(elevation - 0.12f) * 1.5f);
        float day = 1f - night;
        Color sun = Color.Lerp(new Color(1f, 0.93f, 0.8f), new Color(1f, 0.6f, 0.28f), low) * (1.7f * day) + new Color(0.22f, 0.29f, 0.46f) * night;
        Color sky = Color.Lerp(new Color(0.5f, 0.52f, 0.55f), new Color(0.17f, 0.20f, 0.31f), night);
        Vector4 fade = new Vector4(Foot.y + 10f, 230f, Mathf.Lerp(0.18f, 0.08f, night), 0f);
        foreach (Material house in new[] { his, freed })
        {
            house.SetColor("_Haze", RenderSettings.fogColor);
            house.SetColor("_Sun", sun);
            house.SetColor("_Sky", sky);
            house.SetVector("_SunWay", new Vector4(-0.62f, 0.42f, -0.66f, 0f));
            house.SetVector("_Fade", fade);
        }

        // Lamps flicker. His red breathes: slow, and never quite out.
        float lamps = 0.92f + 0.08f * Mathf.Sin(Time.time * 0.7f);
        float breath = 0.84f + 0.16f * Mathf.Sin(Time.time * 0.9f);
        freed.SetColor("_Glow", new Color(1f, 0.55f, 0.2f) * (Mathf.Lerp(0.6f, 2.6f, night) * lamps));
        his.SetColor("_Glow", new Color(1f, 0.43f, 0.15f) * (Mathf.Lerp(0.7f, 2.5f, night) * breath));
        float hold = 1f - Mathf.Clamp01(fall);
        glare.color = Color.Lerp(new Color(1f, 0.62f, 0.28f, 0.10f), new Color(0.34f, 0.12f, 0.12f, 0.60f * (0.8f + 0.2f * breath)), hold) * new Color(1f, 1f, 1f, Mathf.Lerp(0.30f, 1f, night));

        Vector3 crown = Foot + PalaceMesh.Fire;
        thread.color = new Color(0.01f, 0.008f, 0.014f, 0.5f * night * hold);
        for (int i = 0; i < Threads; i++)
        {
            // A district that has its darkness back gives nothing more.
            bool taking = night > 0.05f && hold > 0f && !DistrictLife.IsAlive(CityMap.DistrictAt(roofs[i]));
            threads[i].enabled = taking;
            if (!taking) continue;

            for (int k = 0; k < Knots; k++)
            {
                float t = k / (Knots - 1f);
                Vector3 at = Vector3.Lerp(roofs[i], crown, t * t * (0.4f + 0.6f * t));
                at.y = Mathf.Lerp(roofs[i].y, crown.y, 1f - Mathf.Pow(1f - t, 1.25f));
                float sway = Mathf.Sin(t * Mathf.PI) * 9f;
                float clock = Time.time * 0.35f + i * 1.7f;
                line[k] = at + new Vector3(Mathf.Sin(clock + t * 7f), Mathf.Sin(clock * 0.8f + t * 5f) * 0.4f, Mathf.Cos(clock * 1.1f + t * 6f)) * sway;
            }

            threads[i].SetPositions(line);
        }
    }

    // ---------------------------------------------------------------- The palace underfoot

    /// <summary>The palace is a picture made for a distance; these are the floors that let him walk up it.</summary>
    private static void PalaceStairs(Transform parent)
    {
        GameObject floors = new GameObject("Palace Floors");
        floors.transform.SetParent(parent, false);
        Vector3 foot = Foot;
        const float rise = 32f;
        const float run = 42f;
        for (int i = 0; i < PalaceMesh.Terraces; i++)
        {
            float front = PalaceMesh.Front(i);
            float depth = 260f - front;
            BoxCollider floor = floors.AddComponent<BoxCollider>();
            floor.center = foot + new Vector3(0f, rise * (i + 0.5f), front + depth * 0.5f + 3f);
            floor.size = new Vector3(PalaceMesh.Half(i) * 2f - 6f, rise, depth);

            // One smooth slope lies along the noses of the steps.
            float half = PalaceMesh.Stair(i) * 0.40f - 0.55f;
            GameObject slope = new GameObject("Flight " + i);
            slope.transform.SetParent(floors.transform, false);
            slope.layer = floors.layer;
            Vector3 low = foot + new Vector3(0f, rise * i + 0.17f, front - run + 3.5f);
            Vector3 way = new Vector3(0f, rise, run);
            Quaternion turn = Quaternion.LookRotation(way);
            slope.transform.SetPositionAndRotation(low + way * 0.5f + turn * Vector3.down * 0.5f, turn);
            slope.AddComponent<BoxCollider>().size = new Vector3(half * 2f, 1f, way.magnitude + 0.7f);
            foreach (int side in new[] { -1, 1 })
            {
                GameObject rail = new GameObject("Rail");
                rail.transform.SetParent(slope.transform, false);
                rail.transform.localPosition = new Vector3(side * (half + 0.55f), 1f, 0f);
                rail.AddComponent<BoxCollider>().size = new Vector3(1.1f, 3f, way.magnitude + 0.7f);
            }
        }
    }
}
