using UnityEngine;

public class Levitate : MonoBehaviour
{
    [Header("Settings")]
    public float speed = 2.0f;   // How fast it bobs
    public float height = 0.5f;  // How high it goes

    Vector3 startPos;

    void Start()
    {
        // Save the starting position so we bob around that specific point
        startPos = transform.position;
    }

    void Update()
    {
        // Calculate the new Y position using a Sine wave
        float newY = startPos.y + Mathf.Sin(Time.time * speed) * height;

        // Apply the new position
        transform.position = new Vector3(startPos.x, newY, startPos.z);
    }
}
