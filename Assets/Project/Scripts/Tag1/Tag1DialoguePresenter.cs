using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Zentrale, austauschbare Text-/Dialoganzeige für Tag 1.
///
/// Bewusste Grenzen:
/// - Es wird KEIN neuer Dialogbaum erfunden. Die Texte sind reine Inspector-Daten.
/// - Die Fortschrittslogik bleibt vollständig in <see cref="Tag1FlowController"/>.
///   Dieser Presenter liest nur den öffentlichen <c>StepIndex</c> und zeigt an.
/// - Fehlende Texte, Clips oder Referenzen erzeugen niemals Exceptions,
///   sondern höchstens eine Debug-Ausgabe.
///
/// Späteres Teammodel: nur die Inspector-Felder (Sprecher/Text/Cue-ID) füllen,
/// optional eine AudioSource am Tag1AudioCue-Objekt zuweisen.
/// </summary>
[DisallowMultipleComponent]
public class Tag1DialoguePresenter : MonoBehaviour
{
    [Serializable]
    public class StepLine
    {
        [Tooltip("Tag1-Schritt (Tag1FlowController.StepIndex), für den diese Zeile gilt.")]
        public int stepIndex;

        [Tooltip("Sprechername, z. B. Torvald, Nora, Linde.")]
        public string speaker = "";

        [Tooltip("Anzuzeigender Text. Leer = für diesen Schritt wird nichts angezeigt.")]
        [TextArea(2, 4)]
        public string line = "";

        [Tooltip("Optionale Cue-ID, z. B. tag1.torvald.lark. Leer = kein Audio.")]
        public string cueId = "";

        [Tooltip("Automatische Anzeigedauer in Sekunden. 0 = Standarddauer benutzen.")]
        public float duration;
    }

    [Header("Anzeige-Referenzen (optional)")]
    [Tooltip("Optional. Bleibt das leer, sucht der Presenter die vorhandene Szenenanzeige.")]
    [SerializeField] private CanvasGroup panel;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text lineText;
    [SerializeField] private Canvas worldCanvas;
    [SerializeField] private CanvasGroup choiceGroup;
    [SerializeField] private Button[] choiceButtons = new Button[0];
    [SerializeField] private TMP_Text[] choiceButtonLabels = new TMP_Text[0];
    [SerializeField] private Tag1ObjectiveDisplay objectiveDisplay;

    [Header("Verhalten")]
    [Tooltip("Tag1FlowController, dessen StepIndex beobachtet wird. Optional.")]
    [SerializeField] private Tag1FlowController flow;

    [Tooltip("Cue-Ablage für die Audioausgabe. Optional.")]
    [SerializeField] private Tag1AudioCue audioCues;

    [Tooltip("Standarddauer der Anzeige in Sekunden.")]
    [SerializeField] private float defaultDuration = 5f;

    [Tooltip("Auch dann eine Debug-Zeile schreiben, wenn kein Text hinterlegt ist.")]
    [SerializeField] private bool logWhenUnconfigured = true;

    [Header("Texte pro Schritt (austauschbar im Inspector)")]
    [SerializeField] private List<StepLine> stepLines = new List<StepLine>();

    private Coroutine hideRoutine;
    private int lastObservedStep = int.MinValue;
    private bool runtimeUiAttempted;
    private TMP_Text runtimeSpeaker;
    private TMP_Text runtimeLine;
    private CanvasGroup runtimeGroup;
    private Action<int> choiceSelected;
    private bool choiceListenersBound;
    private UnityAction[] choiceButtonActions = new UnityAction[0];
    private bool objectiveSuppressed;

    private bool HasAssignedUi => lineText != null || speakerText != null;

    private void Awake()
    {
        BindChoiceButtons();
        HideImmediate();
    }

    private void OnDestroy()
    {
        if (choiceButtons == null)
            return;
        for (int i = 0; i < choiceButtonActions.Length && i < choiceButtons.Length; i++)
        {
            if (choiceButtons[i] != null)
                choiceButtons[i].onClick.RemoveListener(choiceButtonActions[i]);
        }
    }

    private void BindChoiceButtons()
    {
        if (choiceListenersBound || choiceButtons == null)
            return;

        choiceButtonActions = new UnityAction[choiceButtons.Length];
        for (int i = 0; i < choiceButtons.Length; i++)
        {
            int buttonIndex = i;
            if (choiceButtons[i] != null)
            {
                choiceButtonActions[i] = () => OnChoiceButton(buttonIndex);
                choiceButtons[i].onClick.AddListener(choiceButtonActions[i]);
            }
        }
        choiceListenersBound = true;
    }

    private void OnChoiceButton(int index)
    {
        choiceSelected?.Invoke(index);
    }

    private void OnEnable()
    {
        // Startzustand angleichen, damit der erste Schritt nicht verschluckt wird.
        lastObservedStep = int.MinValue;
    }

    private void Update()
    {
        if (flow == null)
            return;

        int step = flow.StepIndex;
        if (step == lastObservedStep)
            return;

        lastObservedStep = step;
        ShowForStep(step);
    }

    /// <summary>
    /// Zeigt den zum Schritt hinterlegten Text und spielt dessen Cue.
    /// Nicht konfigurierte Schritte werden stillschweigend übersprungen.
    /// </summary>
    public void ShowForStep(int stepIndex)
    {
        StepLine entry = Find(stepIndex);
        if (entry == null)
        {
            if (logWhenUnconfigured)
                Debug.Log($"[Tag1DialoguePresenter] Schritt {stepIndex}: kein Dialogtext hinterlegt.", this);
            return;
        }

        Show(entry.speaker, entry.line, entry.cueId, entry.duration);
    }

    /// <summary>
    /// Zentrale Anzeige-Methode. Alle Parameter dürfen leer sein.
    /// </summary>
    public void Show(string speaker, string line, string cueId = "", float duration = 0f)
    {
        if (!string.IsNullOrEmpty(cueId) && audioCues != null)
            audioCues.Play(cueId);

        if (string.IsNullOrEmpty(line) && string.IsNullOrEmpty(speaker))
        {
            // Reiner Audio-Cue ohne Text.
            Debug.Log($"[Tag1DialoguePresenter] Cue '{cueId}' ohne Text.", this);
            return;
        }

        SetDialogCanvasVisible(true);
        bool displayed = TryDisplay(speaker, line, cueId);
        SetObjectiveSuppressed(displayed);
        if (!displayed)
            SetDialogCanvasVisible(false);
        if (!displayed)
            Debug.Log($"[Tag1DialoguePresenter] {speaker}: {line} (cue '{cueId}')", this);

        if (hideRoutine != null)
            StopCoroutine(hideRoutine);

        float effective = duration > 0f ? duration : defaultDuration;
        if (effective > 0f)
            hideRoutine = StartCoroutine(HideAfter(effective));
    }

    /// <summary>Shows a line without timeout; the dialogue controller owns sequence timing.</summary>
    public void PresentLine(string speaker, string line, string cueId = "")
    {
        if (hideRoutine != null)
        {
            StopCoroutine(hideRoutine);
            hideRoutine = null;
        }

        if (!string.IsNullOrEmpty(cueId))
        {
            if (audioCues != null)
                audioCues.Play(cueId);
            else
                Tag1AudioCue.PlayCue(cueId);
        }

        SetDialogCanvasVisible(true);
        bool displayed = TryDisplay(speaker, line, cueId);
        SetObjectiveSuppressed(displayed);
        if (!displayed)
            SetDialogCanvasVisible(false);
        if (!displayed)
            Debug.Log($"[Tag1DialoguePresenter] {speaker}: {line} (cue '{cueId}')", this);
    }

    public void ShowChoices(IReadOnlyList<string> labels, Action<int> onSelected)
    {
        BindChoiceButtons();
        if (hideRoutine != null)
        {
            StopCoroutine(hideRoutine);
            hideRoutine = null;
        }
        choiceSelected = onSelected;
        if (choiceButtons == null || choiceButtonLabels == null || choiceGroup == null)
        {
            Debug.LogWarning("[Tag1DialoguePresenter] Choice UI references are incomplete.", this);
            return;
        }

        for (int i = 0; i < choiceButtons.Length; i++)
        {
            bool valid = labels != null && i < labels.Count && choiceButtons[i] != null;
            if (choiceButtons[i] != null)
            {
                choiceButtons[i].gameObject.SetActive(valid);
                choiceButtons[i].interactable = valid;
            }
            if (i < choiceButtonLabels.Length && choiceButtonLabels[i] != null)
                choiceButtonLabels[i].text = valid ? labels[i] : string.Empty;
        }

        SetObjectiveSuppressed(true);
        SetDialogCanvasVisible(true);
        choiceGroup.alpha = 1f;
        choiceGroup.interactable = true;
        choiceGroup.blocksRaycasts = true;
    }

    public void HideChoices()
    {
        choiceSelected = null;
        if (choiceButtons != null)
        {
            foreach (Button button in choiceButtons)
            {
                if (button != null)
                    button.interactable = false;
            }
        }
        if (choiceGroup != null)
        {
            choiceGroup.alpha = 0f;
            choiceGroup.interactable = false;
            choiceGroup.blocksRaycasts = false;
        }
    }

    public void CloseConversation()
    {
        HideChoices();
        Clear();
    }

    /// <summary>Blendet die Anzeige aus.</summary>
    public void Clear()
    {
        if (hideRoutine != null)
        {
            StopCoroutine(hideRoutine);
            hideRoutine = null;
        }

        HideImmediate();
    }

    /// <summary>Trägt fehlende Standard-Cue-Einträge nach, ohne vorhandene zu überschreiben.</summary>
    public void EnsureAudioCues()
    {
        if (audioCues != null)
            audioCues.EnsureDefaultEntries();
    }

    private bool TryDisplay(string speaker, string line, string cueId)
    {
        if (HasAssignedUi)
        {
            if (speakerText != null)
                speakerText.text = speaker ?? string.Empty;
            if (lineText != null)
                lineText.text = line ?? string.Empty;
            if (panel != null)
                panel.alpha = 1f;
            return true;
        }

        EnsureRuntimeUi();
        if (runtimeLine == null && runtimeSpeaker == null)
            return false;

        if (runtimeSpeaker != null)
            runtimeSpeaker.text = speaker ?? string.Empty;
        if (runtimeLine != null)
            runtimeLine.text = line ?? string.Empty;
        if (runtimeGroup != null)
            runtimeGroup.alpha = 1f;
        return true;
    }

    private IEnumerator HideAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        HideImmediate();
        hideRoutine = null;
    }

    private void HideImmediate()
    {
        if (panel != null)
            panel.alpha = 0f;

        if (runtimeGroup != null)
            runtimeGroup.alpha = 0f;

        HideChoices();
        SetDialogCanvasVisible(false);
        SetObjectiveSuppressed(false);
    }

    private void SetDialogCanvasVisible(bool visible)
    {
        if (worldCanvas != null && worldCanvas.enabled != visible)
            worldCanvas.enabled = visible;
    }

    private void SetObjectiveSuppressed(bool suppressed)
    {
        if (objectiveSuppressed == suppressed)
            return;

        objectiveSuppressed = suppressed;
        if (objectiveDisplay == null)
            objectiveDisplay = FindAnyObjectByType<Tag1ObjectiveDisplay>();
        if (objectiveDisplay != null)
            objectiveDisplay.SetDialogPrioritySuppressed(suppressed);
    }

    private StepLine Find(int stepIndex)
    {
        if (stepLines == null)
            return null;

        foreach (StepLine entry in stepLines)
        {
            if (entry != null && entry.stepIndex == stepIndex)
                return entry;
        }

        return null;
    }

    /// <summary>
    /// Baut nur dann eine Anzeige, wenn keine Referenzen zugewiesen sind.
    /// Schlägt der Aufbau fehl, bleibt der Presenter funktionsfähig (nur Log).
    /// </summary>
    private void EnsureRuntimeUi()
    {
        if (runtimeUiAttempted || HasAssignedUi)
            return;

        runtimeUiAttempted = true;

        try
        {
            if (worldCanvas == null)
            {
                GameObject existingCanvas = GameObject.Find("Tag1DialogueCanvas");
                if (existingCanvas != null)
                    worldCanvas = existingCanvas.GetComponent<Canvas>();
            }

            if (worldCanvas == null)
            {
                Debug.LogWarning("[Tag1DialoguePresenter] The scene dialogue canvas is missing; no replacement was created.", this);
                return;
            }

            TMP_Text[] existingText = worldCanvas.GetComponentsInChildren<TMP_Text>(true);
            if (speakerText == null)
                foreach (TMP_Text text in existingText)
                    if (text.name == "Speaker") { speakerText = text; break; }
            if (lineText == null)
                foreach (TMP_Text text in existingText)
                    if (text.name == "DialogueText" || text.name == "Line") { lineText = text; break; }
            if (panel == null)
                foreach (CanvasGroup group in worldCanvas.GetComponentsInChildren<CanvasGroup>(true))
                    if (group.name == "DialoguePanel") { panel = group; break; }

            runtimeGroup = panel;
            runtimeSpeaker = speakerText;
            runtimeLine = lineText;
        }
        catch (Exception exception)
        {
            // Niemals eine Exception nach außen tragen – nur loggen.
            runtimeSpeaker = null;
            runtimeLine = null;
            Debug.LogWarning($"[Tag1DialoguePresenter] Laufzeit-Anzeige konnte nicht erstellt werden: {exception.Message}", this);
        }
    }
}
