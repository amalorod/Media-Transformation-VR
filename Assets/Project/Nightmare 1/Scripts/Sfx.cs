using UnityEngine;

public static class Sfx
{
    public static void Play(AudioClip clip, Vector3 position, float volume = 1f)
    {
        if (clip != null) AudioSource.PlayClipAtPoint(clip, position, volume);
    }

    public static AudioSource CreateLoop(AudioClip clip, Transform parent)
    {
        if (clip == null) return null;

        var go = new GameObject("Sound " + clip.name);
        go.transform.SetParent(parent, false);
        var source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.minDistance = 0.5f;
        source.maxDistance = 10f;
        return source;
    }
}

[System.Serializable]
public class MoveSound
{
    public AudioClip clip;
    [Range(0f, 1f)] public float volume = 1f;

    AudioSource source;
    float lastMove = -10f;

    public void Tick(bool moved, Transform parent)
    {
        if (clip == null) return;
        if (source == null) source = Sfx.CreateLoop(clip, parent);
        if (moved) lastMove = Time.time;

        source.volume = volume;
        bool shouldPlay = Time.time - lastMove < 0.15f;
        if (shouldPlay && !source.isPlaying) source.Play();
        else if (!shouldPlay && source.isPlaying) source.Pause();
    }
}