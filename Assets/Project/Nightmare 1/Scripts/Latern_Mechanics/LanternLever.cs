using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Kommt auf den Hebel. Der Drehwinkel regelt die Lichtstärke.
[RequireComponent(typeof(XRSimpleInteractable))]
public class LanternLever : MonoBehaviour
{
    [Header("Drehung")]
    public Vector3 hingeAxis = new Vector3(0, 0, 1);   // lokale Achse des Hebels
    public float minAngle = -45f;                      // relativ zur Startstellung
    public float maxAngle = 45f;

    [Header("Blende (Hebel unten = dunkel)")]
    public float closedTolerance = 8f;                 // so viele Grad vor dem Anschlag gelten noch
    public bool closedAtMax;                           // anhaken, falls "unten" bei Max Angle ist

    public bool IsClosed => closedAtMax ? angle >= maxAngle - closedTolerance
                                        : angle <= minAngle + closedTolerance;

    [Header("Licht")]
    public Light lanternLight;
    public float minIntensity = 0.2f;
    public float maxIntensity = 3f;
    public float minRange = 2f;
    public float maxRange = 8f;

    [Header("Spotlight-Winkel")]
    public float minSpotAngle = 30f;       // Hebel auf Minimum
    public float maxSpotAngle = 70f;       // Hebel auf Maximum
    [Range(0f, 1f)]
    public float innerAngleRatio = 0.6f;   // kleiner = weicherer Rand

    [Header("Sounds (optional)")]
    public MoveSound moveSound;
    public AudioClip clickSound;
    public float clickEvery = 15f;                     // Grad

    XRSimpleInteractable interactable;
    IXRSelectInteractor hand;
    Quaternion startRotation;
    Vector3 grabDirection;
    float angle, angleAtGrab;

    void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        startRotation = transform.localRotation;
    }

    void Start() => ApplyLight();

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

    Vector3 AxisInParent() => startRotation * hingeAxis.normalized;

    Vector3 HandDirection()
    {
        Vector3 position = hand.GetAttachTransform(interactable).position;
        Vector3 local = transform.parent.InverseTransformPoint(position) - transform.localPosition;
        return Vector3.ProjectOnPlane(local, AxisInParent());
    }

    void LateUpdate()
    {
        if (hand == null) { moveSound.Tick(false, transform); return; }

        float delta = Vector3.SignedAngle(grabDirection, HandDirection(), AxisInParent());
        float previous = angle;
        angle = Mathf.Clamp(angleAtGrab + delta, minAngle, maxAngle);
        moveSound.Tick(Mathf.Abs(angle - previous) > 0.2f, transform);
        if (clickEvery > 0f && Mathf.FloorToInt(angle / clickEvery) != Mathf.FloorToInt(previous / clickEvery))
            Sfx.Play(clickSound, transform.position);
        transform.localRotation = Quaternion.AngleAxis(angle, AxisInParent()) * startRotation;
        ApplyLight();
    }

    void ApplyLight()
    {
        if (lanternLight == null) return;

        lanternLight.enabled = !IsClosed;

        float t = Mathf.InverseLerp(minAngle, maxAngle, angle);
        lanternLight.intensity = Mathf.Lerp(minIntensity, maxIntensity, t);
        lanternLight.range = Mathf.Lerp(minRange, maxRange, t);

        if (lanternLight.type == LightType.Spot)
        {
            float spot = Mathf.Lerp(minSpotAngle, maxSpotAngle, t);
            lanternLight.spotAngle = spot;
            lanternLight.innerSpotAngle = spot * innerAngleRatio;
        }
    }
}