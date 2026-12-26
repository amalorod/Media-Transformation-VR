using UnityEngine;

public class IgnorePlayer : MonoBehaviour
{
    void Start()
    {
        var player = FindFirstObjectByType<CharacterController>();
        if (player == null) return;

        foreach (var c in GetComponentsInChildren<Collider>())
            Physics.IgnoreCollision(c, player, true);
    }
}