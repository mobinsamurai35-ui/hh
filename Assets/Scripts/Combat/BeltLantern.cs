using UnityEngine;

/// <summary>The one light Kian carries: it hangs from his belt, breathes a little, and shows him and whatever comes close.</summary>
[DisallowMultipleComponent]
public sealed class BeltLantern : MonoBehaviour
{
    [SerializeField] private string lanternName = "Kian Lantern";
    [SerializeField] private Color color = new Color(1f, 0.56f, 0.24f);
    [SerializeField, Min(0f)] private float intensity = 1.5f;
    [SerializeField, Min(0f)] private float range = 11f;

    private Light flame;

    private void Start()
    {
        foreach (Renderer part in GetComponentsInChildren<Renderer>())
        {
            if (!part.name.Replace('_', ' ').StartsWith(lanternName)) continue;

            Transform holder = part is SkinnedMeshRenderer skin && skin.rootBone != null ? skin.rootBone : part.transform;
            foreach (Transform bone in GetComponentsInChildren<Transform>())
            {
                if (bone.name == "Hips") holder = bone;
            }

            foreach (Transform bone in GetComponentsInChildren<Transform>())
            {
                if (bone.name == "Lantern") holder = bone;        // The light swings with it, and so do the shadows on the wall.
            }

            flame = new GameObject("Flame").AddComponent<Light>();
            flame.transform.SetParent(holder, true);
            flame.transform.position = part.bounds.center + transform.forward * 0.16f;   // A little ahead of the glass, or it burns his own coat white.
            flame.type = LightType.Point;
            flame.color = color;
            flame.range = range;
            flame.shadows = LightShadows.None;
            GameObject wick = Prims.Part(flame.transform, "Sphere", Vector3.zero, Vector3.one, color, 5f);
            Vector3 size = flame.transform.lossyScale;
            wick.transform.position = part.bounds.center;
            wick.transform.localScale = new Vector3(0.035f / size.x, 0.06f / size.y, 0.035f / size.z);
            return;
        }

        enabled = false;
    }

    private void Update()
    {
        float t = Time.time;
        flame.intensity = intensity * (0.86f + 0.10f * Mathf.PerlinNoise(t * 5.1f, 0f) + 0.10f * Mathf.PerlinNoise(0f, t * 1.7f));
    }
}
