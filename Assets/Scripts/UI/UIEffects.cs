using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Slants a graphic into a parallelogram.</summary>
public sealed class UISkew : BaseMeshEffect
{
    public float amount = 0.4f;

    public override void ModifyMesh(VertexHelper helper)
    {
        if (!IsActive()) return;

        float bottom = ((RectTransform)transform).rect.yMin;
        UIVertex vertex = default;
        for (int i = 0; i < helper.currentVertCount; i++)
        {
            helper.PopulateUIVertex(ref vertex, i);
            vertex.position.x += (vertex.position.y - bottom) * amount;
            helper.SetUIVertex(vertex, i);
        }
    }
}

/// <summary>Letter spacing for single-line text without rich text tags.</summary>
public sealed class UITracking : BaseMeshEffect
{
    public float spacing = 4f;

    private readonly List<UIVertex> vertices = new List<UIVertex>();

    public override void ModifyMesh(VertexHelper helper)
    {
        Text text = GetComponent<Text>();
        if (!IsActive() || text == null) return;

        vertices.Clear();
        helper.GetUIVertexStream(vertices);
        int letters = vertices.Count / 6;
        if (letters < 2) return;

        int column = (int)text.alignment % 3;   // 0 left, 1 centre, 2 right.
        float shift = -(letters - 1) * spacing * column * 0.5f;
        for (int i = 0; i < letters * 6; i++)
        {
            UIVertex vertex = vertices[i];
            vertex.position.x += shift + (i / 6) * spacing;
            vertices[i] = vertex;
        }

        helper.Clear();
        helper.AddUIVertexTriangleStream(vertices);
    }
}

/// <summary>Small grow on hover. Runs on unscaled time so it works while paused.</summary>
public sealed class UIHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private float target = 1f;

    public void OnPointerEnter(PointerEventData eventData) => target = 1.035f;

    public void OnPointerExit(PointerEventData eventData) => target = 1f;

    private void OnDisable()
    {
        target = 1f;
        transform.localScale = Vector3.one;
    }

    private void Update()
    {
        float scale = Mathf.MoveTowards(transform.localScale.x, target, Time.unscaledDeltaTime * 0.6f);
        transform.localScale = Vector3.one * scale;
    }
}

/// <summary>A lamp that catches or goes out. The flame rises out of the wick; the iron only warms.</summary>
public sealed class UISwitch : MonoBehaviour
{
    private static readonly Color Fire = new Color(1f, 0.74f, 0.36f);

    private Image iron, flame, glow;
    private Graphic words;
    private float lit;
    private float seed;
    private bool on;

    public void Bind(Image ironImage, Image flameImage, Image glowImage, bool value)
    {
        iron = ironImage;
        flame = flameImage;
        glow = glowImage;
        on = value;
        lit = value ? 1f : 0f;
        seed = Random.value * 40f;
        Update();
    }

    /// <summary>The words beside the lamp are read by its light: they dim when it goes out.</summary>
    public void Reads(Graphic label) => words = label;

    public void Set(bool value) => on = value;

    private void Update()
    {
        if (iron == null) return;

        lit = Mathf.MoveTowards(lit, on ? 1f : 0f, Time.unscaledDeltaTime * (on ? 4.5f : 3f));
        float t = Time.unscaledTime + seed;
        float breath = 0.88f + 0.12f * Mathf.PerlinNoise(t * 3.1f, seed);
        iron.color = Color.Lerp(new Color(0.36f, 0.31f, 0.25f), new Color(0.80f, 0.63f, 0.40f), lit);
        flame.color = new Color(Fire.r, Fire.g, Fire.b, lit);
        flame.rectTransform.localScale = new Vector3(1f, Mathf.SmoothStep(0.2f, 1f, lit) * (0.94f + 0.06f * breath), 1f);
        glow.color = Fire * new Color(1f, 1f, 1f, 0.2f * lit * breath);
        if (words != null) words.color = new Color(words.color.r, words.color.g, words.color.b, Mathf.Lerp(0.38f, 1f, lit));
    }
}

/// <summary>Tells when the pointer comes over something.</summary>
public sealed class UIPeek : MonoBehaviour, IPointerEnterHandler
{
    public System.Action Entered { get; set; }

    public void OnPointerEnter(PointerEventData eventData) => Entered?.Invoke();
}
