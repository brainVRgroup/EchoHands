using UnityEngine;
using Manus.Interaction;

public class ManusBridge : MonoBehaviour
{
    private SpherePiece spherePiece;
    private Rigidbody rb;
    private bool isBeingHeld = false;

    private void Awake()
    {
        spherePiece = GetComponent<SpherePiece>();
        rb = GetComponent<Rigidbody>();
    }

    private void FixedUpdate()
    {
        // Check if the glove is currently grabbing this object
        // We do this by checking if the object's transform is being manipulated by Manus
        bool currentlyHeld = CheckIfHeld();

        if (currentlyHeld && !isBeingHeld)
        {
            // MOMENT OF GRAB
            OnManusGrab();
        }
        else if (!currentlyHeld && isBeingHeld)
        {
            // MOMENT OF RELEASE
            OnManusRelease();
        }

        isBeingHeld = currentlyHeld;
    }

    private bool CheckIfHeld()
    {
        // This checks if there are any active interaction hands attached to this object
        // It's the most reliable way to 'ask' the Manus script if it's busy
        var grabbedObj = GetComponent<GrabbedObject>();
        if (grabbedObj != null)
        {
            return grabbedObj.hands.Count > 0;
        }
        return false;
    }

    private void OnManusGrab()
    {
        if (spherePiece != null)
        {
            spherePiece.DetachFromSlot();
            spherePiece.SetDragging(true);
        }
    }

    private void OnManusRelease()
    {
        if (spherePiece != null)
        {
            spherePiece.SetDragging(false);
        }

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            // This wakes up the physics so it notices the Pagoda slots
            rb.WakeUp();
        }
    }
}