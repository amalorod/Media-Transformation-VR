using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Prevents loose Tag 1 Rigidbody props from remaining below a walkable floor.
/// Objects held by the player or mounted in a miniature puppet socket are left alone.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(XRGrabInteractable))]
public sealed class Tag1FloorSafety : MonoBehaviour
{
    [Tooltip("Fallback floor Y used only when no configured floor collider can be found.")]
    [SerializeField] private float minimumFloorY = 0.02f;

    [Tooltip("Height of the lowest collider point above the detected floor after recovery.")]
    [SerializeField] private float recoveryHeight = 0.08f;

    [SerializeField, Min(0.02f)] private float checkInterval = 0.1f;
    [SerializeField] private LayerMask floorLayers = ~0;
    [SerializeField] private bool restoreOnRelease = true;

    private const float FloorTolerance = 0.01f;
    private const float DeepFallDistance = 1f;
    private const float RayStartClearance = 5f;
    private const float RayLength = 1000f;
    private const float SafeSurfaceBand = 0.35f;
    private const float SafeVelocity = 0.2f;

    private XRGrabInteractable grabInteractable;
    private Rigidbody body;
    private float nextCheckTime;
    private float lastFloorY;
    private bool hasLastFloor;
    private Vector3 lastSafePosition;
    private Quaternion lastSafeRotation;
    private bool hasSafeTransform;
    private bool subscribed;

    private void Awake()
    {
        ResolveReferences();
    }

    private void OnEnable()
    {
        ResolveReferences();
        if (grabInteractable != null && !subscribed)
        {
            grabInteractable.selectExited.AddListener(OnSelectExited);
            subscribed = true;
        }

        nextCheckTime = Time.time;
    }

    private void Start()
    {
        if (IsMountedInPuppetSocket())
            return;

        Bounds bounds = GetObjectBounds();
        float floorY = GetFloorY(bounds);
        if (bounds.min.y >= floorY - FloorTolerance)
            RememberSafeTransform(floorY);

        CheckAndRecover();
    }

    private void OnDisable()
    {
        if (subscribed && grabInteractable != null)
            grabInteractable.selectExited.RemoveListener(OnSelectExited);

        subscribed = false;
    }

    private void Update()
    {
        if (IsMountedInPuppetSocket() || (grabInteractable != null && grabInteractable.isSelected))
            return;

        if (Time.time < nextCheckTime)
            return;

        nextCheckTime = Time.time + Mathf.Max(0.02f, checkInterval);
        CheckAndRecover();
    }

    private void OnSelectExited(SelectExitEventArgs args)
    {
        if (restoreOnRelease && !IsMountedInPuppetSocket())
            CheckAndRecover();
    }

    private void CheckAndRecover()
    {
        if (IsMountedInPuppetSocket() || (grabInteractable != null && grabInteractable.isSelected))
            return;

        Bounds bounds = GetObjectBounds();
        float floorY = GetFloorY(bounds);

        if (hasSafeTransform && bounds.max.y < floorY - DeepFallDistance)
        {
            RestoreLastSafeTransform();
            return;
        }

        if (bounds.min.y < floorY - FloorTolerance)
        {
            Vector3 position = transform.position;
            position.y += floorY + Mathf.Max(0f, recoveryHeight) - bounds.min.y;
            transform.position = position;

            if (body != null && !body.isKinematic && body.linearVelocity.y < 0f)
            {
                Vector3 velocity = body.linearVelocity;
                velocity.y = 0f;
                body.linearVelocity = velocity;
            }

            Physics.SyncTransforms();
            bounds = GetObjectBounds();
        }

        if (bounds.min.y >= floorY - FloorTolerance &&
            bounds.min.y <= floorY + SafeSurfaceBand &&
            (body == null || body.linearVelocity.sqrMagnitude <= SafeVelocity * SafeVelocity))
        {
            RememberSafeTransform(floorY);
        }
    }

    private float GetFloorY(Bounds objectBounds)
    {
        float referenceFloorY = hasLastFloor ? lastFloorY : minimumFloorY;
        float originY = Mathf.Max(objectBounds.max.y, referenceFloorY, minimumFloorY) + RayStartClearance;
        Vector3 origin = new Vector3(objectBounds.center.x, originY, objectBounds.center.z);
        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            Vector3.down,
            RayLength,
            floorLayers.value,
            QueryTriggerInteraction.Ignore);

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.normal.y < 0.5f || IsExcludedFloorCollider(hit.collider))
                continue;

            lastFloorY = hit.point.y;
            hasLastFloor = true;
            return lastFloorY;
        }

        return hasLastFloor ? lastFloorY : minimumFloorY;
    }

    private Bounds GetObjectBounds()
    {
        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        bool found = false;
        Bounds combined = new Bounds(transform.position, Vector3.zero);

        foreach (Collider candidate in colliders)
        {
            if (candidate == null || !candidate.enabled || !candidate.gameObject.activeInHierarchy || candidate.isTrigger)
                continue;

            if (!found)
            {
                combined = candidate.bounds;
                found = true;
            }
            else
            {
                combined.Encapsulate(candidate.bounds);
            }
        }

        return found ? combined : new Bounds(transform.position, Vector3.one * 0.05f);
    }

    private bool IsExcludedFloorCollider(Collider candidate)
    {
        if (candidate == null)
            return true;

        for (Transform current = candidate.transform; current != null; current = current.parent)
        {
            if (current == transform || current.IsChildOf(transform))
                return true;

            if (current.GetComponent<XRGrabInteractable>() != null ||
                current.GetComponent<DollhouseRoom>() != null ||
                current.GetComponent<DollhouseRoomSlot>() != null ||
                current.GetComponent<DollhousePuppetSocket>() != null ||
                current.GetComponent<Tag1_BagDropZone>() != null)
                return true;

            string objectName = current.name.ToLowerInvariant();
            if (objectName.Contains("board") || objectName.Contains("slot") ||
                objectName.Contains("socket") || objectName.Contains("dropzone") ||
                objectName.Contains("marker") || objectName.Contains("doorblocker"))
                return true;
        }

        return false;
    }

    private bool IsMountedInPuppetSocket()
    {
        for (Transform current = transform.parent; current != null; current = current.parent)
        {
            if (current.GetComponent<DollhousePuppetSocket>() != null)
                return true;
        }

        return false;
    }

    private void RememberSafeTransform(float floorY)
    {
        lastSafePosition = transform.position;
        lastSafeRotation = transform.rotation;
        lastFloorY = floorY;
        hasLastFloor = true;
        hasSafeTransform = true;
    }

    private void RestoreLastSafeTransform()
    {
        transform.SetPositionAndRotation(lastSafePosition, lastSafeRotation);
        if (body != null && !body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        Physics.SyncTransforms();
    }

    private void ResolveReferences()
    {
        if (grabInteractable == null)
            grabInteractable = GetComponent<XRGrabInteractable>();
        if (body == null)
            body = GetComponent<Rigidbody>();
    }
}
