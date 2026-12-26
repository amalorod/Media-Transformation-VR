using System.Collections.Generic;
using UnityEngine;

// Kommt auf ein leeres Objekt an der Dochtspitze (Kerze / Lampe)
public class Wick : MonoBehaviour
{
    public static readonly List<Wick> All = new List<Wick>();

    public GameObject flame;              // Partikel + Licht
    public float igniteRadius = 0.03f;
    public bool startLit;                 // brennt schon beim Spielstart

    [Header("Optional: Tür muss offen sein")]
    public Transform door;
    public float minDoorAngle = 20f;

    [Header("Ausgehen (nur für die Laterne anhaken)")]
    public bool canGoOut;
    public float tiltLimit = 80f;          // Grad
    public float shakeSpeed = 3f;          // m/s
    public float shakeAcceleration = 30f;  // m/s²
    public float shakeTime = 0.15f;        // so lange muss geschüttelt werden (s)
    public float fallSpeed = 2.2f;         // m/s nach unten

    [Header("Sounds (optional)")]
    public AudioClip igniteSound;
    public AudioClip burnLoopSound;
    public AudioClip extinguishSound;

    AudioSource burnLoop;

    public bool IsLit { get; private set; }

    void SetLoop(bool on)
    {
        if (burnLoop == null) burnLoop = Sfx.CreateLoop(burnLoopSound, transform);
        if (burnLoop == null) return;
        if (on) burnLoop.Play();
        else burnLoop.Stop();
    }

    Quaternion doorClosed;
    Vector3 localUp, lastPosition, velocity;
    float litTime, stress;
    Transform player;

    void Awake()
    {
        if (door != null) doorClosed = door.localRotation;
        localUp = transform.InverseTransformDirection(Vector3.up);
        flame.SetActive(false);
    }

    void Start()
    {
        var controller = FindFirstObjectByType<CharacterController>();
        if (controller != null) player = controller.transform;

        if (startLit)
        {
            IsLit = true;
            litTime = Time.time;
            flame.SetActive(true);
            SetLoop(true);
        }
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    float Tilt => Vector3.Angle(transform.TransformDirection(localUp), Vector3.up);

    public void TryLight()
    {
        if (IsLit) return;
        if (door != null && Quaternion.Angle(door.localRotation, doorClosed) < minDoorAngle) return;
        if (canGoOut && Tilt > tiltLimit) return;

        IsLit = true;
        litTime = Time.time;
        stress = 0f;
        flame.SetActive(true);
        Sfx.Play(igniteSound, transform.position);
        SetLoop(true);
    }

    public void Extinguish()
    {
        if (IsLit) Sfx.Play(extinguishSound, transform.position);
        SetLoop(false);
        IsLit = false;
        flame.SetActive(false);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Position relativ zum Spieler, damit Laufen und Drehen nicht zählen
        Vector3 position = player != null ? player.InverseTransformPoint(transform.position) : transform.position;
        Vector3 step = position - lastPosition;
        lastPosition = position;
        if (step.magnitude > 1f) { velocity = Vector3.zero; return; }  // Teleport

        Vector3 previous = velocity;
        velocity = Vector3.Lerp(velocity, step / dt, 1f - Mathf.Exp(-15f * dt));

        if (!IsLit || !canGoOut || Time.time - litTime < 0.5f) return;

        float acceleration = (velocity - previous).magnitude / dt;
        bool shaking = velocity.magnitude > shakeSpeed || acceleration > shakeAcceleration;
        stress = shaking ? stress + dt : Mathf.Max(0f, stress - dt * 0.5f);

        if (Tilt > tiltLimit || stress > shakeTime || velocity.y < -fallSpeed)
            Extinguish();
    }
}