using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public class PoolPartyEarlyReturnVolume : MonoBehaviour
{
    private PoolPartyGameController owner;

    public void SetOwner(PoolPartyGameController controller)
    {
        owner = controller;

        Collider collider = GetComponent<Collider>();
        if (collider != null)
        {
            collider.isTrigger = true;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        NotifyOwner(other);
    }

    private void OnTriggerStay(Collider other)
    {
        NotifyOwner(other);
    }

    private void NotifyOwner(Collider other)
    {
        if (owner == null || other == null)
        {
            return;
        }

        ExperimentSphere sphere = other.GetComponentInParent<ExperimentSphere>();
        if (sphere != null)
        {
            owner.HandleEarlyReturnVolumeEntered(this, sphere);
        }
    }
}
