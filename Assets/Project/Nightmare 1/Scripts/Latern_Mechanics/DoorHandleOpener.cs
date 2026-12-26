using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Kommt auf den DoorHandle. Dreht die Tür, solange der Griff gehalten wird.
[RequireComponent(typeof(XRSimpleInteractable))]
public class DoorHandleOpener : MonoBehaviour
{
    [Tooltip("Die Tür (BullsEyeLaternDoor). Leer = direktes Parent-Objekt.")]
    public Transform door;

    [Tooltip("Drehachse im lokalen Raum der Tür")]
    public Vector3 hingeAxis = new Vector3(0, 0, 1);

    public float minAngle = 0f;
    public float maxAngle = 80f;

    [Header("Sounds (optional)")]
    public MoveSound moveSound;
    public AudioClip openSound;
    public AudioClip closeSound;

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
        if (hand == null) { moveSound.Tick(false, transform); return; }

        float delta = Vector3.SignedAngle(grabDirection, HandDirection(), AxisInParent());
        float previous = angle;
        angle = Mathf.Clamp(angleAtGrab + delta, minAngle, maxAngle);

        moveSound.Tick(Mathf.Abs(angle - previous) > 0.2f, transform);
        bool wasClosed = Mathf.Abs(previous) < 3f;
        bool isClosed = Mathf.Abs(angle) < 3f;
        if (wasClosed && !isClosed) Sfx.Play(openSound, transform.position);
        if (!wasClosed && isClosed) Sfx.Play(closeSound, transform.position);
        door.localRotation = Quaternion.AngleAxis(angle, AxisInParent()) * closedRotation;
    }

    Vector3 AxisInParent()
    {
        return closedRotation * hingeAxis.normalized;
    }

    // Richtung vom Scharnier zur Hand, gerechnet relativ zur Laterne.
    // Deshalb funktioniert es auch, während die Laterne bewegt wird.
    Vector3 HandDirection()
    {
        Vector3 handPosition = hand.GetAttachTransform(interactable).position;
        Vector3 local = door.parent.InverseTransformPoint(handPosition) - door.localPosition;
        return Vector3.ProjectOnPlane(local, AxisInParent());
    }
}