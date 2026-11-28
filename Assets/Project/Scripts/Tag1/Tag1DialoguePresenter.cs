using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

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
    [Tooltip("Optional. Bleibt das leer, baut der Presenter eine schlichte Weltraum-Anzeige.")]
    [SerializeField] private CanvasGroup panel;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text lineText;
    [SerializeField] private Canvas worldCanvas;
    [SerializeField] private CanvasGroup choiceGroup;
    [SerializeField] private Button[] choiceButtons = new Button[0];
    [SerializeField] private TMP_Text[] choiceButtonLabels = new TMP_Text[0];
    [SerializeField] private Transform headTransform;
    [SerializeField] private Transform xrOriginTransform;
    [SerializeField] private Tag1ObjectiveDisplay objectiveDisplay;

    [Header("World-Space-Platzierung")]
    [SerializeField, Min(0.1f)] private float distanceFromPlayer = 1.3f;
    [SerializeField] private float verticalOffset = -0.12f;
    [SerializeField] private bool keepUpright = true;
    [SerializeField, Min(0.1f)] private float minimumDistance = 0.9f;
    [SerializeField, Min(0.1f)] private float maximumDistance = 1.8f;
    [SerializeField, Min(0f)] private float obstructionSphereRadius = 0.05f;
    [SerializeField, Min(0f)] private float obstructionClearance = 0.10f;
    [SerializeField] private LayerMask obstructionLayers = Physics.DefaultRaycastLayers;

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
    private Vector3 lastHorizontalForward = Vector3.forward;
    private bool hasLastHorizontalForward;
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

        SetObjectiveSuppressed(true);
        PositionInFrontOfPlayer();
        if (!TryDisplay(speaker, line, cueId))
            Debug.Log($"[Tag1DialoguePresenter] {speaker}: {line} (cue '{cueId}')", this);

        if (hideRoutine != null)
            StopCoroutine(hideRoutine);

        float effective = duration > 0f ? duration : defaultDuration;
        if (effective > 0f)
            hideRoutine = StartCoroutine(HideAfter(effective));
    }

    /// <summary>Compatibility alias for older callers.</summary>
    public void PositionForConversation()
    {
        PositionInFrontOfPlayer();
    }

    /// <summary>Places the canvas before the current camera, accounting for nearby room geometry.</summary>
    public void PositionInFrontOfPlayer()
    {
        if (worldCanvas == null)
            return;

        Transform head = headTransform;
        if (head == null && Camera.main != null)
            head = Camera.main.transform;
        if (head == null)
            return;

        Vector3 forward = head.forward;
        if (keepUpright)
            forward = Vector3.ProjectOnPlane(forward, Vector3.up);

        if (forward.sqrMagnitude < 0.0001f)
        {
            Vector3 fallback = hasLastHorizontalForward ? lastHorizontalForward : Vector3.zero;
            if (fallback.sqrMagnitude < 0.0001f && xrOriginTransform != null)
                fallback = xrOriginTransform.forward;
            if (fallback.sqrMagnitude < 0.0001f && head.root != null)
                fallback = head.root.forward;
            forward = keepUpright ? Vector3.ProjectOnPlane(fallback, Vector3.up) : fallback;
        }
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;
        forward.Normalize();

        if (keepUpright)
        {
            lastHorizontalForward = forward;
            hasLastHorizontalForward = true;
        }

        float minDistance = Mathf.Max(0.1f, minimumDistance);
        float maxDistance = Mathf.Max(minDistance, maximumDistance);
        float distance = Mathf.Clamp(distanceFromPlayer, minDistance, maxDistance);
        Vector3 desiredPosition = head.position + forward * distance + Vector3.up * verticalOffset;
        distance = AvoidRoomGeometry(head, desiredPosition, forward, distance, minDistance, maxDistance);

        Vector3 position = head.position + forward * distance + Vector3.up * verticalOffset;
        Vector3 canvasForward;
        Vector3 canvasUp;
        if (keepUpright)
        {
            canvasForward = -forward;
            canvasUp = Vector3.up;
        }
        else
        {
            canvasForward = head.position - position;
            canvasUp = head.up;
        }

        if (canvasForward.sqrMagnitude < 0.0001f)
            canvasForward = -forward;
        worldCanvas.transform.SetPositionAndRotation(position, Quaternion.LookRotation(canvasForward.normalized, canvasUp));
    }

    private float AvoidRoomGeometry(Transform head, Vector3 desiredPosition, Vector3 forward,
        float requestedDistance, float minDistance, float maxDistance)
    {
        Vector3 toCanvas = desiredPosition - head.position;
        float rayDistance = toCanvas.magnitude;
        if (rayDistance <= 0.01f)
            return requestedDistance;

        RaycastHit[] hits = Physics.SphereCastAll(
            head.position,
            obstructionSphereRadius,
            toCanvas / rayDistance,
            rayDistance,
            obstructionLayers,
            QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (left, right) => left.distance.CompareTo(right.distance));

        foreach (RaycastHit hit in hits)
        {
            Collider blocker = hit.collider;
            if (blocker == null || !BlocksCanvasView(blocker, head))
                continue;

            float safeDistance = hit.distance - obstructionClearance;
            if (safeDistance >= minDistance)
                return Mathf.Clamp(safeDistance, minDistance, Mathf.Min(requestedDistance, maxDistance));

            // When the minimum cannot fit before a nearby obstacle, favor visibility over distance.
            return Mathf.Max(0.2f, safeDistance);
        }

        return requestedDistance;
    }

    private bool BlocksCanvasView(Collider candidate, Transform head)
    {
        Transform hitTransform = candidate.transform;
        if (candidate.isTrigger ||
            hitTransform == head || hitTransform.IsChildOf(head) ||
            (head.root != null && (hitTransform == head.root || hitTransform.IsChildOf(head.root))) ||
            (xrOriginTransform != null && (hitTransform == xrOriginTransform || hitTransform.IsChildOf(xrOriginTransform))) ||
            (worldCanvas != null && (hitTransform == worldCanvas.transform || hitTransform.IsChildOf(worldCanvas.transform))) ||
            candidate.GetComponentInParent<CharacterController>() != null)
            return false;

        float size = candidate.bounds.size.magnitude;
        bool largeRoomGeometry = size >= 0.9f;
        XRBaseInteractable interactable = candidate.GetComponentInParent<XRBaseInteractable>();
        if (interactable != null && !largeRoomGeometry)
            return false;

        if (candidate.attachedRigidbody != null && !candidate.attachedRigidbody.isKinematic && !largeRoomGeometry)
            return false;

        return candidate.gameObject.isStatic || largeRoomGeometry;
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

        SetObjectiveSuppressed(true);
        PositionInFrontOfPlayer();
        if (!TryDisplay(speaker, line, cueId))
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
        PositionInFrontOfPlayer();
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
        SetObjectiveSuppressed(false);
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
            if (TMP_Settings.defaultFontAsset == null)
                return;

            GameObject canvasObject = new GameObject("Tag1DialogueCanvas");
            canvasObject.transform.SetParent(transform, false);

            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;

            runtimeGroup = canvasObject.AddComponent<CanvasGroup>();
            runtimeGroup.alpha = 0f;
            runtimeGroup.interactable = false;
            runtimeGroup.blocksRaycasts = false;

            RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(420f, 140f);
            canvasObject.transform.localScale = Vector3.one * 0.0012f;
            canvasObject.transform.localPosition = new Vector3(0f, -0.25f, 1.1f);

            runtimeSpeaker = CreateText(canvasObject.transform, "Speaker", new Vector2(0f, 34f), 30f, FontStyles.Bold);
            runtimeLine = CreateText(canvasObject.transform, "Line", new Vector2(0f, -12f), 26f, FontStyles.Normal);
        }
        catch (Exception exception)
        {
            // Niemals eine Exception nach außen tragen – nur loggen.
            runtimeSpeaker = null;
            runtimeLine = null;
            Debug.LogWarning($"[Tag1DialoguePresenter] Laufzeit-Anzeige konnte nicht erstellt werden: {exception.Message}", this);
        }
    }

    private TMP_Text CreateText(Transform parent, string name, Vector2 anchoredPosition, float fontSize, FontStyles style)
    {
        GameObject textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);

        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(1f, 0.96f, 0.9f, 1f);
        text.raycastTarget = false;

        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(400f, 60f);
        rect.anchoredPosition = anchoredPosition;
        return text;
    }
}
