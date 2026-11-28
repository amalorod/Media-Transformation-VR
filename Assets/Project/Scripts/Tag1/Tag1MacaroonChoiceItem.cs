using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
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
    [SerializeField] private Collider tableSupportCollider;

    private Rigidbody body;
    private XRGrabInteractable grab;
    private Tag1FloorSafety floorSafety;
    private Collider[] physicalColliders;
    private readonly HashSet<Tag1MacaroonChoiceZone> currentZones = new HashSet<Tag1MacaroonChoiceZone>();
    private Tag1MacaroonChoiceZone currentChoiceZone;
    private IXRSelectInteractor selectingInteractor;
    private int grabSequenceId;
    private bool resolved;
    private bool shownForTask;
    private bool hasBeenGrabbed;
    private bool wasHeldThisGrab;
    private bool restoreFloorSafetyAfterRelease;

    public event Action<Tag1MacaroonChoiceItem, IXRSelectInteractor, bool, int> Released;

    public bool IsHeld => grab != null && grab.isSelected;
    public bool WasHeldThisGrab => wasHeldThisGrab;
    public IXRSelectInteractor SelectingInteractor => selectingInteractor;
    public int GrabSequenceId => grabSequenceId;
    public Tag1MacaroonChoiceZone CurrentChoiceZone => currentChoiceZone;
    public string GetActionLine() => "Choose what to do";

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        grab = GetComponent<XRGrabInteractable>();
        floorSafety = GetComponent<Tag1FloorSafety>();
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
        if (resolved || state == null || IsHeld)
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
        selectingInteractor = args.interactorObject as IXRSelectInteractor;
        wasHeldThisGrab = selectingInteractor != null;
        grabSequenceId++;
        currentZones.Clear();
        currentChoiceZone = null;

        if (!hasBeenGrabbed)
        {
            hasBeenGrabbed = true;
            if (tableSupportCollider != null)
                tableSupportCollider.enabled = false;
        }

        if (floorSafety != null)
        {
            restoreFloorSafetyAfterRelease = floorSafety.enabled;
            floorSafety.enabled = false;
        }

        if (flow != null && flow.StepIndex == 4 && Tag1InteractionPrompt.Instance != null)
            Tag1InteractionPrompt.Instance.Show("Macaroons", "Choose what to do");
    }

    private void OnReleased(SelectExitEventArgs args)
    {
        IXRSelectInteractor releasedInteractor = args.interactorObject as IXRSelectInteractor;
        bool restoreThrowSetting = args.isCanceled && grab != null;
        bool throwOnDetachBeforeRelease = grab != null && grab.throwOnDetach;
        if (restoreThrowSetting)
            grab.throwOnDetach = false;

        Released?.Invoke(this, releasedInteractor, args.isCanceled, grabSequenceId);

        if (Tag1InteractionPrompt.Instance != null)
            Tag1InteractionPrompt.Instance.Hide();

        StartCoroutine(ResumeLooseObjectSafety(
            grabSequenceId,
            restoreThrowSetting,
            throwOnDetachBeforeRelease));
    }

    private IEnumerator ResumeLooseObjectSafety(
        int sequence,
        bool restoreThrowSetting,
        bool throwOnDetachBeforeRelease)
    {
        // Let XRI finish restoring the Rigidbody and let all release listeners inspect
        // the overlap before floor recovery can move the object.
        yield return null;

        if (resolved || sequence != grabSequenceId)
            yield break;

        if (restoreThrowSetting && grab != null)
            grab.throwOnDetach = throwOnDetachBeforeRelease;

        if (floorSafety != null && restoreFloorSafetyAfterRelease)
            floorSafety.enabled = true;

        restoreFloorSafetyAfterRelease = false;
        wasHeldThisGrab = false;
        selectingInteractor = null;
        currentZones.Clear();
        currentChoiceZone = null;
    }

    internal void RegisterChoiceZone(Tag1MacaroonChoiceZone zone)
    {
        if (!wasHeldThisGrab || zone == null)
            return;

        currentZones.Add(zone);
        currentChoiceZone = zone;
    }

    internal void UnregisterChoiceZone(Tag1MacaroonChoiceZone zone)
    {
        if (zone == null || zone.IsOverlappingMacaroons(this))
            return;

        currentZones.Remove(zone);
        if (currentChoiceZone == zone)
            currentChoiceZone = null;
    }

    public Tag1MacaroonChoiceZone ResolveCurrentChoiceZone()
    {
        // Trigger callbacks can arrive before or after SelectExit. Recompute overlap
        // for cached zones and all registered zones at the moment of release.
        foreach (Tag1MacaroonChoiceZone zone in Tag1MacaroonChoiceZone.GetRegisteredZones())
        {
            if (zone != null && zone.CanAcceptRelease(this))
            {
                currentZones.Add(zone);
                currentChoiceZone = zone;
                return zone;
            }
        }

        currentZones.Clear();
        currentChoiceZone = null;
        return null;
    }

    private void ConsumeObject()
    {
        if (grab != null) grab.enabled = false;
        if (floorSafety != null) floorSafety.enabled = false;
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
        if (anchor == null || IsHeld)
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
        if (floorSafety != null) floorSafety.enabled = false;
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
