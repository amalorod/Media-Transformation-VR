using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Keeps physical XR grabs in hand range while leaving UI rays and non-grab interactions alone.
/// Attach to an XRGrabInteractable; the filter registers itself with that interactable.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(XRGrabInteractable))]
public sealed class Tag1GrabDistanceFilter : MonoBehaviour, IXRSelectFilter
{
    [SerializeField, Min(0f)] private float maximumDistance = 0.5f;

    private XRGrabInteractable grabInteractable;
    private bool registered;

    public bool canProcess => isActiveAndEnabled && grabInteractable != null;

    private void Awake()
    {
        ResolveInteractable();
    }

    private void OnEnable()
    {
        ResolveInteractable();
        if (grabInteractable == null || registered)
            return;

        grabInteractable.selectFilters.Add(this);
        registered = true;
    }

    private void OnDisable()
    {
        if (registered && grabInteractable != null)
            grabInteractable.selectFilters.Remove(this);

        registered = false;
    }

    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        if (!canProcess || interactor == null || interactable == null || interactable != grabInteractable)
            return true;

        // Aimed rays must never select physical grab objects. Their UI ray path is independent
        // because UI controls are not XRGrabInteractables.
        if (interactor is XRRayInteractor || interactor is XRGazeInteractor)
            return false;

        // Socket placement is a separate system and is not constrained by hand reach.
        if (interactor is XRSocketInteractor)
            return true;

        Vector3 origin = interactor.transform.position;
        float closestDistanceSquared = float.PositiveInfinity;
        Collider[] colliders = grabInteractable.GetComponentsInChildren<Collider>(true);
        bool foundSolidCollider = false;

        foreach (Collider candidate in colliders)
        {
            if (candidate == null || !candidate.enabled || !candidate.gameObject.activeInHierarchy || candidate.isTrigger)
                continue;

            foundSolidCollider = true;
            closestDistanceSquared = Mathf.Min(closestDistanceSquared, (candidate.ClosestPoint(origin) - origin).sqrMagnitude);
        }

        // Trigger-only interactables still use their trigger bounds as the physical target.
        if (!foundSolidCollider)
        {
            foreach (Collider candidate in colliders)
            {
                if (candidate == null || !candidate.enabled || !candidate.gameObject.activeInHierarchy)
                    continue;

                closestDistanceSquared = Mathf.Min(closestDistanceSquared, (candidate.ClosestPoint(origin) - origin).sqrMagnitude);
            }
        }

        if (float.IsPositiveInfinity(closestDistanceSquared))
            closestDistanceSquared = (grabInteractable.transform.position - origin).sqrMagnitude;

        float allowedDistance = Mathf.Max(0f, maximumDistance);
        return closestDistanceSquared <= allowedDistance * allowedDistance;
    }

    private void ResolveInteractable()
    {
        if (grabInteractable == null)
            grabInteractable = GetComponent<XRGrabInteractable>();
    }
}
