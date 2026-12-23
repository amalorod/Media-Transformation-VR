using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
public class DollhouseOfficeGridTest : MonoBehaviour
{
    [SerializeField] private Transform gridOrigin;
    [SerializeField] private Transform worldGridOrigin;
    [SerializeField] private Transform worldRoom;

    [SerializeField] private Transform worldFloorCenterReference;

    [SerializeField] private bool startsOnBoard = true;
    [SerializeField] private Quaternion savedRotationInGrid = Quaternion.identity;
    [SerializeField] private Vector3 savedFloorCenterInRoom;

    [SerializeField] private Transform placedRoomsParent;
    private Transform looseParent;

    [ContextMenu("Save Grid Reference")]
    private void SaveGridReference()
    {
        savedRotationInGrid =
            Quaternion.Inverse(gridOrigin.rotation) * transform.rotation;

        savedFloorCenterInRoom = transform.InverseTransformPoint(
            gridOrigin.TransformPoint(CellCenter(startCell)));
    }

    private Quaternion worldStartRotationInGrid;
    private Vector3 worldFloorCenterInRoom;

    private const float CellSize = 0.25f;

    [SerializeField] private Vector2Int startCell = new Vector2Int(2, 0);

    private Vector2Int lastCell;
    private int lastQuarterTurn;
    private DollhouseGridOccupancy occupancy;

    private int GetNearestQuarterTurn()
    {
        Quaternion heldInGrid =
            Quaternion.Inverse(gridOrigin.rotation) * transform.rotation;

        int bestTurn = 0;
        float bestAngle = float.PositiveInfinity;

        for (int i = 0; i < 4; i++)
        {
            Quaternion candidate =
                Quaternion.AngleAxis(i * 90f, Vector3.up) * rightRotationInGrid;

            float angle = Quaternion.Angle(heldInGrid, candidate);
            if (angle < bestAngle)
            {
                bestAngle = angle;
                bestTurn = i;
            }
        }

        return bestTurn;
    }

    private XRGrabInteractable grab;
    private Rigidbody body;
    private Quaternion rightRotationInGrid;
    private Vector3 floorCenterInRoom;


    private void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        body = GetComponent<Rigidbody>();

        if (gridOrigin == null)
        {
            Debug.LogError("GridOrigin im Inspector zuweisen.", this);
            enabled = false;
            return;
        }

        // Die im Editor ausgerichtete Pose liefert den Pivot-Versatz.
        rightRotationInGrid = Quaternion.Inverse(gridOrigin.rotation)
                              * transform.rotation;
        floorCenterInRoom = transform.InverseTransformPoint(
            gridOrigin.TransformPoint(CellCenter(startCell)));

        if (!startsOnBoard)
        {
            rightRotationInGrid = savedRotationInGrid;
            floorCenterInRoom = savedFloorCenterInRoom;
        }

        if (worldGridOrigin != null && worldRoom != null)
        {
            worldStartRotationInGrid =
                Quaternion.Inverse(worldGridOrigin.rotation) * worldRoom.rotation;

            Vector3 floorCenter = worldFloorCenterReference != null
            ? worldFloorCenterReference.position
            : worldGridOrigin.TransformPoint(WorldCellCenter(startCell));

            worldFloorCenterInRoom = worldRoom.InverseTransformPoint(floorCenter);

            Debug.Log($"{name}: Startzelle {startCell}, Weltmitte im Raster {WorldCellCenter(startCell)}, Ursprung {worldGridOrigin.name}", this);
        }

        lastCell = startsOnBoard ? startCell : new Vector2Int(-1, -1);
        occupancy = gridOrigin.GetComponent<DollhouseGridOccupancy>();

        if (occupancy == null ||
            (startsOnBoard && !occupancy.TryMove(this, startCell, startCell)))
        {
            Debug.LogError($"Grid-Belegung fehlt oder Startzelle {startCell} ist blockiert.", this);
            enabled = false;
        }
    }


    private void OnEnable()
    {
        grab.selectEntered.AddListener(OnGrabbed);
        grab.selectExited.AddListener(OnReleased);
    }

    private void OnDisable()
    {
        if (grab == null)
            return;

        grab.selectEntered.RemoveListener(OnGrabbed);
        grab.selectExited.RemoveListener(OnReleased);
    }


    private void OnGrabbed(SelectEnterEventArgs args)
    {
        if (lastCell.x < 0 || !occupancy.TryRelease(this, lastCell))
            return;

        Vector2Int previousCell = lastCell;
        lastCell = new Vector2Int(-1, -1);
        lastQuarterTurn = 0;

        // Die bisherige Öffnung schließen, sobald die Zelle frei ist.
        occupancy.UpdateDoorBlockers(previousCell, previousCell, false);

        if (worldRoom != null)
            worldRoom.gameObject.SetActive(false);
    }

    private void OnReleased(SelectExitEventArgs args)
    {
        Vector3 floor = gridOrigin.InverseTransformPoint(
            transform.TransformPoint(floorCenterInRoom));

        var requestedCell = new Vector2Int(
            Mathf.FloorToInt(floor.x / CellSize),
            Mathf.FloorToInt(floor.z / CellSize));

        StartCoroutine(SnapAfterRelease(requestedCell, GetNearestQuarterTurn()));
    }

    private IEnumerator SnapAfterRelease(Vector2Int cell, int quarterTurn)
    {
        // XR zuerst das Loslassen abschließen lassen.
        yield return null;

        if (grab.isSelected)
            yield break;

        if (!occupancy.TryMove(this, lastCell, cell))
        {
            // Kein Snap: Das Modul bleibt greifbar und kann auf der Ablage landen.
            body.isKinematic = false;
            body.useGravity = true;
            yield break;
        }

        if (placedRoomsParent != null)
            transform.SetParent(placedRoomsParent, true);

        Vector2Int previousCell = lastCell;
        Quaternion turn = Quaternion.AngleAxis(quarterTurn * 90f, Vector3.up);

        body.useGravity = false;
        body.isKinematic = true;

        transform.rotation = gridOrigin.rotation * turn * rightRotationInGrid;

        Vector3 targetCenter = gridOrigin.TransformPoint(CellCenter(cell));
        transform.position +=
            targetCenter - transform.TransformPoint(floorCenterInRoom);

        lastCell = cell;
        lastQuarterTurn = quarterTurn;

        // Immer synchronisieren, auch beim erneuten Einsetzen in dieselbe Zelle.
        SyncWorldRoom(cell, turn);

        int requiredTurn = cell.x == startCell.x ? 0 : 2;
        bool accessOpen = quarterTurn == requiredTurn;
        occupancy.UpdateDoorBlockers(previousCell, cell, accessOpen);
    }

    private static Vector3 CellCenter(Vector2Int cell)
    {
        return new Vector3((cell.x + 0.5f) * CellSize, 0f,
                           (cell.y + 0.5f) * CellSize);
    }

    private void OnDrawGizmos()
    {
        if (gridOrigin == null)
            return;

        Gizmos.color = Color.blue;
        float edge = 3 * CellSize;
        for (int i = 0; i <= 3; i++)
        {
            float line = i * CellSize;
            Gizmos.DrawLine(
                gridOrigin.TransformPoint(new Vector3(line, 0.002f, 0f)),
                gridOrigin.TransformPoint(new Vector3(line, 0.002f, edge)));
            Gizmos.DrawLine(
                gridOrigin.TransformPoint(new Vector3(0f, 0.002f, line)),
                gridOrigin.TransformPoint(new Vector3(edge, 0.002f, line)));
        }
    }

    private void SyncWorldRoom(Vector2Int cell, Quaternion turn)
    {
        if (worldGridOrigin == null || worldRoom == null)
            return;

        worldRoom.rotation = worldGridOrigin.rotation * turn * worldStartRotationInGrid;

        Vector3 targetCenter = worldGridOrigin.TransformPoint(WorldCellCenter(cell));
        worldRoom.position += targetCenter - worldRoom.TransformPoint(worldFloorCenterInRoom);
        worldRoom.gameObject.SetActive(true);
        Debug.Log(
    $"{name}: Zielzelle {cell}, " +
    $"Sollmitte lokal {WorldCellCenter(cell).ToString("F3")}, " +
    $"berechnete Bodenmitte lokal " +
    $"{worldGridOrigin.InverseTransformPoint(worldRoom.TransformPoint(worldFloorCenterInRoom)).ToString("F3")}, " +
    $"Pivot lokal {worldGridOrigin.InverseTransformPoint(worldRoom.position).ToString("F3")}",
    this);
    }

    private static Vector3 WorldCellCenter(Vector2Int cell)
    {
        const float cellSize = 5f;
        return new Vector3(
            (cell.x + 0.5f) * cellSize,
            0f,
            (cell.y + 0.5f) * cellSize
        );
    }
}