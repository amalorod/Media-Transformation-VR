using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public sealed class XRBoardDial : MonoBehaviour
{
    [SerializeField] private Transform visualPlate;
    [SerializeField] private Transform gridBoard;
    [SerializeField] private XRSimpleInteractable[] handles;
    [SerializeField] private AudioSource rotationAudio;
    private float lastAudibleMovement;

    private IXRSelectInteractable activeHandle;
    private Transform handAttach;
    private Vector3 previousDirection;

    private void OnEnable()
    {
        foreach (var handle in handles)
        {
            if (handle == null) continue;
            handle.selectEntered.AddListener(OnGrab);
            handle.selectExited.AddListener(OnRelease);
        }
    }

    private void OnDisable()
    {
        foreach (var handle in handles)
        {
            if (handle == null) continue;
            handle.selectEntered.RemoveListener(OnGrab);
            handle.selectExited.RemoveListener(OnRelease);
        }

        activeHandle = null;
        handAttach = null;
        previousDirection = Vector3.zero;

        if (rotationAudio != null)
            rotationAudio.Stop();
    }

    private void OnGrab(SelectEnterEventArgs args)
    {
        if (activeHandle != null || visualPlate == null || gridBoard == null)
            return;

        handAttach = args.interactorObject.GetAttachTransform(args.interactableObject);
        if (handAttach == null) return;

        activeHandle = args.interactableObject;
        previousDirection = GetHandDirection();
    }

    private void OnRelease(SelectExitEventArgs args)
    {
        if (!ReferenceEquals(args.interactableObject, activeHandle))
            return;

        activeHandle = null;
        handAttach = null;
        previousDirection = Vector3.zero;

        if (rotationAudio != null)
            rotationAudio.Stop();
    }

    private void LateUpdate()
    {
        if (handAttach == null) return;

        Vector3 direction = GetHandDirection();

        if (previousDirection != Vector3.zero && direction != Vector3.zero)
        {
            float angle = Vector3.SignedAngle(previousDirection, direction, Vector3.up);
            Vector3 pivot = visualPlate.position;

            visualPlate.RotateAround(pivot, Vector3.up, angle);
            gridBoard.RotateAround(pivot, Vector3.up, angle);

            float degreesPerSecond =
            Mathf.Abs(angle) / Mathf.Max(Time.unscaledDeltaTime, 0.0001f);

            if (rotationAudio != null && rotationAudio.clip != null &&
                degreesPerSecond >= 5f)
            {
                lastAudibleMovement = Time.unscaledTime;

                if (!rotationAudio.isPlaying)
                    rotationAudio.Play();
            }
        }

        if (rotationAudio != null && rotationAudio.isPlaying &&
    Time.unscaledTime - lastAudibleMovement >= 0.15f)
        {
            rotationAudio.Stop();
        }

        previousDirection = direction;
    }

    private Vector3 GetHandDirection()
    {
        Vector3 flat = Vector3.ProjectOnPlane(
            handAttach.position - visualPlate.position, Vector3.up);

        // Direkt am Mittelpunkt ist die Drehrichtung nicht zuverlässig.
        return flat.sqrMagnitude > 0.0004f ? flat.normalized : Vector3.zero;
    }
}