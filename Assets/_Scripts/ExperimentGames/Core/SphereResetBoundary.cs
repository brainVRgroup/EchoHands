using UnityEngine;

public class SphereResetBoundary : MonoBehaviour
{
    [SerializeField] private bool resetOnExit = true;

    private void OnTriggerExit(Collider other)
    {
        if (!resetOnExit)
        {
            return;
        }

        ExperimentSphere sphere = other.GetComponentInParent<ExperimentSphere>();
        if (sphere == null)
        {
            return;
        }

        MiniGameController owner = sphere.Owner;
        if (owner == null || !owner.UsesPlayArea(this))
        {
            return;
        }

        if (sphere.IsSnappedToTarget)
        {
            return;
        }

        sphere.ResetToResetPose("play-area-exit");
    }
}
