using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class CharacterModel
{
    [Tooltip("Enemy or form id: latch_raider, kiln_brute, needle_warden, auctioneer, king, tollwarden...")]
    public string id;
    public GameObject prefab;
    [Tooltip("States: Idle, Walk, Run, Attack1-3, Heavy, Dodge, Guard, Hit, Death. Missing ones are skipped.")]
    public RuntimeAnimatorController controller;
    [Tooltip("Where in the attack clips the blow lands, 0 to 1.")]
    [Range(0.1f, 0.8f)] public float hitMoment = 0.42f;
}

/// <summary>
/// Which model each fighter wears. Lives at Resources/CharacterModels. Fill it by hand,
/// or with Lamplit > Link Character Packs, which fits the packs already in the project to these roles.
/// </summary>
public sealed class CharacterModelLibrary : ScriptableObject
{
    public List<CharacterModel> models = new List<CharacterModel>();

    private static CharacterModelLibrary loaded;
    private static readonly Dictionary<string, Vector2> Sizes = new Dictionary<string, Vector2>();   // Lowest and highest point, as modelled.

    /// <summary>How tall each being really is, in metres, to the tips of wings and horns. Called or worn, it is the same being.</summary>
    private static readonly Dictionary<string, float> Heights = new Dictionary<string, float>
    {
        { "flicker", 1.5f }, { "kitewright", 2.5f }, { "reefbound", 2.16f }, { "palimpsest", 2.45f },
        { "tollwarden", 2.75f }, { "stillheron", 2.75f }, { "orrery", 2.4f }, { "oldnight", 3.65f }
    };

    public static float HeightOf(string id, float otherwise) => Heights.TryGetValue(id, out float height) ? height : otherwise;

    public static CharacterModel Find(string id)
    {
        if (loaded == null) loaded = Resources.Load<CharacterModelLibrary>("CharacterModels");
        return loaded == null || string.IsNullOrEmpty(id)
            ? null
            : loaded.models.Find(m => m.id == id && m.prefab != null);
    }

    /// <summary>Puts the model under a holder at the given height, feet on the floor. Null without a model.</summary>
    public static CharacterModel Dress(Transform holder, string id, float height)
    {
        CharacterModel model = Find(id);
        if (model == null) return null;

        GameObject body = Instantiate(model.prefab, holder, false);
        body.transform.localPosition = Vector3.zero;
        body.transform.localRotation = Quaternion.identity;
        foreach (Collider part in body.GetComponentsInChildren<Collider>()) part.enabled = false;
        foreach (Transform part in body.GetComponentsInChildren<Transform>()) part.gameObject.layer = holder.gameObject.layer;

        Fit(body.transform, id, height);

        Move(body, model);
        return model;
    }

    /// <summary>
    /// Hands a body its moves. Never trust the prefab to remember them: setting the people up again once left Kian's own copy without,
    /// and he stood frozen in one pose.
    /// </summary>
    public static void Move(GameObject body, CharacterModel model)
    {
        Animator animator = body.GetComponentInChildren<Animator>();
        if (animator == null) return;

        if (model != null && model.controller != null) animator.runtimeAnimatorController = model.controller;
        if (animator.runtimeAnimatorController == null) Debug.LogError(body.name + " has no moves. Run Lamplit > Set Up People.", body);
    }

    /// <summary>Makes a fresh model this tall under its holder, feet on the holder's floor.</summary>
    public static void Fit(Transform body, string id, float height)
    {
        if (!Sizes.TryGetValue(id, out Vector2 size)) Sizes[id] = size = Measure(body);
        if (size.y <= size.x) return;

        float scale = height / (size.y - size.x);
        body.localScale *= scale;
        body.localPosition = Vector3.down * (size.x * scale);
    }

    /// <summary>
    /// Lowest and highest point of the body standing straight, as it was bound. The renderers' own bounds follow the pose the file
    /// was saved in: the citizens were saved cowering, so they were stretched to twice their height.
    /// </summary>
    private static Vector2 Measure(Transform body)
    {
        Vector2 size = new Vector2(float.MaxValue, float.MinValue);
        foreach (Renderer part in body.GetComponentsInChildren<Renderer>())
        {
            Mesh mesh = part is SkinnedMeshRenderer skin ? skin.sharedMesh : part.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (mesh == null) continue;

            Bounds bounds = mesh.bounds;
            Matrix4x4 place = body.worldToLocalMatrix * part.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                float y = place.MultiplyPoint3x4(corner).y;
                size.x = Mathf.Min(size.x, y);
                size.y = Mathf.Max(size.y, y);
            }
        }

        return size;
    }
}
