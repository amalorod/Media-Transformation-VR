using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class HandHider : MonoBehaviour
{
    [Tooltip("Near-Far Interactor")]
    public XRBaseInteractor interactor;

    readonly List<Renderer> hidden = new List<Renderer>();

    void Update()
    {
        bool holding = interactor.hasSelection &&
                       interactor.interactablesSelected[0] is XRGrabInteractable;

        if (holding && hidden.Count == 0)
        {
            foreach (var r in GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled = false; hidden.Add(r); }
        }
        else if (!holding && hidden.Count > 0)
        {
            foreach (var r in hidden) r.enabled = true;
            hidden.Clear();
        }
    }
}