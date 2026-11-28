using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public sealed class Tag1MacaroonChoiceZone : MonoBehaviour
{
    public enum ZoneKind { Eat, Burn, Hide }

    private static readonly List<Tag1MacaroonChoiceZone> Registry = new List<Tag1MacaroonChoiceZone>();

    [SerializeField] private ZoneKind kind;
    [SerializeField] private string choiceId;
    [SerializeField] private Tag1MacaroonState state;
    [SerializeField] private Tag1FlowController flow;
    [SerializeField] private Tag1MacaroonChoiceItem macaroon;
    [SerializeField] private Transform hideAnchor;
    [SerializeField] private Collider triggerCollider;
    [SerializeField] private GameObject marker;
    [SerializeField] private Transform headTransform;
    [SerializeField] private Color markerTint = Color.white;

    private bool lastMarkerVisible;
    private bool lastHeld;
    private bool lastHighlighted;
    private bool hasMarkerState;
    private Renderer[] markerRenderers;
    private MaterialPropertyBlock markerBlock;

    public string ChoiceId => choiceId;

    private void Awake()
    {
        if (triggerCollider == null) triggerCollider = GetComponent<Collider>();
        if (triggerCollider != null) triggerCollider.isTrigger = true;
        CacheMarkerRenderers();
    }

    private void OnEnable()
    {
        if (!Registry.Contains(this)) Registry.Add(this);
        if (macaroon != null) macaroon.Released += OnMacaroonReleased;
    }

    private void OnDisable()
    {
        Registry.Remove(this);
        if (macaroon != null) macaroon.Released -= OnMacaroonReleased;
    }

    private void Update()
    {
        bool stepActive = state != null && state.IsChoiceStepActive;
        bool held = macaroon != null && macaroon.IsHeld;
        bool active = stepActive && (kind != ZoneKind.Eat || held);

        if (triggerCollider != null) triggerCollider.enabled = active;
        UpdateMarker(stepActive, held, held && macaroon != null && macaroon.CurrentChoiceZone == this);

        if (kind == ZoneKind.Eat && headTransform != null)
        {
            transform.position = headTransform.position + headTransform.forward * 0.15f - headTransform.up * 0.12f;
            transform.rotation = headTransform.rotation;
        }
    }

    private void OnTriggerStay(Collider other)
    {
        TrackMacaroons(other);
    }

    private void OnTriggerEnter(Collider other)
    {
        TrackMacaroons(other);
    }

    private void TrackMacaroons(Collider other)
    {
        if (state == null || macaroon == null || state.ChoiceCompleted || !state.IsChoiceStepActive)
            return;

        Tag1MacaroonChoiceItem candidate = other.GetComponentInParent<Tag1MacaroonChoiceItem>();
        if (candidate == null || candidate != macaroon)
            return;

        if (!candidate.IsHeld || !candidate.WasHeldThisGrab)
            return;

        candidate.RegisterChoiceZone(this);
        string action = kind == ZoneKind.Eat
            ? "Release to eat"
            : kind == ZoneKind.Burn
                ? "Release to burn"
                : "Hide in piano · Release to hide";
        if (Tag1InteractionPrompt.Instance != null)
            Tag1InteractionPrompt.Instance.Show("Macaroons", action);
    }

    private void OnTriggerExit(Collider other)
    {
        Tag1MacaroonChoiceItem candidate = other.GetComponentInParent<Tag1MacaroonChoiceItem>();
        if (candidate != null && candidate == macaroon)
            candidate.UnregisterChoiceZone(this);
    }

    private void OnMacaroonReleased(
        Tag1MacaroonChoiceItem candidate,
        IXRSelectInteractor selectingInteractor,
        bool isCanceled,
        int sequence)
    {
        if (candidate != macaroon || isCanceled || state == null || !state.IsChoiceStepActive ||
            !candidate.WasHeldThisGrab || selectingInteractor == null ||
            selectingInteractor != candidate.SelectingInteractor || sequence != candidate.GrabSequenceId ||
            !(selectingInteractor is NearFarInteractor) && !(selectingInteractor is XRDirectInteractor))
            return;

        Physics.SyncTransforms();
        if (candidate.ResolveCurrentChoiceZone() != this)
            return;

        StartCoroutine(CompleteChoiceAfterSelectExit(candidate, sequence));
    }

    private IEnumerator CompleteChoiceAfterSelectExit(Tag1MacaroonChoiceItem candidate, int sequence)
    {
        // XRI must finish SelectExit before the interactable, colliders, or parent change.
        yield return new WaitForEndOfFrame();

        if (candidate == null || candidate.IsHeld || candidate.GrabSequenceId != sequence ||
            state == null || !state.IsChoiceStepActive)
            yield break;

        Physics.SyncTransforms();
        if (candidate.ResolveCurrentChoiceZone() != this)
            yield break;

        if (candidate.CompleteChoice(ToChoice(kind), choiceId, hideAnchor) &&
            Tag1InteractionPrompt.Instance != null)
            Tag1InteractionPrompt.Instance.Hide();
    }

    internal bool TryGetReleaseOverlap(Tag1MacaroonChoiceItem candidate, out float penetrationDepth)
    {
        penetrationDepth = 0f;
        if (candidate != macaroon || !isActiveAndEnabled || triggerCollider == null ||
            !triggerCollider.enabled || state == null || state.ChoiceCompleted ||
            !state.IsChoiceStepActive || candidate.IsHeld)
            return false;

        Physics.SyncTransforms();
        Collider[] colliders = candidate.GetComponentsInChildren<Collider>(true);
        bool foundOverlap = false;
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider objectCollider = colliders[i];
            if (objectCollider == null || !objectCollider.enabled ||
                !objectCollider.gameObject.activeInHierarchy || objectCollider.isTrigger)
                continue;

            if (Physics.ComputePenetration(
                objectCollider,
                objectCollider.transform.position,
                objectCollider.transform.rotation,
                triggerCollider,
                triggerCollider.transform.position,
                triggerCollider.transform.rotation,
                out _,
                out float depth))
            {
                penetrationDepth = Mathf.Max(penetrationDepth, depth);
                foundOverlap = true;
            }
        }

        return foundOverlap;
    }

    internal bool IsOverlappingMacaroons(Tag1MacaroonChoiceItem candidate)
    {
        if (candidate == null || triggerCollider == null || !triggerCollider.enabled)
            return false;

        Physics.SyncTransforms();
        Collider[] colliders = candidate.GetComponentsInChildren<Collider>(true);
        foreach (Collider objectCollider in colliders)
        {
            if (objectCollider == null || !objectCollider.enabled ||
                !objectCollider.gameObject.activeInHierarchy || objectCollider.isTrigger)
                continue;

            if (Physics.ComputePenetration(
                objectCollider,
                objectCollider.transform.position,
                objectCollider.transform.rotation,
                triggerCollider,
                triggerCollider.transform.position,
                triggerCollider.transform.rotation,
                out _,
                out _))
                return true;
        }

        return false;
    }

    internal static IEnumerable<Tag1MacaroonChoiceZone> GetRegisteredZones()
    {
        return Registry;
    }

    private void UpdateMarker(bool visible, bool held, bool highlighted)
    {
        if (marker == null)
            return;

        if (!hasMarkerState || lastMarkerVisible != visible)
        {
            marker.SetActive(visible);
            lastMarkerVisible = visible;
            hasMarkerState = true;
        }

        if (lastHeld == held && lastHighlighted == highlighted)
            return;

        lastHeld = held;
        lastHighlighted = highlighted;
        if (markerBlock == null)
            markerBlock = new MaterialPropertyBlock();
        if (markerRenderers == null || markerRenderers.Length == 0)
            CacheMarkerRenderers();

        float blend = highlighted ? 0.62f : held ? 0.38f : 0.22f;
        foreach (Renderer target in markerRenderers)
        {
            if (target == null)
                continue;

            target.GetPropertyBlock(markerBlock);
            Color original = Color.white;
            if (target.sharedMaterial != null)
            {
                if (target.sharedMaterial.HasProperty("_BaseColor"))
                    original = target.sharedMaterial.GetColor("_BaseColor");
                else if (target.sharedMaterial.HasProperty("_Color"))
                    original = target.sharedMaterial.GetColor("_Color");
            }

            Color tint = Color.Lerp(original, markerTint, blend);
            if (target.sharedMaterial != null && target.sharedMaterial.HasProperty("_BaseColor"))
                markerBlock.SetColor("_BaseColor", tint);
            else
                markerBlock.SetColor("_Color", tint);

            if (target.sharedMaterial != null && target.sharedMaterial.HasProperty("_EmissionColor"))
                markerBlock.SetColor("_EmissionColor", markerTint * (highlighted ? 0.32f : held ? 0.16f : 0.04f));

            target.SetPropertyBlock(markerBlock);
        }
    }

    private void CacheMarkerRenderers()
    {
        markerRenderers = marker != null ? marker.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
    }

    public static void DisableAll()
    {
        for (int i = Registry.Count - 1; i >= 0; --i)
        {
            Tag1MacaroonChoiceZone zone = Registry[i];
            if (zone == null)
            {
                Registry.RemoveAt(i);
                continue;
            }

            if (zone.triggerCollider != null) zone.triggerCollider.enabled = false;
            if (zone.marker != null) zone.marker.SetActive(false);
            zone.enabled = false;
        }
    }

    public static MacaroonChoice ToChoice(ZoneKind value)
    {
        switch (value)
        {
            case ZoneKind.Eat: return MacaroonChoice.Eat;
            case ZoneKind.Burn: return MacaroonChoice.Burn;
            case ZoneKind.Hide: return MacaroonChoice.Hide;
            default: return MacaroonChoice.None;
        }
    }
}
