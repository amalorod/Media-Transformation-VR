using System.Collections;
using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Single-puppet socket for a miniature room.
/// </summary>
[DisallowMultipleComponent]
public sealed class DollhousePuppetSocket : MonoBehaviour
{
    [SerializeField] private Transform acceptedPuppet;
    [SerializeField, Range(0.05f, 0.5f)] private float targetScaleFactor = 0.25f;
    [SerializeField, Min(0.01f)] private float snapRadius = 0.25f;
    [SerializeField] private bool alignFeetToTarget;
    [SerializeField] private Renderer markerRenderer;
    [SerializeField] private Color idleColor = new Color(1f, 0.68f, 0.16f, 1f);
    [SerializeField] private Color validColor = new Color(0.18f, 0.82f, 0.30f, 1f);

    private XRGrabInteractable puppetGrab;
    private Rigidbody puppetRigidbody;
    private Transform originalParent;
    private Vector3 originalWorldScale;
    private bool originalIsKinematic;
    private bool originalUseGravity;
    private bool originalGrabEnabled;
    private bool hasOriginalState;
    private bool held;
    private bool occupied;
    private MaterialPropertyBlock propertyBlock;

    public Transform AcceptedPuppet => acceptedPuppet;
    public float TargetScaleFactor => targetScaleFactor;
    public float SnapRadius => snapRadius;
    public bool AlignFeetToTarget => alignFeetToTarget;
    public bool Occupied => occupied;

    private void Awake()
    {
        if (acceptedPuppet == null)
        {
            Debug.LogError($"{name} requires an accepted puppet reference.", this);
            enabled = false;
            return;
        }

        puppetGrab = acceptedPuppet.GetComponent<XRGrabInteractable>();
        puppetRigidbody = acceptedPuppet.GetComponent<Rigidbody>();
        if (puppetGrab == null || puppetRigidbody == null)
        {
            Debug.LogError($"{name} requires an XRGrabInteractable and Rigidbody on its accepted puppet.", this);
            enabled = false;
            return;
        }

        originalParent = acceptedPuppet.parent;
        originalWorldScale = acceptedPuppet.lossyScale;
        originalIsKinematic = puppetRigidbody.isKinematic;
        originalUseGravity = puppetRigidbody.useGravity;
        originalGrabEnabled = puppetGrab.enabled;
        hasOriginalState = true;

        puppetGrab.selectEntered.AddListener(OnPuppetGrabbed);
        puppetGrab.selectExited.AddListener(OnPuppetReleased);
        if (markerRenderer != null)
            markerRenderer.enabled = false;
    }

    private void OnDestroy()
    {
        if (puppetGrab == null)
            return;

        puppetGrab.selectEntered.RemoveListener(OnPuppetGrabbed);
        puppetGrab.selectExited.RemoveListener(OnPuppetReleased);
    }

    private void Update()
    {
        if (!occupied && puppetGrab != null && puppetGrab.isSelected)
            held = true;

        RefreshMarker();
    }

    private void OnPuppetGrabbed(SelectEnterEventArgs args)
    {
        if (!IsAcceptedPuppet())
            return;

        if (occupied)
            RestoreOriginalState();

        held = true;
        occupied = false;
        RefreshMarker();
    }

    private void OnPuppetReleased(SelectExitEventArgs args)
    {
        if (!IsAcceptedPuppet())
            return;

        held = false;
        if (Vector3.Distance(acceptedPuppet.position, transform.position) <= snapRadius)
        {
            StartCoroutine(PlacePuppetAfterSelectExit());
            return;
        }

        RestorePhysicsForFreePuppet();
        RefreshMarker();
    }

    private IEnumerator PlacePuppetAfterSelectExit()
    {
        // Let XRI finish its detach/throw work before the socket makes the body
        // kinematic and reparents it. This avoids a kinematic-throw conflict.
        yield return new WaitForEndOfFrame();

        if (occupied || !IsAcceptedPuppet() || puppetGrab.isSelected)
            yield break;

        if (Vector3.Distance(acceptedPuppet.position, transform.position) <= snapRadius)
            PlacePuppet();
        else
            RestorePhysicsForFreePuppet();
    }

    private bool IsAcceptedPuppet()
    {
        return acceptedPuppet != null &&
               puppetGrab != null &&
               puppetRigidbody != null;
    }

    private void PlacePuppet()
    {
        if (!hasOriginalState || !IsAcceptedPuppet())
            return;

        puppetRigidbody.linearVelocity = Vector3.zero;
        puppetRigidbody.angularVelocity = Vector3.zero;
        puppetRigidbody.useGravity = false;
        puppetRigidbody.isKinematic = true;

        acceptedPuppet.SetParent(transform, false);
        acceptedPuppet.localPosition = Vector3.zero;
        acceptedPuppet.localRotation = Quaternion.identity;
        SetWorldScale(Vector3.Scale(originalWorldScale, Vector3.one * targetScaleFactor));

        if (alignFeetToTarget && TryGetFootContactPoint(out Vector3 footContactPoint))
            acceptedPuppet.position += transform.position - footContactPoint;

        occupied = true;
        held = false;
        RefreshMarker();
    }

    private void RestoreOriginalState()
    {
        if (!hasOriginalState || acceptedPuppet == null)
            return;

        // Called when a placed puppet is picked up. XRI owns Rigidbody movement
        // for the duration of the selection; only remove the socket parent here.
        acceptedPuppet.SetParent(originalParent, true);
        SetWorldScale(originalWorldScale);
    }

    private void RestorePhysicsForFreePuppet()
    {
        if (puppetRigidbody == null)
            return;

        puppetRigidbody.isKinematic = originalIsKinematic;
        puppetRigidbody.useGravity = originalUseGravity;
        puppetGrab.enabled = originalGrabEnabled;
    }

    private void SetWorldScale(Vector3 worldScale)
    {
        Vector3 parentScale = acceptedPuppet.parent != null
            ? acceptedPuppet.parent.lossyScale
            : Vector3.one;

        acceptedPuppet.localScale = new Vector3(
            SafeDivide(worldScale.x, parentScale.x),
            SafeDivide(worldScale.y, parentScale.y),
            SafeDivide(worldScale.z, parentScale.z));
    }

    private bool TryGetFootContactPoint(out Vector3 footContactPoint)
    {
        footContactPoint = Vector3.zero;
        if (acceptedPuppet == null)
            return false;

        Renderer[] renderers = acceptedPuppet.GetComponentsInChildren<Renderer>(true);
        bool hasNamedFeet = false;
        foreach (Renderer puppetRenderer in renderers)
        {
            if (IsVisibleMeshRenderer(puppetRenderer) && IsFootRenderer(puppetRenderer))
            {
                hasNamedFeet = true;
                break;
            }
        }

        float lowestProjection = float.PositiveInfinity;
        Vector3 up = transform.up.normalized;
        foreach (Renderer puppetRenderer in renderers)
        {
            if (!IsVisibleMeshRenderer(puppetRenderer) || (hasNamedFeet && !IsFootRenderer(puppetRenderer)))
                continue;

            Mesh mesh = GetMesh(puppetRenderer);
            if (mesh == null)
                continue;

            foreach (Vector3 vertex in mesh.vertices)
            {
                Vector3 worldPoint = puppetRenderer.transform.TransformPoint(vertex);
                lowestProjection = Mathf.Min(lowestProjection, Vector3.Dot(worldPoint, up));
            }
        }

        if (float.IsPositiveInfinity(lowestProjection))
            return false;

        Vector3 pointSum = Vector3.zero;
        int pointCount = 0;
        const float supportTolerance = 0.0002f;
        foreach (Renderer puppetRenderer in renderers)
        {
            if (!IsVisibleMeshRenderer(puppetRenderer) || (hasNamedFeet && !IsFootRenderer(puppetRenderer)))
                continue;

            Mesh mesh = GetMesh(puppetRenderer);
            if (mesh == null)
                continue;

            foreach (Vector3 vertex in mesh.vertices)
            {
                Vector3 worldPoint = puppetRenderer.transform.TransformPoint(vertex);
                if (Vector3.Dot(worldPoint, up) > lowestProjection + supportTolerance)
                    continue;

                pointSum += worldPoint;
                pointCount++;
            }
        }

        if (pointCount == 0)
            return false;

        footContactPoint = pointSum / pointCount;
        return true;
    }

    private static bool IsVisibleMeshRenderer(Renderer puppetRenderer)
    {
        return puppetRenderer != null &&
               puppetRenderer.enabled &&
               puppetRenderer.gameObject.activeInHierarchy &&
               GetMesh(puppetRenderer) != null;
    }

    private static Mesh GetMesh(Renderer puppetRenderer)
    {
        MeshFilter meshFilter = puppetRenderer.GetComponent<MeshFilter>();
        if (meshFilter != null)
            return meshFilter.sharedMesh;

        SkinnedMeshRenderer skinnedRenderer = puppetRenderer as SkinnedMeshRenderer;
        return skinnedRenderer != null ? skinnedRenderer.sharedMesh : null;
    }

    private static bool IsFootRenderer(Renderer puppetRenderer)
    {
        return puppetRenderer.name.StartsWith("Shoe_", StringComparison.OrdinalIgnoreCase) ||
               puppetRenderer.name.StartsWith("Foot_", StringComparison.OrdinalIgnoreCase);
    }

    private static float SafeDivide(float value, float divisor)
    {
        return Mathf.Abs(divisor) > 0.0001f ? value / divisor : value;
    }

    private void RefreshMarker()
    {
        if (markerRenderer == null)
            return;

        bool visible = held && !occupied;
        markerRenderer.enabled = visible;
        if (!visible)
            return;

        Color color = acceptedPuppet != null &&
                      Vector3.Distance(acceptedPuppet.position, transform.position) <= snapRadius
            ? validColor
            : idleColor;

        if (propertyBlock == null)
            propertyBlock = new MaterialPropertyBlock();

        propertyBlock.Clear();
        propertyBlock.SetColor("_BaseColor", color);
        markerRenderer.SetPropertyBlock(propertyBlock);
    }
}
