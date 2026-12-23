using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRSimpleInteractable))]
public sealed class XRDrawerSlide : MonoBehaviour
{
    [SerializeField] private Transform drawer;
    [SerializeField] private Vector3 axisInParent = Vector3.up;
    [SerializeField, Min(0f)] private float travel = 0.003463482f;
    [SerializeField] private AudioSource drawerAudio;

    private XRSimpleInteractable handle;
    private Transform drawerParent;
    private Transform handAttach;
    private Vector3 closedPosition;
    private Vector3 axis;
    private float handAtGrab;
    private float drawerAtGrab;

    private void Awake()
    {
        handle = GetComponent<XRSimpleInteractable>();

        if (drawer == null || drawer.parent == null ||
            axisInParent.sqrMagnitude < 0.000001f)
        {
            Debug.LogError("Schublade, Parent und Bewegungsachse prüfen.", this);
            enabled = false;
            return;
        }

        drawerParent = drawer.parent;
        closedPosition = drawer.localPosition;
        axis = axisInParent.normalized;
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
        if (handAttach == null) return;

        handAtGrab = HandAlongAxis();
        drawerAtGrab = Vector3.Dot(drawer.localPosition - closedPosition, axis);
    }

    private void OnRelease(SelectExitEventArgs args)
    {
        handAttach = null;
    }

    private void LateUpdate()
    {
        if (handAttach == null) return;

        float wanted = drawerAtGrab + HandAlongAxis() - handAtGrab;
        float distance = Mathf.Clamp(wanted, 0f, travel);

        float previousDistance = Vector3.Dot(
    drawer.localPosition - closedPosition, axis);
        float halfway = travel * 0.5f;

        if (travel > 0f && previousDistance < halfway && distance >= halfway &&
            drawerAudio != null && drawerAudio.clip != null)
        {
            drawerAudio.PlayOneShot(drawerAudio.clip);
        }

        drawer.localPosition = closedPosition + axis * distance;
    }

    private float HandAlongAxis()
    {
        Vector3 localHand = drawerParent.InverseTransformPoint(handAttach.position);
        return Vector3.Dot(localHand, axis);
    }
}