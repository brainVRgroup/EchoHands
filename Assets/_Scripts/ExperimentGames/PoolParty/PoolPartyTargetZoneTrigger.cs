using UnityEngine;

[RequireComponent(typeof(Collider))]
public class PoolPartyTargetZoneTrigger : MonoBehaviour
{
    [SerializeField] private PoolPartyTargetZone targetZone;

    private void Awake()
    {
        if (targetZone == null)
        {
            targetZone = GetComponentInParent<PoolPartyTargetZone>();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        ExperimentSphere sphere = other.GetComponentInParent<ExperimentSphere>();
        if (sphere != null)
        {
            targetZone?.HandleSphereEntered(sphere);
        }
    }

    private void OnTriggerStay(Collider other)
    {
        ExperimentSphere sphere = other.GetComponentInParent<ExperimentSphere>();
        if (sphere != null)
        {
            targetZone?.HandleSphereEntered(sphere);
        }
    }
}
