using System;
using UnityEngine;

[Serializable]
public class PoolPartyRoundDefinition
{
    [SerializeField] private string roundName = "Round";
    [SerializeField] private Transform sphereSpawnPoint;
    [SerializeField] private Transform[] startPoints;
    [SerializeField] private Transform[] resetPoints;
    [SerializeField] private Transform sphereResetPoint;
    [SerializeField] private PoolPartyTargetZone[] targetZones;
    [SerializeField] private float flyDurationSeconds = 0.75f;
    [SerializeField] private float flyArcHeight = 0.25f;
    [SerializeField] private int correctPoints = 10;
    [SerializeField] private int missPoints = 5;

    public string RoundName => roundName;
    public Transform SphereSpawnPoint => sphereSpawnPoint;
    public Transform[] StartPoints => startPoints;
    public Transform[] ResetPoints => resetPoints;
    public Transform SphereResetPoint => sphereResetPoint != null ? sphereResetPoint : sphereSpawnPoint;
    public PoolPartyTargetZone[] TargetZones => targetZones;
    public float FlyDurationSeconds => flyDurationSeconds;
    public float FlyArcHeight => flyArcHeight;
    public int CorrectPoints => correctPoints;
    public int MissPoints => missPoints;
}
