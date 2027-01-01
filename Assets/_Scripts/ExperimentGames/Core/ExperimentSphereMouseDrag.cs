using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(ExperimentSphere))]
public class ExperimentSphereMouseDrag : MonoBehaviour
{
    private enum DragMode
    {
        ScreenDepth,
        WorldPlane
    }

    [Header("Input")]
    [SerializeField] private Camera inputCamera;

    [Header("Drag")]
    [SerializeField] private DragMode dragMode = DragMode.ScreenDepth;
    [SerializeField] private Transform planeAnchor;
    [SerializeField] private Vector3 planeNormal = Vector3.up;
    [Header("Release Physics")]
    [SerializeField] private bool useReleasePhysicsOverride;
    [SerializeField] private bool releaseAsKinematic;
    [SerializeField] private bool releaseUseGravity = true;

    private Rigidbody body;
    private ExperimentSphere sphere;
    private Plane dragPlane;
    private Vector3 dragOffset;
    private float dragDepth;
    private bool isDragging;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        sphere = GetComponent<ExperimentSphere>();

        if (inputCamera == null)
        {
            inputCamera = Camera.main;
        }
    }

    private void Update()
    {
        if (!isDragging || !ExperimentSequenceManager.IsOperatorInputLocked)
        {
            return;
        }

        HandlePointerUp();
    }

    public void HandlePointerDown(Camera overrideCamera = null)
    {
        if (isDragging || ExperimentSequenceManager.IsOperatorInputLocked)
        {
            return;
        }

        if (overrideCamera != null)
        {
            inputCamera = overrideCamera;
        }

        if (inputCamera == null)
        {
            inputCamera = Camera.main;
        }

        if (inputCamera == null)
        {
            return;
        }

        sphere.NotifyGrabStarted();

        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            body.useGravity = false;
        }

        if (dragMode == DragMode.WorldPlane)
        {
            Vector3 normal = planeNormal.sqrMagnitude > 0f ? planeNormal.normalized : Vector3.up;
            Vector3 point = planeAnchor != null ? planeAnchor.position : transform.position;
            dragPlane = new Plane(normal, point);

            Ray ray = inputCamera.ScreenPointToRay(Input.mousePosition);
            if (dragPlane.Raycast(ray, out float enter))
            {
                Vector3 hitPoint = ray.GetPoint(enter);
                dragOffset = transform.position - hitPoint;
            }
            else
            {
                dragOffset = Vector3.zero;
            }
        }
        else
        {
            Vector3 screenPoint = inputCamera.WorldToScreenPoint(transform.position);
            dragDepth = screenPoint.z;

            Vector3 mousePoint = new Vector3(Input.mousePosition.x, Input.mousePosition.y, dragDepth);
            Vector3 worldPoint = inputCamera.ScreenToWorldPoint(mousePoint);
            dragOffset = transform.position - worldPoint;
        }

        isDragging = true;
    }

    public void HandlePointerDrag()
    {
        if (!isDragging || inputCamera == null || ExperimentSequenceManager.IsOperatorInputLocked)
        {
            return;
        }

        Vector3 targetPosition;

        if (dragMode == DragMode.WorldPlane)
        {
            Ray ray = inputCamera.ScreenPointToRay(Input.mousePosition);
            if (!dragPlane.Raycast(ray, out float enter))
            {
                return;
            }

            targetPosition = ray.GetPoint(enter) + dragOffset;
        }
        else
        {
            Vector3 mousePoint = new Vector3(Input.mousePosition.x, Input.mousePosition.y, dragDepth);
            targetPosition = inputCamera.ScreenToWorldPoint(mousePoint) + dragOffset;
        }

        transform.position = targetPosition;
    }

    public void HandlePointerUp()
    {
        if (!isDragging)
        {
            return;
        }

        isDragging = false;

        if (body != null)
        {
            if (useReleasePhysicsOverride)
            {
                body.isKinematic = releaseAsKinematic;
                body.useGravity = releaseUseGravity;
            }
            else
            {
                body.isKinematic = false;
                body.useGravity = true;
            }

            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.WakeUp();
        }

        // Mouse drag can use a dedicated release mode without affecting
        // Manus/hand grab release physics logic.
        sphere.NotifyGrabEnded(true);
    }

    public void SetReleasePhysicsOverride(bool enabled, bool isKinematic, bool useGravity)
    {
        useReleasePhysicsOverride = enabled;
        releaseAsKinematic = isKinematic;
        releaseUseGravity = useGravity;
    }

    private void OnMouseDown()
    {
        HandlePointerDown();
    }

    private void OnMouseDrag()
    {
        HandlePointerDrag();
    }

    private void OnMouseUp()
    {
        HandlePointerUp();
    }
}
