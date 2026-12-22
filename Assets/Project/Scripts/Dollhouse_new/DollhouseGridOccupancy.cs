using System.Collections.Generic;
using UnityEngine;

public class DollhouseGridOccupancy : MonoBehaviour
{
    [SerializeField] private Vector2Int[] fixedCells = new Vector2Int[0];

    private readonly Dictionary<Vector2Int, Component> occupied =
        new Dictionary<Vector2Int, Component>();


    [System.Serializable]
    private class DoorBlockerEntry
    {
        public Vector2Int cell;
        public GameObject blocker;
    }

    [SerializeField]
    private DoorBlockerEntry[] doorBlockers =
        new DoorBlockerEntry[0];

    private void Awake()
    {
        foreach (var entry in doorBlockers)
        {
            if (entry != null && entry.blocker != null)
                entry.blocker.SetActive(true);
        }
    }

    public bool TryRelease(Component room, Vector2Int cell)
    {
        if (!occupied.TryGetValue(cell, out Component occupant) || occupant != room)
            return false;

        return occupied.Remove(cell);
    }

    public void UpdateDoorBlockers(
        Vector2Int previousCell, Vector2Int currentCell, bool accessOpen)
    {
        foreach (var entry in doorBlockers)
        {
            if (entry == null || entry.blocker == null)
                continue;

            if (entry.cell == currentCell)
                entry.blocker.SetActive(!accessOpen);
            else if (entry.cell == previousCell)
                entry.blocker.SetActive(true);
        }
    }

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