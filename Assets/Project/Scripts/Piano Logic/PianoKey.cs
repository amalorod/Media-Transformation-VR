using System;
using UnityEngine;

public class PianoKey : MonoBehaviour
{
    public static event Action<PianoKey> Pressed;

    public Transform visual;
    public Renderer visualRenderer;
    public AudioSource audioSource;
    public Material glowMaterial;
    public Vector3 pressAxis = Vector3.right;
    public float pressAngle = 2.5f;
    public bool isBlack;

    // "Key_060_C4" -> "C4"
    public string Note => name.Split('_')[2];

    int holders;
    Quaternion restRotation;
    Material normalMaterial;

    void Awake()
    {
        restRotation = visual.localRotation;
        normalMaterial = visualRenderer.sharedMaterial;
    }

    public void Press()
    {
        if (++holders > 1) return;
        visual.localRotation = restRotation * Quaternion.AngleAxis(pressAngle, pressAxis);
        audioSource.volume = 1f;
        audioSource.Play();
        Pressed?.Invoke(this);
    }

    public void Release()
    {
        if (--holders > 0) return;
        visual.localRotation = restRotation;
    }

    public void SetGlow(bool on)
    {
        visualRenderer.sharedMaterial = on ? glowMaterial : normalMaterial;
    }

    void Update()
    {
        if (holders == 0 && audioSource.isPlaying)
        {
            audioSource.volume -= 8f * Time.deltaTime;
            if (audioSource.volume <= 0f) audioSource.Stop();
        }
    }
}
