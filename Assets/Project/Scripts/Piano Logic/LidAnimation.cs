using System.Collections;
using UnityEngine;

// Spielt einen Clip einmal ab. Gehört auf das GrandPiano.
public class LidAnimation : MonoBehaviour
{
    public AnimationClip openClip;
    bool opened;

    void Start() => openClip.SampleAnimation(gameObject, 0); // geschlossen

    [ContextMenu("Öffnen testen")]
    public void Open()
    {
        if (opened) return;
        opened = true;
        StartCoroutine(Animate());
    }

    IEnumerator Animate()
    {
        for (float t = 0; t < openClip.length; t += Time.deltaTime)
        {
            openClip.SampleAnimation(gameObject, t);
            yield return null;
        }
        openClip.SampleAnimation(gameObject, openClip.length);
    }
}
