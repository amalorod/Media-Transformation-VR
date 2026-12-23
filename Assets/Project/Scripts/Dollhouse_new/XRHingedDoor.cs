using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRSimpleInteractable))]
public sealed class XRHingedDoor : MonoBehaviour
{
    [SerializeField] private Transform door;
    [SerializeField] private Vector3 hingeAxisInParent = Vector3.up;
    [SerializeField] private bool reverseOpening;
    [SerializeField, Range(0f, 180f)] private float maxOpenAngle = 180f;
    [SerializeField] private AudioSource doorAudio;

    private XRSimpleInteractable handle;
    private Transform handAttach;
    private Quaternion closedRotation;
    private Vector3 axis;
    private Vector3 previousDirection;
    private float openAngle;

    private void Awake()
    {
        handle = GetComponent<XRSimpleInteractable>();

        if (door == null || door.parent == null ||
            hingeAxisInParent.sqrMagnitude < 0.000001f)
        {
            Debug.LogError("Tür, Parent und Scharnierachse prüfen.", this);
            enabled = false;
            return;
        }

        closedRotation = door.localRotation;
        axis = hingeAxisInParent.normalized;
        if (reverseOpening)
            axis = -axis;
    }

    private void OnEnable()
    {
        handle.selectEntered.AddListener(OnGrab);
        handle.selectExited.AddListener(OnRelease);
    }

    private void OnDisable()
    {
        handAttach = null;
        if (handle == null) return;

        handle.selectEntered.RemoveListener(OnGrab);
        handle.selectExited.RemoveListener(OnRelease);
    }

    private void OnGrab(SelectEnterEventArgs args)
    {
        handAttach = args.interactorObject.GetAttachTransform(args.interactableObject);
        previousDirection = handAttach != null ? GetHandDirection() : Vector3.zero;
    }

    private void OnRelease(SelectExitEventArgs args)
    {
        handAttach = null;
    }

    private void LateUpdate()
    {
        if (handAttach == null) return;

        Vector3 direction = GetHandDirection();
        if (direction == Vector3.zero)
        {
            previousDirection = Vector3.zero;
            return;
        }

        if (previousDirection != Vector3.zero)
        {
            float delta = Vector3.SignedAngle(previousDirection, direction, axis);
            float previousAngle = openAngle;

            openAngle = Mathf.Clamp(openAngle + delta, 0f, maxOpenAngle);
            door.localRotation = Quaternion.AngleAxis(openAngle, axis) * closedRotation;

            float halfway = maxOpenAngle * 0.5f;
            if (previousAngle < halfway && openAngle >= halfway &&
                doorAudio != null && doorAudio.clip != null)
            {
                doorAudio.PlayOneShot(doorAudio.clip);
            }
        }

        previousDirection = direction;
    }

    private Vector3 GetHandDirection()
    {
        Vector3 handInParent = door.parent.InverseTransformPoint(handAttach.position);
        Vector3 fromHinge = handInParent - door.localPosition;
        return Vector3.ProjectOnPlane(fromHinge, axis).normalized;
    }
}
