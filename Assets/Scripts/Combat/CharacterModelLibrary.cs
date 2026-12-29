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

        Renderer[] renderers = body.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer part in renderers) bounds.Encapsulate(part.bounds);
            float scale = height / Mathf.Max(0.1f, bounds.size.y);
            body.transform.localScale *= scale;
            body.transform.position += Vector3.up * ((holder.position.y - bounds.min.y) * scale);
        }

        Animator animator = body.GetComponentInChildren<Animator>();
        if (animator != null && model.controller != null) animator.runtimeAnimatorController = model.controller;
        return model;
    }
}
