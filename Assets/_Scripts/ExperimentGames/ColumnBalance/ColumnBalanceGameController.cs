using System;
using System.Collections;
using TMPro;
using UnityEngine;

public class ColumnBalanceGameController : MiniGameController
{
    [Serializable]
    private struct ColumnHeightBounds
    {
        [SerializeField] private float minHeight;
        [SerializeField] private float maxHeight;

        public ColumnHeightBounds(float minHeight, float maxHeight)
        {
            this.minHeight = minHeight;
            this.maxHeight = maxHeight;
        }

        public float MinHeight => minHeight;
        public float MaxHeight => maxHeight;
    }

    private enum ColumnLinkTarget
    {
        A = 0,
        B = 1,
        C = 2
    }

    [SerializeField] private int roundCount = 1;
    [SerializeField] private ColumnPushHandle[] columns = new ColumnPushHandle[3];
    [SerializeField] private ColumnBalanceRoundDefinition[] rounds;

    [Header("Pair Coupling")]
    [SerializeField, Min(0f)] private float pairCouplingStrength = 0.75f;
    [SerializeField] private ColumnLinkTarget pushALinkedColumn = ColumnLinkTarget.C;
    [SerializeField] private ColumnLinkTarget pushBLinkedColumn = ColumnLinkTarget.A;
    [SerializeField] private ColumnLinkTarget pushCLinkedColumn = ColumnLinkTarget.B;

    [Header("Legacy Coupling Effects (Unused, kept for compatibility)")]
    [SerializeField] private Vector3 pushAEffect = new Vector3(-1f, 0.3f, 0f);
    [SerializeField] private Vector3 pushBEffect = new Vector3(0f, -1f, -0.3f);
    [SerializeField] private Vector3 pushCEffect = new Vector3(0.3f, 0f, -1f);

    [Header("Height Limits (Per Column)")]
    [SerializeField] private ColumnHeightBounds[] columnHeightBounds = new ColumnHeightBounds[3];
    [Header("Height Limits (Legacy Fallback)")]
    [SerializeField] private float minHeight = 0.2f;
    [SerializeField] private float maxHeight = 1.2f;
    [Header("Solvability Guard")]
    [SerializeField] private bool autoEnsureTopMarkerSolvableRange = true;
    [SerializeField, Min(0f)] private float solvableRangePadding = 0.01f;

    [Header("Push Tuning")]
    [SerializeField, Min(0f)] private float pushScale = 1f;
    [SerializeField, Min(0f)] private float minimumPushDelta = 0.0005f;

    [Header("Solve Condition")]
    [SerializeField] private bool solveUsingTopMarkers = true;
    [SerializeField, Min(0f)] private float equalTolerance = 0.03f;
    [SerializeField, Min(0f)] private float equalHoldSeconds = 0.8f;
    [SerializeField] private bool requirePlayerPushBeforeSolve = true;

    [Header("Reset Behavior")]
    [SerializeField] private bool animateManualReset = true;
    [SerializeField, Min(0.01f)] private float manualResetDurationSeconds = 0.35f;
    [Header("Visual Flow")]
    [SerializeField] private bool hideColumnsUntilRoundTriggered = true;
    [Header("Layout Guard")]
    [SerializeField] private bool keepMiddleColumnBetweenOuterColumns = false;
    [SerializeField] private bool useExplicitColumnLocalPositions = false;
    [SerializeField] private Vector3[] explicitColumnLocalPositions = new Vector3[3];
    [SerializeField] private bool useExplicitStageTwoLocalPositions = false;
    [SerializeField] private Vector3[] explicitStageTwoLocalPositions = new Vector3[3];
    [Header("Round Entry")]
    [SerializeField] private bool useTwoStageRoundEntrance = true;
    [SerializeField] private float stageOneAnchorHeight = 0f;
    [SerializeField, Min(0f)] private float stageTwoDurationSeconds = 0.45f;
    [SerializeField, Min(0f)] private float stageOneHoldSeconds = 0f;
    [Header("Position 2 Randomization")]
    [SerializeField] private bool randomizePlayablePositionHeights = true;
    [SerializeField] private bool useScaleOnlyPlayableState = true;
    [SerializeField] private bool randomizeOnManualReset = false;
    [SerializeField, Min(1)] private int randomizationStepsMin = 4;
    [SerializeField, Min(1)] private int randomizationStepsMax = 9;
    [SerializeField, Min(0f)] private float randomizationStepAmountMin = 0.03f;
    [SerializeField, Min(0f)] private float randomizationStepAmountMax = 0.14f;
    [SerializeField, Min(1)] private int randomizationAttempts = 60;
    [SerializeField, Min(0f)] private float minimumRandomizedTopSpread = 0.08f;
    [Header("Position 2 Height Scale (Y)")]
    [SerializeField] private bool randomizeColumnHeightScaleY = true;
    [SerializeField, Min(0.1f)] private float minColumnScaleYMultiplier = 0.75f;
    [SerializeField, Min(0.1f)] private float maxColumnScaleYMultiplier = 1.35f;
    [SerializeField, Range(0f, 1f)] private float minimumScaleDifferencePercent = 0.18f;
    [SerializeField, Min(1)] private int scaleRandomizationAttempts = 8;
    [SerializeField] private bool randomizeScaleOnManualReset = false;
    [Header("Round Completion Exit")]
    [SerializeField] private bool sinkColumnsBeforeRoundComplete = true;
    [SerializeField, Min(0f)] private float roundCompleteSinkDurationSeconds = 0.7f;
    [SerializeField, Min(0f)] private float roundCompleteSinkExtraOffset = 0.2f;
    [SerializeField, Min(0f)] private float sinkTopMarkerBelowFloorOnComplete = 0.2f;
    [Header("Instruction UI")]
    [SerializeField] private GameObject instructionScreen;
    [SerializeField] private TMP_Text instructionText;
    [SerializeField, TextArea] private string instructionMessage = "Push the columns so their tops line up at the same height.";
    [SerializeField] private TMP_FontAsset instructionFontOverride;
    [SerializeField] private bool showInstructionWhileWaitingForTrigger = true;
    [SerializeField] private bool showInstructionDuringRound = true;
    [Header("Ground Anchor")]
    [SerializeField] private bool anchorColumnsToFloorByBottomMarkers = true;
    [SerializeField] private Transform floorReference;
    [SerializeField, Min(0f)] private float floorYFallback = 0f;
    [SerializeField, Min(0f)] private float startBottomClearance = 0.01f;
    [SerializeField] private float minimumBottomClearanceDuringPush = -0.04f;
    [SerializeField, Min(0f)] private float maximumBottomLiftDuringPush = 0.005f;
    [SerializeField, Min(0f)] private float minimumTopMarkerAboveFloorDuringPush = 0.02f;

    private readonly float[] logicalHeights = new float[3];
    private readonly float[] runtimeMinHeights = new float[3];
    private readonly float[] runtimeMaxHeights = new float[3];
    private readonly float[] cachedRoundStartHeights = new float[3];
    private readonly Vector3[] baselineColumnScales = new Vector3[3];
    private readonly float[] cachedRoundStartScaleYMultipliers = new float[3];
    private bool runtimeBoundsInitialized;
    private bool hasCachedRoundStartHeights;
    private bool baselineScalesCaptured;
    private bool isResolvingRoundWithSink;
    private bool isManualResetAnimating;
    private int manualResetCount;
    private float equalHoldTimer;
    private bool hasRegisteredPushThisRound;
    private bool hasLoggedMissingTopMarkers;
    private Coroutine roundEntranceRoutine;
    private Coroutine solveWatchRoutine;
    private Coroutine manualResetRoutine;

    public override int RoundCount => Mathf.Max(0, roundCount);

    public void PrepareForOperatorSkip()
    {
        StopRunningRoutines();
        SetColumnInputEnabled(false);
        SetInstructionVisible(false);
    }

    protected override void Awake()
    {
        base.Awake();
        EnsureFixedPairMapping();
        EnsureColumnHeightBounds();
        InitializeRuntimeBounds();
        BindColumns();
        EnsureColumnLayout();
        CaptureBaselineColumnScales();
        SetColumnInputEnabled(false);
        if (hideColumnsUntilRoundTriggered)
        {
            SetColumnsVisible(false);
        }

        SetInstructionVisible(false);
    }

    protected override void OnGameActivated()
    {
        EnsureFixedPairMapping();
        EnsureColumnHeightBounds();
        InitializeRuntimeBounds();
        BindColumns();
        EnsureColumnLayout();
        CaptureBaselineColumnScales();
        SetColumnInputEnabled(false);
        if (hideColumnsUntilRoundTriggered)
        {
            SetColumnsVisible(false);
        }

        ApplyInstructionPresentation();
        SetInstructionVisible(showInstructionWhileWaitingForTrigger);

        ColumnBalanceRoundDefinition firstRound = GetRound(0);
        if (firstRound != null)
        {
            PositionColumnsAtRoundSpawn(firstRound);
        }
    }

    protected override void OnGameDeactivated()
    {
        StopRunningRoutines();
        SetColumnInputEnabled(false);
        if (hideColumnsUntilRoundTriggered)
        {
            SetColumnsVisible(false);
        }

        SetInstructionVisible(false);
    }

    protected override void OnRoundPrepared(int roundIndex)
    {
        InitializeRuntimeBounds();
        CaptureBaselineColumnScales();
        hasCachedRoundStartHeights = false;
        isResolvingRoundWithSink = false;
        manualResetCount = 0;
        equalHoldTimer = 0f;
        hasRegisteredPushThisRound = false;
        hasLoggedMissingTopMarkers = false;
        EnsureColumnLayout();
        SetColumnInputEnabled(false);
        if (hideColumnsUntilRoundTriggered)
        {
            SetColumnsVisible(false);
        }

        ApplyInstructionPresentation();
        SetInstructionVisible(showInstructionWhileWaitingForTrigger);

        ColumnBalanceRoundDefinition round = GetRound(roundIndex);
        if (round != null)
        {
            PositionColumnsAtRoundSpawn(round);
        }
    }

    protected override void OnRoundTriggered(int roundIndex, RoundStartTrigger trigger)
    {
        EnsureColumnLayout();

        if (hideColumnsUntilRoundTriggered)
        {
            SetColumnsVisible(true);
        }

        ApplyInstructionPresentation();

        if (!HasValidColumnSetup())
        {
            Log("Column setup is incomplete. Marking round ready without puzzle logic.");
            MarkRoundReady();
            return;
        }

        ColumnBalanceRoundDefinition round = GetRound(roundIndex);
        if (round == null)
        {
            Log("No round definition configured. Marking round ready without puzzle logic.");
            MarkRoundReady();
            return;
        }

        ResetLogicalHeightsToRoundStart(round);
        RandomizeColumnScaleForRoundIfEnabled(forManualReset: false);
        EnsureScaleRandomizationDiversity(forManualReset: false);
        if (useScaleOnlyPlayableState)
        {
            SetAllLogicalHeights(stageOneAnchorHeight);
        }

        EnsureTopMarkerSolvableRange();
        if (!useScaleOnlyPlayableState)
        {
            RandomizePlayableHeightsIfEnabled(forManualReset: false);
        }

        ClampLogicalHeightsToBounds();

        if (roundEntranceRoutine != null)
        {
            StopCoroutine(roundEntranceRoutine);
        }

        roundEntranceRoutine = StartCoroutine(AnimateRoundEntrance(round));
    }

    protected override void OnRoundActivated(int roundIndex)
    {
        equalHoldTimer = 0f;
        hasRegisteredPushThisRound = false;
        hasLoggedMissingTopMarkers = false;
        isManualResetAnimating = false;
        SetColumnInputEnabled(true);
        SyncVisualHeights(immediate: false);
        SetInstructionVisible(showInstructionDuringRound);

        if (solveWatchRoutine != null)
        {
            StopCoroutine(solveWatchRoutine);
        }

        solveWatchRoutine = StartCoroutine(WatchSolveState());
    }

    protected override void OnRoundCleanup(int roundIndex)
    {
        isResolvingRoundWithSink = false;
        StopRunningRoutines();
        SetColumnInputEnabled(false);
        if (hideColumnsUntilRoundTriggered)
        {
            SetColumnsVisible(false);
        }

        SetInstructionVisible(false);
    }

    protected override void OnRoundCompleted(int roundIndex)
    {
        SetInstructionVisible(false);
    }

    protected override void OnManualResetRequested()
    {
        if (!HasValidColumnSetup())
        {
            return;
        }

        ColumnBalanceRoundDefinition round = GetRound(CurrentRoundIndex);
        if (round == null)
        {
            return;
        }

        if (roundEntranceRoutine != null)
        {
            StopCoroutine(roundEntranceRoutine);
            roundEntranceRoutine = null;
        }

        manualResetCount++;
        equalHoldTimer = 0f;
        hasRegisteredPushThisRound = false;
        isManualResetAnimating = false;

        if (manualResetRoutine != null)
        {
            StopCoroutine(manualResetRoutine);
            manualResetRoutine = null;
        }

        if (solveWatchRoutine != null)
        {
            StopCoroutine(solveWatchRoutine);
            solveWatchRoutine = null;
        }

        if (!hasCachedRoundStartHeights)
        {
            Log("Manual reset ignored because position 2 has not been cached yet.");
            if (State == MiniGameState.Active)
            {
                solveWatchRoutine = StartCoroutine(WatchSolveState());
            }

            return;
        }

        RestoreCachedRoundStartHeights();
        ClampLogicalHeightsToBounds();

        if (animateManualReset)
        {
            manualResetRoutine = StartCoroutine(AnimateToLogicalHeights(manualResetDurationSeconds));
        }
        else
        {
            SetColumnInputEnabled(State == MiniGameState.Active);
            if (State == MiniGameState.Active)
            {
                solveWatchRoutine = StartCoroutine(WatchSolveState());
            }

            SyncVisualHeights(immediate: true);
        }
    }

    public void NotifyColumnPush(int pushedColumnIndex, float downwardAmount)
    {
        if (State != MiniGameState.Active)
        {
            return;
        }

        if (!HasValidColumnSetup())
        {
            return;
        }

        if (downwardAmount <= minimumPushDelta)
        {
            return;
        }

        float scaledPush = downwardAmount * Mathf.Max(0f, pushScale);
        int linkedColumnIndex = GetLinkedColumnIndex(pushedColumnIndex);
        if (linkedColumnIndex < 0 || linkedColumnIndex >= logicalHeights.Length || linkedColumnIndex == pushedColumnIndex)
        {
            return;
        }

        float pushedTargetHeight = logicalHeights[pushedColumnIndex] - scaledPush;
        float linkedTargetHeight = logicalHeights[linkedColumnIndex] + (scaledPush * Mathf.Max(0f, pairCouplingStrength));

        float clampedPushedHeight = ClampHeight(pushedColumnIndex, pushedTargetHeight);
        float clampedLinkedHeight = ClampHeight(linkedColumnIndex, linkedTargetHeight);
        float pushedAppliedDelta = Mathf.Abs(clampedPushedHeight - logicalHeights[pushedColumnIndex]);
        float linkedAppliedDelta = Mathf.Abs(clampedLinkedHeight - logicalHeights[linkedColumnIndex]);
        if (pushedAppliedDelta <= minimumPushDelta && linkedAppliedDelta <= minimumPushDelta)
        {
            return;
        }

        hasRegisteredPushThisRound = true;
        logicalHeights[pushedColumnIndex] = clampedPushedHeight;
        logicalHeights[linkedColumnIndex] = clampedLinkedHeight;
        SyncVisualHeights(immediate: false);
    }

    private IEnumerator AnimateRoundEntrance(ColumnBalanceRoundDefinition round)
    {
        float[] finalHeights = new float[3];
        for (int i = 0; i < finalHeights.Length; i++)
        {
            finalHeights[i] = logicalHeights[i];
        }

        float[] anchorHeights = new float[3];
        for (int i = 0; i < anchorHeights.Length; i++)
        {
            anchorHeights[i] = useTwoStageRoundEntrance ? stageOneAnchorHeight : finalHeights[i];
        }

        bool hasStageOneLayout = TryGetExplicitColumnLocalPositions(out Vector3[] stageOneLayout);
        Vector3[] stageTwoLayout = null;
        bool hasStageTwoLayout = hasStageOneLayout && TryGetExplicitStageTwoLocalPositions(out stageTwoLayout);

        float[] spawnHeights = new float[3];
        for (int i = 0; i < spawnHeights.Length; i++)
        {
            // Spawn can start below gameplay min-height so columns truly rise from underground.
            spawnHeights[i] = anchorHeights[i] + round.SpawnOffset;
            columns[i].SetLogicalHeight(spawnHeights[i], immediate: true);
        }

        float riseDuration = Mathf.Max(0.01f, round.RiseDurationSeconds);
        float overshoot = Mathf.Max(0f, round.RiseOvershootHeight);
        float settleDuration = Mathf.Max(0f, round.SettleDurationSeconds);

        if (overshoot > 0f)
        {
            float[] overshootHeights = new float[3];
            for (int i = 0; i < overshootHeights.Length; i++)
            {
                overshootHeights[i] = ClampHeight(i, anchorHeights[i] + overshoot);
            }

            yield return AnimateHeights(spawnHeights, overshootHeights, riseDuration, easeOut: true);
            if (settleDuration > 0f)
            {
                yield return AnimateHeights(overshootHeights, anchorHeights, settleDuration, easeOut: false);
            }
            else
            {
                SetAllHeightsImmediate(anchorHeights);
            }
        }
        else
        {
            yield return AnimateHeights(spawnHeights, anchorHeights, riseDuration, easeOut: true);
        }

        SetAllHeightsImmediate(anchorHeights);

        if (useTwoStageRoundEntrance && stageOneHoldSeconds > 0f)
        {
            yield return new WaitForSeconds(stageOneHoldSeconds);
        }

        if (useTwoStageRoundEntrance && !HeightsApproximatelyEqual(anchorHeights, finalHeights))
        {
            float stageTwoDuration = Mathf.Max(0f, stageTwoDurationSeconds);
            if (stageTwoDuration > 0f)
            {
                if (hasStageTwoLayout)
                {
                    yield return AnimateStageTwo(anchorHeights, finalHeights, stageOneLayout, stageTwoLayout, stageTwoDuration);
                }
                else
                {
                    yield return AnimateHeights(anchorHeights, finalHeights, stageTwoDuration, easeOut: false);
                }
            }
            else if (hasStageTwoLayout)
            {
                ApplyStageTwoLayoutImmediate(stageOneLayout, stageTwoLayout);
            }
        }

        if (hasStageTwoLayout)
        {
            ApplyStageTwoLayoutImmediate(stageOneLayout, stageTwoLayout);
        }

        SetAllHeightsImmediate(finalHeights);
        GroundColumnsAtPlayableStart();
        ApplyBottomMarkerGroundLimits();
        EnsureTopMarkerSolvableRange();
        ClampLogicalHeightsToBounds();
        SyncVisualHeights(immediate: true);
        CacheCurrentRoundStartHeights();
        roundEntranceRoutine = null;
        MarkRoundReady();
    }

    private IEnumerator AnimateStageTwo(float[] fromHeights, float[] toHeights, Vector3[] stageOneLayout, Vector3[] stageTwoLayout, float duration)
    {
        float safeDuration = Mathf.Max(0.01f, duration);
        float elapsed = 0f;

        while (elapsed < safeDuration)
        {
            float t = Mathf.Clamp01(elapsed / safeDuration);
            for (int i = 0; i < 3; i++)
            {
                Vector3 baseline = Vector3.Lerp(stageOneLayout[i], stageTwoLayout[i], t);
                // Preserve stage-one baseline Y so stage-two Y is represented by logical height offset.
                baseline.y = stageOneLayout[i].y;
                columns[i].SetBaselineLocalPosition(baseline);

                float height = Mathf.Lerp(fromHeights[i], toHeights[i], t);
                columns[i].SetLogicalHeight(height, immediate: true);
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        ApplyStageTwoLayoutImmediate(stageOneLayout, stageTwoLayout);
        SetAllHeightsImmediate(toHeights);
    }

    private IEnumerator AnimateToLogicalHeights(float durationSeconds)
    {
        isManualResetAnimating = true;
        SetColumnInputEnabled(false);

        float duration = Mathf.Max(0.01f, durationSeconds);
        float[] fromHeights = new float[3];
        float[] toHeights = new float[3];

        for (int i = 0; i < 3; i++)
        {
            fromHeights[i] = columns[i] != null ? columns[i].CurrentVisualHeight : logicalHeights[i];
            toHeights[i] = logicalHeights[i];
        }

        yield return AnimateHeights(fromHeights, toHeights, duration, easeOut: false);
        isManualResetAnimating = false;
        manualResetRoutine = null;

        if (State == MiniGameState.Active)
        {
            SetColumnInputEnabled(true);
            solveWatchRoutine = StartCoroutine(WatchSolveState());
        }
    }

    private IEnumerator AnimateHeights(float[] fromHeights, float[] toHeights, float duration, bool easeOut)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            float blended = easeOut ? EaseOutCubic(t) : t;

            for (int i = 0; i < 3; i++)
            {
                float height = Mathf.Lerp(fromHeights[i], toHeights[i], blended);
                if (columns[i] != null)
                {
                    columns[i].SetLogicalHeight(height, immediate: true);
                }
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        SetAllHeightsImmediate(toHeights);
    }

    private IEnumerator WatchSolveState()
    {
        while (State == MiniGameState.Active)
        {
            if (isManualResetAnimating)
            {
                equalHoldTimer = 0f;
                yield return null;
                continue;
            }

            if (requirePlayerPushBeforeSolve && !hasRegisteredPushThisRound)
            {
                equalHoldTimer = 0f;
                yield return null;
                continue;
            }

            float spread = GetSolveSpread();
            if (spread <= Mathf.Max(0f, equalTolerance))
            {
                equalHoldTimer += Time.deltaTime;
                if (equalHoldTimer >= Mathf.Max(0f, equalHoldSeconds))
                {
                    ResolveRoundSolved();
                    yield break;
                }
            }
            else
            {
                equalHoldTimer = 0f;
            }

            yield return null;
        }
    }

    private void ResolveRoundSolved()
    {
        if (isResolvingRoundWithSink)
        {
            return;
        }

        ColumnBalanceRoundDefinition round = GetRound(CurrentRoundIndex);
        int perfectPoints = round != null ? Mathf.Max(0, round.PerfectPoints) : 10;
        int minimumPoints = round != null ? Mathf.Max(0, round.MinimumPoints) : 5;
        int resetPenalty = round != null ? Mathf.Max(0, round.ResetPenalty) : 1;
        int awardedPoints = Mathf.Max(minimumPoints, perfectPoints - (manualResetCount * resetPenalty));
        if (sinkColumnsBeforeRoundComplete && HasValidColumnSetup())
        {
            isResolvingRoundWithSink = true;
            StartCoroutine(ResolveRoundSolvedWithSink(awardedPoints, perfectPoints));
            return;
        }

        CompleteCurrentRound(awardedPoints, perfectPoints, true, "Balanced");
    }

    private IEnumerator ResolveRoundSolvedWithSink(int awardedPoints, int perfectPoints)
    {
        SetColumnInputEnabled(false);

        float[] fromHeights = new float[3];
        float[] sinkHeights = new float[3];

        ColumnBalanceRoundDefinition round = GetRound(CurrentRoundIndex);
        float spawnOffset = round != null ? round.SpawnOffset : -1f;
        float entryHeight = useTwoStageRoundEntrance ? stageOneAnchorHeight : 0f;
        float targetTopY = ResolveFloorY() - Mathf.Max(0f, sinkTopMarkerBelowFloorOnComplete);

        for (int i = 0; i < 3; i++)
        {
            fromHeights[i] = columns[i] != null ? columns[i].CurrentVisualHeight : logicalHeights[i];
            float baseSinkHeight = entryHeight + spawnOffset - Mathf.Max(0f, roundCompleteSinkExtraOffset);
            float sinkHeight = baseSinkHeight;
            if (columns[i] != null && columns[i].TryGetCurrentTopY(out float topY))
            {
                float topOffset = topY - fromHeights[i];
                float topDrivenSinkHeight = targetTopY - topOffset;
                sinkHeight = Mathf.Min(sinkHeight, topDrivenSinkHeight);
            }

            sinkHeights[i] = sinkHeight;
        }

        float duration = Mathf.Max(0f, roundCompleteSinkDurationSeconds);
        if (duration > 0f)
        {
            yield return AnimateHeights(fromHeights, sinkHeights, duration, easeOut: false);
        }
        else
        {
            SetAllHeightsImmediate(sinkHeights);
        }

        isResolvingRoundWithSink = false;
        CompleteCurrentRound(awardedPoints, perfectPoints, true, "Balanced");
    }

    private ColumnBalanceRoundDefinition GetRound(int roundIndex)
    {
        if (rounds == null || rounds.Length == 0)
        {
            return null;
        }

        if (roundIndex >= 0 && roundIndex < rounds.Length && rounds[roundIndex] != null)
        {
            return rounds[roundIndex];
        }

        for (int i = rounds.Length - 1; i >= 0; i--)
        {
            if (rounds[i] != null)
            {
                return rounds[i];
            }
        }

        return null;
    }

    private void BindColumns()
    {
        if (columns == null)
        {
            return;
        }

        for (int i = 0; i < columns.Length; i++)
        {
            if (columns[i] != null)
            {
                columns[i].Bind(this, i);
            }
        }
    }

    private void SetColumnInputEnabled(bool enabled)
    {
        if (columns == null)
        {
            return;
        }

        for (int i = 0; i < columns.Length; i++)
        {
            if (columns[i] != null)
            {
                columns[i].SetInputEnabled(enabled);
            }
        }
    }

    private void SetColumnsVisible(bool visible)
    {
        if (columns == null)
        {
            return;
        }

        for (int i = 0; i < columns.Length; i++)
        {
            if (columns[i] == null || columns[i].gameObject == null)
            {
                continue;
            }

            if (columns[i].gameObject.activeSelf != visible)
            {
                columns[i].gameObject.SetActive(visible);
            }
        }
    }

    private bool HasValidColumnSetup()
    {
        if (columns == null || columns.Length < 3)
        {
            return false;
        }

        for (int i = 0; i < 3; i++)
        {
            if (columns[i] == null)
            {
                return false;
            }
        }

        return true;
    }

    private void ResetLogicalHeightsToRoundStart(ColumnBalanceRoundDefinition round)
    {
        if (TryGetExplicitStageTwoHeightOffsets(out float[] explicitOffsets))
        {
            for (int i = 0; i < logicalHeights.Length; i++)
            {
                logicalHeights[i] = ClampHeight(i, explicitOffsets[i]);
            }

            return;
        }

        for (int i = 0; i < logicalHeights.Length; i++)
        {
            float fallback = 0.5f;
            logicalHeights[i] = ClampHeight(i, round.GetStartHeight(i, fallback));
        }
    }

    private bool TryGetExplicitStageTwoHeightOffsets(out float[] offsets)
    {
        offsets = null;
        if (!TryGetExplicitColumnLocalPositions(out Vector3[] stageOnePositions) ||
            !TryGetExplicitStageTwoLocalPositions(out Vector3[] stageTwoPositions))
        {
            return false;
        }

        offsets = new float[3];
        for (int i = 0; i < 3; i++)
        {
            offsets[i] = stageTwoPositions[i].y - stageOnePositions[i].y;
        }

        return true;
    }

    private bool TryGetExplicitColumnLocalPositions(out Vector3[] positions)
    {
        positions = null;
        if (!useExplicitColumnLocalPositions || explicitColumnLocalPositions == null || explicitColumnLocalPositions.Length < 3)
        {
            return false;
        }

        positions = explicitColumnLocalPositions;
        return true;
    }

    private bool TryGetExplicitStageTwoLocalPositions(out Vector3[] positions)
    {
        positions = null;
        if (!useExplicitStageTwoLocalPositions || explicitStageTwoLocalPositions == null || explicitStageTwoLocalPositions.Length < 3)
        {
            return false;
        }

        positions = explicitStageTwoLocalPositions;
        return true;
    }

    private void ApplyStageTwoLayoutIfConfigured()
    {
        if (!HasValidColumnSetup())
        {
            return;
        }

        if (!TryGetExplicitColumnLocalPositions(out Vector3[] stageOneLayout) ||
            !TryGetExplicitStageTwoLocalPositions(out Vector3[] stageTwoLayout))
        {
            return;
        }

        ApplyStageTwoLayoutImmediate(stageOneLayout, stageTwoLayout);
    }

    private void ApplyStageTwoLayoutImmediate(Vector3[] stageOneLayout, Vector3[] stageTwoLayout)
    {
        for (int i = 0; i < 3; i++)
        {
            Vector3 baseline = stageTwoLayout[i];
            // Keep baseline Y from stage one so logical height controls the stage-two vertical offset.
            baseline.y = stageOneLayout[i].y;
            columns[i].SetBaselineLocalPosition(baseline);
        }
    }

    private void PositionColumnsAtRoundSpawn(ColumnBalanceRoundDefinition round)
    {
        if (!HasValidColumnSetup() || round == null)
        {
            return;
        }

        ResetLogicalHeightsToRoundStart(round);
        for (int i = 0; i < logicalHeights.Length; i++)
        {
            // Keep pre-trigger pose consistent with round entrance start.
            float entryHeight = useTwoStageRoundEntrance ? stageOneAnchorHeight : logicalHeights[i];
            float spawnHeight = entryHeight + round.SpawnOffset;
            columns[i].SetLogicalHeight(spawnHeight, immediate: true);
        }
    }

    private static bool HeightsApproximatelyEqual(float[] a, float[] b, float epsilon = 0.0001f)
    {
        if (a == null || b == null || a.Length != b.Length)
        {
            return false;
        }

        for (int i = 0; i < a.Length; i++)
        {
            if (Mathf.Abs(a[i] - b[i]) > epsilon)
            {
                return false;
            }
        }

        return true;
    }

    private void EnsureColumnLayout()
    {
        if (!HasValidColumnSetup())
        {
            return;
        }

        bool changedLayout = false;
        if (useExplicitColumnLocalPositions && explicitColumnLocalPositions != null && explicitColumnLocalPositions.Length >= 3)
        {
            for (int i = 0; i < 3; i++)
            {
                if (columns[i] == null)
                {
                    continue;
                }

                Transform columnTransform = columns[i].transform;
                Vector3 targetLocal = explicitColumnLocalPositions[i];
                if (columnTransform.parent != null)
                {
                    if (columnTransform.localPosition != targetLocal)
                    {
                        columnTransform.localPosition = targetLocal;
                        changedLayout = true;
                    }
                }
                else
                {
                    if (columnTransform.position != targetLocal)
                    {
                        columnTransform.position = targetLocal;
                        changedLayout = true;
                    }
                }
            }
        }

        if (!keepMiddleColumnBetweenOuterColumns)
        {
            if (changedLayout)
            {
                for (int i = 0; i < columns.Length; i++)
                {
                    if (columns[i] != null)
                    {
                        columns[i].CaptureBaselinePose();
                    }
                }
            }
            return;
        }

        Transform first = columns[0].transform;
        Transform middle = columns[1].transform;
        Transform third = columns[2].transform;
        if (first == null || middle == null || third == null)
        {
            return;
        }

        Vector3 between = (first.position + third.position) * 0.5f;
        Vector3 middlePosition = middle.position;
        middlePosition.x = between.x;
        middlePosition.z = between.z;
        middle.position = middlePosition;
        changedLayout = true;

        // Re-capture baselines after runtime layout alignment so height animation stays stable.
        if (changedLayout)
        {
            for (int i = 0; i < columns.Length; i++)
            {
                if (columns[i] != null)
                {
                    columns[i].CaptureBaselinePose();
                }
            }
        }
    }

    private void SyncVisualHeights(bool immediate)
    {
        if (!HasValidColumnSetup())
        {
            return;
        }

        for (int i = 0; i < logicalHeights.Length; i++)
        {
            columns[i].SetLogicalHeight(logicalHeights[i], immediate);
        }
    }

    private void SetAllHeightsImmediate(float[] heights)
    {
        if (!HasValidColumnSetup() || heights == null)
        {
            return;
        }

        for (int i = 0; i < logicalHeights.Length; i++)
        {
            float value = i < heights.Length ? heights[i] : logicalHeights[i];
            columns[i].SetLogicalHeight(value, immediate: true);
        }
    }

    private void CaptureColumnVisualState(float[] heights, Vector3[] baselines, Vector3[] scales)
    {
        if (!HasValidColumnSetup())
        {
            return;
        }

        for (int i = 0; i < 3; i++)
        {
            if (heights != null && i < heights.Length)
            {
                heights[i] = columns[i] != null ? columns[i].CurrentVisualHeight : logicalHeights[i];
            }

            if (baselines != null && i < baselines.Length)
            {
                baselines[i] = columns[i] != null ? columns[i].BaselineLocalPosition : Vector3.zero;
            }

            if (scales != null && i < scales.Length)
            {
                Transform root = ResolveColumnMovableRoot(columns[i]);
                scales[i] = root != null ? root.localScale : Vector3.one;
            }
        }
    }

    private void RestoreColumnVisualState(float[] heights, Vector3[] baselines, Vector3[] scales)
    {
        if (!HasValidColumnSetup())
        {
            return;
        }

        for (int i = 0; i < 3; i++)
        {
            Transform root = ResolveColumnMovableRoot(columns[i]);
            if (root != null && scales != null && i < scales.Length)
            {
                root.localScale = scales[i];
            }

            if (columns[i] != null && baselines != null && i < baselines.Length)
            {
                columns[i].SetBaselineLocalPosition(baselines[i]);
            }

            if (columns[i] != null && heights != null && i < heights.Length)
            {
                columns[i].SetLogicalHeight(heights[i], immediate: true);
            }
        }
    }

    private float GetHeightSpread()
    {
        float minValue = logicalHeights[0];
        float maxValue = logicalHeights[0];

        for (int i = 1; i < logicalHeights.Length; i++)
        {
            minValue = Mathf.Min(minValue, logicalHeights[i]);
            maxValue = Mathf.Max(maxValue, logicalHeights[i]);
        }

        return maxValue - minValue;
    }

    private float GetSolveSpread()
    {
        if (!solveUsingTopMarkers)
        {
            return GetHeightSpread();
        }

        if (TryGetTopMarkerSpread(out float spread))
        {
            return spread;
        }

        if (!hasLoggedMissingTopMarkers)
        {
            hasLoggedMissingTopMarkers = true;
            Log("TopMarker not found on one or more columns. Falling back to logical-height solve check.");
        }

        return GetHeightSpread();
    }

    private bool TryGetTopMarkerSpread(out float spread)
    {
        spread = 0f;
        if (!HasValidColumnSetup())
        {
            return false;
        }

        float minValue = float.PositiveInfinity;
        float maxValue = float.NegativeInfinity;

        for (int i = 0; i < 3; i++)
        {
            if (columns[i] == null || !columns[i].TryGetCurrentTopY(out float topY))
            {
                return false;
            }

            minValue = Mathf.Min(minValue, topY);
            maxValue = Mathf.Max(maxValue, topY);
        }

        spread = maxValue - minValue;
        return true;
    }

    private Vector3 GetEffectVector(int pushedColumnIndex)
    {
        switch (pushedColumnIndex)
        {
            case 0:
                return pushAEffect;
            case 1:
                return pushBEffect;
            case 2:
                return pushCEffect;
            default:
                return Vector3.zero;
        }
    }

    private int GetLinkedColumnIndex(int pushedColumnIndex)
    {
        switch (pushedColumnIndex)
        {
            case 0:
                return (int)pushALinkedColumn;
            case 1:
                return (int)pushBLinkedColumn;
            case 2:
                return (int)pushCLinkedColumn;
            default:
                return -1;
        }
    }

    private bool IsWithinColumnBounds(int columnIndex, float value)
    {
        GetColumnBounds(columnIndex, out float safeMin, out float safeMax);
        return value >= safeMin && value <= safeMax;
    }

    private float ClampHeight(int columnIndex, float value)
    {
        GetColumnBounds(columnIndex, out float safeMin, out float safeMax);
        return Mathf.Clamp(value, safeMin, safeMax);
    }

    private void GetColumnBounds(int columnIndex, out float safeMin, out float safeMax)
    {
        if (runtimeBoundsInitialized &&
            columnIndex >= 0 &&
            columnIndex < runtimeMinHeights.Length)
        {
            safeMin = runtimeMinHeights[columnIndex];
            safeMax = runtimeMaxHeights[columnIndex];
            return;
        }

        GetSerializedColumnBounds(columnIndex, out safeMin, out safeMax);
    }

    private void GetSerializedColumnBounds(int columnIndex, out float safeMin, out float safeMax)
    {
        float fallbackMin = Mathf.Min(minHeight, maxHeight);
        float fallbackMax = Mathf.Max(minHeight, maxHeight);
        if (columnHeightBounds == null ||
            columnIndex < 0 ||
            columnIndex >= columnHeightBounds.Length)
        {
            safeMin = fallbackMin;
            safeMax = fallbackMax;
            return;
        }

        ColumnHeightBounds bounds = columnHeightBounds[columnIndex];
        safeMin = Mathf.Min(bounds.MinHeight, bounds.MaxHeight);
        safeMax = Mathf.Max(bounds.MinHeight, bounds.MaxHeight);

        // Migration safety: when new bounds are still default-zero in older scenes, inherit legacy bounds.
        if (Mathf.Approximately(safeMin, 0f) &&
            Mathf.Approximately(safeMax, 0f) &&
            (!Mathf.Approximately(fallbackMin, 0f) || !Mathf.Approximately(fallbackMax, 0f)))
        {
            safeMin = fallbackMin;
            safeMax = fallbackMax;
        }
    }

    private void EnsureFixedPairMapping()
    {
        // Fixed design mapping:
        // A -> C
        // B -> A
        // C -> B
        pushALinkedColumn = ColumnLinkTarget.C;
        pushBLinkedColumn = ColumnLinkTarget.A;
        pushCLinkedColumn = ColumnLinkTarget.B;
    }

    private void EnsureColumnHeightBounds()
    {
        float fallbackMin = Mathf.Min(minHeight, maxHeight);
        float fallbackMax = Mathf.Max(minHeight, maxHeight);

        if (columnHeightBounds == null)
        {
            columnHeightBounds = new ColumnHeightBounds[3];
        }

        if (columnHeightBounds.Length < 3)
        {
            Array.Resize(ref columnHeightBounds, 3);
        }

        for (int i = 0; i < 3; i++)
        {
            ColumnHeightBounds bounds = columnHeightBounds[i];
            float min = bounds.MinHeight;
            float max = bounds.MaxHeight;

            if (Mathf.Approximately(min, 0f) &&
                Mathf.Approximately(max, 0f) &&
                (!Mathf.Approximately(fallbackMin, 0f) || !Mathf.Approximately(fallbackMax, 0f)))
            {
                min = fallbackMin;
                max = fallbackMax;
            }

            if (min > max)
            {
                float temp = min;
                min = max;
                max = temp;
            }

            columnHeightBounds[i] = new ColumnHeightBounds(min, max);
        }
    }

    private void InitializeRuntimeBounds()
    {
        EnsureColumnHeightBounds();
        for (int i = 0; i < 3; i++)
        {
            GetSerializedColumnBounds(i, out float safeMin, out float safeMax);
            runtimeMinHeights[i] = safeMin;
            runtimeMaxHeights[i] = safeMax;
        }

        runtimeBoundsInitialized = true;
    }

    private void ClampLogicalHeightsToBounds()
    {
        for (int i = 0; i < logicalHeights.Length; i++)
        {
            logicalHeights[i] = ClampHeight(i, logicalHeights[i]);
        }
    }

    private void SetAllLogicalHeights(float value)
    {
        for (int i = 0; i < logicalHeights.Length; i++)
        {
            logicalHeights[i] = value;
        }
    }

    private void EnsureTopMarkerSolvableRange()
    {
        if (!autoEnsureTopMarkerSolvableRange ||
            !solveUsingTopMarkers ||
            !HasValidColumnSetup() ||
            !runtimeBoundsInitialized)
        {
            return;
        }

        if (!TryGetTopMarkerOffsets(out float[] topOffsets))
        {
            return;
        }

        float lower = float.NegativeInfinity;
        float upper = float.PositiveInfinity;
        for (int i = 0; i < 3; i++)
        {
            lower = Mathf.Max(lower, topOffsets[i] + runtimeMinHeights[i]);
            upper = Mathf.Min(upper, topOffsets[i] + runtimeMaxHeights[i]);
        }

        if (lower <= upper)
        {
            return;
        }

        // No overlap => no common top height is reachable.
        // Keep max bounds intact (to preserve floor-anchor limits) and lower mins only.
        float targetTop = upper;
        float padding = Mathf.Max(0f, solvableRangePadding);
        for (int i = 0; i < 3; i++)
        {
            float requiredLogical = targetTop - topOffsets[i];
            if (requiredLogical < runtimeMinHeights[i])
            {
                runtimeMinHeights[i] = requiredLogical - padding;
            }
        }

        Log($"Adjusted runtime min-bounds for top-marker solvability. targetTop={targetTop:F3}");
    }

    private void RandomizePlayableHeightsIfEnabled(bool forManualReset)
    {
        if (!randomizePlayablePositionHeights)
        {
            return;
        }

        if (forManualReset && !randomizeOnManualReset)
        {
            return;
        }

        if (!TryGetSolvedLogicalHeights(out float[] solvedHeights, out float[] topOffsets))
        {
            return;
        }

        int attempts = Mathf.Max(1, randomizationAttempts);
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            float[] candidate = new float[3];
            for (int i = 0; i < 3; i++)
            {
                candidate[i] = solvedHeights[i];
            }

            bool appliedAnyStep = false;
            int stepCountMin = Mathf.Max(1, randomizationStepsMin);
            int stepCountMax = Mathf.Max(stepCountMin, randomizationStepsMax);
            int stepCount = UnityEngine.Random.Range(stepCountMin, stepCountMax + 1);

            for (int step = 0; step < stepCount; step++)
            {
                int pushedIndex = UnityEngine.Random.Range(0, 3);
                float minAmount = Mathf.Max(0f, randomizationStepAmountMin);
                float maxAmount = Mathf.Max(minAmount, randomizationStepAmountMax);
                float amount = UnityEngine.Random.Range(minAmount, maxAmount);
                if (amount <= 0f)
                {
                    continue;
                }

                if (!TryApplyInversePush(candidate, pushedIndex, amount))
                {
                    continue;
                }

                appliedAnyStep = true;
            }

            if (!appliedAnyStep)
            {
                continue;
            }

            float spread = GetTopSpreadForLogicalHeights(candidate, topOffsets);
            if (spread < Mathf.Max(0f, minimumRandomizedTopSpread))
            {
                continue;
            }

            for (int i = 0; i < 3; i++)
            {
                logicalHeights[i] = candidate[i];
            }

            return;
        }

        // Fallback: keep round solvable even when randomization attempts fail.
        for (int i = 0; i < 3; i++)
        {
            logicalHeights[i] = solvedHeights[i];
        }
    }

    private void RandomizeColumnScaleForRoundIfEnabled(bool forManualReset)
    {
        if (!randomizeColumnHeightScaleY)
        {
            ApplyRoundStartScaleYMultipliers(1f, 1f, 1f);
            return;
        }

        if (forManualReset && !randomizeScaleOnManualReset && hasCachedRoundStartHeights)
        {
            return;
        }

        float minScale = Mathf.Max(0.1f, minColumnScaleYMultiplier);
        float maxScale = Mathf.Max(minScale, maxColumnScaleYMultiplier);
        float minimumSpread = Mathf.Max(0f, minimumScaleDifferencePercent) * Mathf.Max(0.1f, minScale);
        if ((maxScale - minScale) < minimumSpread)
        {
            maxScale = minScale + minimumSpread;
        }

        float midScale = 0.5f * (minScale + maxScale);

        // Keep visual differences obvious every round: assign low/mid/high in random order.
        float a = minScale;
        float b = midScale;
        float c = maxScale;
        int permutation = UnityEngine.Random.Range(0, 6);
        switch (permutation)
        {
            case 1:
                a = minScale; b = maxScale; c = midScale;
                break;
            case 2:
                a = midScale; b = minScale; c = maxScale;
                break;
            case 3:
                a = midScale; b = maxScale; c = minScale;
                break;
            case 4:
                a = maxScale; b = minScale; c = midScale;
                break;
            case 5:
                a = maxScale; b = midScale; c = minScale;
                break;
        }

        ApplyRoundStartScaleYMultipliers(a, b, c);
        Log($"Column Y-scale multipliers: A={a:F3}, B={b:F3}, C={c:F3}");
    }

    private void EnsureScaleRandomizationDiversity(bool forManualReset)
    {
        if (!randomizeColumnHeightScaleY || !HasValidColumnSetup())
        {
            return;
        }

        if (forManualReset && !randomizeScaleOnManualReset && hasCachedRoundStartHeights)
        {
            return;
        }

        int attempts = Mathf.Max(1, scaleRandomizationAttempts);
        for (int i = 0; i < attempts; i++)
        {
            if (HasSufficientScaleDiversity())
            {
                return;
            }

            RandomizeColumnScaleForRoundIfEnabled(forManualReset: false);
        }

        Log("Column scale randomization did not reach desired diversity after retries.");
    }

    private bool HasSufficientScaleDiversity()
    {
        float minMultiplier = Mathf.Min(
            cachedRoundStartScaleYMultipliers[0],
            Mathf.Min(cachedRoundStartScaleYMultipliers[1], cachedRoundStartScaleYMultipliers[2]));
        float maxMultiplier = Mathf.Max(
            cachedRoundStartScaleYMultipliers[0],
            Mathf.Max(cachedRoundStartScaleYMultipliers[1], cachedRoundStartScaleYMultipliers[2]));
        float safeMax = Mathf.Max(0.0001f, maxMultiplier);
        float spreadPercent = (maxMultiplier - minMultiplier) / safeMax;
        if (spreadPercent < Mathf.Max(0f, minimumScaleDifferencePercent))
        {
            return false;
        }

        if (minimumRandomizedTopSpread > 0f &&
            TryGetTopMarkerSpread(out float topSpread) &&
            topSpread < minimumRandomizedTopSpread)
        {
            return false;
        }

        return true;
    }

    private void CaptureBaselineColumnScales()
    {
        if (!HasValidColumnSetup())
        {
            return;
        }

        for (int i = 0; i < 3; i++)
        {
            Transform root = ResolveColumnMovableRoot(columns[i]);
            if (root == null)
            {
                continue;
            }

            baselineColumnScales[i] = root.localScale;
        }

        baselineScalesCaptured = true;
    }

    private Transform ResolveColumnMovableRoot(ColumnPushHandle handle)
    {
        if (handle == null)
        {
            return null;
        }

        return handle.MovableRootTransform;
    }

    private void ApplyRoundStartScaleYMultipliers(float a, float b, float c)
    {
        if (!HasValidColumnSetup())
        {
            return;
        }

        if (!baselineScalesCaptured)
        {
            CaptureBaselineColumnScales();
        }

        float[] multipliers = { a, b, c };
        for (int i = 0; i < 3; i++)
        {
            Transform root = ResolveColumnMovableRoot(columns[i]);
            if (root == null)
            {
                continue;
            }

            Vector3 baseScale = baselineColumnScales[i] == Vector3.zero ? root.localScale : baselineColumnScales[i];
            baseScale.y = Mathf.Max(0.01f, baseScale.y * Mathf.Max(0.1f, multipliers[i]));
            root.localScale = baseScale;
            cachedRoundStartScaleYMultipliers[i] = multipliers[i];
        }
    }

    private void GroundColumnsAtPlayableStart()
    {
        if (!anchorColumnsToFloorByBottomMarkers || !HasValidColumnSetup())
        {
            return;
        }

        float targetBottomY = ResolveFloorY() + Mathf.Max(0f, startBottomClearance);
        bool changedAny = false;

        for (int i = 0; i < 3; i++)
        {
            if (columns[i] == null || !columns[i].TryGetCurrentBottomY(out float bottomY))
            {
                continue;
            }

            float deltaY = targetBottomY - bottomY;
            if (Mathf.Abs(deltaY) < 0.0001f)
            {
                continue;
            }

            Vector3 baseline = columns[i].BaselineLocalPosition;
            baseline.y += deltaY;
            columns[i].SetBaselineLocalPosition(baseline);
            changedAny = true;
        }

        if (changedAny)
        {
            SyncVisualHeights(immediate: true);
        }
    }

    private void ApplyBottomMarkerGroundLimits()
    {
        if (!anchorColumnsToFloorByBottomMarkers || !runtimeBoundsInitialized || !HasValidColumnSetup())
        {
            return;
        }

        float floorY = ResolveFloorY();
        float minBottomY = floorY + minimumBottomClearanceDuringPush;
        float maxBottomY = floorY + Mathf.Max(0f, maximumBottomLiftDuringPush);
        float minTopY = floorY + Mathf.Max(0f, minimumTopMarkerAboveFloorDuringPush);
        for (int i = 0; i < 3; i++)
        {
            if (columns[i] == null || !columns[i].TryGetCurrentBottomY(out float bottomY))
            {
                continue;
            }

            float bottomOffset = bottomY - columns[i].CurrentVisualHeight;
            float requiredMinLogical = minBottomY - bottomOffset;
            float requiredMaxLogical = maxBottomY - bottomOffset;
            if (columns[i].TryGetCurrentTopY(out float topY))
            {
                float topOffset = topY - columns[i].CurrentVisualHeight;
                float requiredFromTopMarker = minTopY - topOffset;
                requiredMinLogical = Mathf.Max(requiredMinLogical, requiredFromTopMarker);
            }

            runtimeMinHeights[i] = Mathf.Max(runtimeMinHeights[i], requiredMinLogical);
            runtimeMaxHeights[i] = Mathf.Min(runtimeMaxHeights[i], requiredMaxLogical);
            if (runtimeMinHeights[i] > runtimeMaxHeights[i])
            {
                runtimeMinHeights[i] = runtimeMaxHeights[i];
            }
        }
    }

    private float ResolveFloorY()
    {
        return floorReference != null ? floorReference.position.y : floorYFallback;
    }

    private bool TryGetSolvedLogicalHeights(out float[] solvedHeights, out float[] topOffsets)
    {
        solvedHeights = new float[3];

        if (solveUsingTopMarkers && TryGetTopMarkerOffsets(out topOffsets))
        {
            float lower = float.NegativeInfinity;
            float upper = float.PositiveInfinity;
            for (int i = 0; i < 3; i++)
            {
                lower = Mathf.Max(lower, topOffsets[i] + runtimeMinHeights[i]);
                upper = Mathf.Min(upper, topOffsets[i] + runtimeMaxHeights[i]);
            }

            if (lower > upper)
            {
                return false;
            }

            float targetTop = (lower + upper) * 0.5f;
            for (int i = 0; i < 3; i++)
            {
                solvedHeights[i] = ClampHeight(i, targetTop - topOffsets[i]);
            }

            return true;
        }

        topOffsets = null;
        for (int i = 0; i < 3; i++)
        {
            solvedHeights[i] = 0.5f * (runtimeMinHeights[i] + runtimeMaxHeights[i]);
        }

        return true;
    }

    private bool TryApplyInversePush(float[] state, int pushedColumnIndex, float amount)
    {
        if (state == null || state.Length < 3 || amount <= 0f)
        {
            return false;
        }

        int linkedColumnIndex = GetLinkedColumnIndex(pushedColumnIndex);
        if (pushedColumnIndex < 0 ||
            pushedColumnIndex >= 3 ||
            linkedColumnIndex < 0 ||
            linkedColumnIndex >= 3 ||
            linkedColumnIndex == pushedColumnIndex)
        {
            return false;
        }

        float coupling = Mathf.Max(0f, pairCouplingStrength);
        float pushedTarget = state[pushedColumnIndex] + amount;
        float linkedTarget = state[linkedColumnIndex] - (amount * coupling);
        if (!IsWithinColumnBounds(pushedColumnIndex, pushedTarget) ||
            !IsWithinColumnBounds(linkedColumnIndex, linkedTarget))
        {
            return false;
        }

        state[pushedColumnIndex] = pushedTarget;
        state[linkedColumnIndex] = linkedTarget;
        return true;
    }

    private float GetTopSpreadForLogicalHeights(float[] state, float[] topOffsets)
    {
        if (state == null || state.Length < 3)
        {
            return 0f;
        }

        if (topOffsets == null || topOffsets.Length < 3)
        {
            float minValue = state[0];
            float maxValue = state[0];
            for (int i = 1; i < 3; i++)
            {
                minValue = Mathf.Min(minValue, state[i]);
                maxValue = Mathf.Max(maxValue, state[i]);
            }

            return maxValue - minValue;
        }

        float minTop = topOffsets[0] + state[0];
        float maxTop = minTop;
        for (int i = 1; i < 3; i++)
        {
            float top = topOffsets[i] + state[i];
            minTop = Mathf.Min(minTop, top);
            maxTop = Mathf.Max(maxTop, top);
        }

        return maxTop - minTop;
    }

    private void CacheCurrentRoundStartHeights()
    {
        for (int i = 0; i < 3; i++)
        {
            cachedRoundStartHeights[i] = logicalHeights[i];
        }

        hasCachedRoundStartHeights = true;
    }

    private void RestoreCachedRoundStartScaleY()
    {
        ApplyRoundStartScaleYMultipliers(
            cachedRoundStartScaleYMultipliers[0],
            cachedRoundStartScaleYMultipliers[1],
            cachedRoundStartScaleYMultipliers[2]);
    }

    private void RestoreCachedRoundStartHeights()
    {
        for (int i = 0; i < 3; i++)
        {
            logicalHeights[i] = ClampHeight(i, cachedRoundStartHeights[i]);
        }
    }

    private bool TryGetTopMarkerOffsets(out float[] topOffsets)
    {
        topOffsets = new float[3];
        for (int i = 0; i < 3; i++)
        {
            if (columns[i] == null || !columns[i].TryGetCurrentTopY(out float topY))
            {
                topOffsets = null;
                return false;
            }

            topOffsets[i] = topY - columns[i].CurrentVisualHeight;
        }

        return true;
    }

    private void StopRunningRoutines()
    {
        if (roundEntranceRoutine != null)
        {
            StopCoroutine(roundEntranceRoutine);
            roundEntranceRoutine = null;
        }

        if (solveWatchRoutine != null)
        {
            StopCoroutine(solveWatchRoutine);
            solveWatchRoutine = null;
        }

        if (manualResetRoutine != null)
        {
            StopCoroutine(manualResetRoutine);
            manualResetRoutine = null;
        }
    }

    private void ApplyInstructionPresentation()
    {
        if (instructionText == null && instructionScreen != null)
        {
            instructionText = instructionScreen.GetComponent<TMP_Text>();
        }

        if (instructionText == null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(instructionMessage))
        {
            instructionText.text = instructionMessage;
        }

        if (instructionFontOverride != null && instructionText.font != instructionFontOverride)
        {
            instructionText.font = instructionFontOverride;
        }
    }

    private void SetInstructionVisible(bool visible)
    {
        ApplyInstructionPresentation();

        if (instructionScreen != null && instructionScreen.activeSelf != visible)
        {
            instructionScreen.SetActive(visible);
        }
    }

    private static float EaseOutCubic(float t)
    {
        float clamped = Mathf.Clamp01(t);
        float inverse = 1f - clamped;
        return 1f - (inverse * inverse * inverse);
    }

    private void OnValidate()
    {
        roundCount = Mathf.Max(0, roundCount);
        minHeight = Mathf.Min(minHeight, maxHeight);
        maxHeight = Mathf.Max(minHeight, maxHeight);
        pairCouplingStrength = Mathf.Max(0f, pairCouplingStrength);
        solvableRangePadding = Mathf.Max(0f, solvableRangePadding);
        randomizationStepsMin = Mathf.Max(1, randomizationStepsMin);
        randomizationStepsMax = Mathf.Max(randomizationStepsMin, randomizationStepsMax);
        randomizationStepAmountMin = Mathf.Max(0f, randomizationStepAmountMin);
        randomizationStepAmountMax = Mathf.Max(randomizationStepAmountMin, randomizationStepAmountMax);
        randomizationAttempts = Mathf.Max(1, randomizationAttempts);
        minimumRandomizedTopSpread = Mathf.Max(0f, minimumRandomizedTopSpread);
        minColumnScaleYMultiplier = Mathf.Max(0.1f, minColumnScaleYMultiplier);
        maxColumnScaleYMultiplier = Mathf.Max(minColumnScaleYMultiplier, maxColumnScaleYMultiplier);
        minimumScaleDifferencePercent = Mathf.Clamp01(minimumScaleDifferencePercent);
        scaleRandomizationAttempts = Mathf.Max(1, scaleRandomizationAttempts);
        roundCompleteSinkDurationSeconds = Mathf.Max(0f, roundCompleteSinkDurationSeconds);
        roundCompleteSinkExtraOffset = Mathf.Max(0f, roundCompleteSinkExtraOffset);
        sinkTopMarkerBelowFloorOnComplete = Mathf.Max(0f, sinkTopMarkerBelowFloorOnComplete);
        startBottomClearance = Mathf.Max(0f, startBottomClearance);
        minimumBottomClearanceDuringPush = Mathf.Clamp(minimumBottomClearanceDuringPush, -5f, 0.5f);
        maximumBottomLiftDuringPush = Mathf.Max(0f, maximumBottomLiftDuringPush);
        minimumTopMarkerAboveFloorDuringPush = Mathf.Max(0f, minimumTopMarkerAboveFloorDuringPush);
        EnsureFixedPairMapping();
        EnsureColumnHeightBounds();
        pushScale = Mathf.Max(0f, pushScale);
        minimumPushDelta = Mathf.Max(0f, minimumPushDelta);
        equalTolerance = Mathf.Max(0f, equalTolerance);
        equalHoldSeconds = Mathf.Max(0f, equalHoldSeconds);
        manualResetDurationSeconds = Mathf.Max(0.01f, manualResetDurationSeconds);
        stageTwoDurationSeconds = Mathf.Max(0f, stageTwoDurationSeconds);
        stageOneHoldSeconds = Mathf.Max(0f, stageOneHoldSeconds);

        if (explicitColumnLocalPositions != null && explicitColumnLocalPositions.Length < 3)
        {
            Array.Resize(ref explicitColumnLocalPositions, 3);
        }

        if (explicitStageTwoLocalPositions != null && explicitStageTwoLocalPositions.Length < 3)
        {
            Array.Resize(ref explicitStageTwoLocalPositions, 3);
        }

        ApplyInstructionPresentation();
    }
}
