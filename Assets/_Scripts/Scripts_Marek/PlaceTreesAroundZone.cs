// 12/19/2025 AI-Tag
// This was created with the help of Assistant, a Unity Artificial Intelligence product.

using System;
using UnityEngine;

public class PlaceTreesAroundZone : MonoBehaviour
{
    public GameObject treePrefab; // Assign the Tree prefab in the Inspector
    public Vector3 zoneMin = new Vector3(-26.4366455f, 8.03808594f, -11.5466557f);
    public Vector3 zoneMax = new Vector3(26.0633583f, 6.28808594f, 30.7033443f);
    public int treeCount = 100;

    void Start()
    {
        // Create a parent GameObject
        GameObject treeGroup = new GameObject("TreeGroup");

        for (int i = 0; i < treeCount; i++)
        {
            Vector3 position = GeneratePositionOutsideZone();
            GameObject treeInstance = Instantiate(treePrefab, position, Quaternion.identity);
            treeInstance.transform.parent = treeGroup.transform;
        }
    }

    Vector3 GeneratePositionOutsideZone()
    {
        Vector3 position;
        do
        {
            float x = UnityEngine.Random.Range(zoneMin.x - 10, zoneMax.x + 10);
            float y = UnityEngine.Random.Range(zoneMin.y - 10, zoneMax.y + 10);
            float z = UnityEngine.Random.Range(zoneMin.z - 10, zoneMax.z + 10);

            position = new Vector3(x, y, z);
        }
        while (IsInsideZone(position));

        return position;
    }

    bool IsInsideZone(Vector3 position)
    {
        return position.x > zoneMin.x && position.x < zoneMax.x &&
               position.y > zoneMin.y && position.y < zoneMax.y &&
               position.z > zoneMin.z && position.z < zoneMax.z;
    }
}
