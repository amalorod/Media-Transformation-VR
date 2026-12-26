using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class ObjectSounds : MonoBehaviour
{
    public AudioClip grabSound;
    public AudioClip impactSound;
    public float minImpactSpeed = 0.5f;

    XRGrabInteractable grab;
    float lastImpact;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        if (grab != null) grab.selectEntered.AddListener(args => Sfx.Play(grabSound, transform.position));
    }

    void OnCollisionEnter(Collision collision)
    {
        if (Time.timeSinceLevelLoad < 1f || Time.time - lastImpact < 0.15f) return;

        float speed = collision.relativeVelocity.magnitude;
        if (speed < minImpactSpeed) return;

        lastImpact = Time.time;
        Sfx.Play(impactSound, transform.position, Mathf.Clamp01(speed / 3f));
    }
}