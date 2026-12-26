using System.Collections.Generic;
using UnityEngine;

// Reibefläche an der Seite der Schachtel (auf beide Seiten legen)
[RequireComponent(typeof(BoxCollider))]
public class Striker : MonoBehaviour
{
    public static readonly List<Striker> All = new List<Striker>();

    public ParticleSystem sparks;
    public BoxCollider Area { get; private set; }

    void Awake() => Area = GetComponent<BoxCollider>();
    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);
}