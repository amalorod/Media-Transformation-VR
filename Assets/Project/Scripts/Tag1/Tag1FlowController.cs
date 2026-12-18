using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Steuert Tag 1 in fester Storyboard-Reihenfolge (Paket 1, Paket 2 und Paket 3).
/// Schritte werden entweder aus Modulzuständen und Distanzen gelesen oder über Report(id)
/// von Interactables und Pickups gemeldet. Das Overlay zeigt aktuelles Ziel, kurze Bestätigung
/// und nächstes Ziel und lässt sich über OverlayVisible abschalten.
/// </summary>
public class Tag1FlowController : MonoBehaviour
{
    [Header("Paket 1")]
    [SerializeField] private DollhouseRoom officeModule;
    [SerializeField] private DollhouseRoom childrenModule;
    [SerializeField] private Transform torvaldPuppet;
    [SerializeField] private DollhousePuppetSocket torvaldPuppetSocket;
    [SerializeField] private Tag1DialogueController dialogueController;
    [SerializeField] private Transform[] shoppingBags;
    [SerializeField] private Tag1_BagDropZone bagDropZone;
    [SerializeField] private float puppetDistance = 0.3f;
    [SerializeField] private float prologDuration = 3f;

    [Header("Paket 2")]
    [SerializeField] private DollhouseRoom kitchenModule;
    [SerializeField] private Transform bobPuppet;
    [SerializeField] private DollhousePuppetSocket bobPuppetSocket;
    [SerializeField] private Transform lindePuppet;
    [SerializeField] private DollhousePuppetSocket lindePuppetSocket;
    [SerializeField] private Transform roomAMini;
    [SerializeField] private float heistDuration = 30f;
    [SerializeField] private float krogstadDelay = 2f;
    [SerializeField] private GameObject figureBob;
    [SerializeField] private GameObject figureLinde;
    [SerializeField] private GameObject figureKrogstad;
    [SerializeField] private GameObject figureRank;
    [SerializeField] private GameObject figureAnneMarie;
    [SerializeField] private GameObject armPart;
    [SerializeField] private GameObject kopfPart;
    [SerializeField] private GameObject pocketWatch;

    [Header("Paket 3")]
    [SerializeField] private Transform torvaldPunkt;
    [SerializeField] private DollhouseRoom bedroomModule;
    [SerializeField] private GameObject alcoveWorldRoom;
    [SerializeField] private GameObject alcoveAccessBlocker;
    [SerializeField] private GameObject alcoveDoorFrame;
    [SerializeField] private Transform[] assemblyParts;
    [SerializeField] private Transform[] assemblyZones;
    [SerializeField] private GameObject puppetNoraComplete;
    [SerializeField] private float assemblyTolerance = 0.25f;
    [SerializeField] private float fadeDuration = 2f;

    [Header("Anzeige")]
    [SerializeField] private bool overlayVisible = false;
    [SerializeField] private float confirmDuration = 2.5f;

    [Header("VR-Objective")]
    [SerializeField] private Tag1ObjectiveDisplay objectiveDisplay;
    [SerializeField] private bool objectiveVisible = true;

    private static readonly string[] Titles =
    {
        "Prolog: Im Flur beginnen",                                              // 0
        "Tüten ins Wohnzimmer tragen",                                           // 1
        "Büro-Modul auf dem Mini-Haus einsetzen",                                // 2
        "Torvald-Puppe ins Büro-Modul stellen",                                  // 3
        "Makronen: Entscheidung treffen (Essen / Verbrennen / Verstecken)",      // 4
        "Schlafzimmer-Modul einsetzen",                                          // 5
        "Paket 1 abgeschlossen (Zwischenstand)",                                 // 6
        "Küche freischalten: Küchen-Modul auf dem Mini-Haus einsetzen",          // 7
        "Bob-Puppe ins Schlafzimmer-Modul stellen",                              // 8
        "Beine-Teil aus dem Schaukelpferd nehmen",                               // 9
        "Zwei Hausarbeiten erledigen (Staub, Kartoffeln, Blumen, Kinderzimmer)", // 10
        "Torvald-Puppe in die Küche stellen (Büro-Heist beginnt)",               // 11
        "Büro durchsuchen: Bankunterlagen, Schlüssel, Arm-Teil, Papier",         // 12
        "Schatulle mit dem Büro-Schlüssel öffnen",                               // 13
        "Schatullen-Code eingeben (Innenbox)",                                   // 14
        "Papas Taschenuhr aus der Innenbox nehmen",                              // 15
        "Klavier-Rätsel: Kopf-Teil finden (Reihenfolge)",                        // 16
        "Torso-Teil im Schlafzimmer-Kleiderschrank finden",                      // 17
        "Linde-Puppe ins Mini-Haus stellen",                                     // 18
        "Lindes Geheimnis: Entscheidung treffen",                                // 19
        "Krogstad erscheint",                                                    // 20
        "Rank: Mantel an der Garderobe prüfen",                                  // 21
        "Kinder: drei Verstecke finden",                                         // 22
        "Paket 2 abgeschlossen – Krogstads Konfrontation steht bevor.",          // 23
        "Krogstad: Schuldschein vom Tisch aufnehmen",                            // 24
        "Haltung gegenüber Krogstad wählen (Trotzig / Flehend / Schweigend)",    // 25
        "Baum schmücken: drei Kerzen anzünden",                                  // 26
        "Wohnzimmertür abschließen (Schlüssel vom Haken)",                       // 27
        "Torvald-Puppe ins Wohnzimmer zurückstellen (Torvalds Rückkehr)",        // 28
        "Torvald fragt: Lügen oder Wahrheit?",                                   // 29
        "Rebellion: Nora-Puppe aus Arm, Kopf, Torso und Beinen zusammensetzen",  // 30
        "Rebellion: Puppe selbst aufrichten",                                    // 31
        "Abend: Kinder ins Bett bringen",                                        // 32
        "Schlafzimmer-Modul einsetzen (Alkoven)",                                // 33
        "Im Alkoven schlafen gehen",                                             // 34
        "Tag 1 abgeschlossen."                                                   // 35
    };

    private static readonly string[] EnglishTitles =
    {
        "Open the door and carry the bags to the living room",     // 0
        "Open the door and carry the bags to the living room",     // 1
        "Place the office module on the mini house",               // 2
        "Put the Torvald doll into the office module",             // 3
        "Eat, burn, or hide the macaroons",                         // 4
        "Place the bedroom module",                                // 5
        "Part 1 complete: the house is ready",                     // 6
        "Place the kitchen module on the mini house",              // 7
        "Put the Bob doll into the bedroom module",                // 8
        "Take the leg piece from the rocking horse",               // 9
        "Do two chores: dust, potatoes, flowers, tidy the nursery", // 10
        "Put the Torvald doll into the kitchen (heist starts)",    // 11
        "Search the office: bank papers, key, arm piece, paper",   // 12
        "Open the casket with the office key",                     // 13
        "Enter the code in the inner box",                         // 14
        "Take Papa's pocket watch from the inner box",             // 15
        "Piano puzzle: find the head piece (in order)",            // 16
        "Find the torso piece in the bedroom wardrobe",            // 17
        "Put the Linde doll into the mini house",                  // 18
        "Linde's secret: make a choice",                           // 19
        "Krogstad appears",                                        // 20
        "Check the coat at the hallway (Rank)",                    // 21
        "Kids: find three hiding spots",                           // 22
        "Part 2 complete: Krogstad's confrontation is next",       // 23
        "Take the promissory note from the table",                 // 24
        "Choose your stance toward Krogstad",                      // 25
        "Light three candles on the tree",                         // 26
        "Lock the living room door (key on the hook)",             // 27
        "Return the Torvald doll to the living room",              // 28
        "Torvald asks: lie or truth?",                             // 29
        "Assemble the Nora doll from four pieces",                 // 30
        "Stand the doll up (rebellion)",                           // 31
        "Evening: put the children to bed",                        // 32
        "Place the bedroom module (alcove)",                       // 33
        "Go to sleep in the alcove",                               // 34
        "Day 1 complete."                                          // 35
    };

    private static readonly string[] PianoOrder = { "Klavier_1", "Klavier_3", "Klavier_2" };
    private const string SafeCode = "2909";

    private int stepIndex;
    private float stepTimer;
    private string confirmText = "";
    private float confirmTimer;
    private float objectiveCompleteTimer;
    private string objectiveCompletedText = "";

    private string makronenChoice = "";
    private string lindeChoice = "";
    private string codeInput = "";
    private int pianoProgress;
    private bool keyFound;
    private bool codeHintShown;
    private bool pocketWatchFound;
    private bool ringWorn;
    private bool pianoSolved;
    private bool heistRunning;
    private bool heistCaught;
    private float heistTimer;
    private readonly HashSet<string> heistItems = new HashSet<string>();
    private readonly HashSet<string> chores = new HashSet<string>();
    private readonly HashSet<string> hideSpots = new HashSet<string>();

    private string konfrontationHaltung = "";
    private string torvaldAntwort = "";
    private readonly HashSet<string> candles = new HashSet<string>();
    private readonly HashSet<int> assembled = new HashSet<int>();
    private bool rebellion;
    private bool tag1Complete;
    private float fadeTimer;

    private void Awake()
    {
        UpdateAlcoveAccess();
    }

    public int StepIndex => stepIndex;
    public string MakronenChoice => makronenChoice;
    public string LindeChoice => lindeChoice;
    public bool KeyFound => keyFound;
    public bool CodeHintShown => codeHintShown;
    public bool PocketWatchFound => pocketWatchFound;
    public bool RingWorn => ringWorn;
    public bool PianoSolved => pianoSolved;
    public bool HeistCaught => heistCaught;
    public string KonfrontationHaltung => konfrontationHaltung;
    public string TorvaldAntwort => torvaldAntwort;
    public bool Rebellion => rebellion;
    public bool Tag1Complete => tag1Complete;
    public bool ObjectiveCompleteActive => objectiveCompleteTimer > 0f;
    public string ObjectiveCompletedText => objectiveCompletedText;
    public bool OverlayVisible
    {
        get => overlayVisible;
        set => overlayVisible = value;
    }

    private void Update()
    {
        UpdateAlcoveAccess();

        if (confirmTimer > 0f)
            confirmTimer -= Time.deltaTime;

        if (objectiveCompleteTimer > 0f)
            objectiveCompleteTimer -= Time.deltaTime;

        if (tag1Complete)
            fadeTimer += Time.deltaTime;

        if (heistRunning)
        {
            heistTimer -= Time.deltaTime;
            if (heistTimer <= 0f)
            {
                heistRunning = false;
                if (heistItems.Count < 4)
                {
                    heistCaught = true;
                    Confirm("Torvald bemerkt die offenen Schubladen. Die Suche läuft weiter.");
                }
            }
        }

        if (stepIndex >= Titles.Length)
            return;

        switch (stepIndex)
        {
            case 0:
                stepTimer += Time.deltaTime;
                if (stepTimer >= prologDuration)
                    Complete("Prolog gelesen. Die Tüten warten im Flur.");
                break;

            case 1:
                if (AllBagsInDropZone())
                    Complete("Tüten im Wohnzimmer abgestellt.");
                break;

            case 2:
                if (officeModule != null && officeModule.IsPlacedOnGrid)
                    Complete("Büro-Modul auf dem Mini-Haus eingesetzt.");
                break;

            case 3:
                if (officeModule != null && officeModule.IsPlacedOnGrid &&
                    torvaldPuppetSocket != null && torvaldPuppetSocket.Occupied)
                {
                    if (dialogueController != null)
                        dialogueController.TryStartGreeting(this, officeModule, torvaldPuppetSocket);
                    Complete("Torvald-Puppe im Miniaturbüro platziert.");
                }
                break;

            case 5:
                if (childrenModule != null && childrenModule.IsPlacedOnGrid)
                    Complete("Schlafzimmer-Modul eingesetzt.");
                break;

            case 6:
                stepTimer += Time.deltaTime;
                if (stepTimer >= 2f)
                    Complete("Paket 1 abgeschlossen. Paket 2 beginnt.");
                break;

            case 7:
                if (kitchenModule != null && kitchenModule.IsPlacedOnGrid)
                    Complete("Küche freigeschaltet.");
                break;

            case 8:
                if (bobPuppetSocket != null &&
                    bobPuppetSocket.Occupied &&
                    bobPuppetSocket.AcceptedPuppet == bobPuppet)
                {
                    if (figureBob != null) figureBob.SetActive(true);
                    Complete("Bob im Schlafzimmer: \"Mama? Anne-Marie was holding my hand... Is it already Christmas?\"");
                }
                break;

            case 11:
                if (Near(torvaldPuppet, kitchenModule != null ? kitchenModule.transform : null, puppetDistance))
                {
                    heistRunning = true;
                    heistTimer = heistDuration;
                    Complete("Torvald geht in die Küche. Die Zeit läuft.");
                }
                break;

            case 12:
                if (heistItems.Count >= 4)
                {
                    heistRunning = false;
                    Complete("Büro durchsucht.");
                }
                break;

            case 18:
                if (lindePuppetSocket != null &&
                    lindePuppetSocket.Occupied &&
                    lindePuppetSocket.AcceptedPuppet == lindePuppet)
                {
                    if (figureLinde != null) figureLinde.SetActive(true);
                    Complete("Linde erscheint im Flur.");
                }
                break;

            case 20:
                stepTimer += Time.deltaTime;
                if (stepTimer >= krogstadDelay)
                {
                    if (figureKrogstad != null) figureKrogstad.SetActive(true);
                    Complete("Krogstad: \"It is only dry business matters, madame.\"");
                }
                break;

            case 23:
                stepTimer += Time.deltaTime;
                if (stepTimer >= 2f)
                    Complete("Paket 2 abgeschlossen. Paket 3 beginnt.");
                break;

            case 28:
                if (Near(torvaldPuppet, torvaldPunkt, puppetDistance))
                    Complete("Torvald kehrt zurück. Er fragt: \"Has someone been here? I saw Krogstad leave the house.\"");
                break;

            case 30:
                UpdateAssembly();
                break;

            case 33:
                if (bedroomModule != null && bedroomModule.IsPlacedOnGrid)
                    Complete("Schlafzimmer-Modul eingesetzt. Der Alkoven ist zugänglich.");
                break;
        }
    }

    private void UpdateAlcoveAccess()
    {
        // Keep the walkable room at its authored scene pose. Access depends on
        // both the bedroom objective and a valid snap of the assigned module.
        if (alcoveWorldRoom != null && !alcoveWorldRoom.activeSelf)
            alcoveWorldRoom.SetActive(true);

        bool alcovePlacedForObjective = stepIndex >= 33 &&
            bedroomModule != null && bedroomModule.IsPlacedOnGrid;

        if (alcoveAccessBlocker != null &&
            alcoveAccessBlocker.activeSelf == alcovePlacedForObjective)
        {
            alcoveAccessBlocker.SetActive(!alcovePlacedForObjective);
        }

        if (alcoveDoorFrame != null &&
            alcoveDoorFrame.activeSelf != alcovePlacedForObjective)
        {
            alcoveDoorFrame.SetActive(alcovePlacedForObjective);
        }
    }

    /// <summary>
    /// Meldung von Interactables und Pickups. Wirkt nur im Schritt, zu dem die id gehört.
    /// </summary>
    public void Report(string id)
    {
        if (string.IsNullOrEmpty(id))
            return;

        if (dialogueController != null && dialogueController.BlocksGameplay)
            return;

        // Ehering ist eine optionale Entscheidung innerhalb der Schatulle, ohne Schrittwechsel.
        if (id == "Ehering")
        {
            if (keyFound)
            {
                ringWorn = true;
                Confirm("Ehering angezogen.");
            }
            return;
        }

        switch (stepIndex)
        {
            case 4:
                if (id == "Essen" || id == "Verbrennen" || id == "Verstecken")
                {
                    makronenChoice = id;
                    Complete("Makronen: " + id + ".");
                }
                break;

            case 9:
                if (id == "Beine")
                    Complete("Beine-Teil aus dem Schaukelpferd genommen.");
                break;

            case 10:
                if (id == "Staub" || id == "tag1.chore.dust" || id == "Kartoffeln" || id == "Blumen" || id == "Kinderzimmer")
                {
                    chores.Add(id == "tag1.chore.dust" ? "Staub" : id);
                    if (chores.Count >= 2)
                        Complete("Zwei Hausarbeiten geschafft.");
                }
                break;

            case 12:
                if (id == "Bankunterlagen" || id == "Schluessel" || id == "Arm" || id == "Papier")
                {
                    if (heistItems.Add(id))
                    {
                        if (id == "Schluessel") keyFound = true;
                        if (id == "Papier") codeHintShown = true;
                        if (id == "Arm" && armPart != null) armPart.SetActive(true);
                        Confirm("Gefunden: " + id + " (" + heistItems.Count + " von 4).");
                    }
                }
                break;

            case 13:
                if (id == "Schatulle" && keyFound)
                    Complete("Schatulle geöffnet. Ehering, Konto-Heft und Innenbox.");
                break;

            case 14:
                if (id.StartsWith("Ziffer_"))
                {
                    codeInput += id.Substring(7);
                    if (codeInput == SafeCode)
                    {
                        if (pocketWatch != null)
                            pocketWatch.SetActive(true);
                        Complete("Innenbox geöffnet.");
                    }
                    else if (!SafeCode.StartsWith(codeInput))
                    {
                        codeInput = "";
                        Confirm("Falsche Eingabe. Die Zahlen werden zurückgesetzt.");
                    }
                    else
                    {
                        Confirm("Code: " + codeInput);
                    }
                }
                break;

            case 15:
                if (id == "Taschenuhr" && !pocketWatchFound)
                {
                    pocketWatchFound = true;
                    Complete("Papas Taschenuhr genommen. Ticken aus der Erinnerung.");
                }
                break;

            case 16:
                if (id == PianoOrder[pianoProgress])
                {
                    pianoProgress++;
                    if (pianoProgress >= PianoOrder.Length)
                    {
                        pianoSolved = true;
                        if (kopfPart != null) kopfPart.SetActive(true);
                        Complete("Klavier-Rätsel gelöst. Das Kopf-Teil liegt im Resonanzraum.");
                    }
                }
                else if (id.StartsWith("Klavier_"))
                {
                    pianoProgress = 0;
                    Confirm("Falsche Taste. Die Reihenfolge beginnt neu.");
                }
                break;

            case 17:
                if (id == "Torso")
                    Complete("Torso-Teil im Kleiderschrank gefunden.");
                break;

            case 19:
                if (id == "Linde_Alles" || id == "Linde_Andeuten" || id == "Linde_Schweigen")
                {
                    lindeChoice = id;
                    Complete("Linde: " + id + ".");
                }
                break;

            case 21:
                if (id == "Rank_Mantel")
                {
                    if (figureRank != null) figureRank.SetActive(true);
                    Complete("Rank erscheint: \"I'd like the torment to last as long as possible.\"");
                }
                break;

            case 22:
                if (id == "Versteck_1" || id == "Versteck_2" || id == "Versteck_3")
                {
                    hideSpots.Add(id);
                    if (hideSpots.Count >= 3)
                    {
                        if (figureAnneMarie != null) figureAnneMarie.SetActive(true);
                        Complete("Die Kinder sind gefunden. Anne-Marie ist da.");
                    }
                }
                break;

            case 24:
                if (id == "Schuldschein")
                    Complete("Krogstad: \"Your father died on the 29th of September.\"");
                break;

            case 25:
                if (id == "Trotzig" || id == "Flehend" || id == "Schweigend")
                {
                    konfrontationHaltung = id;
                    if (figureKrogstad != null) figureKrogstad.SetActive(false);
                    Complete("Krogstad geht: \"If I am thrown out again, you shall keep me company.\"");
                }
                break;

            case 26:
                if (id == "Kerze_1" || id == "Kerze_2" || id == "Kerze_3")
                {
                    candles.Add(id);
                    if (candles.Count >= 3)
                        Complete("Der Baum brennt mit drei Kerzen.");
                }
                break;

            case 27:
                if (id == "Tuer_Abschliessen")
                    Complete("Wohnzimmertür abgeschlossen.");
                break;

            case 29:
                if (id == "Luege" || id == "Wahrheit")
                {
                    torvaldAntwort = id;
                    Complete(id == "Luege"
                        ? "Nora: \"No one was here.\" Torvald: \"A songbird must never sing a false note.\""
                        : "Nora: \"Krogstad came by, he wanted a favor.\" Torvald wird ernst.");
                }
                break;

            case 31:
                if (id == "Rebellion_Aufrichten")
                {
                    rebellion = true;
                    Complete("Rebellion: Die Puppe steht aufrecht. Ein Dur-Glockenton.");
                }
                break;

            case 32:
                if (id == "Abend_Bett")
                    Complete("Die Kinder gehen ins Bett. Der Abend ist vorbei.");
                break;

            case 34:
                if (id == "Tag1_Ende")
                {
                    tag1Complete = true;
                    fadeTimer = 0f;
                    Complete("Tag 1 abgeschlossen.");
                }
                break;
        }
    }

    private void UpdateAssembly()
    {
        if (assemblyParts == null || assemblyZones == null)
            return;

        int count = Mathf.Min(assemblyParts.Length, assemblyZones.Length);
        for (int i = 0; i < count; i++)
        {
            if (assembled.Contains(i))
                continue;

            if (Near(assemblyParts[i], assemblyZones[i], assemblyTolerance))
            {
                assembled.Add(i);
                Confirm("Teil eingesetzt (" + assembled.Count + " von " + count + ").");
            }
        }

        if (assembled.Count >= count)
        {
            if (puppetNoraComplete != null) puppetNoraComplete.SetActive(true);
            Complete("Die Nora-Puppe ist zusammengesetzt.");
        }
    }

    private void Complete(string text)
    {
        Debug.Log("[Tag1] " + text);
        Confirm(text);
        if (stepIndex != 0 && stepIndex < EnglishTitles.Length)
        {
            objectiveCompletedText = EnglishTitles[stepIndex];
            objectiveCompleteTimer = confirmDuration;
        }
        stepIndex++;
        stepTimer = 0f;
    }

    /// <summary>Called after the first Torvald greeting and its selected response complete.</summary>
    public void CompleteTorvaldGreeting(string selectedChoiceId)
    {
        if (stepIndex != 3 || string.IsNullOrEmpty(selectedChoiceId))
            return;

        Complete("Torvald greeting completed.");
    }

    private void LateUpdate()
    {
        if (objectiveDisplay == null)
            return;

        objectiveDisplay.SetVisible(objectiveVisible);
        if (!objectiveVisible)
            return;

        if (objectiveCompleteTimer > 0f)
            objectiveDisplay.SetText("OBJECTIVE COMPLETE", objectiveCompletedText);
        else if (stepIndex == 14)
            objectiveDisplay.SetText("CODE ENTRY", EnglishTitles[stepIndex] + "\nCode: " + codeInput.PadRight(SafeCode.Length, '_'));
        else if (stepIndex == 16)
            objectiveDisplay.SetText("OBJECTIVE", EnglishTitles[stepIndex] + "\nOrder: 1 → 3 → 2\nProgress: " + pianoProgress + "/" + PianoOrder.Length);
        else
            objectiveDisplay.SetText("OBJECTIVE", EnglishTitles[Mathf.Min(stepIndex, EnglishTitles.Length - 1)]);
    }

    private void Confirm(string text)
    {
        Debug.Log("[Tag1] " + text);
        confirmText = text;
        confirmTimer = confirmDuration;
    }

    private bool AllBagsInDropZone()
    {
        if (bagDropZone == null)
            return false;

        // Initialize the zone with our bags if not already done
        if (shoppingBags != null && shoppingBags.Length >= 2)
        {
            // We use a simple setup here, assuming shoppingBags[0] is Bag A and [1] is Bag B
            // If the script already has them assigned in the inspector, that's fine too.
            // But we ensure it knows about them.
            bagDropZone.Setup(shoppingBags[0], shoppingBags[1]);
        }

        return bagDropZone.AreAllBagsInZone;
    }

    private static bool Near(Transform a, Transform b, float distance)
    {
        if (a == null || b == null)
            return false;

        return Vector3.Distance(a.position, b.position) <= distance;
    }

    private void OnGUI()
    {
        if (tag1Complete)
        {
            float alpha = Mathf.Clamp01(fadeTimer / Mathf.Max(fadeDuration, 0.01f));
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;
            if (alpha >= 1f)
            {
                GUI.Label(new Rect(Screen.width * 0.5f - 120f, Screen.height * 0.5f, 240f, 30f), "Tag 1 abgeschlossen.");
            }
            return;
        }

        if (!overlayVisible)
            return;

        string current = Titles[Mathf.Min(stepIndex, Titles.Length - 1)];
        string next = stepIndex < Titles.Length - 1 ? Titles[stepIndex + 1] : "-";

        GUILayout.BeginArea(new Rect(10f, 10f, 760f, 140f), GUI.skin.box);
        GUILayout.Label("Aktuelles Ziel: " + current);
        if (confirmTimer > 0f && confirmText.Length > 0)
            GUILayout.Label("✓ " + confirmText);
        GUILayout.Label("Nächstes Ziel: " + next);
        GUILayout.EndArea();
    }
}
