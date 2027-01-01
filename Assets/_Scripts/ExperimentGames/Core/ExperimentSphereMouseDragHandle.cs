using UnityEngine;

[RequireComponent(typeof(Collider))]
public class ExperimentSphereMouseDragHandle : MonoBehaviour
{
    [SerializeField] private ExperimentSphereMouseDrag targetDrag;
    [SerializeField] private Camera inputCamera;

    private void Awake()
    {
        if (targetDrag == null)
        {
            targetDrag = GetComponentInParent<ExperimentSphereMouseDrag>();
        }
    }

    private void OnMouseDown()
    {
        targetDrag?.HandlePointerDown(inputCamera);
    }

    private void OnMouseDrag()
    {
        targetDrag?.HandlePointerDrag();
    }

    private void OnMouseUp()
    {
        targetDrag?.HandlePointerUp();
    }
}
