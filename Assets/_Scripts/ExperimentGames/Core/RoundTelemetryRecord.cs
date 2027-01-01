using System;

[Serializable]
public class RoundTelemetryRecord
{
    public string gameId;
    public int roundIndex;
    public float triggerTimestamp = -1f;
    public float spawnTimestamp = -1f;
    public float firstGrabTimestamp = -1f;
    public float completionTimestamp = -1f;
    public int resetCount;
    public int pointsAwarded;
    public int maxPoints;
    public bool primaryObjectiveAchieved;
    public string resultLabel;

    public RoundTelemetryRecord Clone()
    {
        return new RoundTelemetryRecord
        {
            gameId = gameId,
            roundIndex = roundIndex,
            triggerTimestamp = triggerTimestamp,
            spawnTimestamp = spawnTimestamp,
            firstGrabTimestamp = firstGrabTimestamp,
            completionTimestamp = completionTimestamp,
            resetCount = resetCount,
            pointsAwarded = pointsAwarded,
            maxPoints = maxPoints,
            primaryObjectiveAchieved = primaryObjectiveAchieved,
            resultLabel = resultLabel
        };
    }
}
