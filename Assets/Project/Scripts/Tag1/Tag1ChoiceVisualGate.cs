using UnityEngine;

/// <summary>Shows an existing world choice prop only during its associated Tag 1 flow step.</summary>
[DisallowMultipleComponent]
public sealed class Tag1ChoiceVisualGate : MonoBehaviour
{
    [SerializeField] private Tag1FlowController flow;
    [SerializeField, Min(0)] private int visibleStep;
    [SerializeField] private GameObject visualRoot;

    private Renderer[] renderers;
    private Tag1InteractableLabel label;
    private bool applied;
    private bool lastVisible;

    private void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>(true);
        label = GetComponent<Tag1InteractableLabel>();
    }

    private void Update()
    {
        bool visible = flow != null && flow.StepIndex == visibleStep;
        if (applied && visible == lastVisible)
            return;

        applied = true;
        lastVisible = visible;
        if (visualRoot != null && visualRoot.activeSelf != visible)
            visualRoot.SetActive(visible);
        if (renderers == null)
            renderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in renderers)
            if (r != null) r.enabled = visible;
        if (label != null) label.enabled = visible;
    }
}
