using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>Step-scoped interaction for the four finds in the office search.</summary>
[DisallowMultipleComponent]
public sealed class Tag1OfficeSearchItem : MonoBehaviour
{
    [SerializeField] private Tag1FlowController flow;
    [SerializeField] private int activeStep = 12;
    [SerializeField] private string reportId;
    [SerializeField] private GameObject revealOnSelect;
    [SerializeField] private bool remainAvailableAfterSelect;

    private XRBaseInteractable interactable;
    private Collider[] colliders;
    private Tag1InteractableLabel label;
    private bool collected;

    private void Awake()
    {
        interactable = GetComponent<XRBaseInteractable>();
        colliders = GetComponents<Collider>();
        label = GetComponent<Tag1InteractableLabel>();
    }

    private void OnEnable()
    {
        if (interactable == null)
            interactable = GetComponent<XRBaseInteractable>();
        if (interactable != null)
            interactable.selectEntered.AddListener(OnSelected);
        ApplyStepGate();
    }

    private void OnDisable()
    {
        if (interactable != null)
            interactable.selectEntered.RemoveListener(OnSelected);
    }

    private void Update() => ApplyStepGate();

    private void ApplyStepGate()
    {
        bool available = collected || (flow != null && flow.StepIndex == activeStep);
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

    private void OnSelected(SelectEnterEventArgs args) => TryInteract();

    /// <summary>Shared by the XR selection event and the focused play-mode smoke check.</summary>
    public bool TryInteract()
    {
        if (flow == null || (!collected && flow.StepIndex != activeStep))
            return false;

        if (revealOnSelect != null)
        {
            revealOnSelect.SetActive(true);
            return true;
        }

        if (!string.IsNullOrEmpty(reportId))
            flow.Report(reportId);
        if (remainAvailableAfterSelect)
            collected = true;
        ApplyStepGate();
        return true;
    }
}
