using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Kommt auf den Tray. Zieht ihn aus der Schachtel.
[RequireComponent(typeof(XRSimpleInteractable))]
public class TraySlider : MonoBehaviour
{
    [Tooltip("Ausziehrichtung im lokalen Raum der Matchbox")]
    public Vector3 slideAxis = new Vector3(0, 0, 1);
    [Tooltip("Maximaler Auszug in Metern")]
    public float openDistance = 0.04f;

    public bool IsOpen => offset > openDistance * 0.5f;

    XRSimpleInteractable interactable;
    XRGrabInteractable box;
    IXRSelectInteractor hand;
    Vector3 closedPosition, grabPoint;
    float offset, offsetAtGrab;
    bool closing;

    [Tooltip("Tempo beim automatischen Schließen (m/s)")]
    public float closeSpeed = 0.15f;

    public void Close() => closing = true;

    [Header("Sounds (optional)")]
    public MoveSound moveSound;
    public AudioClip openedSound;
    public AudioClip closedSound;

    void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        box = transform.parent.GetComponentInParent<XRGrabInteractable>();
        if (box == null) Debug.LogError("TraySlider: Die Matchbox braucht ein XR Grab Interactable", this);
        closedPosition = transform.localPosition;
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
        closing = false;
        grabPoint = HandPoint();
        offsetAtGrab = offset;
    }

    void OnRelease(SelectExitEventArgs args)
    {
        if (args.interactorObject == hand) hand = null;
    }

    Vector3 HandPoint()
    {
        return transform.parent.InverseTransformPoint(hand.GetAttachTransform(interactable).position);
    }

    void LateUpdate()
    {
        Vector3 worldAxis = transform.parent.TransformDirection(slideAxis).normalized;
        float previous = offset;

        // Ziehen geht nur, solange die Schachtel gehalten wird
        if (hand != null && box != null && box.isSelected)
        {
            Vector3 moved = transform.parent.TransformVector(HandPoint() - grabPoint);
            offset = Mathf.Clamp(offsetAtGrab + Vector3.Dot(moved, worldAxis), 0f, openDistance);
        }
        else if (closing)
        {
            offset = Mathf.MoveTowards(offset, 0f, closeSpeed * Time.deltaTime);
            if (offset <= 0f) closing = false;
        }
        else { moveSound.Tick(false, transform); return; }

        moveSound.Tick(Mathf.Abs(offset - previous) > 0.0002f, transform);
        float end = openDistance * 0.98f;
        if (previous < end && offset >= end) Sfx.Play(openedSound, transform.position);
        if (previous > 0.001f && offset <= 0.001f) Sfx.Play(closedSound, transform.position);

        transform.localPosition = closedPosition + transform.parent.InverseTransformVector(worldAxis * offset);
    }
}