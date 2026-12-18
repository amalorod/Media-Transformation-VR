using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRSimpleInteractable))]
public class XRBoardYaw : MonoBehaviour
{
    [SerializeField] private Transform rotationRoot;

    private XRSimpleInteractable interactable;
    private Transform hand;
    private Vector3 previousDirection;

    private void Awake() => interactable = GetComponent<XRSimpleInteractable>();

    private void OnEnable()
    {
        interactable.selectEntered.AddListener(BeginTurn);
        interactable.selectExited.AddListener(EndTurn);
    }

    private void OnDisable()
    {
        interactable.selectEntered.RemoveListener(BeginTurn);
        interactable.selectExited.RemoveListener(EndTurn);
        hand = null;
    }

    private void BeginTurn(SelectEnterEventArgs args)
    {
        if (rotationRoot == null) return;

        hand = args.interactorObject.GetAttachTransform(interactable);
        previousDirection = hand != null ? GetDirection() : Vector3.zero;
    }

    private void EndTurn(SelectExitEventArgs args) => hand = null;

    private Vector3 GetDirection()
    {
        return Vector3.ProjectOnPlane(
            hand.position - rotationRoot.position, rotationRoot.up);
    }

    private void LateUpdate()
    {
        if (hand == null) return;

        Vector3 direction = GetDirection();

        // Nahe der Mitte ist der Drehwinkel nicht stabil bestimmbar.
        const float minRadiusSquared = 0.025f * 0.025f;
        if (direction.sqrMagnitude >= minRadiusSquared &&
            previousDirection.sqrMagnitude >= minRadiusSquared)
        {
            float delta = Vector3.SignedAngle(
                previousDirection, direction, rotationRoot.up);
            rotationRoot.Rotate(0f, delta, 0f, Space.Self);
        }

        previousDirection = direction;
    }
}