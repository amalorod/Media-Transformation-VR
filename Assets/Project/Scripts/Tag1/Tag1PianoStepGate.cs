using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>Limits the existing piano choice areas to the head-piece puzzle step.</summary>
[DisallowMultipleComponent]
public sealed class Tag1PianoStepGate : MonoBehaviour
{
    [SerializeField] private Tag1FlowController flow;
    [SerializeField, Min(0)] private int activeStep = 16;
    [SerializeField] private GameObject[] choiceAreas;

    private bool hasApplied;
    private bool lastActive;

    private void Awake()
    {
        if (flow == null)
            flow = FindAnyObjectByType<Tag1FlowController>();
    }

    private void Update()
    {
        bool active = flow != null && flow.StepIndex == activeStep;
        if (hasApplied && active == lastActive)
            return;

        hasApplied = true;
        lastActive = active;
        if (choiceAreas == null)
            return;

        foreach (GameObject area in choiceAreas)
        {
            if (area == null)
                continue;

            foreach (Collider collider in area.GetComponentsInChildren<Collider>(true))
                collider.enabled = active;
            foreach (XRBaseInteractable interactable in area.GetComponentsInChildren<XRBaseInteractable>(true))
                interactable.enabled = active;
            foreach (Tag1Choice choice in area.GetComponentsInChildren<Tag1Choice>(true))
                choice.enabled = active;
            foreach (Tag1InteractableLabel label in area.GetComponentsInChildren<Tag1InteractableLabel>(true))
                label.enabled = active;
            foreach (Renderer renderer in area.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = active;
        }
    }
}
