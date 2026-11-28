using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Low-frequency emergency recovery for loose grabbable rigidbodies. Normal floor
/// collisions remain responsible for support; this only recovers an object after it
/// has fallen below the scene's static world geometry.
/// </summary>
[DisallowMultipleComponent]
public sealed class XRGrabbableWorldSafety : MonoBehaviour
{
    [SerializeField, Min(1f)] private float killPlaneMargin = 8f;
    [SerializeField, Min(1f)] private float fallbackKillY = -20f;
    [SerializeField, Min(1f)] private float checksPerSecond = 10f;
    [SerializeField, Min(0.1f)] private float registryRefreshInterval = 1f;

    private sealed class TrackedBody
    {
        public XRGrabInteractable grab;
        public Rigidbody body;
        public Vector3 safePosition;
        public Quaternion safeRotation;
        public bool hasSafePose;
    }

    private const float SafeSpeed = 0.45f;
    private const float FloorTolerance = 0.08f;
    private const float MaximumRestHeight = 0.45f;
    private const float RayHeight = 0.4f;
    private const float RayDistance = 3f;

    private readonly List<XRGrabInteractable> grabScratch = new List<XRGrabInteractable>(32);
    private readonly List<Collider> colliderScratch = new List<Collider>(16);
    private readonly RaycastHit[] floorHits = new RaycastHit[24];
    private readonly List<TrackedBody> tracked = new List<TrackedBody>(32);
    private float nextRegistryRefresh;
    private float nextCheckTime;
    private float killY;
    private int nextBodyIndex;

    public float KillY => killY;

    private void Awake()
    {
        killY = CalculateKillY();
        RefreshRegistry();
        nextCheckTime = Time.unscaledTime;
    }

    private void OnEnable()
    {
        nextRegistryRefresh = Time.unscaledTime;
        nextCheckTime = Time.unscaledTime;
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextRegistryRefresh)
        {
            nextRegistryRefresh = Time.unscaledTime + Mathf.Max(0.1f, registryRefreshInterval);
            RefreshRegistry();
        }

        if (tracked.Count == 0 || Time.unscaledTime < nextCheckTime)
            return;

        nextCheckTime = Time.unscaledTime + 1f / Mathf.Max(1f, checksPerSecond);
        if (nextBodyIndex >= tracked.Count)
            nextBodyIndex = 0;

        TrackedBody entry = tracked[nextBodyIndex++];
        CheckBody(entry);
    }

    private void RefreshRegistry()
    {
        grabScratch.Clear();
        grabScratch.AddRange(FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Exclude));

        for (int i = tracked.Count - 1; i >= 0; i--)
        {
            if (tracked[i].grab == null || !grabScratch.Contains(tracked[i].grab))
                tracked.RemoveAt(i);
        }

        foreach (XRGrabInteractable grab in grabScratch)
        {
            if (grab == null || FindTracked(grab) != null)
                continue;

            Rigidbody body = grab.GetComponent<Rigidbody>();
            if (body == null)
                continue;

            TrackedBody entry = new TrackedBody
            {
                grab = grab,
                body = body,
                safePosition = grab.transform.position,
                safeRotation = grab.transform.rotation,
                hasSafePose = true,
            };
            tracked.Add(entry);
        }

        if (nextBodyIndex >= tracked.Count)
            nextBodyIndex = 0;
    }

    private TrackedBody FindTracked(XRGrabInteractable grab)
    {
        for (int i = 0; i < tracked.Count; i++)
        {
            if (tracked[i].grab == grab)
                return tracked[i];
        }

        return null;
    }

    private void CheckBody(TrackedBody entry)
    {
        if (entry == null || entry.grab == null || entry.body == null ||
            !entry.grab.isActiveAndEnabled || entry.grab.isSelected || entry.body.isKinematic ||
            IsSocketed(entry.grab.transform) || IsPlacedRoom(entry.grab))
            return;

        Bounds bounds = GetBounds(entry.grab);
        if (bounds.max.y < killY)
        {
            Recover(entry);
            return;
        }

        if (entry.body.linearVelocity.sqrMagnitude > SafeSpeed * SafeSpeed ||
            !TryFindSupportingSurface(entry.grab, bounds, out float floorY))
            return;

        float undersideOffset = bounds.min.y - floorY;
        if (undersideOffset >= -FloorTolerance && undersideOffset <= MaximumRestHeight)
        {
            entry.safePosition = entry.grab.transform.position;
            entry.safeRotation = entry.grab.transform.rotation;
            entry.hasSafePose = true;
        }
    }

    private bool TryFindSupportingSurface(XRGrabInteractable grab, Bounds bounds, out float surfaceY)
    {
        Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + RayHeight, bounds.center.z);
        int hitCount = Physics.RaycastNonAlloc(
            origin,
            Vector3.down,
            floorHits,
            RayDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);

        float bestDistance = float.PositiveInfinity;
        surfaceY = 0f;
        bool found = false;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = floorHits[i];
            Collider candidate = hit.collider;
            if (candidate == null || candidate.transform.IsChildOf(grab.transform) ||
                candidate.GetComponentInParent<XRGrabInteractable>() != null ||
                candidate.GetComponentInParent<CharacterController>() != null ||
                hit.normal.y < 0.5f || hit.distance >= bestDistance)
                continue;

            bestDistance = hit.distance;
            surfaceY = hit.point.y;
            found = true;
        }

        return found;
    }

    private Bounds GetBounds(XRGrabInteractable grab)
    {
        grab.GetComponentsInChildren(true, colliderScratch);
        bool hasBounds = false;
        Bounds result = new Bounds(grab.transform.position, Vector3.one * 0.05f);
        foreach (Collider candidate in colliderScratch)
        {
            if (candidate == null || !candidate.enabled || !candidate.gameObject.activeInHierarchy || candidate.isTrigger)
                continue;

            if (!hasBounds)
            {
                result = candidate.bounds;
                hasBounds = true;
            }
            else
            {
                result.Encapsulate(candidate.bounds);
            }
        }

        return result;
    }

    private void Recover(TrackedBody entry)
    {
        if (!entry.hasSafePose)
            return;

        entry.body.position = entry.safePosition;
        entry.body.rotation = entry.safeRotation;
        entry.body.linearVelocity = Vector3.zero;
        entry.body.angularVelocity = Vector3.zero;
        entry.body.WakeUp();
        Physics.SyncTransforms();
    }

    private bool IsSocketed(Transform target)
    {
        for (Transform current = target; current != null; current = current.parent)
        {
            if (current.GetComponent<DollhousePuppetSocket>() != null)
                return true;
        }

        return false;
    }

    private static bool IsPlacedRoom(XRGrabInteractable grab)
    {
        DollhouseRoom room = grab.GetComponent<DollhouseRoom>();
        return room != null && room.IsPlacedOnGrid;
    }

    private float CalculateKillY()
    {
        float lowestStaticBound = float.PositiveInfinity;
        Collider[] allColliders = FindObjectsByType<Collider>();
        foreach (Collider candidate in allColliders)
        {
            if (candidate == null || !candidate.enabled || !candidate.gameObject.activeInHierarchy || candidate.isTrigger ||
                candidate.GetComponentInParent<XRGrabInteractable>() != null ||
                candidate.GetComponentInParent<CharacterController>() != null)
                continue;

            lowestStaticBound = Mathf.Min(lowestStaticBound, candidate.bounds.min.y);
        }

        return float.IsInfinity(lowestStaticBound)
            ? fallbackKillY
            : lowestStaticBound - Mathf.Max(1f, killPlaneMargin);
    }
}
