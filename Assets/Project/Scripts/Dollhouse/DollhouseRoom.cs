using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Puppenhaus-Raum (Miniatur) für die Nora-Mechanik.
/// Räume stehen plan zum Boden, richten sich in 90°-Schritten aus,
/// können außerhalb des Boards abgelegt werden und synchronisieren
/// ihre finale Position mit der lebensgroßen Welt.
/// </summary>
[RequireComponent(typeof(Collider))]
[RequireComponent(typeof(Rigidbody))]
public class DollhouseRoom : MonoBehaviour
{
    [Header("Grid & Board")]
    [SerializeField] private DollhouseGrid grid;

    [Header("XR Interaktion")]
    [SerializeField] private XRGrabInteractable grabInteractable;

    [Header("Raumgröße (in Grid-Zellen)")]
    [SerializeField] private int width = 1;
    [SerializeField] private int depth = 1;

    [Header("Fester Story-Slot")]
    [SerializeField] private DollhouseRoomSlotType requiredSlotType = DollhouseRoomSlotType.None;
    [SerializeField] private Transform moduleSnapAnchor;
    [SerializeField] private bool useFixedSlotPlacement;

    [Header("Magnetic Snap")]
    [FormerlySerializedAs("snapDistance")]
    [SerializeField] private float doorSnapDistance = 0.04f;

    [Header("Nora / Spieler-Standort")]
    [Tooltip("Ist dies der Raum, in dem Nora sich aktuell physisch befindet?")]
    [SerializeField] private bool isPlayerCurrentRoom = false;

    [Tooltip("Wenn aktiv, kann der Raum, in dem Nora steht, nicht angehoben werden.")]
    [SerializeField] private bool lockWhenPlayerInside = true;

    [Header("Welt-Synchronisation")]
    [SerializeField] private Transform worldRoom;
    [SerializeField] private Transform worldGridOrigin;
    [SerializeField] private float worldScaleFactor = 20f;
    [SerializeField] private int floorIndex = 0;
    [SerializeField] private float worldFloorHeight = 3f;
    [SerializeField] private float worldYawOffsetDegrees;

    [Tooltip("Optionale Bodenreferenz des WorldRoom. Ihre Oberkante (Collider, sonst Renderer) wird auf die Soll-Bodenhöhe gesetzt.")]
    [SerializeField] private Transform worldFloorReference;

    [SerializeField] private WorldDoorSocketMapping[] worldDoorSocketMappings;

    [System.Serializable]
    private class WorldDoorSocketMapping
    {
        [SerializeField] private DoorSocket miniSocket;
        [SerializeField] private Transform worldSocket;

        public DoorSocket MiniSocket => miniSocket;
        public Transform WorldSocket => worldSocket;
    }

    [Tooltip("World-Raum deaktivieren, wenn die Miniatur außerhalb des Grids liegt.")]
    [SerializeField] private bool hideWorldRoomWhenOffGrid = false;

    [Header("Tür-Verbindungen")]
    [SerializeField] private DoorSocket[] doorSockets;
    [Tooltip("Wenn aktiv, werden die DoorSockets beim Platzieren auf den ModuleSnapAnchor gesetzt. Deaktivieren, wenn die lokale Socket-Position dem sichtbaren Visual folgen soll.")]
    [SerializeField] private bool alignDoorSocketsToModuleSnapAnchor = true;

    private Collider roomCollider;
    private Rigidbody roomRigidbody;
    private bool isPlacedOnGrid = false;
    private bool hasWarnedMissingWorldFloorReference = false;
    private Vector3 placementPreviewPosition;
    private Quaternion placementPreviewRotation;

    public int Width => width;
    public int Depth => depth;
    public int FloorIndex => floorIndex;
    public DollhouseRoomSlotType RequiredSlotType => requiredSlotType;
    public Transform ModuleSnapAnchor => moduleSnapAnchor;
    public Vector3 ModuleSnapAnchorPosition => moduleSnapAnchor != null ? moduleSnapAnchor.position : transform.position;
    public bool IsPlacedOnGrid => isPlacedOnGrid;
    public bool IsPlayerCurrentRoom => isPlayerCurrentRoom;
    public bool HasValidPlacementPreview { get; private set; }
    public Vector3 PlacementPreviewPosition => placementPreviewPosition;
    public Quaternion PlacementPreviewRotation => placementPreviewRotation;

    private void Awake()
    {
        roomCollider = GetComponent<Collider>();
        roomRigidbody = GetComponent<Rigidbody>();

        if (grabInteractable == null)
        {
            grabInteractable = GetComponent<XRGrabInteractable>();
        }

        if (doorSockets == null || doorSockets.Length == 0)
        {
            doorSockets = GetComponentsInChildren<DoorSocket>();
        }

        ConfigureGrabSettings();
    }

    private void Start()
    {
        SnapUprightAndQuantizeRotation();
        if (requiredSlotType == DollhouseRoomSlotType.None)
        {
            TryPlaceOnGridOrTable();
        }
        else
        {
            if (grid != null)
                grid.ClearRoom(this);
            isPlacedOnGrid = false;
            if (worldRoom != null)
                worldRoom.gameObject.SetActive(false);
            SetOffGridPhysics();
        }
        CheckDoorConnections();
        UpdateWorldRoom();
    }

    private void OnEnable()
    {
        if (grabInteractable == null)
            return;

        grabInteractable.selectEntered.AddListener(OnGrabbed);
        grabInteractable.selectExited.AddListener(OnReleased);
    }

    private void OnDisable()
    {
        if (grabInteractable == null)
            return;

        grabInteractable.selectEntered.RemoveListener(OnGrabbed);
        grabInteractable.selectExited.RemoveListener(OnReleased);
    }

    private void LateUpdate()
    {
        if (grabInteractable == null || !grabInteractable.isSelected)
        {
            HasValidPlacementPreview = false;
            return;
        }

        if (grid != null)
        {
            // Während des Greifens X/Z-Neigung entfernen; Y bleibt frei drehbar.
            Quaternion boardRotation = grid.transform.rotation;
            Quaternion boardLocalRotation =
                Quaternion.Inverse(boardRotation) * transform.rotation;

            transform.rotation = boardRotation * Quaternion.Euler(
                0f,
                boardLocalRotation.eulerAngles.y,
                0f
            );
        }

        UpdatePlacementPreview();
    }

    private void ConfigureGrabSettings()
    {
        if (grabInteractable == null)
            return;

        // Verhindert ein starkes Springen zum Controller beim Greifen.
        grabInteractable.useDynamicAttach = true;
        grabInteractable.throwOnDetach = false;

        if (isPlayerCurrentRoom && lockWhenPlayerInside)
        {
            grabInteractable.enabled = false;
        }

        // requireDirectHandGrab wird derzeit bewusst nicht automatisch
        // auf Interaction Layers angewendet.
        // Die Layer-Konfiguration erfolgt im Unity-Inspector.
    }

    private void OnGrabbed(SelectEnterEventArgs args)
    {
        if (requiredSlotType != DollhouseRoomSlotType.None)
        {
            DollhouseRoomSlot.ReleaseOccupiedSlot(this);
            DollhouseRoomSlot.SetHeldModule(this);
            if (worldRoom != null)
                worldRoom.gameObject.SetActive(false);
        }

        // XRGrabInteractable switches the Rigidbody to its configured movement type.
        // Do not compete with that transition while the object is selected.
        HasValidPlacementPreview = false;

        if (grid != null && isPlacedOnGrid)
        {
            grid.ClearRoom(this);
            isPlacedOnGrid = false;
        }

        CheckDoorConnections();
    }

    private void OnReleased(SelectExitEventArgs args)
    {
        if (requiredSlotType != DollhouseRoomSlotType.None)
        {
            ReleaseToRequiredSlot();
            return;
        }

        SnapUprightAndQuantizeRotation();
        HasValidPlacementPreview = false;

        // Außerhalb des Grids findet keinerlei Grid- oder World-Synchronisierung statt.
        if (!IsInsideGrid())
        {
            if (grid != null)
                grid.ClearRoom(this);

            isPlacedOnGrid = false;
            if (grid != null && grid.transform.parent != null &&
                transform.parent == grid.transform.parent)
            {
                DetachFromBoard();
            }

            SetOffGridPhysics();

            if (hideWorldRoomWhenOffGrid && worldRoom != null)
                worldRoom.gameObject.SetActive(false);

            CheckDoorConnections();
            return;
        }

        // Auf dem Board bleibt der Raum kinematisch; zuerst wird die Zielzelle belegt.
        SetGridPhysics();
        if (TryPlaceOnGrid())
        {
            TryMagneticSnap();
            if (!TryPlaceAtCurrentPosition())
            {
                Debug.LogWarning(
                    $"The snapped position for {name} could not be represented by a free grid footprint; keeping the socket-aligned position.",
                    this);
            }
        }

        CheckDoorConnections();
        UpdateWorldRoom();
    }

    private void ReleaseToRequiredSlot()
    {
        DollhouseRoomSlot slot = DollhouseRoomSlot.FindCompatibleSlot(this, ModuleSnapAnchorPosition);
        if (slot != null && TryPlaceInSlot(slot, true))
        {
            DollhouseRoomSlot.ClearHeldModule(this);
            return;
        }

        if (grid != null)
            grid.ClearRoom(this);

        isPlacedOnGrid = false;
        if (grid != null && grid.transform.parent != null &&
            transform.parent == grid.transform.parent)
        {
            DetachFromBoard();
        }

        if (worldRoom != null)
            worldRoom.gameObject.SetActive(false);

        SetOffGridPhysics();
        CheckDoorConnections();
        DollhouseRoomSlot.ClearHeldModule(this);
    }

    private bool TryPlaceInSlot(DollhouseRoomSlot slot, bool requireSnapDistance)
    {
        if (slot == null ||
            grid == null ||
            moduleSnapAnchor == null ||
            !slot.Matches(this) ||
            slot.Grid != grid ||
            !slot.IsAvailableFor(this) ||
            (requireSnapDistance && !slot.IsWithinSnapRadius(ModuleSnapAnchorPosition)))
        {
            return false;
        }

        // Solve the technical root pose from the visible opening anchors.
        Quaternion targetRotation = slot.SnapTransform.rotation *
                                    Quaternion.Inverse(moduleSnapAnchor.localRotation);
        Vector3 anchorOffset = Vector3.Scale(moduleSnapAnchor.localPosition, transform.localScale);
        Vector3 targetRootPosition = slot.SnapTransform.position - targetRotation * anchorOffset;
        GetSnappedYRotation(targetRotation, out float yRotation);
        // Office keeps its existing fixed-slot behavior; other modules opt in per instance.
        bool fixedSlotPlacement =
            requiredSlotType == DollhouseRoomSlotType.Office || useFixedSlotPlacement;
        int startX = slot.GridX;
        int startZ = slot.GridZ;
        if (!fixedSlotPlacement &&
            (!grid.TryGetGridCoordinates(
                 targetRootPosition,
                 width,
                 depth,
                 yRotation,
                 out startX,
                 out startZ) ||
             startX != slot.GridX ||
             startZ != slot.GridZ))
        {
            return false;
        }

        grid.ClearRoom(this);
        if ((!fixedSlotPlacement && !grid.CanPlaceRoom(this, startX, startZ, yRotation)) ||
            !slot.TryOccupy(this))
        {
            return false;
        }

        transform.SetPositionAndRotation(targetRootPosition, targetRotation);
        grid.OccupyRoom(this, startX, startZ, yRotation);
        SetGridPhysics();
        isPlacedOnGrid = true;

        // Sockets werden auf denselben sichtbaren Türanker gelegt.
        AlignDoorSocketsToGridEdges();
        AttachToBoard();
        if (fixedSlotPlacement)
            AlignVisualRootToBoardSurface();
        HasValidPlacementPreview = false;

        CheckDoorConnections();
        if (fixedSlotPlacement)
        {
            // The walkable room already has its authored world pose. Placement only unlocks it.
            if (worldRoom != null)
                worldRoom.gameObject.SetActive(true);
        }
        else
        {
            UpdateWorldRoom();
        }
        return true;
    }

    private void AlignVisualRootToBoardSurface()
    {
        if (grid == null || grid.transform.parent == null)
            return;

        Transform visualRoot = transform.Find("VisualRoot");
        Transform boardSurface = grid.transform.parent.Find("BoardVisual");
        BoxCollider surfaceCollider = boardSurface != null
            ? boardSurface.GetComponent<BoxCollider>()
            : null;
        if (visualRoot == null || surfaceCollider == null)
            return;

        float boardTop = surfaceCollider.center.y + surfaceCollider.size.y * 0.5f;
        float lowestVisiblePoint = float.PositiveInfinity;
        foreach (Renderer renderer in visualRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                continue;

            Bounds bounds = renderer.localBounds;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 localPoint = new Vector3(
                    (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                    (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                Vector3 boardPoint = boardSurface.InverseTransformPoint(
                    renderer.transform.TransformPoint(localPoint));
                lowestVisiblePoint = Mathf.Min(lowestVisiblePoint, boardPoint.y);
            }
        }

        if (float.IsPositiveInfinity(lowestVisiblePoint))
            return;

        float lift = boardTop + 0.001f - lowestVisiblePoint;
        float boardVerticalScale = boardSurface.TransformVector(Vector3.up).magnitude;
        visualRoot.position += boardSurface.up * lift * boardVerticalScale;
    }

    private void SnapUprightAndQuantizeRotation()
    {
        GetSnappedYRotation(transform.rotation, out float snappedY);
        Quaternion boardRotation = grid != null
            ? grid.transform.rotation
            : Quaternion.identity;

        transform.rotation = boardRotation * Quaternion.Euler(0f, snappedY, 0f);
    }

    private void GetSnappedYRotation(Quaternion rotation, out float snappedY)
    {
        Quaternion boardRotation = grid != null
            ? grid.transform.rotation
            : Quaternion.identity;
        Quaternion boardLocalRotation = Quaternion.Inverse(boardRotation) * rotation;
        snappedY = Mathf.Repeat(Mathf.Round(boardLocalRotation.eulerAngles.y / 90f) * 90f, 360f);
    }

    private void TryPlaceOnGridOrTable()
    {
        if (IsInsideGrid())
        {
            SetGridPhysics();
            TryPlaceOnGrid();
            return;
        }

        isPlacedOnGrid = false;
        SetOffGridPhysics();
    }

    private bool IsInsideGrid()
    {
        if (grid == null)
            return false;

        Vector3 localPosition = grid.transform.InverseTransformPoint(transform.position);
        GetSnappedYRotation(transform.rotation, out float yRotation);
        grid.GetEffectiveDimensions(width, depth, yRotation, out int occupiedWidth, out int occupiedDepth);

        float minX = occupiedWidth * grid.cellSize * 0.5f;
        float minZ = occupiedDepth * grid.cellSize * 0.5f;
        float maxX = (grid.gridWidth - occupiedWidth * 0.5f) * grid.cellSize;
        float maxZ = (grid.gridDepth - occupiedDepth * 0.5f) * grid.cellSize;

        return localPosition.x >= minX && localPosition.x <= maxX &&
               localPosition.z >= minZ && localPosition.z <= maxZ;
    }

    private void UpdatePlacementPreview()
    {
        HasValidPlacementPreview = IsInsideGrid() && TryGetPlacementTarget(
            transform.position,
            out placementPreviewPosition,
            out placementPreviewRotation,
            out _,
            out _);
    }

    private bool TryGetPlacementTarget(
        Vector3 requestedPosition,
        out Vector3 targetPosition,
        out Quaternion targetRotation,
        out int startX,
        out int startZ)
    {
        targetPosition = default;
        targetRotation = transform.rotation;
        startX = -1;
        startZ = -1;

        if (grid == null)
            return false;

        GetSnappedYRotation(transform.rotation, out float yRotation);
        Quaternion boardRotation = grid.transform.rotation;
        targetRotation = boardRotation * Quaternion.Euler(0f, yRotation, 0f);

        if (!grid.TryGetGridCoordinates(
            requestedPosition,
            width,
            depth,
            yRotation,
            out int requestedX,
            out int requestedZ))
        {
            return false;
        }

        if (grid.CanPlaceRoom(this, requestedX, requestedZ, yRotation))
        {
            startX = requestedX;
            startZ = requestedZ;
        }
        else if (!grid.FindNearestValidPosition(
            this,
            requestedX,
            requestedZ,
            yRotation,
            out startX,
            out startZ))
        {
            return false;
        }

        float roomBottomOffset = GetRoomBottomOffset();
        targetPosition = grid.GetWorldPositionForCell(
            startX,
            startZ,
            width,
            depth,
            yRotation,
            roomBottomOffset);
        return true;
    }

    private bool TryPlaceOnGrid()
    {
        if (grid == null)
            return false;

        if (!TryGetPlacementTarget(
            transform.position,
            out Vector3 targetPosition,
            out Quaternion targetRotation,
            out int startX,
            out int startZ))
        {
            GetSnappedYRotation(transform.rotation, out float requestedYRotation);
            if (grid.TryGetGridCoordinates(
                transform.position,
                width,
                depth,
                requestedYRotation,
                out int requestedX,
                out int requestedZ))
            {
                transform.rotation = grid.transform.rotation * Quaternion.Euler(0f, requestedYRotation, 0f);
                transform.position = grid.GetWorldPositionForCell(
                    requestedX,
                    requestedZ,
                    width,
                    depth,
                    requestedYRotation,
                    GetRoomBottomOffset());
                Debug.LogWarning($"No free grid position is available for {name}.", this);
            }

            isPlacedOnGrid = false;
            return false;
        }

        transform.SetPositionAndRotation(targetPosition, targetRotation);
        grid.ClearRoom(this);
        GetSnappedYRotation(targetRotation, out float yRotation);
        grid.OccupyRoom(this, startX, startZ, yRotation);
        SetGridPhysics();
        isPlacedOnGrid = true;
        AlignDoorSocketsToGridEdges();
        AttachToBoard();
        return true;
    }

    private bool TryPlaceAtCurrentPosition()
    {
        GetSnappedYRotation(transform.rotation, out float yRotation);
        if (!IsInsideGrid() || !grid.TryGetGridCoordinates(
            transform.position,
            width,
            depth,
            yRotation,
            out int startX,
            out int startZ))
        {
            return false;
        }

        if (!grid.CanPlaceRoom(this, startX, startZ, yRotation))
            return false;

        grid.OccupyRoom(this, startX, startZ, yRotation);
        isPlacedOnGrid = true;
        AlignDoorSocketsToGridEdges();
        AttachToBoard();
        return true;
    }

    /// <summary>
    /// Setzt jeden Tür-Socket dieses Raums exakt auf die Kante seiner Grid-Fläche
    /// (Seite gemäß DoorSocketSide) und auf eine einheitliche Höhe über dem Grid.
    /// Dadurch liegen gegenüberliegende Sockets benachbarter Räume deckungsgleich,
    /// unabhängig von Collider-Größe oder Neigung des Boards.
    /// </summary>
    private void AlignDoorSocketsToGridEdges()
    {
        if (grid == null || doorSockets == null)
            return;

        if (moduleSnapAnchor != null)
        {
            if (alignDoorSocketsToModuleSnapAnchor)
            {
                foreach (DoorSocket socket in doorSockets)
                {
                    if (socket != null)
                        socket.transform.SetPositionAndRotation(
                            moduleSnapAnchor.position,
                            moduleSnapAnchor.rotation);
                }
            }
            return;
        }

        const float socketGridHeight = 0.02f;
        float halfWidth = width * grid.cellSize * 0.5f;
        float halfDepth = depth * grid.cellSize * 0.5f;
        Vector3 centerGrid = grid.transform.InverseTransformPoint(transform.position);

        foreach (DoorSocket socket in doorSockets)
        {
            if (socket == null)
                continue;

            Vector3 edgeRoom = socket.Side switch
            {
                DoorSocketSide.East => new Vector3(halfWidth, 0f, 0f),
                DoorSocketSide.West => new Vector3(-halfWidth, 0f, 0f),
                DoorSocketSide.North => new Vector3(0f, 0f, halfDepth),
                DoorSocketSide.South => new Vector3(0f, 0f, -halfDepth),
                _ => Vector3.zero
            };

            Vector3 edgeGrid = grid.transform.InverseTransformVector(transform.rotation * edgeRoom);
            Vector3 targetGrid = centerGrid + edgeGrid;
            targetGrid.y = socketGridHeight;
            socket.transform.position = grid.transform.TransformPoint(targetGrid);
        }
    }

    /// <summary>
    /// Hängt den Raum an die Board-Wurzel (Parent des GridAnchor), damit er bei Neigung
    /// und Drehung des Boards mitbewegt wird. Die Welt-Pose bleibt erhalten.
    /// </summary>
    private void AttachToBoard()
    {
        if (grid == null || grid.transform.parent == null)
            return;

        Transform board = grid.transform.parent;
        if (transform.parent != board)
            transform.SetParent(board, true);
    }

    /// <summary>
    /// Löst den Raum wieder von der Board-Wurzel, wenn er vom Grid genommen wird.
    /// </summary>
    private void DetachFromBoard()
    {
        if (grid == null || grid.transform.parent == null)
            return;

        if (transform.parent == grid.transform.parent)
            transform.SetParent(null, true);
    }

    /// <summary>
    /// Abstand zwischen Raum-Ursprung und tiefstem Collider-Punkt, gemessen entlang der
    /// Board-Hochachse. Für Box- und Kugel-Collider wird der tiefste Punkt exakt berechnet.
    ///
    /// Die frühere Näherung über die Welt-AABB hat bei geneigtem Board spürbar zu hoch
    /// platziert: die Welt-AABB eines um 30° gekippten Quaders ist deutlich größer als der
    /// Quader selbst, wodurch der Raum sichtbar über dem Board schwebte.
    /// </summary>
    private float GetRoomBottomOffset()
    {
        Vector3 up = grid.transform.up;

        if (roomCollider is BoxCollider boxCollider)
        {
            Vector3 center = boxCollider.transform.TransformPoint(boxCollider.center);
            Vector3 axisX = boxCollider.transform.TransformVector(
                new Vector3(boxCollider.size.x * 0.5f, 0f, 0f));
            Vector3 axisY = boxCollider.transform.TransformVector(
                new Vector3(0f, boxCollider.size.y * 0.5f, 0f));
            Vector3 axisZ = boxCollider.transform.TransformVector(
                new Vector3(0f, 0f, boxCollider.size.z * 0.5f));

            float supportDistance =
                Mathf.Abs(Vector3.Dot(axisX, up)) +
                Mathf.Abs(Vector3.Dot(axisY, up)) +
                Mathf.Abs(Vector3.Dot(axisZ, up));

            float lowestProjection = Vector3.Dot(center, up) - supportDistance;
            return Vector3.Dot(transform.position, up) - lowestProjection;
        }

        if (roomCollider is SphereCollider sphereCollider)
        {
            Vector3 center = sphereCollider.transform.TransformPoint(sphereCollider.center);
            float radius = sphereCollider.radius * MaxAbsComponent(sphereCollider.transform.lossyScale);
            float lowestProjection = Vector3.Dot(center, up) - radius;
            return Vector3.Dot(transform.position, up) - lowestProjection;
        }

        // Fallback: bisheriges Verhalten über die Welt-AABB.
        Bounds bounds = roomCollider.bounds;
        Vector3 absoluteUp = new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z));
        float aabbSupportDistance = Vector3.Dot(absoluteUp, bounds.extents);
        float aabbLowestProjection = Vector3.Dot(bounds.center, up) - aabbSupportDistance;
        return Vector3.Dot(transform.position, up) - aabbLowestProjection;
    }

    private static float MaxAbsComponent(Vector3 value)
    {
        return Mathf.Max(Mathf.Abs(value.x), Mathf.Max(Mathf.Abs(value.y), Mathf.Abs(value.z)));
    }

    private void SetGridPhysics()
    {
        roomRigidbody.useGravity = false;
        roomRigidbody.isKinematic = true;
    }

    private void SetOffGridPhysics()
    {
        roomRigidbody.isKinematic = false;
        roomRigidbody.useGravity = true;
        roomRigidbody.linearVelocity = Vector3.zero;
        roomRigidbody.angularVelocity = Vector3.zero;
    }

    private void TryMagneticSnap()
    {
        if (doorSockets == null ||
            doorSockets.Length == 0)
        {
            return;
        }

        DoorSocket[] allSockets =
          FindObjectsByType<DoorSocket>();

        DoorSocket nearestOwnSocket = null;
        DoorSocket nearestTargetSocket = null;
        float nearestDistance = float.MaxValue;

        foreach (DoorSocket ownSocket in doorSockets)
        {
            if (ownSocket == null)
                continue;

            foreach (DoorSocket otherSocket in allSockets)
            {
                if (otherSocket == null || otherSocket == ownSocket)
                    continue;

                DollhouseRoom otherRoom = otherSocket.GetComponentInParent<DollhouseRoom>();
                if (otherRoom == null || otherRoom == this || !otherRoom.isPlacedOnGrid ||
                    !ownSocket.IsCompatibleWith(otherSocket))
                {
                    continue;
                }

                float distance = Vector3.Distance(
                    ownSocket.transform.position,
                    otherSocket.transform.position);

                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearestOwnSocket = ownSocket;
                    nearestTargetSocket = otherSocket;
                }
            }
        }

        if (nearestOwnSocket != null &&
            nearestTargetSocket != null &&
            nearestDistance <= doorSnapDistance)
        {
            SnapToDoorSocket(
                nearestOwnSocket,
                nearestTargetSocket
            );
        }
    }

    private void SnapToDoorSocket(
        DoorSocket ownSocket,
        DoorSocket targetSocket)
    {
        Vector3 offset = targetSocket.transform.position - ownSocket.transform.position;
        offset.y = 0f;
        transform.position += offset;

        if (Debug.isDebugBuild)
        {
            float snappedDistance = Vector3.Distance(
                ownSocket.transform.position,
                targetSocket.transform.position);
            if (snappedDistance > 0.001f)
            {
                Debug.LogWarning(
                    $"DoorSocket snap for {name} left a {snappedDistance:F4} m gap (Y is intentionally unchanged).",
                    this);
            }
        }
    }

    private void UpdateWorldRoom()
    {
        if (worldRoom == null || grid == null || worldGridOrigin == null)
        {
            Debug.Log(
                $"[WorldDoorSync] miniRoom={name}: WorldRoom sync skipped (missing {nameof(worldRoom)}, {nameof(grid)}, or {nameof(worldGridOrigin)} reference).",
                this);
            return;
        }

        if (!isPlacedOnGrid)
        {
            if (hideWorldRoomWhenOffGrid)
            {
                worldRoom.gameObject.SetActive(false);
            }

            Debug.Log($"[WorldDoorSync] miniRoom={name}: WorldRoom sync skipped (room is not placed on the grid).", this);
            return;
        }

        worldRoom.gameObject.SetActive(true);

        Vector3 miniLocal = grid.transform.InverseTransformPoint(transform.position);
        Vector3 scaledLocal = new Vector3(
            miniLocal.x * worldScaleFactor,
            0f,
            miniLocal.z * worldScaleFactor
        );
        Vector3 floorOffset = Vector3.up * (floorIndex * worldFloorHeight);
        Vector3 worldPosition = worldGridOrigin.TransformPoint(scaledLocal + floorOffset);

        Debug.Log(
            $"[WorldRoomSync] {name}: room={transform.position}, miniLocal={miniLocal}, scaledLocal={scaledLocal}, origin={worldGridOrigin.position}, world={worldPosition}",
            this);

        worldRoom.position = worldPosition;

        GetSnappedYRotation(transform.rotation, out float yRotation);
        float worldYaw = Mathf.Repeat(
            worldGridOrigin.eulerAngles.y + yRotation + worldYawOffsetDegrees,
            360f);
        worldRoom.rotation = Quaternion.Euler(0f, worldYaw, 0f);

        ApplyWorldFloorHeight();

        AlignWorldRoomToConnectedDoorSocket();
    }

    /// <summary>
    /// Korrigiert ausschließlich die Welt-Y-Position des WorldRoom, sodass die Bodenoberkante
    /// der worldFloorReference auf origin.y + floorIndex * worldFloorHeight liegt.
    /// X und Z bleiben unverändert.
    /// </summary>
    private void ApplyWorldFloorHeight()
    {
        if (!TryGetWorldFloorTopY(out float currentFloorTopY))
        {
            if (!hasWarnedMissingWorldFloorReference)
            {
                hasWarnedMissingWorldFloorReference = true;
                Debug.LogWarning(
                    $"[WorldFloorSync] {name}: worldFloorReference fehlt oder enthält weder Collider noch Renderer. Bisheriges Höhenverhalten bleibt unverändert.",
                    this);
            }

            return;
        }

        float targetFloorTopY = worldGridOrigin.position.y + floorIndex * worldFloorHeight;
        float deltaY = targetFloorTopY - currentFloorTopY;
        worldRoom.position += Vector3.up * deltaY;
    }

    private bool TryGetWorldFloorTopY(out float floorTopY)
    {
        floorTopY = float.MinValue;
        if (worldFloorReference == null)
            return false;

        // Transform-Änderungen müssen für die Collider-Bounds bereits synchronisiert sein.
        Physics.SyncTransforms();

        bool found = false;
        foreach (Collider col in worldFloorReference.GetComponentsInChildren<Collider>())
        {
            floorTopY = found ? Mathf.Max(floorTopY, col.bounds.max.y) : col.bounds.max.y;
            found = true;
        }

        if (found)
            return true;

        foreach (Renderer rend in worldFloorReference.GetComponentsInChildren<Renderer>())
        {
            floorTopY = found ? Mathf.Max(floorTopY, rend.bounds.max.y) : rend.bounds.max.y;
            found = true;
        }

        return found;
    }

    private void AlignWorldRoomToConnectedDoorSocket()
    {
        if (doorSockets == null || doorSockets.Length == 0)
        {
            Debug.Log($"[WorldDoorSync] miniRoom={name}: No connected mapped mini socket (room has no mini sockets).", this);
            return;
        }

        DoorSocket ownMiniSocket = null;
        DoorSocket targetMiniSocket = null;
        Transform ownWorldSocket = null;
        Transform targetWorldSocket = null;
        float nearestMiniDistance = float.MaxValue;
        bool foundConnectedMappedMiniSocket = false;
        bool targetMappingMissing = false;

        DoorSocket[] allSockets = FindObjectsByType<DoorSocket>();
        foreach (DoorSocket miniSocket in doorSockets)
        {
            if (miniSocket == null)
                continue;

            bool hasOwnMapping = TryGetWorldDoorSocket(miniSocket, out Transform mappedOwnWorldSocket);
            string mappedWorldSocketName = hasOwnMapping ? mappedOwnWorldSocket.name : "<missing>";
            Debug.Log(
                $"[WorldDoorSync] miniRoom={name}, miniSocket={miniSocket.name}, IsConnected={miniSocket.IsConnected}, worldSocket={mappedWorldSocketName}",
                this);

            if (!miniSocket.IsConnected)
                continue;

            if (!hasOwnMapping)
            {
                Debug.Log(
                    $"[WorldDoorSync] miniRoom={name}, miniSocket={miniSocket.name}: Target world socket mapping missing for this mini socket.",
                    this);
                continue;
            }

            foundConnectedMappedMiniSocket = true;
            foreach (DoorSocket otherMiniSocket in allSockets)
            {
                if (otherMiniSocket == null || otherMiniSocket == miniSocket ||
                    !otherMiniSocket.IsConnected ||
                    !miniSocket.IsNearAndCompatible(otherMiniSocket))
                {
                    continue;
                }

                DollhouseRoom otherRoom = otherMiniSocket.GetComponentInParent<DollhouseRoom>();
                Transform mappedTargetWorldSocket;
                if (otherRoom != null && otherRoom != this && otherRoom.isPlacedOnGrid)
                {
                    if (!otherRoom.TryGetWorldDoorSocket(otherMiniSocket, out mappedTargetWorldSocket))
                    {
                        targetMappingMissing = true;
                        Debug.Log(
                            $"[WorldDoorSync] miniRoom={name}, miniSocket={miniSocket.name}, targetMiniSocket={otherMiniSocket.name}, IsConnected={miniSocket.IsConnected}: Target world socket mapping missing.",
                            this);
                        continue;
                    }
                }
                else
                {
                    DollhouseFixedSocketHost fixedHost =
                        otherMiniSocket.GetComponentInParent<DollhouseFixedSocketHost>();
                    if (otherRoom != null || fixedHost == null ||
                        !fixedHost.TryGetWorldDoorSocket(otherMiniSocket, out mappedTargetWorldSocket))
                    {
                        continue;
                    }
                }

                float miniDistance = Vector3.Distance(
                    miniSocket.transform.position,
                    otherMiniSocket.transform.position);
                if (miniDistance >= nearestMiniDistance)
                    continue;

                nearestMiniDistance = miniDistance;
                ownMiniSocket = miniSocket;
                targetMiniSocket = otherMiniSocket;
                ownWorldSocket = mappedOwnWorldSocket;
                targetWorldSocket = mappedTargetWorldSocket;
            }
        }

        if (ownMiniSocket == null || targetMiniSocket == null ||
            ownWorldSocket == null || targetWorldSocket == null)
        {
            string reason = !foundConnectedMappedMiniSocket
                ? "No connected mapped mini socket"
                : targetMappingMissing
                    ? "Target world socket mapping missing"
                    : "No connected mapped mini socket pair";
            Debug.Log($"[WorldDoorSync] miniRoom={name}: {reason}; no WorldRoom correction applied.", this);
            return;
        }

        float distanceBefore = Vector3.Distance(ownWorldSocket.position, targetWorldSocket.position);
        Vector3 worldOffset = targetWorldSocket.position - ownWorldSocket.position;
        worldOffset.y = 0f;
        worldRoom.position += worldOffset;
        float distanceAfter = Vector3.Distance(ownWorldSocket.position, targetWorldSocket.position);

        Debug.Log(
            $"[WorldDoorSync] miniRoom={name}, miniSocket={ownMiniSocket.name}, IsConnected={ownMiniSocket.IsConnected}, worldSocket={ownWorldSocket.name}, targetMiniSocket={targetMiniSocket.name}, targetWorldSocket={targetWorldSocket.name}, worldDistanceBefore={distanceBefore:F4}, worldDistanceAfter={distanceAfter:F4}",
            this);
    }

    private bool TryGetWorldDoorSocket(DoorSocket miniSocket, out Transform mappedWorldSocket)
    {
        if (worldDoorSocketMappings != null)
        {
            foreach (WorldDoorSocketMapping mapping in worldDoorSocketMappings)
            {
                if (mapping != null && mapping.MiniSocket == miniSocket && mapping.WorldSocket != null)
                {
                    mappedWorldSocket = mapping.WorldSocket;
                    return true;
                }
            }
        }

        mappedWorldSocket = null;
        return false;
    }

    public void CheckDoorConnections()
    {
        DoorSocket[] allSockets = FindObjectsByType<DoorSocket>();
        DollhouseRoom[] rooms = FindObjectsByType<DollhouseRoom>();
        HashSet<DoorSocket> connectedSockets = new HashSet<DoorSocket>();

        foreach (DollhouseRoom room in rooms)
        {
            if (room == null || !room.isPlacedOnGrid || room.doorSockets == null)
                continue;

            foreach (DoorSocket ownSocket in room.doorSockets)
            {
                if (ownSocket == null)
                    continue;

                foreach (DoorSocket otherSocket in allSockets)
                {
                    if (otherSocket == null ||
                        otherSocket == ownSocket ||
                        otherSocket.transform.IsChildOf(room.transform))
                    {
                        continue;
                    }

                    DollhouseRoom otherRoom = otherSocket.GetComponentInParent<DollhouseRoom>();
                    bool isFixedHallwaySocket =
                        otherSocket.GetComponentInParent<DollhouseFixedSocketHost>() != null;
                    if (otherRoom == null ? !isFixedHallwaySocket
                        : otherRoom == room || !otherRoom.isPlacedOnGrid)
                    {
                        continue;
                    }

                    if (ownSocket.IsNearAndCompatible(otherSocket))
                    {
                        connectedSockets.Add(ownSocket);
                        connectedSockets.Add(otherSocket);
                    }
                }
            }
        }

        foreach (DoorSocket socket in allSockets)
        {
            if (socket != null)
                socket.SetConnected(connectedSockets.Contains(socket));
        }
    }

    public void SetPlayerInside(bool inside)
    {
        isPlayerCurrentRoom = inside;

        if (grabInteractable != null &&
            lockWhenPlayerInside)
        {
            grabInteractable.enabled = !inside;
        }
    }
}
