using System.Collections.Generic;
using UnityEngine;

public class PagodaGameManager : MonoBehaviour
{
    [Header("Prefabs")]
    [SerializeField] private SpherePiece spherePrefab;

    [Header("Scene References")]
    [SerializeField] private PagodaSlot[] pagodasInScene;
    [SerializeField] private Transform sphereSpawnPoint;
    [SerializeField] private float sphereSpawnHeight = 0f;
    [SerializeField] private float flyDurationSeconds = 0.75f;
    [SerializeField] private float flyHeight = 0.2f;
    [SerializeField] private float resetDelaySeconds = 1.5f;

    [Header("Colors")]
    [SerializeField][ColorUsageAttribute(true, true)] private Color[] colors = new[] { Color.red, Color.green, Color.blue };

    private readonly List<PagodaSlot> pagodas = new List<PagodaSlot>();
    private readonly List<SpherePiece> spheres = new List<SpherePiece>();
    private bool isResetting;

    private void Start()
    {
        Initialize();
    }

    public void Initialize()
    {
        pagodas.Clear();
        spheres.Clear();

        if (pagodasInScene != null && pagodasInScene.Length > 0)
        {
            int count = Mathf.Min(colors.Length, pagodasInScene.Length);
            for (int i = 0; i < count; i++)
            {
                if (pagodasInScene[i] != null)
                {
                    pagodas.Add(pagodasInScene[i]);
                }
            }
        }
        else
        {
            PagodaSlot[] found = FindObjectsOfType<PagodaSlot>();
            int count = Mathf.Min(colors.Length, found.Length);
            for (int i = 0; i < count; i++)
            {
                pagodas.Add(found[i]);
            }
        }

        int colorCount = Mathf.Min(colors.Length, pagodas.Count);
        for (int i = 0; i < colorCount; i++)
        {
            pagodas[i].SetColor(colors[i]);
        }

        SpawnSpheres(colorCount);
    }

    private void SpawnSpheres(int count)
    {
        if (spherePrefab == null) return;
        if (count <= 0) return;

        int[] mapping = GetDerangementForThree(count);
        for (int i = 0; i < count; i++)
        {
            PagodaSlot pagoda = pagodas[i];
            Vector3 spawnPos = sphereSpawnPoint != null
              ? sphereSpawnPoint.position
              : pagoda.SnapPoint.position + Vector3.up * sphereSpawnHeight;
            SpherePiece sphere = Instantiate(spherePrefab, spawnPos, Quaternion.identity);
            sphere.name = $"Sphere_{i + 1}";
            sphere.SetGameManager(this);
            sphere.SetColor(colors[mapping[i]]);
            StartCoroutine(FlySphereToSlot(sphere, pagoda));
            spheres.Add(sphere);
        }
    }

    private System.Collections.IEnumerator FlySphereToSlot(SpherePiece sphere, PagodaSlot pagoda)
    {
        if (sphere == null || pagoda == null) yield break;

        Rigidbody rb = sphere.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        SphereMouseDrag drag = sphere.GetComponent<SphereMouseDrag>();
        if (drag != null) drag.enabled = false;

        Vector3 start = sphere.transform.position;
        Vector3 end = pagoda.SnapPoint.position;
        Vector3 control = (start + end) * 0.5f + Vector3.up * flyHeight;

        if (flyDurationSeconds <= 0f)
        {
            sphere.AssignToSlot(pagoda);
            if (drag != null) drag.enabled = true;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < flyDurationSeconds)
        {
            float t = Mathf.Clamp01(elapsed / flyDurationSeconds);
            sphere.transform.position = QuadraticBezier(start, control, end, t);
            elapsed += Time.deltaTime;
            yield return null;
        }

        sphere.AssignToSlot(pagoda);
        if (drag != null) drag.enabled = true;
    }

    private static Vector3 QuadraticBezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float inv = 1f - t;
        return inv * inv * a + 2f * inv * t * b + t * t * c;
    }

    private int[] GetDerangementForThree(int count)
    {
        if (count != 3)
        {
            int[] fallback = new int[count];
            for (int i = 0; i < count; i++)
            {
                fallback[i] = (i + 1) % count;
            }
            return fallback;
        }

        return Random.value < 0.5f ? new[] { 1, 2, 0 } : new[] { 2, 0, 1 };
    }

    public void CheckWin()
    {
        if (pagodas.Count == 0) return;
        for (int i = 0; i < pagodas.Count; i++)
        {
            PagodaSlot pagoda = pagodas[i];
            if (pagoda == null || pagoda.CurrentSphere == null) return;
            if (pagoda.CurrentSphere.PieceColor != pagoda.SlotColor) return;
        }

        if (isResetting) return;
        Debug.Log("Pagoda puzzle solved!");
        StartCoroutine(ResetAfterDelay());
    }

    private System.Collections.IEnumerator ResetAfterDelay()
    {
        isResetting = true;
        if (resetDelaySeconds > 0f)
        {
            yield return new WaitForSeconds(resetDelaySeconds);
        }

        for (int i = 0; i < spheres.Count; i++)
        {
            if (spheres[i] != null)
            {
                Destroy(spheres[i].gameObject);
            }
        }
        spheres.Clear();

        for (int i = 0; i < pagodas.Count; i++)
        {
            if (pagodas[i] != null)
            {
                pagodas[i].ClearSphere(pagodas[i].CurrentSphere);
            }
        }

        int colorCount = Mathf.Min(colors.Length, pagodas.Count);
        SpawnSpheres(colorCount);
        isResetting = false;
    }
}