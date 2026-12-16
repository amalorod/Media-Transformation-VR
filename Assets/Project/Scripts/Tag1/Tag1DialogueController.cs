using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Serializable]
public class DialogueChoice
{
    public string choiceId = "";
    public string displayText = "";
    public string spokenText = "";
    public string responseSpeaker = "";
    [TextArea(2, 4)] public string responseText = "";
    public string responseAudioCueId = "";
    public int torvaldTrustDelta;
    public int torvaldSuspicionDelta;
    public string nextDialogueId = "";
}

[Serializable]
public class Tag1DialogueNode
{
    public string dialogueId = "";
    public string speaker = "";
    [TextArea(2, 4)] public string text = "";
    public string audioCueId = "";
    public List<DialogueChoice> choices = new List<DialogueChoice>();
    public bool blocksGameplay;
    public string nextDialogueId = "";
}

/// <summary>Small inspector-configurable controller for the first Torvald greeting.</summary>
[DisallowMultipleComponent]
public sealed class Tag1DialogueController : MonoBehaviour
{
    public const string GreetingId = "tag1.torvald.greeting";
    public const string SilentChoiceId = "tag1.greeting.silent";
    public const string LarkChoiceId = "tag1.greeting.lark";
    public const string HomeChoiceId = "tag1.greeting.home";

    [Header("Scene references")]
    [SerializeField] private Tag1DialoguePresenter presenter;
    [SerializeField] private Tag1RelationshipState relationshipState;
    [SerializeField] private Tag1AudioCue audioCues;
    [SerializeField] private float initialLineDuration = 3f;
    [SerializeField] private float responseLineDuration = 2.5f;

    [Header("Inspector dialogue data")]
    [SerializeField] private List<Tag1DialogueNode> dialogueNodes = CreateDefaultNodes();

    [Header("Scene-lifetime progress")]
    [SerializeField] private bool greetingStarted;
    [SerializeField] private bool greetingCompleted;
    [SerializeField] private string selectedChoiceId = "";

    private Tag1FlowController activeFlow;
    private Coroutine sequence;
    private bool choicesVisible;

    public bool GreetingStarted => greetingStarted;
    public bool GreetingCompleted => greetingCompleted;
    public string SelectedChoiceId => selectedChoiceId;
    public bool BlocksGameplay => greetingStarted && !greetingCompleted &&
                                  activeFlow != null && activeFlow.StepIndex == 3;
    public IReadOnlyList<Tag1DialogueNode> DialogueNodes => dialogueNodes;

    private void Awake()
    {
        ResolveReferences();
    }

    private void ResolveReferences()
    {
        if (presenter == null)
            presenter = GetComponent<Tag1DialoguePresenter>();
        if (audioCues == null)
            audioCues = GetComponent<Tag1AudioCue>();
        if (relationshipState == null)
            relationshipState = GetComponent<Tag1RelationshipState>();
    }

    /// <summary>Only the active Tag1FlowController step can begin this greeting.</summary>
    public bool TryStartGreeting(Tag1FlowController flow, DollhouseRoom office, DollhousePuppetSocket torvaldSocket)
    {
        if (greetingStarted || greetingCompleted || flow == null || flow.StepIndex != 3 ||
            office == null || !office.IsPlacedOnGrid || torvaldSocket == null || !torvaldSocket.Occupied)
            return false;

        Tag1DialogueNode opening = FindNode(GreetingId);
        if (opening == null || opening.choices == null || opening.choices.Count == 0)
        {
            Debug.LogError($"[{nameof(Tag1DialogueController)}] Greeting node is not configured.", this);
            return false;
        }

        ResolveReferences();
        activeFlow = flow;
        greetingStarted = true;
        if (presenter != null)
        {
            presenter.PresentLine(opening.speaker, opening.text, opening.audioCueId);
        }
        else
        {
            Debug.Log($"[{nameof(Tag1DialogueController)}] {opening.speaker}: {opening.text}", this);
            PlayCue(opening.audioCueId);
        }

        sequence = StartCoroutine(ShowChoicesAfterDelay(opening));
        return true;
    }

    private IEnumerator ShowChoicesAfterDelay(Tag1DialogueNode opening)
    {
        yield return new WaitForSeconds(Mathf.Max(0f, initialLineDuration));
        if (greetingCompleted || selectedChoiceId.Length > 0)
            yield break;

        choicesVisible = true;
        if (presenter != null)
        {
            string[] labels = opening.choices.Select(choice => choice != null ? choice.displayText : "").ToArray();
            presenter.ShowChoices(labels, OnChoiceSelectedByIndex);
        }
        sequence = null;
    }

    private void OnChoiceSelectedByIndex(int index)
    {
        Tag1DialogueNode opening = FindNode(GreetingId);
        if (opening == null || opening.choices == null || index < 0 || index >= opening.choices.Count)
            return;

        DialogueChoice choice = opening.choices[index];
        if (choice != null)
            SelectChoice(choice.choiceId);
    }

    /// <summary>Called by the XR UI Button; a stable choice ID is the only decision key.</summary>
    public bool SelectChoice(string choiceId)
    {
        if (!choicesVisible || greetingCompleted || !string.IsNullOrEmpty(selectedChoiceId))
            return false;

        Tag1DialogueNode opening = FindNode(GreetingId);
        DialogueChoice choice = opening?.choices?.FirstOrDefault(item => item != null && item.choiceId == choiceId);
        if (choice == null)
            return false;

        selectedChoiceId = choice.choiceId;
        choicesVisible = false;
        if (presenter != null)
            presenter.HideChoices();
        PlayCue(Tag1CueIds.ChoiceConfirm);

        Tag1DialogueNode response = FindNode(choice.nextDialogueId);
        if (response == null)
        {
            response = new Tag1DialogueNode
            {
                dialogueId = choice.nextDialogueId,
                speaker = choice.responseSpeaker,
                text = choice.responseText,
                audioCueId = choice.responseAudioCueId
            };
        }

        if (sequence != null)
            StopCoroutine(sequence);
        sequence = StartCoroutine(PlayResponseSequence(choice, response));
        return true;
    }

    private IEnumerator PlayResponseSequence(DialogueChoice choice, Tag1DialogueNode response)
    {
        if (!string.IsNullOrEmpty(choice.spokenText))
        {
            string spokenCue = choice.choiceId == HomeChoiceId ? Tag1CueIds.GreetingNoraHome : "";
            if (presenter != null)
                presenter.PresentLine("Nora", choice.spokenText, spokenCue);
            else
            {
                Debug.Log($"[{nameof(Tag1DialogueController)}] Nora: {choice.spokenText}", this);
                PlayCue(spokenCue);
            }
            yield return new WaitForSeconds(Mathf.Max(0f, responseLineDuration));
        }

        Tag1DialogueNode current = response;
        while (current != null)
        {
            if (presenter != null)
                presenter.PresentLine(current.speaker, current.text, current.audioCueId);
            else
            {
                Debug.Log($"[{nameof(Tag1DialogueController)}] {current.speaker}: {current.text}", this);
                PlayCue(current.audioCueId);
            }

            yield return new WaitForSeconds(Mathf.Max(0f, responseLineDuration));
            current = string.IsNullOrEmpty(current.nextDialogueId) ? null : FindNode(current.nextDialogueId);
        }

        if (relationshipState != null)
        {
            relationshipState.ApplyTorvaldChoice(
                choice.choiceId,
                choice.torvaldTrustDelta,
                choice.torvaldSuspicionDelta);
        }
        else
        {
            Debug.LogWarning($"[{nameof(Tag1DialogueController)}] No Tag1RelationshipState is assigned.", this);
        }

        greetingCompleted = true;
        sequence = null;
        if (presenter != null)
            presenter.CloseConversation();
        if (activeFlow != null)
            activeFlow.CompleteTorvaldGreeting(selectedChoiceId);
    }

    private void PlayCue(string cueId)
    {
        if (string.IsNullOrEmpty(cueId))
            return;
        if (audioCues != null)
            audioCues.Play(cueId);
        else
            Tag1AudioCue.PlayCue(cueId);
    }

    private Tag1DialogueNode FindNode(string id)
    {
        if (dialogueNodes == null || string.IsNullOrEmpty(id))
            return null;
        return dialogueNodes.FirstOrDefault(node => node != null && node.dialogueId == id);
    }

    /// <summary>Read-only branch check used by isolated validation without applying a decision.</summary>
    public bool TryGetChoiceDeltas(string choiceId, out int trustDelta, out int suspicionDelta)
    {
        trustDelta = 0;
        suspicionDelta = 0;
        DialogueChoice choice = FindNode(GreetingId)?.choices?.FirstOrDefault(item => item != null && item.choiceId == choiceId);
        if (choice == null)
            return false;
        trustDelta = choice.torvaldTrustDelta;
        suspicionDelta = choice.torvaldSuspicionDelta;
        return true;
    }

    private static List<Tag1DialogueNode> CreateDefaultNodes()
    {
        var silent = new DialogueChoice
        {
            choiceId = SilentChoiceId,
            displayText = "Say nothing",
            spokenText = "",
            responseSpeaker = "Torvald",
            responseText = "Why do wives never listen?",
            responseAudioCueId = Tag1CueIds.GreetingTorvaldSilent,
            torvaldTrustDelta = -1,
            nextDialogueId = "tag1.greeting.response.silent"
        };
        var lark = new DialogueChoice
        {
            choiceId = LarkChoiceId,
            displayText = "Yes, she is!",
            spokenText = "Yes, she is!",
            responseSpeaker = "Nora",
            responseText = "Just at this moment!",
            responseAudioCueId = Tag1CueIds.GreetingNoraLark,
            torvaldTrustDelta = 1,
            nextDialogueId = "tag1.greeting.response.lark"
        };
        var home = new DialogueChoice
        {
            choiceId = HomeChoiceId,
            displayText = "I'm home.",
            spokenText = "I'm home.",
            responseSpeaker = "Torvald",
            responseText = "Squirrels are wild animals, you know? They choose when to come home!",
            responseAudioCueId = Tag1CueIds.GreetingTorvaldHome,
            nextDialogueId = "tag1.greeting.response.home"
        };

        return new List<Tag1DialogueNode>
        {
            new Tag1DialogueNode
            {
                dialogueId = GreetingId,
                speaker = "Torvald",
                text = "Is my little lark chirping out there?",
                audioCueId = Tag1CueIds.TorvaldLark,
                choices = new List<DialogueChoice> { silent, lark, home },
                blocksGameplay = true
            },
            new Tag1DialogueNode
            {
                dialogueId = "tag1.greeting.response.silent",
                speaker = "Torvald",
                text = "Why do wives never listen?",
                audioCueId = Tag1CueIds.GreetingTorvaldSilent
            },
            new Tag1DialogueNode
            {
                dialogueId = "tag1.greeting.response.lark",
                speaker = "Nora",
                text = "Just at this moment!",
                audioCueId = Tag1CueIds.GreetingNoraLark
            },
            new Tag1DialogueNode
            {
                dialogueId = "tag1.greeting.response.home",
                speaker = "Torvald",
                text = "Squirrels are wild animals, you know? They choose when to come home!",
                audioCueId = Tag1CueIds.GreetingTorvaldHome,
                nextDialogueId = "tag1.greeting.response.home.followup"
            },
            new Tag1DialogueNode
            {
                dialogueId = "tag1.greeting.response.home.followup",
                speaker = "Torvald",
                text = "Is that the squirrel making all that racket? When did the squirrel come home?"
            }
        };
    }
}
