using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// One scene-level policy registered on every XRI interactor. Normal physical grabs
/// may begin only within hand range; UI and socket interactions keep their own paths.
/// </summary>
[DisallowMultipleComponent]
public sealed class XRGlobalGrabSelectFilter : MonoBehaviour, IXRSelectFilter
{
    private const float MaximumGrabDistance = 0.5f;
    private const float RefreshInterval = 0.5f;

    private readonly HashSet<XRBaseInteractor> registeredInteractors = new HashSet<XRBaseInteractor>();
    private readonly List<Collider> colliderScratch = new List<Collider>(16);
    private float nextRefreshTime;

    public bool canProcess => isActiveAndEnabled;

    private void OnEnable()
    {
        RefreshInteractors();
        nextRefreshTime = Time.unscaledTime + RefreshInterval;
    }

    private void OnDisable()
    {
        foreach (XRBaseInteractor interactor in registeredInteractors)
        {
            if (interactor != null)
                interactor.selectFilters.Remove(this);
        }

        registeredInteractors.Clear();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextRefreshTime)
            return;

        nextRefreshTime = Time.unscaledTime + RefreshInterval;
        RefreshInteractors();
    }

    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        if (interactor == null || !(interactable is XRGrabInteractable grab))
            return true;

        // A live selection is never revoked by hand movement, a cast-mode change,
        // or a distance re-evaluation. XRI remains responsible for ending the grab.
        if (grab.isSelected && grab.IsSelected(interactor))
            return true;

        if (interactor is XRSocketInteractor)
            return true;

        // Aimed rays and gaze are reserved for UI/teleport. NearFar far-cast is
        // rejected explicitly; its near hand region still uses the distance rule.
        if (interactor is XRRayInteractor || interactor is XRGazeInteractor)
            return false;

        if (interactor is NearFarInteractor nearFar &&
            nearFar.selectionRegion.Value == NearFarInteractor.Region.Far)
            return false;

        Transform handPose = interactor.transform;
        if (handPose == null)
            return false;

        grab.GetComponentsInChildren(true, colliderScratch);
        float closestSqrDistance = float.PositiveInfinity;
        bool foundSolidCollider = false;

        for (int i = 0; i < colliderScratch.Count; i++)
        {
            Collider candidate = colliderScratch[i];
            if (candidate == null || !candidate.enabled || !candidate.gameObject.activeInHierarchy || candidate.isTrigger)
                continue;

            foundSolidCollider = true;
            Vector3 closest = candidate.ClosestPoint(handPose.position);
            closestSqrDistance = Mathf.Min(closestSqrDistance, (closest - handPose.position).sqrMagnitude);
        }

        // Trigger-only grabbables are uncommon, but still use their collider surface.
        if (!foundSolidCollider)
        {
            for (int i = 0; i < colliderScratch.Count; i++)
            {
                Collider candidate = colliderScratch[i];
                if (candidate == null || !candidate.enabled || !candidate.gameObject.activeInHierarchy)
                    continue;

                Vector3 closest = candidate.ClosestPoint(handPose.position);
                closestSqrDistance = Mathf.Min(closestSqrDistance, (closest - handPose.position).sqrMagnitude);
            }
        }

        if (float.IsPositiveInfinity(closestSqrDistance))
            closestSqrDistance = (grab.transform.position - handPose.position).sqrMagnitude;

        return closestSqrDistance <= MaximumGrabDistance * MaximumGrabDistance;
    }

    private void RefreshInteractors()
    {
        XRBaseInteractor[] current = FindObjectsByType<XRBaseInteractor>(FindObjectsInactive.Include);
        HashSet<XRBaseInteractor> currentSet = new HashSet<XRBaseInteractor>(current);

        foreach (XRBaseInteractor previous in registeredInteractors)
        {
            if (previous != null && !currentSet.Contains(previous))
                previous.selectFilters.Remove(this);
        }

        registeredInteractors.RemoveWhere(interactor => interactor == null || !currentSet.Contains(interactor));

        foreach (XRBaseInteractor interactor in current)
        {
            if (interactor == null || registeredInteractors.Contains(interactor))
                continue;

            interactor.selectFilters.Add(this);
            registeredInteractors.Add(interactor);
        }
    }
}
