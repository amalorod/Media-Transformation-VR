using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[System.Serializable]
public class Piece
{
    public string title;
    public string notes; // mit Leerzeichen getrennt, z. B. "C4 D4 Fs4"
}

public class PianoLessons : MonoBehaviour
{
    public List<Piece> pieces = new List<Piece>
    {
        new Piece { title = "Alle meine Entchen", notes = "C4 D4 E4 F4 G4 G4" },
        new Piece { title = "Ode an die Freude",  notes = "E4 E4 F4 G4 G4 F4 E4 D4" },
        new Piece { title = "Für Elise",          notes = "E5 Ds5 E5 Ds5 E5 H4 D5 C5 A4" },
    };

    public int startPiece = 0;   // -1 = freies Spielen
    public bool autoNext = true;

    [Header("Fehler")]
    public Material wrongMaterial;       // rot
    public bool flashAllKeys = true;     // aus = nur die falsche Taste
    public float flashDuration = 0.5f;

    public UnityEvent onMistake;
    public UnityEvent onPieceCompleted;

    // Tracking
    public readonly Dictionary<string, int> PlayCounts = new Dictionary<string, int>();
    public readonly HashSet<string> CompletedPieces = new HashSet<string>();

    readonly Dictionary<string, PianoKey> keys = new Dictionary<string, PianoKey>();
    readonly Dictionary<PianoKey, Material> normalMaterials = new Dictionary<PianoKey, Material>();
    readonly List<PianoKey> target = new List<PianoKey>();
    int pieceIndex, noteIndex;

    void Start()
    {
        foreach (var key in GetComponentsInChildren<PianoKey>())
        {
            keys[key.Note] = key;
            normalMaterials[key] = key.visualRenderer.sharedMaterial;
        }
        if (startPiece >= 0) StartPiece(startPiece);
    }

    void OnEnable() => PianoKey.Pressed += OnPressed;
    void OnDisable() => PianoKey.Pressed -= OnPressed;

    public void StartPiece(int index)
    {
        StopAllCoroutines();
        ResetColors();
        target.Clear();
        if (index < 0 || index >= pieces.Count) return;

        foreach (var raw in pieces[index].notes.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
        {
            string note = raw.Replace("#", "s").Replace("B", "H");
            if (!keys.TryGetValue(note, out var key))
            {
                Debug.LogWarning($"Unbekannte Note: {raw}");
                target.Clear();
                return;
            }
            target.Add(key);
        }
        pieceIndex = index;
        noteIndex = 0;
        ShowNext();
    }

    void OnPressed(PianoKey key)
    {
        PlayCounts.TryGetValue(key.Note, out int n);
        PlayCounts[key.Note] = n + 1;

        if (noteIndex >= target.Count) return; // freies Spielen

        if (key != target[noteIndex])
        {
            noteIndex = 0; // Fehler: von vorne
            onMistake?.Invoke();
            StopAllCoroutines();
            ResetColors();
            StartCoroutine(FlashMistake(key));
            return;
        }

        noteIndex++;
        if (noteIndex < target.Count) { ShowNext(); return; }

        StopAllCoroutines();
        ResetColors();
        CompletedPieces.Add(pieces[pieceIndex].title);
        onPieceCompleted?.Invoke();
        if (autoNext && pieceIndex + 1 < pieces.Count) StartCoroutine(NextPiece());
    }

    void ShowNext()
    {
        StopAllCoroutines();
        ResetColors();
        StartCoroutine(Glow(target[noteIndex]));
    }

    IEnumerator FlashMistake(PianoKey wrongKey)
    {
        if (flashAllKeys)
            foreach (var key in keys.Values) key.visualRenderer.sharedMaterial = wrongMaterial;
        else
            wrongKey.visualRenderer.sharedMaterial = wrongMaterial;

        yield return new WaitForSeconds(flashDuration);
        ShowNext(); // wieder normal, erste Note leuchtet grün
    }

    IEnumerator Glow(PianoKey key)
    {
        yield return new WaitForSeconds(0.15f);
        key.SetGlow(true);
    }

    IEnumerator NextPiece()
    {
        yield return new WaitForSeconds(2f);
        StartPiece(pieceIndex + 1);
    }

    void ResetColors()
    {
        foreach (var pair in normalMaterials) pair.Key.visualRenderer.sharedMaterial = pair.Value;
    }
}