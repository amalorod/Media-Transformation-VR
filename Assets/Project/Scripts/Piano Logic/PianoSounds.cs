using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Muss in Assets/Editor liegen
public static class PianoSounds
{
    [MenuItem("Tools/Piano Sounds zuweisen")]
    static void Assign()
    {
        var clips = AssetDatabase.FindAssets("t:AudioClip")
            .Select(AssetDatabase.GUIDToAssetPath)
            .ToList();
        var keys = Object.FindObjectsByType<PianoKey>(FindObjectsSortMode.None);
        int assigned = 0;

        foreach (var key in keys)
        {
            string prefix = key.name.Substring(0, 7); // z. B. "Key_069"
            string path = clips.FirstOrDefault(p => Path.GetFileName(p).StartsWith(prefix));
            if (path == null) continue;

            Undo.RecordObject(key.audioSource, "Piano Sounds");
            key.audioSource.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            EditorUtility.SetDirty(key.audioSource);
            assigned++;
        }

        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log($"{assigned} von {keys.Length} Tasten haben einen Sound. " +
                  $"AudioClips im Projekt: {clips.Count}");
    }
}
