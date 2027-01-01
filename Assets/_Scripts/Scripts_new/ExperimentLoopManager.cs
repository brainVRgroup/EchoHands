using UnityEngine;
using System.Collections;

public class ExperimentLoopManager : MonoBehaviour
{
    [Header("References")]
    public GameObject spherePrefab;
    public Transform spawnPoint;
    public SimulationEffectController effectController;

    [Header("Timings")]
    [Tooltip("Seconds to wait before the very first sphere starts moving.")]
    public float initialStartDelay = 5.0f;

    [Tooltip("Seconds to wait after a success before the next sphere spawns.")]
    public float nextSphereDelay = 8.0f; // New Inspector variable!

    [Header("First Sphere Entrance")]
    public Vector3 firstSphereSpawnOffset = new Vector3(0, 3, 5);

    [Header("Game State")]
    public int maxSpheres = 3;
    private int successCount = 0;
    private GameObject currentSphere;
    private Vector3 homePosition;

    void Awake()
    {
        successCount = 0;
        InteractiveSphere[] allSpheres = FindObjectsByType<InteractiveSphere>(FindObjectsSortMode.None);

        if (allSpheres.Length > 0)
        {
            InteractiveSphere firstSphere = allSpheres[0];
            currentSphere = firstSphere.gameObject;
            homePosition = firstSphere.transform.position;

            firstSphere.transform.localScale = Vector3.one * 0.01f;
            firstSphere.transform.position = homePosition + firstSphereSpawnOffset;
        }
    }

    void Start()
    {
        StartCoroutine(DelayedStart());
    }

    IEnumerator DelayedStart()
    {
        yield return new WaitForSeconds(initialStartDelay);
        InitializeFirstSphere();
    }

    void InitializeFirstSphere()
    {
        if (currentSphere != null)
        {
            InteractiveSphere sphereScript = currentSphere.GetComponent<InteractiveSphere>();
            if (sphereScript != null)
            {
                sphereScript.ConfigurePath(homePosition, homePosition + firstSphereSpawnOffset);
                if (effectController != null) effectController.StartPsychedelics();
            }
        }
    }

    public void OnPagodaSuccess()
    {
        if (currentSphere != null)
        {
            currentSphere.GetComponent<InteractiveSphere>()?.TriggerSuccess();
        }

        if (effectController != null) effectController.CalmDownEffects();

        successCount++;
        if (successCount >= maxSpheres) return;

        // Use the custom delay from the Inspector
        Invoke("SpawnNewSphere", nextSphereDelay);
    }

    void SpawnNewSphere()
    {
        if (spawnPoint == null || spherePrefab == null) return;

        GameObject newObj = Instantiate(spherePrefab, spawnPoint.position, Quaternion.identity);
        currentSphere = newObj;

        if (effectController != null) effectController.StartPsychedelics();

        InteractiveSphere sphereScript = newObj.GetComponent<InteractiveSphere>();
        if (sphereScript != null)
        {
            sphereScript.ConfigurePath(homePosition, spawnPoint.position);
        }
    }
}