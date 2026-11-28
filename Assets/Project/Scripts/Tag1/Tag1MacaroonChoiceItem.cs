using UnityEngine;
using System;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody), typeof(Collider), typeof(XRGrabInteractable))]
public sealed class Tag1MacaroonChoiceItem : MonoBehaviour, ITag1ActionSource
{
    [SerializeField] private Tag1MacaroonState state;
    [SerializeField] private Tag1FlowController flow;
    [SerializeField] private Tag1AudioCue audioCue;
    [SerializeField] private Transform visualRoot;
    [SerializeField] private Transform crumbsAnchor;

    private Rigidbody body;
    private XRGrabInteractable grab;
    private Collider[] physicalColliders;
    private bool resolved;
    private bool shownForTask;

    public event Action<Tag1MacaroonChoiceItem> Released;

    public bool IsHeld => grab != null && grab.isSelected;
    public string GetActionLine() => "Choose what to do";

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        grab = GetComponent<XRGrabInteractable>();
        physicalColliders = GetComponentsInChildren<Collider>(true);
        if (visualRoot == null)
        {
            Transform child = transform.Find("VisualRoot");
            if (child != null) visualRoot = child;
        }
    }

    private void OnEnable()
    {
        if (grab != null)
        {
            grab.selectEntered.AddListener(OnGrabbed);
            grab.selectExited.AddListener(OnReleased);
        }
    }

    private void OnDisable()
    {
        if (grab != null)
        {
            grab.selectEntered.RemoveListener(OnGrabbed);
            grab.selectExited.RemoveListener(OnReleased);
        }
    }

    private void Update()
    {
        if (resolved || state == null)
            return;

        bool visible = state.IsChoiceStepActive;
        if (visible == shownForTask)
            return;

        shownForTask = visible;
        if (visualRoot != null) visualRoot.gameObject.SetActive(visible);
        if (grab != null) grab.enabled = visible;
        Tag1InteractableLabel label = GetComponent<Tag1InteractableLabel>();
        if (label != null) label.enabled = visible;
        foreach (Collider c in physicalColliders)
            if (c != null && !c.isTrigger) c.enabled = visible;
        if (body != null)
        {
            body.isKinematic = !visible;
            body.useGravity = visible;
        }
    }

    public bool CompleteChoice(MacaroonChoice choice, string choiceId, Transform hideAnchor = null)
    {
        if (resolved || state == null)
            return false;

        string location = choice == MacaroonChoice.Hide && hideAnchor != null ? "Piano" : "";
        if (!state.TryComplete(choice, choiceId, location))
            return false;

        resolved = true;
        Tag1InteractableLabel label = GetComponent<Tag1InteractableLabel>();
        if (label != null) label.enabled = false;

        switch (choice)
        {
            case MacaroonChoice.Eat:
                SpawnCrumbs();
                ConsumeObject();
                break;
            case MacaroonChoice.Burn:
                if (audioCue != null) audioCue.Play("tag1.macaroons.burn");
                ConsumeObject();
                break;
            case MacaroonChoice.Hide:
                HideAt(hideAnchor);
                break;
        }

        return true;
    }

    private void OnGrabbed(SelectEnterEventArgs args)
    {
        if (flow != null && flow.StepIndex == 4 && Tag1InteractionPrompt.Instance != null)
            Tag1InteractionPrompt.Instance.Show("Macaroons", "Choose what to do");
    }

    private void OnReleased(SelectExitEventArgs args)
    {
        if (Tag1InteractionPrompt.Instance != null)
            Tag1InteractionPrompt.Instance.Hide();

        Released?.Invoke(this);
    }

    private void ConsumeObject()
    {
        if (grab != null) grab.enabled = false;
        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }
        foreach (Collider c in physicalColliders)
            if (c != null) c.enabled = false;
        if (visualRoot != null) visualRoot.gameObject.SetActive(false);
    }

    private void HideAt(Transform anchor)
    {
        if (anchor == null)
        {
            resolved = false;
            return;
        }

        transform.SetParent(anchor, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.useGravity = false;
            body.isKinematic = true;
        }
        if (grab != null) grab.enabled = false;
        foreach (Collider c in physicalColliders)
            if (c != null) c.enabled = false;
    }

    private void SpawnCrumbs()
    {
        if (visualRoot == null) return;
        Vector3 basePosition = crumbsAnchor != null ? crumbsAnchor.position : transform.position + Vector3.down * 0.12f;
        for (int i = 0; i < 4; i++)
        {
            GameObject crumb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            crumb.name = "MacaroonCrumb_Visual";
            crumb.transform.position = basePosition + new Vector3((i - 1.5f) * 0.025f, 0.009f, (i % 2) * 0.018f);
            crumb.transform.localScale = Vector3.one * 0.018f;
            Collider c = crumb.GetComponent<Collider>();
            if (c != null) Destroy(c);
            crumb.transform.SetParent(crumbsAnchor != null ? crumbsAnchor : visualRoot.parent, true);
            Renderer renderer = crumb.GetComponent<Renderer>();
            if (renderer != null)
            {
                Renderer[] source = visualRoot.GetComponentsInChildren<Renderer>(true);
                if (source.Length > 0) renderer.sharedMaterial = source[0].sharedMaterial;
            }
        }
    }
}
