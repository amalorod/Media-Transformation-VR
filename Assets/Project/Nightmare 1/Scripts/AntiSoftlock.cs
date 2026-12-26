using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Kommt auf wichtige Grab-Objekte. Holt sie zurück, wenn sie hinter einer Wand
// losgelassen werden oder aus der Welt fallen.
[RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
public class AntiSoftlock : MonoBehaviour
{
    public float fallLimit = 5f;   // so weit unter dem Startpunkt gilt als verloren

    XRGrabInteractable grab;
    Rigidbody body;
    Vector3 safePosition;
    Quaternion safeRotation;
    float startHeight;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        body = GetComponent<Rigidbody>();
        safePosition = transform.position;
        safeRotation = transform.rotation;
        startHeight = transform.position.y;
    }

    void OnEnable() => grab.selectExited.AddListener(OnRelease);
    void OnDisable() => grab.selectExited.RemoveListener(OnRelease);

    void LateUpdate()
    {
        if (grab.isSelected && !BehindWall())
        {
            safePosition = transform.position;
            safeRotation = transform.rotation;
        }

        if (transform.position.y < startHeight - fallLimit) Return();
    }

    void OnRelease(SelectExitEventArgs args)
    {
        if (BehindWall()) Return();
    }

    // Liegt etwas Festes (ohne Rigidbody) zwischen Kopf und Objekt?
    bool BehindWall()
    {
        if (Camera.main == null) return false;

        Vector3 head = Camera.main.transform.position;
        Vector3 toObject = body.worldCenterOfMass - head;

        var hits = Physics.RaycastAll(head, toObject.normalized, toObject.magnitude,
                                      Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
        {
            if (hit.collider.attachedRigidbody != null) continue;   // bewegliche Objekte
            if (hit.collider is CharacterController) continue;      // der Spieler selbst
            return true;
        }
        return false;
    }

    void Return()
    {
        transform.SetPositionAndRotation(safePosition, safeRotation);
        body.position = safePosition;
        body.rotation = safeRotation;
        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
    }
}