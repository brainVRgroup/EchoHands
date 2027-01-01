using System;
using UnityEngine;

[Serializable]
public class ColumnBalanceRoundDefinition
{
    [SerializeField] private string roundName = "Round";
    [SerializeField] private float[] startHeights = new float[] { 0.62f, 0.48f, 0.58f };
    [SerializeField] private float spawnOffset = -0.35f;
    [SerializeField, Min(0.01f)] private float riseDurationSeconds = 1.1f;
    [SerializeField, Min(0f)] private float riseOvershootHeight = 0.04f;
    [SerializeField, Min(0f)] private float settleDurationSeconds = 0.15f;
    [SerializeField] private int perfectPoints = 10;
    [SerializeField] private int minimumPoints = 5;
    [SerializeField] private int resetPenalty = 1;

    public string RoundName => roundName;
    public float[] StartHeights => startHeights;
    public float SpawnOffset => spawnOffset;
    public float RiseDurationSeconds => riseDurationSeconds;
    public float RiseOvershootHeight => riseOvershootHeight;
    public float SettleDurationSeconds => settleDurationSeconds;
    public int PerfectPoints => perfectPoints;
    public int MinimumPoints => minimumPoints;
    public int ResetPenalty => resetPenalty;

    public float GetStartHeight(int columnIndex, float fallbackHeight)
    {
        if (startHeights == null || columnIndex < 0 || columnIndex >= startHeights.Length)
        {
            return fallbackHeight;
        }

        return startHeights[columnIndex];
    }
}
