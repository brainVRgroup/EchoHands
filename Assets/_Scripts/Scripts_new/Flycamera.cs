using UnityEngine;

public class FlyCamera : MonoBehaviour
{
    public float speed = 10.0f;
    public float sensitivity = 2.0f;

    void Update()
    {
        // ONLY move or rotate if Right Mouse Button is held
        if (Input.GetMouseButton(1))
        {
            // WASD Movement (Now only works while holding Right Click)
            float moveX = Input.GetAxis("Horizontal") * speed * Time.deltaTime;
            float moveZ = Input.GetAxis("Vertical") * speed * Time.deltaTime;
            transform.Translate(moveX, 0, moveZ);

            // Mouse Rotation
            float rotateX = Input.GetAxis("Mouse X") * sensitivity;
            float rotateY = Input.GetAxis("Mouse Y") * sensitivity;

            transform.Rotate(0, rotateX, 0, Space.World);
            transform.Rotate(-rotateY, 0, 0, Space.Self);
        }
    }
}