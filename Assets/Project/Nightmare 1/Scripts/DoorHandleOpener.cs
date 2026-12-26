using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[RequireComponent(typeof(XRSimpleInteractable))]
public class DoorHandleOpener : MonoBehaviour
{
    [Tooltip("The door for the handle. Empty = parent object")]
    public Transform door;

    [Tooltip("Axis to rotate and how much")]
    public Vector3 hingeAxis = new Vector3(0, 0, 1);

    public float minAngle = 0f;
    public float maxAngle = 80f;

    XRSimpleInteractable interactable;
    IXRSelectInteractor hand;
    Quaternion closedRotation;
    Vector3 grabDirection;
    float angle;
    float angleAtGrab;

    void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        if (door == null) door = transform.parent;
        closedRotation = door.localRotation;
    }

    void OnEnable()
    {
        interactable.selectEntered.AddListener(OnGrab);
        interactable.selectExited.AddListener(OnRelease);
    }

    void OnDisable()
    {
        interactable.selectEntered.RemoveListener(OnGrab);
        interactable.selectExited.RemoveListener(OnRelease);
        hand = null;
    }

    void OnGrab(SelectEnterEventArgs args)
    {
        hand = args.interactorObject;
        grabDirection = HandDirection();
        angleAtGrab = angle;
    }

    void OnRelease(SelectExitEventArgs args)
    {
        if (args.interactorObject == hand) hand = null;
    }

    void LateUpdate()
    {
        if (hand == null) return;

        float delta = Vector3.SignedAngle(grabDirection, HandDirection(), AxisInParent());
        angle = Mathf.Clamp(angleAtGrab + delta, minAngle, maxAngle);
        door.localRotation = Quaternion.AngleAxis(angle, AxisInParent()) * closedRotation;
    }

    Vector3 AxisInParent()
    {
        return closedRotation * hingeAxis.normalized;
    }
    
    Vector3 HandDirection()
    {
        Vector3 handPosition = hand.GetAttachTransform(interactable).position;
        Vector3 local = door.parent.InverseTransformPoint(handPosition) - door.localPosition;
        return Vector3.ProjectOnPlane(local, AxisInParent());
    }
}
