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

/// <summary>Animated on/off switch.</summary>
public sealed class UISwitch : MonoBehaviour
{
    private Image track;
    private Image knob;
    private bool on;

    public void Bind(Image trackImage, Image knobImage, bool value)
    {
        track = trackImage;
        knob = knobImage;
        on = value;
        Apply(1f);
    }

    public void Set(bool value) => on = value;

    private void Update() => Apply(Time.unscaledDeltaTime * 14f);

    private void Apply(float blend)
    {
        if (knob == null) return;

        Vector2 goal = new Vector2(on ? 13f : -13f, 0f);
        knob.rectTransform.anchoredPosition = Vector2.Lerp(knob.rectTransform.anchoredPosition, goal, blend);
        knob.color = Color.Lerp(knob.color, on ? UITheme.InkSolid : UITheme.Muted, blend);
        track.color = Color.Lerp(track.color, on ? UITheme.Lime : UITheme.Raised, blend);
    }
}
