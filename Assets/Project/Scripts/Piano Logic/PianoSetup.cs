using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Muss in Assets/Editor liegen
public static class PianoSetup
{
    [MenuItem("Tools/Piano einrichten")]
    static void Setup()
    {
        var root = Selection.activeGameObject;
        if (!root) { Debug.LogError("Erst das Piano in der Hierarchy auswählen."); return; }

        int layer = LayerMask.NameToLayer("PianoKeys");
        if (layer < 0) { Debug.LogError("Erst den Layer 'PianoKeys' anlegen."); return; }

        if (PrefabUtility.IsPartOfPrefabInstance(root))
            PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(root),
                PrefabUnpackMode.Completely, InteractionMode.UserAction);

        var glow = GlowMaterial();
        var meshes = root.GetComponentsInChildren<MeshFilter>()
            .Where(m => Regex.IsMatch(m.name, @"^Key_\d{3}_") && !m.GetComponentInParent<PianoKey>())
            .ToList();
        int missing = 0;

        foreach (var mf in meshes)
        {
            Transform visual = mf.transform;
            var go = new GameObject(visual.name) { layer = layer };
            Undo.RegisterCreatedObjectUndo(go, "Piano einrichten");
            go.transform.SetParent(visual.parent, false);
            go.transform.localPosition = visual.localPosition;
            go.transform.localRotation = visual.localRotation;
            go.transform.localScale = visual.localScale;
            Undo.SetTransformParent(visual, go.transform, "Piano einrichten");
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            visual.localScale = Vector3.one;
            visual.name = "Visual";

            // Achsen selbst bestimmen, damit der FBX-Import egal ist
            Bounds b = mf.sharedMesh.bounds;
            Vector3 scale = go.transform.lossyScale;
            Vector3 localUp = go.transform.InverseTransformDirection(Vector3.up);
            int up = Mathf.Abs(localUp.x) > 0.7f ? 0 : Mathf.Abs(localUp.y) > 0.7f ? 1 : 2;
            float upSign = Mathf.Sign(localUp[up]);
            int a = (up + 1) % 3, c = (up + 2) % 3;
            int length = b.size[a] * Mathf.Abs(scale[a]) > b.size[c] * Mathf.Abs(scale[c]) ? a : c;

            Vector3 upDir = Vector3.zero; upDir[up] = upSign;
            Vector3 front = Vector3.zero; front[length] = Mathf.Sign(b.center[length]);

            // Trigger: beginnt 3 mm unter der Oberfläche, 5 cm tief
            float meter = 1f / Mathf.Abs(scale[up]);
            Vector3 center = b.center, size = b.size;
            center[up] = b.center[up] + upSign * (b.extents[up] - 0.028f * meter);
            size[up] = 0.05f * meter;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = center;
            box.size = size;

            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.clip = FindClip(go.name);
            if (!source.clip) missing++;

            var key = go.AddComponent<PianoKey>();
            key.visual = visual;
            key.visualRenderer = mf.GetComponent<Renderer>();
            key.audioSource = source;
            key.glowMaterial = glow;
            key.pressAxis = Vector3.Cross(front, -upDir); // Vorderkante kippt nach unten
            key.isBlack = key.Note.Contains("s");
        }

        if (!root.GetComponent<PianoLessons>()) Undo.AddComponent<PianoLessons>(root);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log($"{meshes.Count} Tasten eingerichtet, {missing} ohne Sound.");
    }

    static AudioClip FindClip(string name)
    {
        string path = AssetDatabase.FindAssets(name + " t:AudioClip")
            .Select(AssetDatabase.GUIDToAssetPath)
            .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == name);
        return path == null ? null : AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }

    static Material GlowMaterial()
    {
        const string path = "Assets/PianoGlow.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat) return mat;

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");
        mat = new Material(shader) { color = new Color(0.2f, 0.8f, 0.3f) };
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", new Color(0.1f, 0.8f, 0.2f));
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
