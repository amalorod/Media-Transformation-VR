using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>Enables the existing safe-code digit choices only during code entry.</summary>
[DisallowMultipleComponent]
public sealed class Tag1CodeDigitGate : MonoBehaviour
{
    [SerializeField] private Tag1FlowController flow;
    [SerializeField] private int activeStep = 14;

    private XRBaseInteractable interactable;
    private Collider[] colliders;
    private Tag1InteractableLabel label;

    private void Awake()
    {
        interactable = GetComponent<XRBaseInteractable>();
        colliders = GetComponents<Collider>();
        label = GetComponent<Tag1InteractableLabel>();
    }

    private void OnEnable() => ApplyStepGate();

    private void Update() => ApplyStepGate();

    private void ApplyStepGate()
    {
        bool available = flow != null && flow.StepIndex == activeStep;
        if (interactable != null && interactable.enabled != available)
            interactable.enabled = available;

        if (colliders == null)
            colliders = GetComponents<Collider>();
        foreach (Collider itemCollider in colliders)
            if (itemCollider != null && itemCollider.enabled != available)
                itemCollider.enabled = available;

        if (label != null && label.enabled != available)
            label.enabled = available;
    }
}
