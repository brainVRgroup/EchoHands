using UnityEngine;

public class HandGrabber : MonoBehaviour
{
    [Header("Finger Setup")]
    public Transform thumbTip;
    public Transform indexTip;

    [Header("Settings")]
    public float pinchDistance = 0.05f;
    public float grabRadius = 0.3f; // Slightly larger for safety

    // Internal state
    private FixedJoint currentJoint;
    private GameObject currentObject;
    private float debugTimer = 0f;

    void Update()
    {
        // 1. PINCH DETECTION
        bool isPinching = false;

        // Keyboard Override (Spacebar)
        if (Input.GetKey(KeyCode.Space)) isPinching = true;

        // VR Pinch Logic
        if (thumbTip != null && indexTip != null)
        {
            float dist = Vector3.Distance(thumbTip.position, indexTip.position);
            if (dist < pinchDistance) isPinching = true;
        }

        // 2. LOGIC
        if (isPinching && currentJoint == null)
        {
            // Only try to grab (and log) once every 0.5 seconds to prevent lag
            if (Time.time > debugTimer)
            {
                debugTimer = Time.time + 0.5f;
                TryGrabAndReport();
            }
        }
        else if (!isPinching && currentJoint != null)
        {
            Drop();
        }
    }

    void TryGrabAndReport()
    {
        // Check for ANY collider nearby
        Collider[] hits = Physics.OverlapSphere(transform.position, grabRadius, ~0, QueryTriggerInteraction.Ignore);

        if (hits.Length == 0)
        {
            Debug.Log($"[FAIL] Hand checked radius {grabRadius}m but hit NOTHING. (Check collider on sphere?)");
            return;
        }

        foreach (Collider hit in hits)
        {
            // Ignore ourself
            if (hit.transform.root == transform.root) continue;

            Rigidbody rb = hit.GetComponentInParent<Rigidbody>();
            InteractiveSphere script = hit.GetComponentInParent<InteractiveSphere>();

            // DIAGNOSTIC LOG FOR THE OBJECT WE TOUCHED
            string log = $"[Touching '{hit.name}'] -> ";

            if (script == null)
            {
                log += "No 'InteractiveSphere' script found.";
                Debug.Log(log);
            }
            else if (rb == null)
            {
                log += "Has Script, but MISSING Rigidbody!";
                Debug.LogError(log);
            }
            else
            {
                // SUCCESS CASE
                Debug.Log($"[SUCCESS] Found valid target: {hit.name}. Grabbing now!");
                Grab(rb.gameObject, script);
                return;
            }
        }
    }

    void Grab(GameObject rbObject, InteractiveSphere script)
    {
        currentObject = rbObject;

        currentJoint = gameObject.AddComponent<FixedJoint>();
        currentJoint.connectedBody = rbObject.GetComponent<Rigidbody>();
        currentJoint.breakForce = Mathf.Infinity;

        if (script != null) script.OnPickUp();
    }

    void Drop()
    {
        if (currentJoint != null)
        {
            Destroy(currentJoint);
            currentJoint = null;
        }
        currentObject = null;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, grabRadius);
    }
}