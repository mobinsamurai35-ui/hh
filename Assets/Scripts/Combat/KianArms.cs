using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The weapon of the way he fights. In the hand while he is fighting, across the back or behind the belt while he is not.
/// All of them are part of his model; this only decides which one is there. The lamp pole belongs to the Summoner.
/// </summary>
[DisallowMultipleComponent]
public sealed class KianArms : MonoBehaviour
{
    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    private static readonly Color Ember = new Color(1f, 0.42f, 0.10f);

    private readonly List<(Renderer Part, StyleId Style, bool Worn)> arms = new List<(Renderer, StyleId, bool)>();
    private readonly List<Material> owned = new List<Material>();
    private Renderer pole;
    private Material light;
    private CombatMotion motion;
    private StyleId shown = (StyleId)(-1);
    private bool drawn;
    private float flare;

    public static StyleId Style => BodySystem.Instance != null ? BodySystem.Instance.Style.Id : StyleId.Choir;

    private void Awake()
    {
        foreach (Renderer part in GetComponentsInChildren<Renderer>(true))
        {
            string name = part.name.Replace('_', ' ');
            if (name == "Kian Pole") pole = part;
            bool worn = name.StartsWith("Worn ");
            if (!worn && !name.StartsWith("Weapon ")) continue;

            for (StyleId style = 0; style <= StyleId.Choir; style++)
            {
                if (name.Contains(style.ToString())) arms.Add((part, style, worn));
            }

            Material[] looks = part.sharedMaterials;
            for (int i = 0; i < looks.Length; i++)
            {
                if (looks[i] == null || !looks[i].name.StartsWith("Weapon Light")) continue;
                if (light == null)
                {
                    light = new Material(looks[i]) { globalIlluminationFlags = MaterialGlobalIlluminationFlags.None };
                    light.EnableKeyword("_EMISSION");
                    light.SetColor("_BaseColor", Color.black);
                    owned.Add(light);
                }

                looks[i] = light;
            }

            part.sharedMaterials = looks;
        }

        enabled = arms.Count > 0;
    }

    private void OnDestroy()
    {
        foreach (Material material in owned) Destroy(material);
    }

    private void LateUpdate()
    {
        if (motion == null) motion = GetComponentInParent<CombatMotion>();
        bool out_ = motion != null && motion.Armed;
        StyleId style = Style;
        if (style != shown || out_ != drawn)
        {
            bool draws = out_ && !drawn;
            shown = style;
            drawn = out_;
            if (pole != null) pole.enabled = style == StyleId.Choir;
            foreach ((Renderer part, StyleId of, bool worn) in arms)
            {
                part.enabled = of == style && (of == StyleId.Brawler || worn != out_);
                if (draws && part.enabled && !worn) CombatVfxKit.Embers(part.bounds.center, 0.35f, Ember, 12);
            }

            if (draws && (style == StyleId.Edge || style == StyleId.Swift || style == StyleId.Signhand)) WorldSound.At("draw", transform.position + Vector3.up, 0.5f);
            if (draws) flare = 1f;
        }

        // The thin light in it wakes when it is drawn and burns low at rest.
        flare = Mathf.MoveTowards(flare, 0f, Time.deltaTime * 1.4f);
        bool striking = motion != null && motion.IsStriking;
        if (striking) flare = Mathf.Max(flare, 0.8f);
        if (light != null) light.SetColor(Emission, Ember * ((drawn ? 1.7f : 0.7f) + 5f * flare * flare + 0.25f * Mathf.PerlinNoise(Time.time * 4f, 3f)));
    }
}
