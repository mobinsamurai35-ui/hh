using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Swaps Ben and every alien form to the art-overhaul models. Subscribes to UltimatrixFormManager.FormChanged,
/// lazily instantiates (and caches) one model per form — plus an "Ultimate" styled variant for forms that have
/// one — and toggles them under the player's VisualRoot. Scaling is left entirely to ActionPlayerController
/// (formScale on VisualRoot); this component only plays a short scale punch and the Ultimate aura flash.
/// </summary>
public sealed class PlayerCharacterArt : MonoBehaviour
{
    private const float PunchDuration = 0.3f;

    private UltimatrixFormManager forms;
    private Transform visualRoot;
    private readonly Dictionary<string, GameObject> models = new Dictionary<string, GameObject>();
    private readonly Dictionary<string, CharacterArtAura> auras = new Dictionary<string, CharacterArtAura>();
    private GameObject current;
    private Transform punchTarget;
    private float punchTime = PunchDuration;
    private bool ready;

    public void Initialise(UltimatrixFormManager manager, Transform root)
    {
        forms = manager;
        visualRoot = root;
    }

    private void Start()
    {
        if (forms == null) forms = GetComponent<UltimatrixFormManager>();
        if (visualRoot == null)
        {
            ActionPlayerController controller = GetComponent<ActionPlayerController>();
            if (controller != null) visualRoot = controller.VisualRoot;
        }
        if (forms == null || visualRoot == null)
        {
            Debug.LogWarning("[PlayerCharacterArt] Missing UltimatrixFormManager or VisualRoot; model swapping disabled.", this);
            return;
        }

        ready = true;
        forms.FormChanged += OnFormChanged;
        FormDefinition start = forms.CurrentForm;
        Show(start != null ? start.id : "human", start != null && start.settings != null && start.settings.IsUltimate);
    }

    private void OnDestroy()
    {
        if (forms != null) forms.FormChanged -= OnFormChanged;
    }

    private void OnFormChanged(FormDefinition definition)
    {
        if (!ready || definition == null) return;
        bool ultimate = forms.IsUltimate || (definition.settings != null && definition.settings.IsUltimate);
        Show(definition.id, ultimate);
    }

    private void Show(string formId, bool ultimate)
    {
        string modelId = CharacterArtLibrary.ModelForForm(formId);
        if (string.IsNullOrEmpty(modelId)) return;
        string key = modelId + (ultimate ? "|Ultimate" : string.Empty);

        GameObject model;
        if (!models.TryGetValue(key, out model))
        {
            Color tint = CharacterArtLibrary.UltimateTintFor(formId);
            CharacterArtStyle style = ultimate ? CharacterArtStyle.Ultimate : CharacterArtStyle.Authored;
            model = CharacterArtLibrary.CreateInstance(modelId, style, null, tint, gameObject.layer);
            if (model == null) return;

            if (ultimate)
            {
                CharacterArtInfo info = CharacterArtLibrary.Info(modelId);
                float height = info != null && info.height > 0.1f ? info.height : 1.9f;
                float width = info != null && info.width > 0.1f ? info.width : 1.0f;
                CharacterArtAura aura = CharacterArtAura.Attach(model, tint, Mathf.Max(0.62f, width * 0.42f), height);
                auras[key] = aura;
            }

            model.transform.SetParent(visualRoot, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            model.SetActive(false);
            models[key] = model;
        }

        if (current != null && current != model) current.SetActive(false);
        current = model;
        if (!model.activeSelf) model.SetActive(true);

        CharacterArtAura activeAura;
        if (auras.TryGetValue(key, out activeAura) && activeAura != null)
        {
            activeAura.Flash();
        }

        punchTarget = model.transform;
        punchTime = 0f;
    }

    private void LateUpdate()
    {
        if (punchTarget == null) return;
        if (punchTime >= PunchDuration)
        {
            if (punchTarget.localScale != Vector3.one) punchTarget.localScale = Vector3.one;
            punchTarget = null;
            return;
        }
        punchTime += Time.deltaTime;
        float k = Mathf.Clamp01(punchTime / PunchDuration);
        float eased = 1f - (1f - k) * (1f - k);
        float scale = Mathf.LerpUnclamped(0.86f, 1f, eased) + 0.05f * Mathf.Sin(k * Mathf.PI);
        punchTarget.localScale = new Vector3(scale, scale, scale);
    }
}
