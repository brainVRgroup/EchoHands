using UnityEngine;
using Manus.Skeletons;

public class HandSimulator : MonoBehaviour
{
    public bool isLeftHand = false;

    [Header("Control Settings")]
    public float moveSpeed = 2.0f;
    public float rotationSpeed = 100.0f;

    [Header("Quick Fixes")]
    public bool invertForward = false; // Check these if controls feel backwards
    public bool invertRight = false;

    [Header("Debug Grab")]
    public bool ensureDebugGrabber = true;
    public KeyCode rightHandGrabKey = KeyCode.Space;
    public KeyCode leftHandGrabKey = KeyCode.RightShift;
    public float debugGrabRadius = 0.45f;

    private void Awake()
    {
        AutoDetectHandedness();
        EnsureDebugGrabber();
    }

    private void OnValidate()
    {
        AutoDetectHandedness();
    }

    private void AutoDetectHandedness()
    {
        Skeleton skeleton = GetComponent<Skeleton>();
        if (skeleton == null || skeleton.skeletonData?.nodes == null)
        {
            return;
        }

        for (int i = 0; i < skeleton.skeletonData.nodes.Count; i++)
        {
            Node node = skeleton.skeletonData.nodes[i];
            string nodeName = node?.nodeName;
            if (string.IsNullOrWhiteSpace(nodeName))
            {
                continue;
            }

            string lowered = nodeName.ToLowerInvariant();
            if (lowered.Contains("mesh_hand_l"))
            {
                isLeftHand = true;
                return;
            }

            if (lowered.Contains("mesh_hand_r"))
            {
                isLeftHand = false;
                return;
            }
        }
    }

    private void EnsureDebugGrabber()
    {
        if (!ensureDebugGrabber)
        {
            return;
        }

        ExperimentHandGrabber grabber = GetComponent<ExperimentHandGrabber>();
        if (grabber == null)
        {
            grabber = gameObject.AddComponent<ExperimentHandGrabber>();
        }

        grabber.ConfigureDebugTesting(isLeftHand ? leftHandGrabKey : rightHandGrabKey, debugGrabRadius);
    }

    void Update()
    {
        if (Input.GetMouseButton(1)) return; // Stop if flying camera

        float moveX = 0;
        float moveZ = 0;
        float moveY = 0;

        // --- 1. MOVEMENT INPUT ---
        if (!isLeftHand)
        {
            // Right Hand (WASD)
            moveX = Input.GetAxis("Horizontal"); // A/D
            moveZ = Input.GetAxis("Vertical");   // W/S
            if (Input.GetKey(KeyCode.Q)) moveY = -1;
            if (Input.GetKey(KeyCode.E)) moveY = 1;
        }
        else
        {
            // Left Hand (IJKL)
            if (Input.GetKey(KeyCode.J)) moveX = -1;
            if (Input.GetKey(KeyCode.L)) moveX = 1;
            if (Input.GetKey(KeyCode.I)) moveZ = 1;
            if (Input.GetKey(KeyCode.K)) moveZ = -1;
            if (Input.GetKey(KeyCode.U)) moveY = -1;
            if (Input.GetKey(KeyCode.O)) moveY = 1;
        }

        // Apply Inversions if checked
        if (invertForward) moveZ = -moveZ;
        if (invertRight) moveX = -moveX;

        // --- 2. CALCULATE CAMERA-RELATIVE MOVEMENT ---
        Transform cam = Camera.main.transform;
        Vector3 forward = cam.forward;
        Vector3 right = cam.right;

        // Flatten inputs so looking down doesn't drive you into the ground
        forward.y = 0; right.y = 0;
        forward.Normalize(); right.Normalize();

        Vector3 movement = (forward * moveZ + right * moveX + Vector3.up * moveY) * moveSpeed * Time.deltaTime;
        transform.Translate(movement, Space.World);

        // --- 3. ROTATION INPUT (FIXED) ---
        float rotX = 0f; // Pitch (Nodding)
        float rotY = 0f; // Yaw (Spinning)

        if (Input.GetKey(KeyCode.UpArrow)) rotX = 1f;
        if (Input.GetKey(KeyCode.DownArrow)) rotX = -1f;
        if (Input.GetKey(KeyCode.RightArrow)) rotY = 1f;
        if (Input.GetKey(KeyCode.LeftArrow)) rotY = -1f;

        // Rotate Y around WORLD UP (prevents weird tilting)
        transform.Rotate(Vector3.up * rotY * rotationSpeed * Time.deltaTime, Space.World);

        // Rotate X around LOCAL RIGHT (tilts fingers up/down)
        transform.Rotate(Vector3.right * rotX * rotationSpeed * Time.deltaTime, Space.Self);
    }
}
