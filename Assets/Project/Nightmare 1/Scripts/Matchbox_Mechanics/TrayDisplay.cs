using UnityEngine;

// Kommt auf den Tray. Zeigt so viele Deko-Hölzer, wie im Vorrat sind.
public class TrayDisplay : MonoBehaviour
{
    [Tooltip("Deko-Streichhölzer im Tray (nur Mesh, keine Komponenten)")]
    public GameObject[] visualMatches;

    void Update()
    {
        for (int i = 0; i < visualMatches.Length; i++)
            visualMatches[i].SetActive(i < Match.Stock);
    }
}