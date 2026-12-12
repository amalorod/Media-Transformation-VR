using UnityEngine;
using UnityEngine.XR;

public class PianoTip : MonoBehaviour
{
    public XRNode hand = XRNode.RightHand; // für die Vibration
    public LayerMask keyLayer;
    public float radius = 0.006f;

    readonly Collider[] hits = new Collider[8];
    PianoKey current;

    void Update()
    {
        PianoKey next = FindKey();
        if (next == current) return;

        if (current) current.Release();
        if (next)
        {
            next.Press();
            InputDevices.GetDeviceAtXRNode(hand).SendHapticImpulse(0, 0.3f, 0.03f);
        }
        current = next;
    }

    PianoKey FindKey()
    {
        int count = Physics.OverlapSphereNonAlloc(transform.position, radius, hits,
                                                  keyLayer, QueryTriggerInteraction.Collide);
        PianoKey best = null;
        float bestScore = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            if (!hits[i].TryGetComponent(out PianoKey key)) continue;

            // Reihenfolge: schwarz vor weiß, dann aktuelle Taste, dann die nächste
            float score = (key.isBlack ? 0f : 10f) + (key == current ? 0f : 1f)
                        + Vector3.Distance(transform.position, hits[i].ClosestPoint(transform.position));

            if (score < bestScore) { best = key; bestScore = score; }
        }
        return best;
    }

    void OnDisable()
    {
        if (current) current.Release();
        current = null;
    }
}
