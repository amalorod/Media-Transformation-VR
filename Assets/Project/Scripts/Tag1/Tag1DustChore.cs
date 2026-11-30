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
    [SerializeField] private string choiceId = "tag1.chore.dust";
    [SerializeField] private int activeStep = 10;

    private BoxCollider trigger;
    private bool completed;

    private void Awake()
    {
        trigger = GetComponent<BoxCollider>();
        trigger.isTrigger = true;
    }

    private void Update()
    {
        bool visible = flow != null && flow.StepIndex == activeStep;
        if (trigger != null)
            trigger.enabled = visible && !completed;
        if (duster != null)
            duster.enabled = visible;
        if (dusterCollider != null)
            dusterCollider.enabled = visible;
        if (!completed)
        {
            if (dustMoteA != null) dustMoteA.SetActive(visible);
            if (dustMoteB != null) dustMoteB.SetActive(visible);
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
        flow.Report(choiceId);
    }
}
