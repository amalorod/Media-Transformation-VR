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

    private Quaternion worldStartRotationInGrid;
    private Vector3 worldFloorCenterInRoom;

    private const float CellSize = 0.25f;

    [SerializeField] private Vector2Int startCell = new Vector2Int(2, 0);

    private Vector2Int lastCell;
    private DollhouseGridOccupancy occupancy;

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

        if (worldGridOrigin != null && worldRoom != null)
        {
            worldStartRotationInGrid =
                Quaternion.Inverse(worldGridOrigin.rotation) * worldRoom.rotation;

            worldFloorCenterInRoom = worldRoom.InverseTransformPoint(
                worldGridOrigin.TransformPoint(WorldCellCenter(startCell)));

            Debug.Log($"{name}: Startzelle {startCell}, Weltmitte im Raster {WorldCellCenter(startCell)}, Ursprung {worldGridOrigin.name}", this);
        }

        lastCell = startCell;
        occupancy = gridOrigin.GetComponent<DollhouseGridOccupancy>();

        if (occupancy == null || !occupancy.TryMove(this, startCell, startCell))
        {
            Debug.LogError($"Grid-Belegung fehlt oder Startzelle {startCell} ist blockiert.", this);
            enabled = false;
        }
    }


    private void OnEnable() => grab.selectExited.AddListener(OnReleased);
    private void OnDisable() => grab.selectExited.RemoveListener(OnReleased);

    private void OnReleased(SelectExitEventArgs args)
    {
        Vector3 floor = gridOrigin.InverseTransformPoint(
            transform.TransformPoint(floorCenterInRoom));

        var requestedCell = new Vector2Int(
            Mathf.FloorToInt(floor.x / CellSize),
            Mathf.FloorToInt(floor.z / CellSize));

        StartCoroutine(SnapAfterRelease(requestedCell));
    }

    private IEnumerator SnapAfterRelease(Vector2Int cell)
    {
        // XR zuerst das Loslassen abschließen lassen.
        yield return null;
        if (grab.isSelected)
            yield break;

        if (!occupancy.TryMove(this, lastCell, cell))
            cell = lastCell;

        Quaternion turn = cell.x != startCell.x
            ? Quaternion.AngleAxis(180f, Vector3.up)
            : Quaternion.identity;

        body.useGravity = false;
        body.isKinematic = true;
        transform.rotation = gridOrigin.rotation * turn * rightRotationInGrid;

        Vector3 targetCenter = gridOrigin.TransformPoint(CellCenter(cell));
        transform.position += targetCenter - transform.TransformPoint(floorCenterInRoom);
        if (cell != lastCell)
            SyncWorldRoom(cell, Quaternion.identity);
        lastCell = cell;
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
    }

    private static Vector3 WorldCellCenter(Vector2Int cell)
    {
        return new Vector3(
            -2.5f + 5f * cell.x,
            0f,
            -12.5f + 5f * cell.y
        );
    }
}