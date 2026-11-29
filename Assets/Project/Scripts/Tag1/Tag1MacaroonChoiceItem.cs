using UnityEngine;
using System;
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

    private Rigidbody body;
    private XRGrabInteractable grab;
    private Collider[] physicalColliders;
    private Tag1MacaroonChoiceZone currentChoiceZone;
    private IXRSelectInteractor selectingInteractor;
    private int grabSequenceId;
    private bool resolved;
    private bool wasHeldThisGrab;

    public event Action<Tag1MacaroonChoiceItem, IXRSelectInteractor, bool, int> Released;

    public bool IsHeld { get; private set; }
    public bool WasHeldThisGrab => wasHeldThisGrab;
    public IXRSelectInteractor SelectingInteractor => selectingInteractor;
    public int GrabSequenceId => grabSequenceId;
    public Tag1MacaroonChoiceZone CurrentChoiceZone => currentChoiceZone;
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

    public bool CompleteChoice(MacaroonChoice choice, string choiceId, Transform hideAnchor = null)
    {
        if (resolved || state == null)
            return false;

        if (choice == MacaroonChoice.Hide && hideAnchor == null)
            return false;

        string location = choice == MacaroonChoice.Hide ? "Piano" : "";
        if (!state.TryComplete(choice, choiceId, location))
            return false;

        resolved = true;
        Tag1InteractableLabel label = GetComponent<Tag1InteractableLabel>();
        if (label != null) label.enabled = false;

        switch (choice)
        {
            case MacaroonChoice.Eat:
                SpawnCrumbs();
                if (grab != null) grab.enabled = false;
                gameObject.SetActive(false);
                break;
            case MacaroonChoice.Burn:
                if (audioCue != null) audioCue.Play("tag1.macaroons.burn");
                ConsumeObject();
                gameObject.SetActive(false);
                break;
            case MacaroonChoice.Hide:
                HideAt(hideAnchor);
                break;
        }

        return true;
    }

    private void OnGrabbed(SelectEnterEventArgs args)
    {
        IsHeld = true;
        selectingInteractor = args.interactorObject as IXRSelectInteractor;
        wasHeldThisGrab = selectingInteractor != null;
        grabSequenceId++;
        currentChoiceZone = null;

        if (flow != null && flow.StepIndex == 4 && Tag1InteractionPrompt.Instance != null)
            Tag1InteractionPrompt.Instance.Show("Macaroons", "Choose what to do");
    }

    private void OnReleased(SelectExitEventArgs args)
    {
        IsHeld = false;
        IXRSelectInteractor releasedInteractor = args.interactorObject as IXRSelectInteractor;
        Released?.Invoke(this, releasedInteractor, args.isCanceled, grabSequenceId);

        if (Tag1InteractionPrompt.Instance != null)
            Tag1InteractionPrompt.Instance.Hide();

        wasHeldThisGrab = false;
        selectingInteractor = null;
        currentChoiceZone = null;
    }

    internal void RegisterChoiceZone(Tag1MacaroonChoiceZone zone)
    {
        if (!wasHeldThisGrab || zone == null)
            return;

        currentChoiceZone = zone;
    }

    internal void UnregisterChoiceZone(Tag1MacaroonChoiceZone zone)
    {
        if (zone == null || zone.IsOverlappingMacaroons(this))
            return;

        if (currentChoiceZone == zone)
            currentChoiceZone = null;
    }

    public Tag1MacaroonChoiceZone ResolveCurrentChoiceZone()
    {
        // Trigger callbacks can arrive before or after SelectExit. Recompute overlap
        // for cached zones and all registered zones at the moment of release.
        Tag1MacaroonChoiceZone bestZone = null;
        float bestDepth = 0f;
        bool ambiguous = false;
        foreach (Tag1MacaroonChoiceZone zone in Tag1MacaroonChoiceZone.GetRegisteredZones())
        {
            if (zone != null && zone.TryGetReleaseOverlap(this, out float depth))
            {
                if (bestZone == null || depth > bestDepth + 0.02f)
                {
                    bestZone = zone;
                    bestDepth = depth;
                    ambiguous = false;
                }
                else if (Mathf.Abs(depth - bestDepth) <= 0.02f)
                {
                    ambiguous = true;
                }
            }
        }

        if (ambiguous)
            Debug.LogWarning("Macaroon release overlaps multiple equally valid choice zones; no choice was applied.", this);

        currentChoiceZone = ambiguous ? null : bestZone;
        return currentChoiceZone;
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
            return;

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
        if (!TryGetRectangleTable(out Transform table, out Bounds tableBounds))
            return;

        Vector3 basePosition = new Vector3(tableBounds.center.x, tableBounds.max.y + 0.009f, tableBounds.center.z);
        for (int i = 0; i < 4; i++)
        {
            GameObject crumb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            crumb.name = "MacaroonCrumb_Visual";
            crumb.transform.position = basePosition + new Vector3((i - 1.5f) * 0.025f, 0f, (i % 2) * 0.018f);
            crumb.transform.localScale = Vector3.one * 0.018f;
            Collider c = crumb.GetComponent<Collider>();
            if (c != null)
            {
                c.enabled = false;
                Destroy(c);
            }
            crumb.transform.SetParent(table, true);
            Renderer renderer = crumb.GetComponent<Renderer>();
            if (renderer != null)
            {
                Renderer[] source = visualRoot.GetComponentsInChildren<Renderer>(true);
                if (source.Length > 0) renderer.sharedMaterial = source[0].sharedMaterial;
            }
        }
    }

    private static bool TryGetRectangleTable(out Transform table, out Bounds tableBounds)
    {
        table = null;
        tableBounds = default;
        float largestFootprint = 0f;

        GameObject[] candidates = FindObjectsByType<GameObject>(FindObjectsInactive.Exclude);
        foreach (GameObject candidate in candidates)
        {
            if (candidate.name != "Rectangle Table")
                continue;

            Renderer[] renderers = candidate.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                continue;

            Bounds candidateBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                candidateBounds.Encapsulate(renderers[i].bounds);

            float footprint = candidateBounds.size.x * candidateBounds.size.z;
            if (footprint <= largestFootprint)
                continue;

            largestFootprint = footprint;
            table = candidate.transform;
            tableBounds = candidateBounds;
        }

        return table != null;
    }
}
