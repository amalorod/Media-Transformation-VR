using System.Collections.Generic;
using UnityEngine;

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

    private bool macaroonWasHeldInside;

    public string ChoiceId => choiceId;

    private void Awake()
    {
        if (triggerCollider == null) triggerCollider = GetComponent<Collider>();
        if (triggerCollider != null) triggerCollider.isTrigger = true;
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
        macaroonWasHeldInside = false;
    }

    private void Update()
    {
        bool stepActive = state != null && state.IsChoiceStepActive;
        bool held = macaroon != null && macaroon.IsHeld;
        bool active = stepActive && (kind != ZoneKind.Eat || held);

        if (triggerCollider != null) triggerCollider.enabled = active;
        // The eat zone rides just in front of the camera; its trigger is intentionally invisible.
        if (marker != null) marker.SetActive(stepActive && kind != ZoneKind.Eat);

        if (kind == ZoneKind.Eat && headTransform != null)
        {
            transform.position = headTransform.position + headTransform.forward * 0.15f - headTransform.up * 0.12f;
            transform.rotation = headTransform.rotation;
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (state == null || macaroon == null || state.ChoiceCompleted || !state.IsChoiceStepActive)
            return;

        Tag1MacaroonChoiceItem candidate = other.GetComponentInParent<Tag1MacaroonChoiceItem>();
        if (candidate == null || candidate != macaroon)
            return;

        if (candidate.IsHeld)
        {
            macaroonWasHeldInside = true;
            string action = kind == ZoneKind.Eat
                ? "Release to eat"
                : kind == ZoneKind.Burn
                    ? "Release to burn"
                    : "Hide in piano · Release to hide";
            if (Tag1InteractionPrompt.Instance != null)
                Tag1InteractionPrompt.Instance.Show("Macaroons", action);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        Tag1MacaroonChoiceItem candidate = other.GetComponentInParent<Tag1MacaroonChoiceItem>();
        if (candidate == macaroon && candidate.IsHeld)
            macaroonWasHeldInside = false;
    }

    private void OnMacaroonReleased(Tag1MacaroonChoiceItem candidate)
    {
        if (!macaroonWasHeldInside || candidate != macaroon || state == null || !state.IsChoiceStepActive)
            return;

        macaroonWasHeldInside = false;
        if (candidate.CompleteChoice(ToChoice(kind), choiceId, hideAnchor) && Tag1InteractionPrompt.Instance != null)
            Tag1InteractionPrompt.Instance.Hide();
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
