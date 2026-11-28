using System.Collections.Generic;
using UnityEngine;

/// <summary>Scene-lifetime relationship values for Tag 1.</summary>
[DisallowMultipleComponent]
public sealed class Tag1RelationshipState : MonoBehaviour
{
    [SerializeField] private int torvaldTrust;
    [SerializeField] private int torvaldSuspicion;
    [SerializeField] private List<string> appliedTorvaldChoiceIds = new List<string>();

    public int TorvaldTrust => torvaldTrust;
    public int TorvaldSuspicion => torvaldSuspicion;

    /// <summary>Applies a stable choice ID at most once during this scene.</summary>
    public bool ApplyTorvaldChoice(string choiceId, int trustDelta, int suspicionDelta)
    {
        if (string.IsNullOrEmpty(choiceId))
            return false;

        if (appliedTorvaldChoiceIds == null)
            appliedTorvaldChoiceIds = new List<string>();

        if (appliedTorvaldChoiceIds.Contains(choiceId))
            return false;

        appliedTorvaldChoiceIds.Add(choiceId);
        torvaldTrust += trustDelta;
        torvaldSuspicion += suspicionDelta;
        return true;
    }
}
