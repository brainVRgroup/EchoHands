using UnityEngine;

public class ExperimentHandGrabber : MonoBehaviour
{
    [Header("Finger Setup")]
    [SerializeField] private Transform thumbTip;
    [SerializeField] private Transform indexTip;

    [Header("Settings")]
    [SerializeField] private float pinchDistance = 0.05f;
    [SerializeField] private float grabRadius = 0.3f;
    [SerializeField] private KeyCode debugGrabKey = KeyCode.Space;
    [SerializeField] private bool ensureDebugPhysicsHost = true;
    [SerializeField] private float debugHostColliderRadius = 0.1f;

    private FixedJoint currentJoint;
    private ExperimentSphere currentSphere;

    private void Awake()
    {
        EnsureDebugPhysicsHost();
    }

    public void ConfigureDebugTesting(KeyCode key, float radius)
    {
        debugGrabKey = key;
        grabRadius = Mathf.Max(0.01f, radius);
        EnsureDebugPhysicsHost();
    }

    private void Update()
    {
        if (ExperimentSequenceManager.IsOperatorInputLocked)
        {
            if (currentJoint != null)
            {
                Drop();
            }

            return;
        }

        bool isPinching = Input.GetKey(debugGrabKey);

        if (thumbTip != null && indexTip != null)
        {
            float distance = Vector3.Distance(thumbTip.position, indexTip.position);
            if (distance < pinchDistance)
            {
                isPinching = true;
            }
        }

        if (isPinching && currentJoint == null)
        {
            TryGrab();
        }
        else if (!isPinching && currentJoint != null)
        {
            Drop();
        }
    }

    private void TryGrab()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, grabRadius, ~0, QueryTriggerInteraction.Ignore);
        ExperimentSphere closestSphere = null;
        float closestDistance = float.MaxValue;

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].transform.root == transform.root)
            {
                continue;
            }

            ExperimentSphere sphere = hits[i].GetComponentInParent<ExperimentSphere>();
            if (sphere == null)
            {
                continue;
            }

            Rigidbody body = sphere.GetComponent<Rigidbody>();
            if (body == null)
            {
                continue;
            }

            float distance = Vector3.SqrMagnitude(sphere.transform.position - transform.position);
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestSphere = sphere;
            }
        }

        if (closestSphere == null)
        {
            return;
        }

        Grab(closestSphere);
    }

    private void Grab(ExperimentSphere sphere)
    {
        EnsureDebugPhysicsHost();

        Rigidbody body = sphere.GetComponent<Rigidbody>();
        if (body == null)
        {
            return;
        }

        currentSphere = sphere;
        currentSphere.NotifyGrabStarted();

        currentJoint = gameObject.AddComponent<FixedJoint>();
        currentJoint.connectedBody = body;
        currentJoint.breakForce = Mathf.Infinity;
    }

    private void EnsureDebugPhysicsHost()
    {
        if (!ensureDebugPhysicsHost)
        {
            return;
        }

        Rigidbody hostBody = GetComponent<Rigidbody>();
        if (hostBody == null)
        {
            hostBody = gameObject.AddComponent<Rigidbody>();
        }

        hostBody.useGravity = false;
        hostBody.isKinematic = true;

        SphereCollider hostCollider = GetComponent<SphereCollider>();
        if (hostCollider == null)
        {
            hostCollider = gameObject.AddComponent<SphereCollider>();
        }

        hostCollider.isTrigger = true;
        hostCollider.radius = Mathf.Max(0.01f, debugHostColliderRadius);
    }

    private void Drop()
    {
        if (currentJoint != null)
        {
            Destroy(currentJoint);
            currentJoint = null;
        }

        if (currentSphere != null)
        {
            currentSphere.NotifyGrabEnded();
            currentSphere = null;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, grabRadius);
    }
}
