using UnityEngine;

[RequireComponent(typeof(SpherePiece))]
[RequireComponent(typeof(Rigidbody))]
public class SphereMouseDrag : MonoBehaviour
{
    [SerializeField] private Camera inputCamera;
    [SerializeField] private Vector3 center;

    private Rigidbody rb;
    private SpherePiece sphere;
    private Plane dragPlane;
    private Vector3 dragOffset;
    private bool dragging;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        sphere = GetComponent<SpherePiece>();
        inputCamera = Camera.main;
    }

    private void OnMouseDown()
    {
        //dragPlane = new Plane(Vector3.up, new Vector3(0f, transform.position.y, 0f));
        dragPlane = new Plane(Vector3.right, center);

        Ray ray = inputCamera.ScreenPointToRay(Input.mousePosition);
        if (!dragPlane.Raycast(ray, out float enter)) return;

        Vector3 hitPoint = ray.GetPoint(enter);
        dragOffset = transform.position - hitPoint;

        sphere.DetachFromSlot();
        sphere.SetDragging(true);

        rb.isKinematic = true;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        dragging = true;
    }

    private void OnMouseDrag()
    {
        if (!dragging) return;
        Ray ray = inputCamera.ScreenPointToRay(Input.mousePosition);
        if (!dragPlane.Raycast(ray, out float enter)) return;

        Vector3 hitPoint = ray.GetPoint(enter);
        transform.position = hitPoint + dragOffset;
    }

    private void OnMouseUp()
    {
        if (!dragging) return;
        dragging = false;
        sphere.SetDragging(false);
        rb.isKinematic = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
    }
}
