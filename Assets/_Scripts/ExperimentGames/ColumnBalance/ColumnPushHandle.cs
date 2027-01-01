using System.Collections.Generic;
using Manus.Interaction;
using UnityEngine;

[DisallowMultipleComponent]
public class ColumnPushHandle : MonoBehaviour, IGrabbable
{
    [Header("Column Pose")]
    [SerializeField] private Transform movableRoot;
    [SerializeField] private bool moveInLocalSpace = true;
    [SerializeField, Min(0.01f)] private float visualFollowSpeed = 18f;
    [Header("Solve Marker")]
    [SerializeField] private Transform topMarker;
    [SerializeField] private string topMarkerName = "TopMarker";
    [SerializeField] private Transform bottomMarker;
    [SerializeField] private string bottomMarkerName = "BottomMarker";

    [Header("Mouse Drag (Testing)")]
    [SerializeField] private bool allowMouseDrag = true;
    [SerializeField, Min(0f)] private float mousePushSensitivity = 0.03f;
    [SerializeField] private bool useRaycastMouseDragFallback = true;
    [SerializeField, Min(0f)] private float raycastMouseDragSensitivity = 0.006f;
    [SerializeField] private LayerMask mouseDragRaycastMask = ~0;
    [SerializeField] private bool allowMouseWheelPush = true;
    [SerializeField, Min(0f)] private float mouseWheelPushSensitivity = 0.04f;
    [SerializeField] private LayerMask mouseWheelRaycastMask = ~0;

    [Header("Collider Push (Hands)")]
    [SerializeField] private bool allowColliderPush = true;
    [SerializeField, Min(0f)] private float colliderPushSensitivity = 1f;
    [SerializeField, Min(0f)] private float minimumColliderDownwardDelta = 0.0005f;
    [SerializeField] private string requiredColliderTag = string.Empty;
    [SerializeField] private bool useOverlapProbeForColliderPush = true;
    [SerializeField, Min(0f)] private float overlapProbePadding = 0.03f;
    [SerializeField, Min(1)] private int overlapProbeMaxColliders = 32;
    [SerializeField] private LayerMask colliderPushProbeMask = ~0;
    [SerializeField] private QueryTriggerInteraction colliderPushProbeTriggerInteraction = QueryTriggerInteraction.Collide;
    [Header("Manus Grab Push (Hands)")]
    [SerializeField] private bool allowManusGrabPush = true;
    [SerializeField, Min(0f)] private float manusGrabPushSensitivity = 1f;
    [SerializeField, Min(0f)] private float minimumManusGrabDownwardDelta = 0.0005f;
    private readonly Dictionary<int, float> colliderLastHeights = new Dictionary<int, float>();
    private readonly HashSet<int> probeSeenColliderIds = new HashSet<int>();
    private readonly List<int> probeStaleColliderIds = new List<int>();
    private readonly List<ManusGrabState> manusGrabStates = new List<ManusGrabState>();

    private ColumnBalanceGameController owner;
    private int columnIndex = -1;
    private bool inputEnabled;
    private bool isMouseDragging;
    private bool isRaycastMouseDragging;
    private bool baselineCaptured;
    private Vector3 baselineLocalPosition;
    private Vector3 baselineWorldPosition;
    private float currentHeight;
    private float targetHeight;
    private float lastMouseScreenY;
    private Collider handleCollider;
    private Collider[] overlapProbeResults;

    private sealed class ManusGrabState
    {
        public GrabbedObject.Info Info;
        public Vector3 PreviousGripPosition;
    }

    public float CurrentVisualHeight => currentHeight;
    public Vector3 BaselineLocalPosition => baselineLocalPosition;
    public bool IsManusGrabActive => manusGrabStates.Count > 0;
    public Transform MovableRootTransform
    {
        get
        {
            EnsureMovableRoot();
            return movableRoot != null ? movableRoot : transform;
        }
    }

    private void Awake()
    {
        EnsureMovableRoot();
        handleCollider = GetComponent<Collider>();
        if (handleCollider == null)
        {
            handleCollider = GetComponentInChildren<Collider>();
        }
        CaptureBaselinePose();
        ApplyHeightImmediate(0f);
    }

    private void OnDisable()
    {
        isMouseDragging = false;
        isRaycastMouseDragging = false;
        colliderLastHeights.Clear();
        probeSeenColliderIds.Clear();
        probeStaleColliderIds.Clear();
        manusGrabStates.Clear();
    }

    private void Update()
    {
        if (!baselineCaptured)
        {
            CaptureBaselinePose();
        }

        HandleMouseRaycastDrag();
        HandleMouseWheelPush();
        HandleColliderPushProbe();

        if (Mathf.Approximately(currentHeight, targetHeight))
        {
            return;
        }

        float blend = 1f - Mathf.Exp(-Mathf.Max(0.01f, visualFollowSpeed) * Time.deltaTime);
        currentHeight = Mathf.Lerp(currentHeight, targetHeight, blend);
        if (Mathf.Abs(currentHeight - targetHeight) < 0.0001f)
        {
            currentHeight = targetHeight;
        }

        ApplyHeight(currentHeight);
    }

    public void Bind(ColumnBalanceGameController gameController, int index)
    {
        owner = gameController;
        columnIndex = index;
    }

    public void SetInputEnabled(bool enabled)
    {
        inputEnabled = enabled;
        isMouseDragging = false;
        isRaycastMouseDragging = false;
        colliderLastHeights.Clear();
        probeSeenColliderIds.Clear();
        probeStaleColliderIds.Clear();
        manusGrabStates.Clear();
    }

    public void SetLogicalHeight(float height, bool immediate)
    {
        targetHeight = height;
        if (!immediate)
        {
            return;
        }

        currentHeight = targetHeight;
        ApplyHeightImmediate(currentHeight);
    }

    [ContextMenu("Capture Baseline Pose")]
    public void CaptureBaselinePose()
    {
        EnsureMovableRoot();
        if (movableRoot == null)
        {
            return;
        }

        baselineLocalPosition = movableRoot.localPosition;
        baselineWorldPosition = movableRoot.position;
        baselineCaptured = true;
    }

    public void SetBaselineLocalPosition(Vector3 localPosition)
    {
        EnsureMovableRoot();
        if (movableRoot == null)
        {
            return;
        }

        baselineLocalPosition = localPosition;
        if (movableRoot.parent != null)
        {
            baselineWorldPosition = movableRoot.parent.TransformPoint(localPosition);
        }
        else
        {
            baselineWorldPosition = localPosition;
        }

        baselineCaptured = true;
        ApplyHeight(currentHeight);
    }

    public bool TryGetCurrentTopY(out float worldY)
    {
        ResolveTopMarkerIfNeeded();
        if (topMarker == null)
        {
            worldY = 0f;
            return false;
        }

        worldY = topMarker.position.y;
        return true;
    }

    public bool TryGetCurrentBottomY(out float worldY)
    {
        ResolveBottomMarkerIfNeeded();
        if (bottomMarker == null)
        {
            worldY = 0f;
            return false;
        }

        worldY = bottomMarker.position.y;
        return true;
    }

    private void OnMouseDown()
    {
        if (useRaycastMouseDragFallback || !CanSendPush() || !allowMouseDrag)
        {
            return;
        }

        isMouseDragging = true;
    }

    private void OnMouseUp()
    {
        isMouseDragging = false;
    }

    private void OnMouseDrag()
    {
        if (useRaycastMouseDragFallback || !CanSendPush() || !allowMouseDrag || !isMouseDragging)
        {
            return;
        }

        float dragDownAmount = Mathf.Max(0f, -Input.GetAxis("Mouse Y")) * mousePushSensitivity;
        if (dragDownAmount > 0f)
        {
            owner.NotifyColumnPush(columnIndex, dragDownAmount);
        }
    }

    private void OnTriggerStay(Collider other)
    {
        TryProcessColliderPush(other);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other == null)
        {
            return;
        }

        colliderLastHeights.Remove(other.GetInstanceID());
    }

    private void OnCollisionStay(Collision collision)
    {
        if (collision == null)
        {
            return;
        }

        TryProcessColliderPush(collision.collider);
    }

    private void OnCollisionExit(Collision collision)
    {
        if (collision == null || collision.collider == null)
        {
            return;
        }

        colliderLastHeights.Remove(collision.collider.GetInstanceID());
    }

    private bool CanSendPush()
    {
        return inputEnabled
            && owner != null
            && columnIndex >= 0
            && !ExperimentSequenceManager.IsOperatorInputLocked;
    }

    private bool TryProcessColliderPush(Collider other)
    {
        if (!CanSendPush() || !allowColliderPush || other == null || IsManusGrabActive)
        {
            return false;
        }

        if (!IsEligibleColliderForPush(other))
        {
            return false;
        }

        int instanceId = other.GetInstanceID();
        float currentY = other.transform.position.y;

        if (colliderLastHeights.TryGetValue(instanceId, out float previousY))
        {
            float downwardDelta = previousY - currentY;
            if (downwardDelta > minimumColliderDownwardDelta)
            {
                owner.NotifyColumnPush(columnIndex, downwardDelta * colliderPushSensitivity);
            }
        }

        colliderLastHeights[instanceId] = currentY;
        return true;
    }

    private void TryProcessManusGrabPush()
    {
        if (!CanSendPush() || !allowManusGrabPush || manusGrabStates.Count == 0)
        {
            return;
        }

        float accumulatedDownwardDelta = 0f;
        int contributingHands = 0;

        for (int i = 0; i < manusGrabStates.Count; i++)
        {
            ManusGrabState grabState = manusGrabStates[i];
            Vector3 currentGripPosition = ResolveManusGripWorldPosition(grabState.Info);
            float downwardDelta = grabState.PreviousGripPosition.y - currentGripPosition.y;
            grabState.PreviousGripPosition = currentGripPosition;

            if (downwardDelta <= minimumManusGrabDownwardDelta)
            {
                continue;
            }

            accumulatedDownwardDelta += downwardDelta;
            contributingHands++;
        }

        if (contributingHands <= 0)
        {
            return;
        }

        owner.NotifyColumnPush(
            columnIndex,
            (accumulatedDownwardDelta / contributingHands) * manusGrabPushSensitivity);
    }

    private bool IsEligibleColliderForPush(Collider other)
    {
        if (other == null || other.transform.root == transform.root)
        {
            return false;
        }

        if (!string.IsNullOrEmpty(requiredColliderTag) && !other.CompareTag(requiredColliderTag))
        {
            return false;
        }

        return true;
    }

    private void HandleColliderPushProbe()
    {
        if (!CanSendPush() || !allowColliderPush || !useOverlapProbeForColliderPush)
        {
            return;
        }

        if (handleCollider == null)
        {
            handleCollider = GetComponent<Collider>();
            if (handleCollider == null)
            {
                return;
            }
        }

        int resultCapacity = Mathf.Max(1, overlapProbeMaxColliders);
        if (overlapProbeResults == null || overlapProbeResults.Length != resultCapacity)
        {
            overlapProbeResults = new Collider[resultCapacity];
        }

        Bounds probeBounds = handleCollider.bounds;
        Vector3 halfExtents = probeBounds.extents + (Vector3.one * Mathf.Max(0f, overlapProbePadding));
        int hitCount = Physics.OverlapBoxNonAlloc(
            probeBounds.center,
            halfExtents,
            overlapProbeResults,
            Quaternion.identity,
            colliderPushProbeMask,
            colliderPushProbeTriggerInteraction);

        probeSeenColliderIds.Clear();
        for (int i = 0; i < hitCount; i++)
        {
            Collider other = overlapProbeResults[i];
            if (!TryProcessColliderPush(other))
            {
                continue;
            }

            probeSeenColliderIds.Add(other.GetInstanceID());
        }

        if (colliderLastHeights.Count == 0)
        {
            return;
        }

        probeStaleColliderIds.Clear();
        foreach (int instanceId in colliderLastHeights.Keys)
        {
            if (!probeSeenColliderIds.Contains(instanceId))
            {
                probeStaleColliderIds.Add(instanceId);
            }
        }

        for (int i = 0; i < probeStaleColliderIds.Count; i++)
        {
            colliderLastHeights.Remove(probeStaleColliderIds[i]);
        }
    }

    private Vector3 ResolveManusGripWorldPosition(GrabbedObject.Info grabInfo)
    {
        if (grabInfo == null || grabInfo.interactor == null)
        {
            return transform.position;
        }

        return grabInfo.interactor.transform.TransformPoint(grabInfo.handToObject);
    }

    private void RemoveManusGrabState(GrabbedObject.Info grabInfo)
    {
        if (grabInfo == null)
        {
            return;
        }

        for (int i = manusGrabStates.Count - 1; i >= 0; i--)
        {
            if (manusGrabStates[i].Info == grabInfo)
            {
                manusGrabStates.RemoveAt(i);
            }
        }
    }

    private void EnsureMovableRoot()
    {
        if (movableRoot == null)
        {
            movableRoot = transform;
        }
    }

    private void HandleMouseRaycastDrag()
    {
        if (!CanSendPush() || !allowMouseDrag || !useRaycastMouseDragFallback)
        {
            isRaycastMouseDragging = false;
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            if (IsCursorOverThisColumn(mouseDragRaycastMask))
            {
                isRaycastMouseDragging = true;
                lastMouseScreenY = Input.mousePosition.y;
            }
            else
            {
                isRaycastMouseDragging = false;
            }
        }

        if (!Input.GetMouseButton(0))
        {
            isRaycastMouseDragging = false;
            return;
        }

        if (!isRaycastMouseDragging)
        {
            return;
        }

        float currentMouseY = Input.mousePosition.y;
        float downwardPixels = lastMouseScreenY - currentMouseY;
        lastMouseScreenY = currentMouseY;
        if (downwardPixels <= 0f)
        {
            return;
        }

        float pushAmount = downwardPixels * raycastMouseDragSensitivity;
        if (pushAmount > 0f)
        {
            owner.NotifyColumnPush(columnIndex, pushAmount);
        }
    }

    private void HandleMouseWheelPush()
    {
        if (!CanSendPush() || !allowMouseWheelPush)
        {
            return;
        }

        float wheelDelta = Input.mouseScrollDelta.y;
        if (wheelDelta >= -0.0001f)
        {
            return;
        }

        if (!IsCursorOverThisColumn(mouseWheelRaycastMask))
        {
            return;
        }

        float pushAmount = -wheelDelta * mouseWheelPushSensitivity;
        if (pushAmount > 0f)
        {
            owner.NotifyColumnPush(columnIndex, pushAmount);
        }
    }

    private bool IsCursorOverThisColumn(LayerMask raycastMask)
    {
        Camera pointerCamera = ResolvePointerCamera();
        if (pointerCamera == null)
        {
            return false;
        }

        Ray ray = pointerCamera.ScreenPointToRay(Input.mousePosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 1000f, raycastMask, QueryTriggerInteraction.Collide))
        {
            return false;
        }

        Transform hitTransform = hit.collider != null ? hit.collider.transform : null;
        if (hitTransform == null)
        {
            return false;
        }

        return hitTransform == transform || hitTransform.IsChildOf(transform);
    }

    private static Camera ResolvePointerCamera()
    {
        if (Camera.main != null)
        {
            return Camera.main;
        }

        Camera[] cameras = Camera.allCameras;
        return cameras != null && cameras.Length > 0 ? cameras[0] : null;
    }

    private void ResolveTopMarkerIfNeeded()
    {
        if (topMarker != null)
        {
            return;
        }

        string markerName = string.IsNullOrWhiteSpace(topMarkerName) ? "TopMarker" : topMarkerName;

        Transform marker = transform.Find(markerName);
        if (marker == null && movableRoot != null)
        {
            marker = movableRoot.Find(markerName);
        }

        topMarker = marker;
    }

    private void ResolveBottomMarkerIfNeeded()
    {
        if (bottomMarker != null)
        {
            return;
        }

        string markerName = string.IsNullOrWhiteSpace(bottomMarkerName) ? "BottomMarker" : bottomMarkerName;

        Transform marker = transform.Find(markerName);
        if (marker == null && movableRoot != null)
        {
            marker = movableRoot.Find(markerName);
        }

        bottomMarker = marker;
    }

    private void ApplyHeight(float height)
    {
        EnsureMovableRoot();
        if (movableRoot == null)
        {
            return;
        }

        if (moveInLocalSpace)
        {
            Vector3 localPosition = baselineLocalPosition;
            localPosition.y += height;
            movableRoot.localPosition = localPosition;
            return;
        }

        Vector3 worldPosition = baselineWorldPosition;
        worldPosition.y += height;
        movableRoot.position = worldPosition;
    }

    private void ApplyHeightImmediate(float height)
    {
        currentHeight = height;
        targetHeight = height;
        ApplyHeight(height);
    }

    public void OnGrabbedStart(GrabbedObject grabbedObject)
    {
        manusGrabStates.Clear();
    }

    public void OnGrabbedEnd(GrabbedObject grabbedObject)
    {
        manusGrabStates.Clear();
    }

    public void OnAddedInteractingInfo(GrabbedObject grabbedObject, GrabbedObject.Info info)
    {
        if (!allowManusGrabPush || info == null)
        {
            return;
        }

        RemoveManusGrabState(info);
        manusGrabStates.Add(new ManusGrabState
        {
            Info = info,
            PreviousGripPosition = ResolveManusGripWorldPosition(info)
        });
    }

    public void OnRemovedInteractingInfo(GrabbedObject grabbedObject, GrabbedObject.Info info)
    {
        RemoveManusGrabState(info);
    }

    public void OnGrabbedFixedUpdate(GrabbedObject grabbedObject)
    {
        TryProcessManusGrabPush();
    }

    public void OnGrabbedHandPose(InteractionHand hand, GrabbedObject.Info info)
    {
    }

    private void OnValidate()
    {
        EnsureMovableRoot();
        ResolveTopMarkerIfNeeded();
        ResolveBottomMarkerIfNeeded();
        visualFollowSpeed = Mathf.Max(0.01f, visualFollowSpeed);
        mousePushSensitivity = Mathf.Max(0f, mousePushSensitivity);
        raycastMouseDragSensitivity = Mathf.Max(0f, raycastMouseDragSensitivity);
        mouseWheelPushSensitivity = Mathf.Max(0f, mouseWheelPushSensitivity);
        colliderPushSensitivity = Mathf.Max(0f, colliderPushSensitivity);
        minimumColliderDownwardDelta = Mathf.Max(0f, minimumColliderDownwardDelta);
        overlapProbePadding = Mathf.Max(0f, overlapProbePadding);
        overlapProbeMaxColliders = Mathf.Max(1, overlapProbeMaxColliders);
        manusGrabPushSensitivity = Mathf.Max(0f, manusGrabPushSensitivity);
        minimumManusGrabDownwardDelta = Mathf.Max(0f, minimumManusGrabDownwardDelta);
    }
}


