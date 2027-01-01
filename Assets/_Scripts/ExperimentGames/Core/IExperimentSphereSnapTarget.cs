using UnityEngine;

public interface IExperimentSphereSnapTarget
{
    bool CanAcceptSphere(ExperimentSphere sphere);
    Transform GetSnapPoint(ExperimentSphere sphere);
    void OnSphereSnapped(ExperimentSphere sphere);
    void OnSphereReleased(ExperimentSphere sphere);
}
