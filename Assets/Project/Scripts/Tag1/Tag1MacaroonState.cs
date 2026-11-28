using System.Collections.Generic;
using UnityEngine;

public enum MacaroonChoice
{
    None,
    Eat,
    Burn,
    Hide
}

/// <summary>Scene-lifetime result and single-completion gate for the Tag 1 macaroon choice.</summary>
[DisallowMultipleComponent]
public sealed class Tag1MacaroonState : MonoBehaviour
{
    [SerializeField] private Tag1FlowController flow;
    [SerializeField] private List<GameObject> legacyChoiceObjects = new List<GameObject>();
    [SerializeField] private MacaroonChoice selectedChoice;
    [SerializeField] private string selectedChoiceId = "";
    [SerializeField] private string hideLocationId = "";
    [SerializeField] private bool crumbsRemain;
    [SerializeField] private bool choiceCompleted;
    [SerializeField] private int facade;
    [SerializeField] private int despair;

    public MacaroonChoice SelectedChoice => selectedChoice;
    public string SelectedChoiceId => selectedChoiceId;
    public string HideLocationId => hideLocationId;
    public bool CrumbsRemain => crumbsRemain;
    public bool ChoiceCompleted => choiceCompleted;
    public int Facade => facade;
    public int Despair => despair;
    public bool IsChoiceStepActive => flow != null && flow.StepIndex == 4 && !choiceCompleted;

    private void Update()
    {
        bool lockLegacyChoices = flow != null && flow.StepIndex == 4;
        foreach (GameObject choice in legacyChoiceObjects)
        {
            if (choice != null && choice.activeSelf == lockLegacyChoices)
                choice.SetActive(!lockLegacyChoices);
        }
    }

    public bool TryComplete(MacaroonChoice choice, string choiceId, string locationId = "")
    {
        string expectedId = choice == MacaroonChoice.Eat ? "tag1.macaroons.eat" :
            choice == MacaroonChoice.Burn ? "tag1.macaroons.burn" :
            choice == MacaroonChoice.Hide ? "tag1.macaroons.hide" : "";
        if (choiceCompleted || choice == MacaroonChoice.None || choiceId != expectedId || !IsChoiceStepActive || flow == null)
            return false;

        // Close the gate before invoking callbacks so another zone cannot also complete the step.
        choiceCompleted = true;
        selectedChoice = choice;
        selectedChoiceId = choiceId;
        hideLocationId = choice == MacaroonChoice.Hide ? locationId : "";
        crumbsRemain = choice == MacaroonChoice.Eat;

        if (choice == MacaroonChoice.Burn)
        {
            facade++;
            despair++;
        }

        switch (choice)
        {
            case MacaroonChoice.Eat: flow.Report("Essen"); break;
            case MacaroonChoice.Burn: flow.Report("Verbrennen"); break;
            case MacaroonChoice.Hide: flow.Report("Verstecken"); break;
        }

        Tag1MacaroonChoiceZone.DisableAll();
        return true;
    }
}
