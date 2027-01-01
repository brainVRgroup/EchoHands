using UnityEngine;

public class PagodaSocket : MonoBehaviour
{
    public ExperimentLoopManager loopManager;
    public float snapDistance = 0.5f;
    private bool isOccupied = false;

    void Update()
    {
        if (isOccupied) return;

        // Check for cargo nearby
        Collider[] hits = Physics.OverlapSphere(transform.position, snapDistance);
        foreach (Collider hit in hits)
        {
            if (hit.CompareTag("Cargo"))
            {
                // Only lock if the player has let go (no joint attached)
                if (hit.GetComponent<FixedJoint>() == null)
                {
                    LockSphere(hit.gameObject);
                }
            }
        }
    }

    void LockSphere(GameObject sphere)
    {
        isOccupied = true;

        Rigidbody rb = sphere.GetComponent<Rigidbody>();
        if (rb != null)
        {
            // FIX: Stop the sphere FIRST, then make it Kinematic
            // (Unity 6 Physics requires this order)
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        // Snap to position
        sphere.transform.position = transform.position + Vector3.up * 0.5f;
        sphere.transform.rotation = Quaternion.identity;

        // Trigger the Manager
        if (loopManager != null)
        {
            loopManager.OnPagodaSuccess();
        }
    }

    public void ResetSocket()
    {
        isOccupied = false;
    }
}