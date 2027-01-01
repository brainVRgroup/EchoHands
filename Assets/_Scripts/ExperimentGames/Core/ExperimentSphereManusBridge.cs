using Manus.Interaction;
using UnityEngine;

[RequireComponent(typeof(ExperimentSphere))]
public class ExperimentSphereManusBridge : MonoBehaviour
{
    private ExperimentSphere sphere;
    private Rigidbody body;
    private bool wasHeld;

    private void Awake()
    {
        sphere = GetComponent<ExperimentSphere>();
        body = GetComponent<Rigidbody>();
    }

    private void FixedUpdate()
    {
        GrabbedObject grabbedObject = GetComponent<GrabbedObject>();
        bool isHeld = grabbedObject != null && grabbedObject.hands.Count > 0;
        if (isHeld == wasHeld)
        {
            return;
        }

        wasHeld = isHeld;

        if (isHeld)
        {
            sphere.NotifyGrabStarted();
            return;
        }

        sphere.NotifyGrabEnded();

        if (body != null)
        {
            body.useGravity = true;
            body.WakeUp();
        }
    }
}
