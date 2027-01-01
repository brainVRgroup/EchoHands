using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public abstract class MiniGameController : MonoBehaviour
{
    [Header("Game Setup")]
    [SerializeField] private string gameId = "Game";
    [SerializeField] private GameObject environmentRoot;
    [SerializeField] private RoundStartTrigger[] roundStartTriggers;
    [SerializeField] private SphereResetBoundary[] playAreas;
    [SerializeField] private SphereResetButton[] resetButtons;
    [SerializeField] private float nextRoundDelaySeconds = 1.5f;
    [Header("Sphere Flight")]
    [SerializeField, Min(0.05f)] private float spawnFlightDurationMultiplier = 1f;
    [SerializeField, Min(0.01f)] private float spawnFlightArcHeightMultiplier = 1f;
    [SerializeField] private bool useArrivalEaseOut = true;
    [SerializeField, Range(0.1f, 0.95f)] private float arrivalEaseOutStart = 0.6f;
    [SerializeField, Min(1f)] private float arrivalEaseOutExponent = 2f;
    [Header("Lifecycle")]
    [SerializeField] private bool keepEnvironmentActiveOnDeactivate;
    [SerializeField] private GameObject roundWonScreen;
    [SerializeField] private GameObject gameWonScreen;
    [Header("Keyboard Testing")]
    [SerializeField] private KeyCode keyboardRoundStartKey = KeyCode.T;
    [SerializeField] private KeyCode keyboardResetKey = KeyCode.R;
    [SerializeField] private bool enableDebugLogs = true;

    private readonly List<ExperimentSphere> activeSpheres = new List<ExperimentSphere>();
    private readonly List<GameObject> trackedRoundObjects = new List<GameObject>();

    private Coroutine nextRoundRoutine;
    private Coroutine transientRoundWonScreenRoutine;
    private RoundTelemetryRecord currentRoundTelemetry;
    private bool keyboardTriggerLatched;
    private bool keyboardResetLatched;

    public event Action<MiniGameController> GameCompleted;
    public event Action<MiniGameController, int> GameScoreChanged;
    public event Action<MiniGameController, RoundTelemetryRecord> RoundResolved;

    public string GameId => gameId;
    public int CurrentRoundIndex { get; private set; } = -1;
    public int GameScore { get; private set; }
    public MiniGameState State { get; private set; } = MiniGameState.Inactive;

    public abstract int RoundCount { get; }

    protected int CurrentRoundResetCount => currentRoundTelemetry != null ? currentRoundTelemetry.resetCount : 0;
    protected IReadOnlyList<ExperimentSphere> ActiveSpheres => activeSpheres;

    public void SetNextRoundDelaySeconds(float delaySeconds)
    {
        nextRoundDelaySeconds = Mathf.Max(0f, delaySeconds);
    }

    protected virtual void Awake()
    {
        if (keyboardRoundStartKey == KeyCode.None)
        {
            keyboardRoundStartKey = KeyCode.T;
        }

        if (keyboardResetKey == KeyCode.None)
        {
            keyboardResetKey = KeyCode.R;
        }

        SubscribeTriggers();
        SetRoundWonScreenVisible(false);
        SetGameWonScreenVisible(false);
        SetEnvironmentActive(false);
    }

    protected virtual void OnDestroy()
    {
        UnsubscribeTriggers();
    }

    private void Update()
    {
        if (ExperimentSequenceManager.IsOperatorInputLocked)
        {
            keyboardTriggerLatched = false;
            keyboardResetLatched = false;
            return;
        }

        HandleKeyboardRoundStartInput();
        HandleKeyboardResetInput();
    }

    private void HandleKeyboardRoundStartInput()
    {
        if (State != MiniGameState.WaitingForTrigger)
        {
            keyboardTriggerLatched = false;
            return;
        }

        bool primaryKeyDown = Input.GetKeyDown(keyboardRoundStartKey);
        bool hardcodedTFallbackDown = keyboardRoundStartKey != KeyCode.T && Input.GetKeyDown(KeyCode.T);
        bool primaryKeyHeld = Input.GetKey(keyboardRoundStartKey);
        bool hardcodedTFallbackHeld = keyboardRoundStartKey != KeyCode.T && Input.GetKey(KeyCode.T);

        if (primaryKeyDown || hardcodedTFallbackDown)
        {
            keyboardTriggerLatched = primaryKeyHeld || hardcodedTFallbackHeld;
            TriggerFirstArmedRoundStart();
            return;
        }

        if (!primaryKeyHeld && !hardcodedTFallbackHeld)
        {
            keyboardTriggerLatched = false;
            return;
        }

        if (keyboardTriggerLatched)
        {
            return;
        }

        keyboardTriggerLatched = true;
        TriggerFirstArmedRoundStart();
    }

    private void HandleKeyboardResetInput()
    {
        if (State != MiniGameState.Spawning && State != MiniGameState.Active)
        {
            keyboardResetLatched = false;
            return;
        }

        bool primaryKeyDown = Input.GetKeyDown(keyboardResetKey);
        bool hardcodedRFallbackDown = keyboardResetKey != KeyCode.R && Input.GetKeyDown(KeyCode.R);
        bool primaryKeyHeld = Input.GetKey(keyboardResetKey);
        bool hardcodedRFallbackHeld = keyboardResetKey != KeyCode.R && Input.GetKey(KeyCode.R);

        if (primaryKeyDown || hardcodedRFallbackDown)
        {
            keyboardResetLatched = primaryKeyHeld || hardcodedRFallbackHeld;
            ResetCurrentRoundSpheres();
            return;
        }

        if (!primaryKeyHeld && !hardcodedRFallbackHeld)
        {
            keyboardResetLatched = false;
            return;
        }

        if (keyboardResetLatched)
        {
            return;
        }

        keyboardResetLatched = true;
        ResetCurrentRoundSpheres();
    }

    [ContextMenu("Activate Game")]
    public void ActivateGame()
    {
        if (nextRoundRoutine != null)
        {
            StopCoroutine(nextRoundRoutine);
            nextRoundRoutine = null;
        }

        StopTransientRoundWonScreenRoutine(hideScreen: true);
        GameScore = 0;
        CurrentRoundIndex = -1;
        currentRoundTelemetry = null;

        SetEnvironmentActive(true);
        Log($"Game activated. Total rounds: {RoundCount}.");
        OnGameActivated();
        PrepareNextRound();
    }

    [ContextMenu("Deactivate Game")]
    public void DeactivateGame()
    {
        if (nextRoundRoutine != null)
        {
            StopCoroutine(nextRoundRoutine);
            nextRoundRoutine = null;
        }

        StopTransientRoundWonScreenRoutine(hideScreen: true);
        bool keepEnvironmentActive = ShouldKeepEnvironmentActiveOnDeactivate();
        bool cleanupRoundObjects = ShouldCleanupRoundObjectsOnDeactivate();

        ArmAllTriggers(false);
        if (cleanupRoundObjects)
        {
            CleanupRoundRuntime();
        }
        currentRoundTelemetry = null;
        State = MiniGameState.Inactive;
        SetRoundWonScreenVisible(false);
        SetGameWonScreenVisible(false);
        Log("Game deactivated.");
        OnGameDeactivated();
        if (!keepEnvironmentActive)
        {
            SetEnvironmentActive(false);
        }
    }

    public bool CanSphereInteract(ExperimentSphere sphere)
    {
        return sphere != null
            && sphere.BelongsTo(this, CurrentRoundIndex)
            && !ExperimentSequenceManager.IsOperatorInputLocked
            && (State == MiniGameState.Spawning || State == MiniGameState.Active);
    }

    public bool OwnsSphere(ExperimentSphere sphere)
    {
        return sphere != null && sphere.Owner == this;
    }

    public bool UsesPlayArea(SphereResetBoundary playArea)
    {
        if (playArea == null || playAreas == null)
        {
            return false;
        }

        for (int i = 0; i < playAreas.Length; i++)
        {
            if (playAreas[i] == playArea)
            {
                return true;
            }
        }

        return false;
    }

    public bool UsesResetButton(SphereResetButton resetButton)
    {
        if (resetButton == null || resetButtons == null)
        {
            return false;
        }

        for (int i = 0; i < resetButtons.Length; i++)
        {
            if (resetButtons[i] == resetButton)
            {
                return true;
            }
        }

        return false;
    }

    protected virtual bool CanManualResetCurrentRound()
    {
        return true;
    }

    public void ResetCurrentRoundSpheres()
    {
        if (State != MiniGameState.Spawning && State != MiniGameState.Active)
        {
            return;
        }

        if (!CanManualResetCurrentRound())
        {
            Log($"Manual reset blocked for round {CurrentRoundIndex + 1}.");
            return;
        }

        List<ExperimentSphere> spheresToReset = new List<ExperimentSphere>();
        HashSet<ExperimentSphere> uniqueSpheres = new HashSet<ExperimentSphere>();

        for (int i = activeSpheres.Count - 1; i >= 0; i--)
        {
            ExperimentSphere sphere = activeSpheres[i];
            if (sphere == null)
            {
                activeSpheres.RemoveAt(i);
                continue;
            }

            if (sphere.Owner != this || sphere.RoundIndex != CurrentRoundIndex)
            {
                continue;
            }

            if (uniqueSpheres.Add(sphere))
            {
                spheresToReset.Add(sphere);
            }
        }

        ExperimentSphere[] sceneSpheres = FindObjectsByType<ExperimentSphere>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < sceneSpheres.Length; i++)
        {
            ExperimentSphere sphere = sceneSpheres[i];
            if (sphere == null || sphere.Owner != this || sphere.RoundIndex != CurrentRoundIndex)
            {
                continue;
            }

            if (uniqueSpheres.Add(sphere))
            {
                spheresToReset.Add(sphere);
            }
        }

        // Safety net for unexpected round-index mismatches on leftover owned spheres.
        if (spheresToReset.Count == 0)
        {
            for (int i = 0; i < sceneSpheres.Length; i++)
            {
                ExperimentSphere sphere = sceneSpheres[i];
                if (sphere == null || sphere.Owner != this)
                {
                    continue;
                }

                if (uniqueSpheres.Add(sphere))
                {
                    spheresToReset.Add(sphere);
                }
            }
        }

        Log($"Manual reset requested for round {CurrentRoundIndex + 1}. Resetting spheres: {spheresToReset.Count}.");

        for (int i = 0; i < spheresToReset.Count; i++)
        {
            if (spheresToReset[i] != null)
            {
                spheresToReset[i].ResetToResetPose("manual");
            }
        }

        OnManualResetRequested();
    }

    public void NotifySphereGrabbed(ExperimentSphere sphere)
    {
        if (!CanSphereInteract(sphere) || currentRoundTelemetry == null || currentRoundTelemetry.firstGrabTimestamp >= 0f)
        {
            return;
        }

        currentRoundTelemetry.firstGrabTimestamp = Time.time;
    }

    public void NotifySphereReset(ExperimentSphere sphere, string reason)
    {
        if (!CanSphereInteract(sphere) || currentRoundTelemetry == null)
        {
            return;
        }

        currentRoundTelemetry.resetCount++;
        Log($"Sphere reset. Round {CurrentRoundIndex + 1}, reason: {reason}, reset count: {currentRoundTelemetry.resetCount}.");
        OnSphereReset(sphere, reason);
    }

    protected void MarkRoundReady()
    {
        if (State != MiniGameState.Spawning)
        {
            return;
        }

        if (currentRoundTelemetry != null && currentRoundTelemetry.spawnTimestamp < 0f)
        {
            currentRoundTelemetry.spawnTimestamp = Time.time;
        }

        State = MiniGameState.Active;
        Log($"Round {CurrentRoundIndex + 1} is active.");
        OnRoundActivated(CurrentRoundIndex);
    }

    protected void CompleteCurrentRound(int pointsAwarded, int maxPoints, bool primaryObjectiveAchieved, string resultLabel)
    {
        if (State != MiniGameState.Active && State != MiniGameState.Spawning)
        {
            return;
        }

        State = MiniGameState.Resolving;
        ArmAllTriggers(false);
        StopTransientRoundWonScreenRoutine();

        if (currentRoundTelemetry != null)
        {
            currentRoundTelemetry.completionTimestamp = Time.time;
            currentRoundTelemetry.pointsAwarded = Mathf.Max(0, pointsAwarded);
            currentRoundTelemetry.maxPoints = Mathf.Max(0, maxPoints);
            currentRoundTelemetry.primaryObjectiveAchieved = primaryObjectiveAchieved;
            currentRoundTelemetry.resultLabel = resultLabel;
        }

        GameScore += Mathf.Max(0, pointsAwarded);
        GameScoreChanged?.Invoke(this, GameScore);

        if (currentRoundTelemetry != null)
        {
            RoundResolved?.Invoke(this, currentRoundTelemetry.Clone());
        }

        SetRoundWonScreenVisible(CurrentRoundIndex < RoundCount - 1);
        Log(
            $"Round {CurrentRoundIndex + 1} complete. Result: {resultLabel}, " +
            $"points: {Mathf.Max(0, pointsAwarded)}/{Mathf.Max(0, maxPoints)}, " +
            $"primary objective: {primaryObjectiveAchieved}, total score: {GameScore}.");

        OnRoundCompleted(CurrentRoundIndex);

        if (CurrentRoundIndex >= RoundCount - 1)
        {
            FinishGame();
            return;
        }

        nextRoundRoutine = StartCoroutine(BeginNextRoundAfterDelay());
    }

    protected void RegisterSpawnedSphere(ExperimentSphere sphere, Transform resetAnchor)
    {
        if (sphere == null)
        {
            return;
        }

        TrackRoundObject(sphere.gameObject);
        sphere.ConfigureForRound(this, CurrentRoundIndex, resetAnchor);
        activeSpheres.Add(sphere);

        if (currentRoundTelemetry != null && currentRoundTelemetry.spawnTimestamp < 0f)
        {
            currentRoundTelemetry.spawnTimestamp = Time.time;
        }
    }

    protected void TrackRoundObject(GameObject roundObject)
    {
        if (roundObject == null)
        {
            return;
        }

        trackedRoundObjects.Add(roundObject);
    }

    protected virtual void OnGameActivated()
    {
    }

    protected virtual void OnGameDeactivated()
    {
    }

    protected virtual void OnRoundPrepared(int roundIndex)
    {
    }

    protected virtual void OnRoundActivated(int roundIndex)
    {
    }

    protected virtual bool CanStartRoundOnTrigger(RoundStartTrigger trigger)
    {
        return true;
    }

    protected virtual void OnRoundTriggerAttemptedWhileLocked(int roundIndex, RoundStartTrigger trigger)
    {
    }

    protected virtual void OnRoundCompleted(int roundIndex)
    {
    }

    protected virtual void OnRoundCleanup(int roundIndex)
    {
    }

    protected virtual void OnSphereReset(ExperimentSphere sphere, string reason)
    {
    }

    protected virtual void OnManualResetRequested()
    {
    }

    protected virtual bool ShouldKeepEnvironmentActiveOnDeactivate()
    {
        return keepEnvironmentActiveOnDeactivate;
    }

    protected virtual bool ShouldCleanupRoundObjectsOnDeactivate()
    {
        return true;
    }

    public virtual void ApplySharedPalette()
    {
    }

    public bool TryGetSpawnFlightTuning(
        out float durationMultiplier,
        out bool enableEaseOut,
        out float easeOutStart,
        out float easeOutExponent)
    {
        durationMultiplier = spawnFlightDurationMultiplier;
        enableEaseOut = useArrivalEaseOut;
        easeOutStart = arrivalEaseOutStart;
        easeOutExponent = arrivalEaseOutExponent;
        return true;
    }

    public void ApplySpawnFlightTuning(
        float durationMultiplier,
        bool enableEaseOut,
        float easeOutStart,
        float easeOutExponent)
    {
        spawnFlightDurationMultiplier = Mathf.Max(0.05f, durationMultiplier);
        useArrivalEaseOut = enableEaseOut;
        arrivalEaseOutStart = Mathf.Clamp(easeOutStart, 0.1f, 0.95f);
        arrivalEaseOutExponent = Mathf.Max(1f, easeOutExponent);
    }

    protected abstract void OnRoundTriggered(int roundIndex, RoundStartTrigger trigger);

    protected int CountRegisteredOwnedSpheres(bool currentRoundOnly)
    {
        int count = 0;
        for (int i = activeSpheres.Count - 1; i >= 0; i--)
        {
            ExperimentSphere sphere = activeSpheres[i];
            if (sphere == null)
            {
                activeSpheres.RemoveAt(i);
                continue;
            }

            if (sphere.Owner != this)
            {
                continue;
            }

            if (currentRoundOnly && sphere.RoundIndex != CurrentRoundIndex)
            {
                continue;
            }

            count++;
        }

        return count;
    }

    protected int CountOwnedSpheresInScene(bool currentRoundOnly)
    {
        ExperimentSphere[] sceneSpheres = FindObjectsByType<ExperimentSphere>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        int count = 0;

        for (int i = 0; i < sceneSpheres.Length; i++)
        {
            ExperimentSphere sphere = sceneSpheres[i];
            if (sphere == null || sphere.Owner != this)
            {
                continue;
            }

            if (currentRoundOnly && sphere.RoundIndex != CurrentRoundIndex)
            {
                continue;
            }

            count++;
        }

        return count;
    }

    protected IEnumerator FlySphereToStartPoint(ExperimentSphere sphere, Transform startPoint, float durationSeconds, float arcHeight)
    {
        if (sphere == null || startPoint == null)
        {
            yield break;
        }

        Rigidbody body = sphere.GetComponent<Rigidbody>();
        sphere.SetSnapSuppressed(true);

        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            body.useGravity = false;
        }

        Vector3 startPosition = sphere.transform.position;
        Quaternion startRotation = sphere.transform.rotation;
        Vector3 endPosition = startPoint.position;
        Quaternion endRotation = startPoint.rotation;

        float adjustedDuration = GetAdjustedFlightDuration(durationSeconds);

        if (adjustedDuration <= 0f)
        {
            sphere.transform.SetPositionAndRotation(endPosition, endRotation);
        }
        else
        {
            float arcMultiplier = GetSafeSpawnArcHeightMultiplier();
            float adjustedArcHeight = Mathf.Max(0f, arcHeight * arcMultiplier);
            Vector3 controlPoint = (startPosition + endPosition) * 0.5f + Vector3.up * adjustedArcHeight;
            float elapsed = 0f;

            while (elapsed < adjustedDuration)
            {
                float linearT = Mathf.Clamp01(elapsed / adjustedDuration);
                float t = EvaluateFlightProgress(linearT);
                sphere.transform.position = QuadraticBezier(startPosition, controlPoint, endPosition, t);
                sphere.transform.rotation = Quaternion.Slerp(startRotation, endRotation, t);
                elapsed += Time.deltaTime;
                yield return null;
            }

            sphere.transform.SetPositionAndRotation(endPosition, endRotation);
        }

        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            body.useGravity = false;
        }

        sphere.SetSnapSuppressed(false);
        sphere.TrySnapNow();
        sphere.BeginIdleFloat();
    }

    protected float GetAdjustedFlightDuration(float durationSeconds)
    {
        return durationSeconds <= 0f
            ? 0f
            : Mathf.Max(0.05f, durationSeconds * Mathf.Max(0.05f, spawnFlightDurationMultiplier));
    }

    private float GetSafeSpawnArcHeightMultiplier()
    {
        return spawnFlightArcHeightMultiplier > 0f
            ? spawnFlightArcHeightMultiplier
            : 1f;
    }

    private IEnumerator BeginNextRoundAfterDelay()
    {
        yield return new WaitForSeconds(nextRoundDelaySeconds);
        PrepareNextRound();
    }

    private void PrepareNextRound()
    {
        if (nextRoundRoutine != null)
        {
            StopCoroutine(nextRoundRoutine);
            nextRoundRoutine = null;
        }

        CleanupRoundRuntime();

        if (CurrentRoundIndex >= RoundCount - 1)
        {
            FinishGame();
            return;
        }

        CurrentRoundIndex++;
        currentRoundTelemetry = new RoundTelemetryRecord
        {
            gameId = gameId,
            roundIndex = CurrentRoundIndex
        };

        StopTransientRoundWonScreenRoutine();
        SetRoundWonScreenVisible(false);
        SetGameWonScreenVisible(false);
        State = MiniGameState.WaitingForTrigger;
        Log($"Round {CurrentRoundIndex + 1} prepared. Waiting for trigger.");
        OnRoundPrepared(CurrentRoundIndex);
        ArmAllTriggers(true);
    }

    private void FinishGame()
    {
        ArmAllTriggers(false);
        State = MiniGameState.Complete;
        StopTransientRoundWonScreenRoutine();
        SetRoundWonScreenVisible(false);
        SetGameWonScreenVisible(true);
        Log($"Game complete. Final score: {GameScore}.");
        GameCompleted?.Invoke(this);
    }

    private void CleanupRoundRuntime()
    {
        if (CurrentRoundIndex >= 0)
        {
            OnRoundCleanup(CurrentRoundIndex);
        }

        for (int i = trackedRoundObjects.Count - 1; i >= 0; i--)
        {
            if (trackedRoundObjects[i] != null)
            {
                Destroy(trackedRoundObjects[i]);
            }
        }

        trackedRoundObjects.Clear();
        activeSpheres.Clear();
    }

    private void HandleTrigger(RoundStartTrigger trigger)
    {
        if (State != MiniGameState.WaitingForTrigger)
        {
            return;
        }

        if (!CanStartRoundOnTrigger(trigger))
        {
            Log($"Round {CurrentRoundIndex + 1} trigger blocked by pre-start validation.");
            OnRoundTriggerAttemptedWhileLocked(CurrentRoundIndex, trigger);
            return;
        }

        ArmAllTriggers(false);

        if (currentRoundTelemetry != null)
        {
            currentRoundTelemetry.triggerTimestamp = Time.time;
        }

        State = MiniGameState.Spawning;
        Log($"Round {CurrentRoundIndex + 1} triggered by '{trigger.name}'.");
        OnRoundTriggered(CurrentRoundIndex, trigger);
    }

    private void HandleTriggerWhileDisarmed(RoundStartTrigger trigger)
    {
        OnRoundTriggerAttemptedWhileLocked(CurrentRoundIndex, trigger);
    }

    private void SubscribeTriggers()
    {
        if (roundStartTriggers == null)
        {
            return;
        }

        for (int i = 0; i < roundStartTriggers.Length; i++)
        {
            if (roundStartTriggers[i] != null)
            {
                roundStartTriggers[i].Triggered += HandleTrigger;
                roundStartTriggers[i].TriggeredWhileDisarmed += HandleTriggerWhileDisarmed;
            }
        }
    }

    private void UnsubscribeTriggers()
    {
        if (roundStartTriggers == null)
        {
            return;
        }

        for (int i = 0; i < roundStartTriggers.Length; i++)
        {
            if (roundStartTriggers[i] != null)
            {
                roundStartTriggers[i].Triggered -= HandleTrigger;
                roundStartTriggers[i].TriggeredWhileDisarmed -= HandleTriggerWhileDisarmed;
            }
        }
    }

    private void ArmAllTriggers(bool armed)
    {
        if (roundStartTriggers == null)
        {
            return;
        }

        for (int i = 0; i < roundStartTriggers.Length; i++)
        {
            if (roundStartTriggers[i] != null)
            {
                roundStartTriggers[i].SetArmed(armed);
            }
        }
    }

    private void TriggerFirstArmedRoundStart()
    {
        if (roundStartTriggers == null || roundStartTriggers.Length == 0)
        {
            Log($"Keyboard round-start '{keyboardRoundStartKey}' has no configured trigger. Using direct fallback.");
            ForceStartRoundFromKeyboardFallback("no trigger configured");
            return;
        }

        RoundStartTrigger firstAvailableTrigger = null;
        for (int i = 0; i < roundStartTriggers.Length; i++)
        {
            RoundStartTrigger trigger = roundStartTriggers[i];
            if (trigger == null)
            {
                continue;
            }

            firstAvailableTrigger ??= trigger;
            if (trigger.IsArmed)
            {
                trigger.Trigger();
                return;
            }
        }

        if (firstAvailableTrigger != null)
        {
            Log($"Keyboard round-start '{keyboardRoundStartKey}' using ForceTrigger fallback (no armed trigger found).");
            firstAvailableTrigger.ForceTrigger();
            if (State == MiniGameState.WaitingForTrigger)
            {
                Log($"Keyboard round-start '{keyboardRoundStartKey}' force trigger had no subscriber. Using direct fallback.");
                ForceStartRoundFromKeyboardFallback("force trigger had no subscriber");
            }
            return;
        }

        Log($"Keyboard round-start '{keyboardRoundStartKey}' has no trigger instance. Using direct fallback.");
        ForceStartRoundFromKeyboardFallback("no trigger instance");
    }

    private void ForceStartRoundFromKeyboardFallback(string reason)
    {
        if (State != MiniGameState.WaitingForTrigger)
        {
            return;
        }

        ArmAllTriggers(false);

        if (currentRoundTelemetry != null)
        {
            currentRoundTelemetry.triggerTimestamp = Time.time;
        }

        State = MiniGameState.Spawning;
        Log($"Round {CurrentRoundIndex + 1} triggered by direct keyboard fallback ({reason}).");
        OnRoundTriggered(CurrentRoundIndex, null);
    }

    private void SetEnvironmentActive(bool isActive)
    {
        if (environmentRoot != null && environmentRoot != gameObject)
        {
            environmentRoot.SetActive(isActive);
        }
    }

    private static Vector3 QuadraticBezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float inverse = 1f - t;
        return inverse * inverse * a + 2f * inverse * t * b + t * t * c;
    }

    private float EvaluateFlightProgress(float linearT)
    {
        if (!useArrivalEaseOut)
        {
            return Mathf.Clamp01(linearT);
        }

        float clampedLinear = Mathf.Clamp01(linearT);
        float easeStart = Mathf.Clamp(arrivalEaseOutStart, 0.1f, 0.95f);

        if (clampedLinear <= easeStart)
        {
            return clampedLinear;
        }

        float tail = (clampedLinear - easeStart) / (1f - easeStart);
        float easedTail = 1f - Mathf.Pow(1f - tail, Mathf.Max(1f, arrivalEaseOutExponent));
        return Mathf.Lerp(easeStart, 1f, easedTail);
    }

    protected void FlashRoundWonScreen(float durationSeconds)
    {
        if (roundWonScreen == null || durationSeconds <= 0f)
        {
            return;
        }

        StopTransientRoundWonScreenRoutine();
        SetRoundWonScreenVisible(true);
        transientRoundWonScreenRoutine = StartCoroutine(HideTransientRoundWonScreenAfterDelay(durationSeconds));
    }

    private IEnumerator HideTransientRoundWonScreenAfterDelay(float durationSeconds)
    {
        yield return new WaitForSeconds(Mathf.Max(0.01f, durationSeconds));
        transientRoundWonScreenRoutine = null;

        if (State == MiniGameState.WaitingForTrigger || State == MiniGameState.Spawning || State == MiniGameState.Active)
        {
            SetRoundWonScreenVisible(false);
        }
    }

    private void StopTransientRoundWonScreenRoutine(bool hideScreen = false)
    {
        if (transientRoundWonScreenRoutine != null)
        {
            StopCoroutine(transientRoundWonScreenRoutine);
            transientRoundWonScreenRoutine = null;
        }

        if (hideScreen)
        {
            SetRoundWonScreenVisible(false);
        }
    }

    private void SetRoundWonScreenVisible(bool visible)
    {
        if (roundWonScreen != null)
        {
            roundWonScreen.SetActive(visible);
        }
    }

    private void SetGameWonScreenVisible(bool visible)
    {
        if (gameWonScreen != null)
        {
            gameWonScreen.SetActive(visible);
        }
    }

    protected void Log(string message)
    {
        if (!enableDebugLogs)
        {
            return;
        }

        Debug.Log($"[{gameId}] {message}", this);
    }
}
