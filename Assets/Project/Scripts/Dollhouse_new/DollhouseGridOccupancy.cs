using System.Collections.Generic;
using UnityEngine;

public class DollhouseGridOccupancy : MonoBehaviour
{
    [SerializeField] private Vector2Int[] fixedCells = new Vector2Int[0];

    private readonly Dictionary<Vector2Int, Component> occupied =
        new Dictionary<Vector2Int, Component>();

    public bool TryMove(Component room, Vector2Int from, Vector2Int to)
    {
        if (to.x < 0 || to.x >= 3 || to.y < 0 || to.y >= 3)
            return false;

        if (System.Array.IndexOf(fixedCells, to) >= 0)
            return false;

        if (occupied.TryGetValue(to, out Component occupant) && occupant != room)
            return false;

        if (from != to && occupied.TryGetValue(from, out Component previous)
                       && previous == room)
            occupied.Remove(from);

        occupied[to] = room;
        return true;
    }
}