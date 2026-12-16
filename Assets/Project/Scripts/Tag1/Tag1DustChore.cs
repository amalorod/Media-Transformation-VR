using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>Completes the dust chore when its held duster enters the dust zone.</summary>
[RequireComponent(typeof(BoxCollider))]
public sealed class Tag1DustChore : MonoBehaviour
{
    [SerializeField] private Tag1FlowController flow;
    [SerializeField] private XRGrabInteractable duster;
    [SerializeField] private Collider dusterCollider;
    [SerializeField] private GameObject dustMoteA;
    [SerializeField] private GameObject dustMoteB;
    [SerializeField] private GameObject greyCube;
    [SerializeField] private string choiceId = "tag1.chore.dust";
    [SerializeField] private int activeStep = 10;

    private BoxCollider trigger;
    private bool completed;

    private void Awake()
    {
        trigger = GetComponent<BoxCollider>();
        trigger.isTrigger = true;

        // This is a placed prop, not a loose physics object. Its configured
        // root collider falls and tumbles away before the chore becomes active.
        // XRI uses Instantaneous movement, which can move a kinematic body.
        if (duster != null)
        {
            var body = duster.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.isKinematic = true;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }

        // Der Duster behält seinen Collider dauerhaft aktiv. Ohne aktiven Collider fällt sein
        // This collider stays active so the dust trigger can detect the held duster.
        if (dusterCollider != null)
            dusterCollider.enabled = true;
    }

    private void Update()
    {
        bool visible = flow != null && flow.StepIndex == activeStep;
        if (trigger != null)
            trigger.enabled = visible && !completed;
        // Nur die Greifbarkeit hängt am Schritt, nicht die Physik des Dusters.
        if (duster != null)
            duster.enabled = visible;
        if (!completed)
        {
            if (dustMoteA != null) dustMoteA.SetActive(visible);
            if (dustMoteB != null) dustMoteB.SetActive(visible);
            if (greyCube != null) greyCube.SetActive(visible);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryComplete(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryComplete(other);
    }

    private void TryComplete(Collider other)
    {
        if (completed || flow == null || flow.StepIndex != activeStep || duster == null || !duster.isSelected)
            return;

        if (dusterCollider == null || (other != dusterCollider && !other.transform.IsChildOf(dusterCollider.transform)))
            return;

        completed = true;
        if (dustMoteA != null) dustMoteA.SetActive(false);
        if (dustMoteB != null) dustMoteB.SetActive(false);
        if (greyCube != null) greyCube.SetActive(false);
        flow.Report(choiceId);
    }
}
