using UnityEngine;

public class RotateHand : MonoBehaviour 
{
    public void Start()
    {
        transform.rotation = Quaternion.Euler(180f, 0f, 0f);
    }
}
