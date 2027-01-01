using System;
using UnityEngine;

[Serializable]
public class PagodaRoundDefinition
{
    [SerializeField] private string roundName = "Round";
    [SerializeField] private PagodaTargetSlot[] slots;
    [SerializeField] private Transform sphereSpawnPoint;
    [SerializeField] private Transform[] startPoints;
    [SerializeField] private Transform[] resetPoints;
    [SerializeField] private Transform sphereResetPoint;
    [SerializeField] private float spawnHeightOffset = 0.5f;
    [SerializeField] private float flyDurationSeconds = 0.75f;
    [SerializeField] private float flyArcHeight = 0.25f;
    [SerializeField] private int perfectPoints = 10;
    [SerializeField] private int minimumPoints = 6;
    [SerializeField] private int resetPenalty = 1;

    public string RoundName => roundName;
    public PagodaTargetSlot[] Slots => slots;
    public Transform SphereSpawnPoint => sphereSpawnPoint;
    public Transform[] StartPoints => startPoints;
    public Transform[] ResetPoints => resetPoints;
    public Transform SphereResetPoint => sphereResetPoint != null ? sphereResetPoint : sphereSpawnPoint;
    public float SpawnHeightOffset => spawnHeightOffset;
    public float FlyDurationSeconds => flyDurationSeconds;
    public float FlyArcHeight => flyArcHeight;
    public int PerfectPoints => perfectPoints;
    public int MinimumPoints => minimumPoints;
    public int ResetPenalty => resetPenalty;
}
