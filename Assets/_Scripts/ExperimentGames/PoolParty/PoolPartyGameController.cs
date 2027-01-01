using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class PoolPartyGameController : MiniGameController
{
    [SerializeField] private ExperimentSphere spherePrefab;
    [SerializeField] private int roundCount = 1;
    [SerializeField] private PoolPartyRoundDefinition roundTemplate;
    [Header("Quick Flight Overrides")]
    [SerializeField] private bool overrideRoundFlightSettings = true;
    [SerializeField, Min(0.01f)] private float overriddenFlyDurationSeconds = 5f;
    [SerializeField] private float overriddenFlyArcHeight = 0.4f;
    [SerializeField] private PagodaTargetSlot persistentPagodaSlot;
    [Header("Round Color Rules")]
    [SerializeField] private bool enforceDifferentColorOnLaterRounds = true;
    [Header("Round Trigger Flow")]
    [SerializeField] private bool autoStartFirstRoundWithoutLever = true;
    [SerializeField] private GameObject placeRemainingSphereMessageScreen;
    [SerializeField, Min(0.25f)] private float placeRemainingSphereMessageDurationSeconds = 1.5f;
    [SerializeField, Min(0.05f)] private float nonMeaningfulThrowDecisionDelaySeconds = 0.25f;
    [SerializeField] private string tryAgainMessage = "TRY AGAIN";
    [Header("Ring Visual Flow")]
    [SerializeField] private bool animateRingVisualsOnActivate = true;
    [SerializeField, Min(0f)] private float ringVisualStartDelaySeconds;
    [SerializeField, Min(0f)] private float ringVisualPostPagodaFadeBufferSeconds = 0.1f;
    [SerializeField] private bool animateRingVisualsOnGameComplete = true;
    [SerializeField, Min(0f)] private float ringVisualSinkDelaySeconds = 2f;
    [Header("Ring Readiness Gate")]
    [SerializeField] private bool requireRingVisualsReadyBeforeScoring = true;
    [SerializeField] private bool returnEarlyThrownSphereToStart = true;
    [SerializeField] private PoolPartyEarlyReturnVolume earlyReturnVolume;
    [SerializeField] private string earlyReturnVolumeObjectName = "PoolEarlyReturnVolume";
    [SerializeField, Min(0.05f)] private float earlyReturnDistanceFromPagodaThreshold = 0.45f;
    [SerializeField, Min(0.01f)] private float earlyReturnMonitorIntervalSeconds = 0.05f;
    [SerializeField, Min(0f)] private float earlyReturnBelowPagodaThreshold = 0.08f;
    [Header("Early Return Flight")]
    [SerializeField] private bool overrideEarlyReturnFlightSettings = true;
    [SerializeField, Min(0.01f)] private float earlyReturnFlyDurationSeconds = 1.5f;
    [SerializeField] private float earlyReturnFlyArcHeight = 0.25f;
    [Header("Scored Sphere Exit")]
    [SerializeField] private bool letScoredSphereFallThroughTarget = true;
    [SerializeField] private bool scoredSphereForceNonKinematic = true;
    [SerializeField] private bool scoredSphereEnableGravity = true;
    [SerializeField, Min(0f)] private float scoredSphereDisappearDelaySeconds = 1.2f;
    [Header("Shared Flight Settings")]
    [SerializeField] private bool usePagodaFlightSettingsForSpawnedPoolSpheres = true;
    [SerializeField] private PagodaGameController pagodaFlightSource;
    [SerializeField] private bool copyPagodaArrivalEaseAndMultiplier = true;
    [SerializeField] private bool preferPagodaFlightSpeedOnLaterRounds = true;
    [Header("Sphere Release Physics")]
    [SerializeField] private bool overrideSphereReleasePhysics;
    [SerializeField] private bool releasedSphereIsKinematic;
    [SerializeField] private bool releasedSphereUsesGravity = true;
    [Header("Attempt Progression")]
    [SerializeField] private bool autoAdvanceAfterThrowLimit = true;
    [SerializeField, Min(1)] private int throwAttemptsPerRoundBeforeAdvance = 3;
    [SerializeField, Min(0.05f)] private float meaningfulThrowDistanceFromHomeThreshold = 0.45f;
    [SerializeField, Min(0f)] private float throwLimitAdvanceDelaySeconds = 1f;
    [SerializeField, Min(0.1f)] private float throwRegisteredPopupDurationSeconds = 0.75f;

    [Header("Mouse Drag Test Physics")]
    [SerializeField] private bool overrideMouseDragReleasePhysicsForTesting = true;
    [SerializeField] private bool mouseDragReleasedSphereIsKinematic;
    [SerializeField] private bool mouseDragReleasedSphereUsesGravity;

    private ExperimentSphereColor currentRoundTargetColor = ExperimentSphereColor.Red;
    private ExperimentSphereColor lastSpawnedColor = ExperimentSphereColor.White;
    private bool hasForcedFirstRoundColor;
    private ExperimentSphereColor forcedFirstRoundColor = ExperimentSphereColor.Red;
    private ExperimentSphere forcedFirstRoundSphere;
    private ExperimentSphere standaloneTestingCarryoverSphere;
    private int pendingEntranceFlights;
    private Coroutine pagodaHueTransitionRoutine;
    private Coroutine autoRoundStartRoutine;
    private Coroutine blockedMessageRoutine;
    private Coroutine delayedRingSinkRoutine;
    private Coroutine earlyReturnMonitorRoutine;
    private Coroutine throwAttemptMonitorRoutine;
    private Coroutine throwLimitResolveRoutine;
    private float externalRingVisualStartDelaySeconds;
    private int currentRoundThrowAttemptCount;
    private bool monitoredRoundSphereWasHeld;
    private ExperimentSphere pendingMeaningfulThrowSphere;
    private float pendingMeaningfulThrowReleasedAtTime = -1f;
    private bool retryResetAvailableThisRound;
    private bool meaningfulThrowCommittedThisRound;
    private bool suppressZoneVisualResetOnDeactivate;
    private TMP_Text placeRemainingSphereMessageText;
    private string defaultPlaceRemainingSphereMessage = string.Empty;
    private bool cachedPlaceRemainingSphereMessageText;
    private ExperimentSphere awaitingImpactFeedbackSphere;
    private readonly HashSet<ExperimentSphere> spheresReturningToStart = new HashSet<ExperimentSphere>();
    private readonly HashSet<ExperimentSphere> invalidEarlyRoundOneSpheres = new HashSet<ExperimentSphere>();

    public override int RoundCount => Mathf.Max(0, roundCount);

    public void SetForcedFirstRoundColor(ExperimentSphereColor color)
    {
        forcedFirstRoundColor = color;
        hasForcedFirstRoundColor = true;
    }

    public void SetForcedFirstRoundSphere(ExperimentSphere sphere)
    {
        forcedFirstRoundSphere = sphere;
    }

    public void SetPersistentPagodaSlot(PagodaTargetSlot slot)
    {
        if (slot != null)
        {
            persistentPagodaSlot = slot;
        }
    }

    public void SetExternalRingVisualStartDelay(float delaySeconds)
    {
        externalRingVisualStartDelaySeconds = Mathf.Max(0f, delaySeconds);
    }

    public void ClearForcedFirstRoundCarryover()
    {
        hasForcedFirstRoundColor = false;
        forcedFirstRoundColor = ExperimentSphereColor.Red;
        forcedFirstRoundSphere = null;
        externalRingVisualStartDelaySeconds = 0f;
        CleanupStandaloneTestingCarryoverSphere();
        RestorePagodaCarryoverPresentation();
    }

    public bool PrepareStandalonePagodaCarryoverForTesting(out ExperimentSphereColor carryoverColor)
    {
        ClearForcedFirstRoundCarryover();

        carryoverColor = ChooseStandaloneCarryoverColorForTesting();
        PagodaTargetSlot slot = null;
        PagodaGameController source = ResolvePagodaFlightSource();
        if (source != null)
        {
            source.TryPrepareStandaloneCarryoverPresentation(carryoverColor, out slot);
        }

        if ((slot == null && (slot = ResolvePersistentPagodaSlot()) == null) || spherePrefab == null)
        {
            return false;
        }

        EnsureHierarchyActive(slot.transform);
        ConfigureStandaloneCarryoverSlot(slot, carryoverColor);

        Transform snapPoint = slot.SnapPoint != null ? slot.SnapPoint : slot.transform;
        standaloneTestingCarryoverSphere = Instantiate(spherePrefab, snapPoint.position, snapPoint.rotation);
        standaloneTestingCarryoverSphere.name = "PoolPartyStandaloneCarryoverSphere";
        standaloneTestingCarryoverSphere.SetColor(carryoverColor);
        standaloneTestingCarryoverSphere.SetVisualAlpha(1f);
        standaloneTestingCarryoverSphere.SetReleasePhysicsOverride(
            overrideSphereReleasePhysics,
            releasedSphereIsKinematic,
            releasedSphereUsesGravity);
        ApplyMouseDragReleasePhysics(standaloneTestingCarryoverSphere);
        standaloneTestingCarryoverSphere.SetInteractionEnabled(false, false);
        standaloneTestingCarryoverSphere.ForceSnapToTarget(slot);

        SetForcedFirstRoundColor(carryoverColor);
        SetForcedFirstRoundSphere(standaloneTestingCarryoverSphere);
        SetPersistentPagodaSlot(slot);
        SetExternalRingVisualStartDelay(0f);
        return true;
    }

    public float GetCompletionTransitionDelayHint()
    {
        if (!animateRingVisualsOnGameComplete)
        {
            return 0f;
        }

        float longestSink = 0f;
        if (roundTemplate != null && roundTemplate.TargetZones != null)
        {
            for (int i = 0; i < roundTemplate.TargetZones.Length; i++)
            {
                if (roundTemplate.TargetZones[i] == null)
                {
                    continue;
                }

                longestSink = Mathf.Max(longestSink, roundTemplate.TargetZones[i].GetVisualSinkDurationHint());
            }
        }

        return GetGuaranteedRingSinkStartDelay() + longestSink;
    }

    public void PrepareForOperatorSkip()
    {
        ResetThrowAttemptProgress();
        StopEarlyReturnMonitor();
        ClearCommittedThrowImpactFeedback();
        ClearRetryResetState(hideMessage: true);
        HidePoolStatusMessage();
        suppressZoneVisualResetOnDeactivate = true;
        ForceHideZoneVisualsForOperatorSkip();
        DestroyOwnedSpheresForOperatorSkip();
    }

    protected override void OnGameActivated()
    {
        suppressZoneVisualResetOnDeactivate = false;
        AssignZoneOwners();
        lastSpawnedColor = ExperimentSphereColor.White;
        HidePoolStatusMessage();
        ApplyPagodaFlightTuningOverrides();
        ResolvePersistentPagodaSlot();
        ResolveAndConfigureEarlyReturnVolume();
        PrepareForcedFirstRoundSphereForImmediateInteraction();
        StopZoneVisualMotions(true);
        StartZoneVisualMotions();
    }

    protected override void OnGameDeactivated()
    {
        ResetThrowAttemptProgress();
        ClearCommittedThrowImpactFeedback();
        if (pagodaHueTransitionRoutine != null)
        {
            StopCoroutine(pagodaHueTransitionRoutine);
            pagodaHueTransitionRoutine = null;
        }

        if (autoRoundStartRoutine != null)
        {
            StopCoroutine(autoRoundStartRoutine);
            autoRoundStartRoutine = null;
        }

        if (blockedMessageRoutine != null)
        {
            StopCoroutine(blockedMessageRoutine);
            blockedMessageRoutine = null;
        }

        if (delayedRingSinkRoutine != null)
        {
            StopCoroutine(delayedRingSinkRoutine);
            delayedRingSinkRoutine = null;
        }

        if (earlyReturnMonitorRoutine != null)
        {
            StopCoroutine(earlyReturnMonitorRoutine);
            earlyReturnMonitorRoutine = null;
        }

        spheresReturningToStart.Clear();
        invalidEarlyRoundOneSpheres.Clear();
        if (earlyReturnVolume != null)
        {
            earlyReturnVolume.SetOwner(null);
        }
        HidePoolStatusMessage();
        if (!suppressZoneVisualResetOnDeactivate)
        {
            StopZoneVisualMotions(true);
        }
    }

    protected override void OnRoundTriggerAttemptedWhileLocked(int roundIndex, RoundStartTrigger trigger)
    {
        if (State != MiniGameState.Active || CurrentRoundIndex != 0)
        {
            return;
        }

        ShowPlaceRemainingSphereMessage();
    }

    protected override bool CanStartRoundOnTrigger(RoundStartTrigger trigger)
    {
        int trackedOwnedSpheres = CountRegisteredOwnedSpheres(currentRoundOnly: false);
        int sceneOwnedSpheres = CountOwnedSpheresInScene(currentRoundOnly: false);
        int lingeringSphereCount = Mathf.Max(trackedOwnedSpheres, sceneOwnedSpheres);

        if (lingeringSphereCount <= 0)
        {
            return true;
        }

        ShowPlaceRemainingSphereMessage();
        Log(
            $"Blocked round trigger because lingering owned spheres remain. " +
            $"tracked={trackedOwnedSpheres}, scene={sceneOwnedSpheres}.");
        return false;
    }

    protected override void OnRoundPrepared(int roundIndex)
    {
        ResetThrowAttemptProgress();
        if (!autoStartFirstRoundWithoutLever || roundIndex != 0)
        {
            return;
        }

        if (autoRoundStartRoutine != null)
        {
            StopCoroutine(autoRoundStartRoutine);
        }

        autoRoundStartRoutine = StartCoroutine(AutoStartFirstRoundWhenArmed());
    }

    protected override void OnRoundActivated(int roundIndex)
    {
        StartThrowAttemptMonitorIfNeeded();
        StartEarlyReturnMonitorIfNeeded(roundIndex);
    }

    protected override void OnRoundCompleted(int roundIndex)
    {
        StopThrowAttemptProgressRoutines();
        StopEarlyReturnMonitor();
        ClearCommittedThrowImpactFeedback();
        ClearRetryResetState(hideMessage: true);

        if (!animateRingVisualsOnGameComplete)
        {
            return;
        }

        if (roundIndex >= RoundCount - 1)
        {
            if (delayedRingSinkRoutine != null)
            {
                StopCoroutine(delayedRingSinkRoutine);
            }

            delayedRingSinkRoutine = StartCoroutine(StartZoneVisualSinksAfterCompletionDelay());
        }
    }

    protected override bool CanManualResetCurrentRound()
    {
        return retryResetAvailableThisRound && !meaningfulThrowCommittedThisRound;
    }

    protected override void OnManualResetRequested()
    {
        ClearPendingMeaningfulThrowCandidate();
        ClearCommittedThrowImpactFeedback();
        ClearRetryResetState(hideMessage: true);
    }

    protected override void OnSphereReset(ExperimentSphere sphere, string reason)
    {
        if (sphere != null)
        {
            spheresReturningToStart.Remove(sphere);
            invalidEarlyRoundOneSpheres.Remove(sphere);
        }

        ClearPendingMeaningfulThrowCandidate();
        ClearCommittedThrowImpactFeedback();
        ClearRetryResetState(hideMessage: true);
    }

    public override void ApplySharedPalette()
    {
        AssignZoneOwners();

        if (roundTemplate == null || roundTemplate.TargetZones == null)
        {
            return;
        }

        for (int i = 0; i < roundTemplate.TargetZones.Length; i++)
        {
            if (roundTemplate.TargetZones[i] != null)
            {
                roundTemplate.TargetZones[i].RefreshVisuals();
            }
        }
    }

    protected override void OnRoundTriggered(int roundIndex, RoundStartTrigger trigger)
    {
        PoolPartyRoundDefinition round = roundTemplate;
        if (round == null || spherePrefab == null || round.SphereSpawnPoint == null)
        {
            MarkRoundReady();
            return;
        }

        currentRoundTargetColor = ChooseRoundTargetColor(roundIndex, round);
        lastSpawnedColor = currentRoundTargetColor;

        Transform startPoint = GetEffectiveStartPoint(roundIndex, round);
        Transform resetPoint = GetEffectiveResetPoint(roundIndex, round, startPoint);
        float flightDuration = round.FlyDurationSeconds;
        float flightArcHeight = round.FlyArcHeight;
        ApplyPagodaRoundFlightOverride(ref flightDuration, ref flightArcHeight);
        ApplyRoundFlightOverrides(ref flightDuration, ref flightArcHeight);
        bool reusedExistingSphere;
        ExperimentSphere sphere = AcquireSphereForRound(roundIndex, round, out reusedExistingSphere);

        if (sphere == null)
        {
            MarkRoundReady();
            return;
        }

        sphere.name = $"PoolPartySphere_R{roundIndex + 1}";
        RegisterSpawnedSphere(sphere, resetPoint);
        sphere.SetColor(currentRoundTargetColor);
        sphere.SetVisualAlpha(1f);
        sphere.SetReleasePhysicsOverride(overrideSphereReleasePhysics, releasedSphereIsKinematic, releasedSphereUsesGravity);
        ApplyMouseDragReleasePhysics(sphere);
        sphere.SetInteractionEnabled(true);

        if (roundIndex > 0)
        {
            float syncedHueDuration = GetAdjustedFlightDuration(flightDuration);
            StartPersistentPagodaHueTransition(currentRoundTargetColor, syncedHueDuration);
        }

        Log($"Round {roundIndex + 1} spawned sphere with target color {currentRoundTargetColor}.");

        if (reusedExistingSphere)
        {
            pendingEntranceFlights = 0;
            MarkRoundReady();
            return;
        }

        pendingEntranceFlights = 1;
        StartCoroutine(FlyPoolSphereToStart(sphere, startPoint, flightDuration, flightArcHeight));
    }

    public void HandleZoneEntered(PoolPartyTargetZone zone, ExperimentSphere sphere)
    {
        if (zone == null || sphere == null || State != MiniGameState.Active || !CanSphereInteract(sphere))
        {
            return;
        }

        if (spheresReturningToStart.Contains(sphere))
        {
            return;
        }

        if (invalidEarlyRoundOneSpheres.Contains(sphere))
        {
            if (!meaningfulThrowCommittedThisRound && !sphere.IsHeld && returnEarlyThrownSphereToStart && CurrentRoundIndex == 0)
            {
                ReturnSphereToPoolStart(zone, sphere, roundTemplate);
            }

            return;
        }

        PoolPartyRoundDefinition round = roundTemplate;
        if (round == null)
        {
            return;
        }

        if (requireRingVisualsReadyBeforeScoring && !AreTargetZonesReadyForScoring())
        {
            if (sphere.IsHeld)
            {
                return;
            }

            if (meaningfulThrowCommittedThisRound)
            {
                return;
            }

            if (CurrentRoundIndex == 0)
            {
                invalidEarlyRoundOneSpheres.Add(sphere);
            }

            if (returnEarlyThrownSphereToStart)
            {
                ReturnSphereToPoolStart(zone, sphere, round);
            }

            return;
        }

        bool isCorrect = zone.ZoneColor == sphere.ColorId;
        int awardedPoints = isCorrect ? round.CorrectPoints : round.MissPoints;
        string resultLabel = isCorrect ? "CorrectZone" : "WrongZone";

        HandleScoredSphereExit(zone, sphere);

        Log(
            $"Sphere landed in zone '{zone.name}'. Sphere color: {sphere.ColorId}, " +
            $"zone color: {zone.ZoneColor}, awarded points: {awardedPoints}.");

        ClearCommittedThrowImpactFeedback();
        CompleteCurrentRound(awardedPoints, round.CorrectPoints, isCorrect, resultLabel);
    }

    public void HandleEarlyReturnVolumeEntered(PoolPartyEarlyReturnVolume volume, ExperimentSphere sphere)
    {
        if (volume == null
            || sphere == null
            || sphere.Owner != this
            || sphere.RoundIndex != CurrentRoundIndex
            || CurrentRoundIndex != 0)
        {
            return;
        }

        if ((State != MiniGameState.Spawning && State != MiniGameState.Active)
            || meaningfulThrowCommittedThisRound
            || AreTargetZonesReadyForScoring()
            || spheresReturningToStart.Contains(sphere))
        {
            return;
        }

        invalidEarlyRoundOneSpheres.Add(sphere);
        if (!sphere.IsHeld && returnEarlyThrownSphereToStart)
        {
            ReturnSphereToPoolStart(null, sphere, roundTemplate);
        }
    }

    private void StartThrowAttemptMonitorIfNeeded()
    {
        StopThrowAttemptProgressRoutines();
        monitoredRoundSphereWasHeld = false;
        ClearPendingMeaningfulThrowCandidate();
        ClearRetryResetState(hideMessage: true);

        if (State != MiniGameState.Spawning && State != MiniGameState.Active)
        {
            return;
        }

        throwAttemptMonitorRoutine = StartCoroutine(ThrowAttemptMonitorRoutine());
    }

    private void StopThrowAttemptProgressRoutines()
    {
        if (throwAttemptMonitorRoutine != null)
        {
            StopCoroutine(throwAttemptMonitorRoutine);
            throwAttemptMonitorRoutine = null;
        }

        if (throwLimitResolveRoutine != null)
        {
            StopCoroutine(throwLimitResolveRoutine);
            throwLimitResolveRoutine = null;
        }
    }

    private void ResetThrowAttemptProgress()
    {
        StopThrowAttemptProgressRoutines();
        currentRoundThrowAttemptCount = 0;
        monitoredRoundSphereWasHeld = false;
        meaningfulThrowCommittedThisRound = false;
        ClearPendingMeaningfulThrowCandidate();
        ClearRetryResetState(hideMessage: true);
    }

    private IEnumerator ThrowAttemptMonitorRoutine()
    {
        while (State == MiniGameState.Spawning || State == MiniGameState.Active)
        {
            ExperimentSphere sphere = GetCurrentRoundOwnedSphere();
            bool isHeld = sphere != null && sphere.IsHeld;

            if (isHeld)
            {
                monitoredRoundSphereWasHeld = true;
                if (pendingMeaningfulThrowSphere == sphere)
                {
                    ClearPendingMeaningfulThrowCandidate();
                }

                if (retryResetAvailableThisRound)
                {
                    ClearRetryResetState(hideMessage: true);
                }
            }
            else if (monitoredRoundSphereWasHeld)
            {
                monitoredRoundSphereWasHeld = false;
                pendingMeaningfulThrowSphere = sphere;
                pendingMeaningfulThrowReleasedAtTime = sphere != null ? Time.time : -1f;
                ClearRetryResetState(hideMessage: true);
            }

            TryResolvePendingThrowOutcome();
            yield return null;
        }

        throwAttemptMonitorRoutine = null;
    }

    private void TryResolvePendingThrowOutcome()
    {
        if (pendingMeaningfulThrowSphere == null)
        {
            return;
        }

        if ((State != MiniGameState.Spawning && State != MiniGameState.Active)
            || pendingMeaningfulThrowSphere.Owner != this
            || pendingMeaningfulThrowSphere.RoundIndex != CurrentRoundIndex)
        {
            ClearPendingMeaningfulThrowCandidate();
            return;
        }

        if (pendingMeaningfulThrowSphere.IsHeld)
        {
            ClearPendingMeaningfulThrowCandidate();
            ClearRetryResetState(hideMessage: true);
            return;
        }

        PoolPartyRoundDefinition round = roundTemplate;
        Transform homeAnchor = GetEffectiveStartPoint(CurrentRoundIndex, round);
        if (homeAnchor == null)
        {
            ClearPendingMeaningfulThrowCandidate();
            return;
        }

        if (HasSphereLeftHomeAreaForMeaningfulThrow(pendingMeaningfulThrowSphere, homeAnchor))
        {
            ExperimentSphere committedSphere = pendingMeaningfulThrowSphere;
            ClearPendingMeaningfulThrowCandidate();
            CommitMeaningfulThrowAttempt(committedSphere);
            return;
        }

        if (pendingMeaningfulThrowReleasedAtTime < 0f
            || Time.time - pendingMeaningfulThrowReleasedAtTime < nonMeaningfulThrowDecisionDelaySeconds)
        {
            return;
        }

        ClearPendingMeaningfulThrowCandidate();
        ArmRetryResetState();
    }

    private void CommitMeaningfulThrowAttempt(ExperimentSphere sphere)
    {
        if (sphere == null || meaningfulThrowCommittedThisRound)
        {
            return;
        }

        meaningfulThrowCommittedThisRound = true;
        ClearRetryResetState(hideMessage: true);
        ArmCommittedThrowImpactFeedback(sphere);
        DisableSphereInteractionAfterCommittedThrow(sphere);
        RegisterThrowAttempt();
    }

    private void ArmRetryResetState()
    {
        if (meaningfulThrowCommittedThisRound || retryResetAvailableThisRound)
        {
            return;
        }

        retryResetAvailableThisRound = true;
        ShowTryAgainMessage();
        Log($"Armed TRY AGAIN reset for round {CurrentRoundIndex + 1}.");
    }

    private void ClearRetryResetState(bool hideMessage)
    {
        retryResetAvailableThisRound = false;
        if (hideMessage)
        {
            HidePoolStatusMessage();
        }
    }

    private void ClearPendingMeaningfulThrowCandidate()
    {
        pendingMeaningfulThrowSphere = null;
        pendingMeaningfulThrowReleasedAtTime = -1f;
    }

    private void DisableSphereInteractionAfterCommittedThrow(ExperimentSphere sphere)
    {
        if (sphere == null)
        {
            return;
        }

        ExperimentSphereMouseDrag mouseDrag = sphere.GetComponent<ExperimentSphereMouseDrag>();
        if (mouseDrag != null)
        {
            mouseDrag.enabled = false;
        }

        ExperimentSphereManusBridge manusBridge = sphere.GetComponent<ExperimentSphereManusBridge>();
        if (manusBridge != null)
        {
            manusBridge.enabled = false;
        }

        Manus.Interaction.GrabbableObject grabbableObject = sphere.GetComponent<Manus.Interaction.GrabbableObject>();
        if (grabbableObject != null)
        {
            grabbableObject.enabled = false;
        }
    }


    private void ArmCommittedThrowImpactFeedback(ExperimentSphere sphere)
    {
        ClearCommittedThrowImpactFeedback();
        if (sphere == null)
        {
            return;
        }

        awaitingImpactFeedbackSphere = sphere;
        awaitingImpactFeedbackSphere.ContactDetected += HandleCommittedThrowImpactContact;
    }

    private void ClearCommittedThrowImpactFeedback()
    {
        if (awaitingImpactFeedbackSphere == null)
        {
            return;
        }

        awaitingImpactFeedbackSphere.ContactDetected -= HandleCommittedThrowImpactContact;
        awaitingImpactFeedbackSphere = null;
    }

    private void HandleCommittedThrowImpactContact(ExperimentSphere sphere, Collider other)
    {
        if (sphere == null || sphere != awaitingImpactFeedbackSphere)
        {
            return;
        }

        if (other != null)
        {
            if (other.GetComponentInParent<PoolPartyTargetZoneTrigger>() != null
                || other.GetComponentInParent<PoolPartyTargetZone>() != null)
            {
                ClearCommittedThrowImpactFeedback();
                return;
            }

            if (other.GetComponentInParent<PoolPartyEarlyReturnVolume>() != null)
            {
                return;
            }
        }

        ClearCommittedThrowImpactFeedback();
        if (State == MiniGameState.Active && meaningfulThrowCommittedThisRound)
        {
            FlashRoundWonScreen(throwRegisteredPopupDurationSeconds);
        }
    }
    private void RegisterThrowAttempt()
    {
        if (State != MiniGameState.Active)
        {
            return;
        }

        currentRoundThrowAttemptCount++;
        Log($"Registered pool throw attempt {currentRoundThrowAttemptCount} for round {CurrentRoundIndex + 1}.");

        if (throwLimitResolveRoutine != null)
        {
            StopCoroutine(throwLimitResolveRoutine);
        }

        throwLimitResolveRoutine = StartCoroutine(ResolveThrowLimitAdvanceAfterDelay());
    }

    private IEnumerator ResolveThrowLimitAdvanceAfterDelay()
    {
        float delay = Mathf.Max(0f, throwLimitAdvanceDelaySeconds);
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        throwLimitResolveRoutine = null;

        if (State != MiniGameState.Active || !meaningfulThrowCommittedThisRound)
        {
            yield break;
        }

        PoolPartyRoundDefinition round = roundTemplate;
        if (round == null)
        {
            yield break;
        }

        Log($"Resolving round {CurrentRoundIndex + 1} after a committed meaningful throw without a scored target.");
        CompleteCurrentRound(round.MissPoints, round.CorrectPoints, false, "MeaningfulThrowMiss");
    }

    private void AssignZoneOwners()
    {
        if (roundTemplate == null || roundTemplate.TargetZones == null)
        {
            return;
        }

        for (int i = 0; i < roundTemplate.TargetZones.Length; i++)
        {
            if (roundTemplate.TargetZones[i] != null)
            {
                roundTemplate.TargetZones[i].SetOwner(this);
            }
        }
    }

    private ExperimentSphereColor ChooseRoundTargetColor(int roundIndex, PoolPartyRoundDefinition round)
    {
        List<ExperimentSphereColor> availableColors = GetAvailableZoneColors(round);
        if (availableColors.Count == 0)
        {
            return ExperimentSphereColor.Red;
        }

        if (roundIndex == 0 && hasForcedFirstRoundColor)
        {
            hasForcedFirstRoundColor = false;
            if (availableColors.Contains(forcedFirstRoundColor))
            {
                return forcedFirstRoundColor;
            }
        }

        if (roundIndex > 0 && enforceDifferentColorOnLaterRounds && availableColors.Count > 1)
        {
            availableColors.RemoveAll(color => color == lastSpawnedColor);
        }

        if (availableColors.Count == 0)
        {
            return lastSpawnedColor;
        }

        return availableColors[Random.Range(0, availableColors.Count)];
    }

    private List<ExperimentSphereColor> GetAvailableZoneColors(PoolPartyRoundDefinition round)
    {
        List<ExperimentSphereColor> colors = new List<ExperimentSphereColor>();
        if (round == null || round.TargetZones == null)
        {
            return colors;
        }

        PoolPartyTargetZone[] zones = round.TargetZones;
        for (int i = 0; i < zones.Length; i++)
        {
            if (zones[i] == null)
            {
                continue;
            }

            ExperimentSphereColor zoneColor = zones[i].ZoneColor;
            if (!colors.Contains(zoneColor))
            {
                colors.Add(zoneColor);
            }
        }

        return colors;
    }

    private ExperimentSphere AcquireSphereForRound(int roundIndex, PoolPartyRoundDefinition round, out bool reusedExistingSphere)
    {
        reusedExistingSphere = false;

        if (roundIndex == 0 && forcedFirstRoundSphere != null)
        {
            ExperimentSphere persistedSphere = forcedFirstRoundSphere;
            forcedFirstRoundSphere = null;
            reusedExistingSphere = true;
            return persistedSphere;
        }

        if (round == null || spherePrefab == null || round.SphereSpawnPoint == null)
        {
            return null;
        }

        return Instantiate(spherePrefab, round.SphereSpawnPoint.position, round.SphereSpawnPoint.rotation);
    }

    private void ResolveAndConfigureEarlyReturnVolume()
    {
        PoolPartyEarlyReturnVolume volume = ResolveEarlyReturnVolume();
        if (volume == null)
        {
            return;
        }

        earlyReturnVolume = volume;
        earlyReturnVolume.SetOwner(this);
    }

    private PoolPartyEarlyReturnVolume ResolveEarlyReturnVolume()
    {
        if (earlyReturnVolume != null)
        {
            return earlyReturnVolume;
        }

        PoolPartyEarlyReturnVolume[] existingVolumes =
            FindObjectsByType<PoolPartyEarlyReturnVolume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < existingVolumes.Length; i++)
        {
            PoolPartyEarlyReturnVolume volume = existingVolumes[i];
            if (volume != null && volume.gameObject.name == earlyReturnVolumeObjectName)
            {
                return volume;
            }
        }

        if (string.IsNullOrWhiteSpace(earlyReturnVolumeObjectName))
        {
            return null;
        }

        GameObject volumeObject = GameObject.Find(earlyReturnVolumeObjectName);
        if (volumeObject == null)
        {
            return null;
        }

        Collider volumeCollider = volumeObject.GetComponent<Collider>();
        if (volumeCollider == null)
        {
            return null;
        }

        PoolPartyEarlyReturnVolume runtimeVolume = volumeObject.GetComponent<PoolPartyEarlyReturnVolume>();
        if (runtimeVolume == null)
        {
            runtimeVolume = volumeObject.AddComponent<PoolPartyEarlyReturnVolume>();
        }

        return runtimeVolume;
    }

    private void PrepareForcedFirstRoundSphereForImmediateInteraction()
    {
        if (forcedFirstRoundSphere == null)
        {
            return;
        }

        forcedFirstRoundSphere.SetVisualAlpha(1f);
        forcedFirstRoundSphere.SetReleasePhysicsOverride(overrideSphereReleasePhysics, releasedSphereIsKinematic, releasedSphereUsesGravity);
        ApplyMouseDragReleasePhysics(forcedFirstRoundSphere);
        forcedFirstRoundSphere.SetInteractionEnabled(true, false);
    }

    private ExperimentSphereColor ChooseStandaloneCarryoverColorForTesting()
    {
        List<ExperimentSphereColor> availableColors = GetAvailableZoneColors(roundTemplate);
        if (availableColors.Count == 0)
        {
            return ExperimentSphereColor.Red;
        }

        return availableColors[Random.Range(0, availableColors.Count)];
    }

    private static void EnsureHierarchyActive(Transform target)
    {
        Transform cursor = target;
        while (cursor != null)
        {
            if (!cursor.gameObject.activeSelf)
            {
                cursor.gameObject.SetActive(true);
            }

            cursor = cursor.parent;
        }
    }

    private static void ConfigureStandaloneCarryoverSlot(PagodaTargetSlot slot, ExperimentSphereColor carryoverColor)
    {
        if (slot == null)
        {
            return;
        }

        slot.SetUseTransparentFadeOverride(false);
        slot.SetTargetColor(carryoverColor);
        slot.SetVisualAlpha(1f);
        slot.ClearVisualColorOverride();
        slot.RefreshVisuals();
        slot.SetInteractionEnabled(false);
    }

    private void RestorePagodaCarryoverPresentation()
    {
        PagodaGameController source = ResolvePagodaFlightSource();
        if (source != null)
        {
            source.RestoreStandaloneCarryoverPresentation();
        }
    }

    private void CleanupStandaloneTestingCarryoverSphere()
    {
        if (standaloneTestingCarryoverSphere == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(standaloneTestingCarryoverSphere.gameObject);
        }
        else
        {
            DestroyImmediate(standaloneTestingCarryoverSphere.gameObject);
        }

        standaloneTestingCarryoverSphere = null;
    }

    private void StartPersistentPagodaHueTransition(ExperimentSphereColor targetColorId, float durationSeconds)
    {
        PagodaTargetSlot slot = ResolvePersistentPagodaSlot();
        if (slot == null)
        {
            Log("Pool hue transition skipped because no persistent pagoda slot was resolved.");
            return;
        }

        if (pagodaHueTransitionRoutine != null)
        {
            StopCoroutine(pagodaHueTransitionRoutine);
            pagodaHueTransitionRoutine = null;
        }

        pagodaHueTransitionRoutine = StartCoroutine(AnimatePersistentPagodaHue(slot, targetColorId, durationSeconds));
    }

    private IEnumerator AnimatePersistentPagodaHue(PagodaTargetSlot slot, ExperimentSphereColor targetColorId, float durationSeconds)
    {
        if (slot == null)
        {
            yield break;
        }

        Color fromColor = slot.GetResolvedTargetColor();
        Color toColor = ExperimentSphereColorLibrary.GetTargetColor(targetColorId);
        float duration = Mathf.Max(0.05f, durationSeconds);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            slot.SetVisualColorOverride(Color.Lerp(fromColor, toColor, eased));
            elapsed += Time.deltaTime;
            yield return null;
        }

        slot.SetTargetColor(targetColorId);
        slot.ClearVisualColorOverride();
        slot.RefreshVisuals();
        pagodaHueTransitionRoutine = null;
    }

    private PagodaTargetSlot ResolvePersistentPagodaSlot()
    {
        if (persistentPagodaSlot != null)
        {
            return persistentPagodaSlot;
        }

        PagodaGameController source = ResolvePagodaFlightSource();
        if (source != null && source.TryGetPersistentSlotAfterCompletion(out PagodaTargetSlot slotFromPagoda) && slotFromPagoda != null)
        {
            persistentPagodaSlot = slotFromPagoda;
            return persistentPagodaSlot;
        }

        persistentPagodaSlot = FindActivePersistentPagodaSlotFallback();
        return persistentPagodaSlot;
    }

    private static PagodaTargetSlot FindActivePersistentPagodaSlotFallback()
    {
        PagodaTargetSlot[] slots = FindObjectsByType<PagodaTargetSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null && slots[i].gameObject.activeInHierarchy)
            {
                return slots[i];
            }
        }

        return slots.Length > 0 ? slots[0] : null;
    }

    private Transform GetPersistentPagodaSnapPoint()
    {
        PagodaTargetSlot slot = ResolvePersistentPagodaSlot();
        return slot != null ? slot.SnapPoint : null;
    }

    private Transform GetStartPoint(PoolPartyRoundDefinition round, int index, Transform fallback)
    {
        if (round != null && round.StartPoints != null && index >= 0 && index < round.StartPoints.Length && round.StartPoints[index] != null)
        {
            return round.StartPoints[index];
        }

        return fallback;
    }

    private Transform GetEffectiveStartPoint(int roundIndex, PoolPartyRoundDefinition round)
    {
        if (roundIndex == 0)
        {
            Transform persistentAnchor = GetPersistentPagodaSnapPoint();
            if (persistentAnchor != null)
            {
                return persistentAnchor;
            }
        }

        return GetStartPoint(round, 0, round != null ? round.SphereResetPoint : null);
    }

    private Transform GetEffectiveResetPoint(int roundIndex, PoolPartyRoundDefinition round, Transform fallback)
    {
        if (roundIndex == 0)
        {
            Transform persistentAnchor = GetPersistentPagodaSnapPoint();
            if (persistentAnchor != null)
            {
                return persistentAnchor;
            }
        }

        return GetResetPoint(round, 0, fallback);
    }

    private Transform GetResetPoint(PoolPartyRoundDefinition round, int index, Transform fallback)
    {
        if (round != null && round.ResetPoints != null && index >= 0 && index < round.ResetPoints.Length && round.ResetPoints[index] != null)
        {
            return round.ResetPoints[index];
        }

        if (round != null && round.SphereResetPoint != null)
        {
            return round.SphereResetPoint;
        }

        return fallback;
    }

    private IEnumerator FlyPoolSphereToStart(ExperimentSphere sphere, Transform startPoint, float flyDuration, float flyArcHeight)
    {
        yield return FlySphereToStartPoint(sphere, startPoint, flyDuration, flyArcHeight);

        pendingEntranceFlights = Mathf.Max(0, pendingEntranceFlights - 1);
        if (State == MiniGameState.Spawning && pendingEntranceFlights == 0)
        {
            MarkRoundReady();
        }
    }

    private IEnumerator AutoStartFirstRoundWhenArmed()
    {
        const float timeoutSeconds = 2f;
        float elapsed = 0f;

        while (State == MiniGameState.WaitingForTrigger && elapsed < timeoutSeconds)
        {
            RoundStartTrigger armedTrigger = FindArmedRoundStartTrigger();
            if (armedTrigger != null)
            {
                armedTrigger.Trigger();
                autoRoundStartRoutine = null;
                yield break;
            }

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        autoRoundStartRoutine = null;
    }

    private static RoundStartTrigger FindArmedRoundStartTrigger()
    {
        RoundStartTrigger[] triggers = FindObjectsByType<RoundStartTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < triggers.Length; i++)
        {
            if (triggers[i] != null && triggers[i].IsArmed)
            {
                return triggers[i];
            }
        }

        return null;
    }

    private void ApplyMouseDragReleasePhysics(ExperimentSphere sphere)
    {
        if (sphere == null)
        {
            return;
        }

        ExperimentSphereMouseDrag mouseDrag = sphere.GetComponent<ExperimentSphereMouseDrag>();
        if (mouseDrag == null)
        {
            return;
        }

        mouseDrag.SetReleasePhysicsOverride(
            overrideMouseDragReleasePhysicsForTesting,
            mouseDragReleasedSphereIsKinematic,
            mouseDragReleasedSphereUsesGravity);
    }

    private void ApplyPagodaFlightTuningOverrides()
    {
        if (!copyPagodaArrivalEaseAndMultiplier)
        {
            return;
        }

        PagodaGameController source = ResolvePagodaFlightSource();
        if (source == null)
        {
            return;
        }

        if (!source.TryGetSpawnFlightTuning(
            out float durationMultiplier,
            out bool enableEaseOut,
            out float easeOutStart,
            out float easeOutExponent))
        {
            return;
        }

        ApplySpawnFlightTuning(durationMultiplier, enableEaseOut, easeOutStart, easeOutExponent);
    }

    private void ApplyPagodaRoundFlightOverride(ref float flyDuration, ref float flyArcHeight)
    {
        if (!usePagodaFlightSettingsForSpawnedPoolSpheres || CurrentRoundIndex < 1)
        {
            return;
        }

        PagodaGameController source = ResolvePagodaFlightSource();
        if (source == null)
        {
            return;
        }

        if (source.TryGetRoundFlightSettings(out float sharedDuration, out float sharedArc))
        {
            flyDuration = sharedDuration;
            flyArcHeight = sharedArc;
        }
    }

    private void ApplyRoundFlightOverrides(ref float flyDuration, ref float flyArcHeight)
    {
        if (preferPagodaFlightSpeedOnLaterRounds
            && CurrentRoundIndex > 0
            && usePagodaFlightSettingsForSpawnedPoolSpheres)
        {
            return;
        }

        if (!overrideRoundFlightSettings)
        {
            return;
        }

        flyDuration = Mathf.Max(0.01f, overriddenFlyDurationSeconds);
        flyArcHeight = overriddenFlyArcHeight;
    }

    private PagodaGameController ResolvePagodaFlightSource()
    {
        if (pagodaFlightSource != null)
        {
            return pagodaFlightSource;
        }

        PagodaGameController[] pagodaControllers = FindObjectsByType<PagodaGameController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (pagodaControllers.Length > 0)
        {
            pagodaFlightSource = pagodaControllers[0];
        }

        return pagodaFlightSource;
    }

    private void ShowPlaceRemainingSphereMessage()
    {
        ShowTimedPoolStatusMessage(GetDefaultPlaceRemainingSphereMessage(), placeRemainingSphereMessageDurationSeconds);
    }

    private void ShowTryAgainMessage()
    {
        ShowPersistentPoolStatusMessage(tryAgainMessage);
    }

    private void ShowTimedPoolStatusMessage(string message, float durationSeconds)
    {
        if (placeRemainingSphereMessageScreen == null)
        {
            return;
        }

        StopPoolStatusMessageRoutine();
        ApplyPoolStatusMessageText(message);
        SetPlaceRemainingSphereMessageVisible(true);
        blockedMessageRoutine = StartCoroutine(HidePoolStatusMessageAfterDelay(durationSeconds));
    }

    private void ShowPersistentPoolStatusMessage(string message)
    {
        if (placeRemainingSphereMessageScreen == null)
        {
            return;
        }

        StopPoolStatusMessageRoutine();
        ApplyPoolStatusMessageText(message);
        SetPlaceRemainingSphereMessageVisible(true);
    }

    private IEnumerator HidePoolStatusMessageAfterDelay(float durationSeconds)
    {
        yield return new WaitForSeconds(Mathf.Max(0.01f, durationSeconds));
        blockedMessageRoutine = null;
        RestoreDefaultPlaceRemainingSphereMessageText();
        SetPlaceRemainingSphereMessageVisible(false);
    }

    private void HidePoolStatusMessage()
    {
        StopPoolStatusMessageRoutine();
        RestoreDefaultPlaceRemainingSphereMessageText();
        SetPlaceRemainingSphereMessageVisible(false);
    }

    private void StopPoolStatusMessageRoutine()
    {
        if (blockedMessageRoutine != null)
        {
            StopCoroutine(blockedMessageRoutine);
            blockedMessageRoutine = null;
        }
    }

    private void EnsurePlaceRemainingSphereMessageTextReference()
    {
        if (placeRemainingSphereMessageText != null || placeRemainingSphereMessageScreen == null)
        {
            return;
        }

        placeRemainingSphereMessageText = placeRemainingSphereMessageScreen.GetComponentInChildren<TMP_Text>(true);
        if (placeRemainingSphereMessageText != null && !cachedPlaceRemainingSphereMessageText)
        {
            defaultPlaceRemainingSphereMessage = placeRemainingSphereMessageText.text;
            cachedPlaceRemainingSphereMessageText = true;
        }
    }

    private string GetDefaultPlaceRemainingSphereMessage()
    {
        EnsurePlaceRemainingSphereMessageTextReference();
        return !string.IsNullOrWhiteSpace(defaultPlaceRemainingSphereMessage)
            ? defaultPlaceRemainingSphereMessage
            : "PLACE REMAINING SPHERE";
    }

    private void ApplyPoolStatusMessageText(string message)
    {
        EnsurePlaceRemainingSphereMessageTextReference();
        if (placeRemainingSphereMessageText != null && !string.IsNullOrWhiteSpace(message))
        {
            placeRemainingSphereMessageText.text = message;
        }
    }

    private void RestoreDefaultPlaceRemainingSphereMessageText()
    {
        EnsurePlaceRemainingSphereMessageTextReference();
        if (placeRemainingSphereMessageText != null && cachedPlaceRemainingSphereMessageText)
        {
            placeRemainingSphereMessageText.text = defaultPlaceRemainingSphereMessage;
        }
    }

    private void SetPlaceRemainingSphereMessageVisible(bool visible)
    {
        if (placeRemainingSphereMessageScreen != null)
        {
            placeRemainingSphereMessageScreen.SetActive(visible);
        }
    }

    private void StartZoneVisualMotions()
    {
        if (!animateRingVisualsOnActivate || roundTemplate == null || roundTemplate.TargetZones == null)
        {
            return;
        }

        float postFadeBuffer = externalRingVisualStartDelaySeconds > 0.001f
            ? ringVisualPostPagodaFadeBufferSeconds
            : 0f;
        float delay = Mathf.Max(0f, ringVisualStartDelaySeconds + externalRingVisualStartDelaySeconds + postFadeBuffer);

        for (int i = 0; i < roundTemplate.TargetZones.Length; i++)
        {
            if (roundTemplate.TargetZones[i] != null)
            {
                roundTemplate.TargetZones[i].StartVisualMotion(delay);
            }
        }
    }

    private void ForceHideZoneVisualsForOperatorSkip()
    {
        if (roundTemplate == null || roundTemplate.TargetZones == null)
        {
            return;
        }

        for (int i = 0; i < roundTemplate.TargetZones.Length; i++)
        {
            if (roundTemplate.TargetZones[i] != null)
            {
                roundTemplate.TargetZones[i].ForceHideForOperatorSkip();
            }
        }
    }

    private void DestroyOwnedSpheresForOperatorSkip()
    {
        HashSet<ExperimentSphere> spheresToDestroy = new HashSet<ExperimentSphere>();
        IReadOnlyList<ExperimentSphere> activeSpheres = ActiveSpheres;
        for (int i = 0; i < activeSpheres.Count; i++)
        {
            ExperimentSphere sphere = activeSpheres[i];
            if (sphere != null && sphere.Owner == this)
            {
                spheresToDestroy.Add(sphere);
            }
        }

        ExperimentSphere[] sceneSpheres = FindObjectsByType<ExperimentSphere>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < sceneSpheres.Length; i++)
        {
            ExperimentSphere sphere = sceneSpheres[i];
            if (sphere != null && sphere.Owner == this)
            {
                spheresToDestroy.Add(sphere);
            }
        }

        foreach (ExperimentSphere sphere in spheresToDestroy)
        {
            if (sphere == null)
            {
                continue;
            }

            if (Application.isPlaying)
            {
                Destroy(sphere.gameObject);
            }
            else
            {
                DestroyImmediate(sphere.gameObject);
            }
        }
    }

    private void StopZoneVisualMotions(bool resetToBase)
    {
        if (roundTemplate == null || roundTemplate.TargetZones == null)
        {
            return;
        }

        for (int i = 0; i < roundTemplate.TargetZones.Length; i++)
        {
            if (roundTemplate.TargetZones[i] != null)
            {
                roundTemplate.TargetZones[i].StopVisualMotion(resetToBase);
            }
        }
    }

    private IEnumerator StartZoneVisualSinksAfterCompletionDelay()
    {
        float delay = GetGuaranteedRingSinkStartDelay();
        if (delay > 0f)
        {
            // Realtime wait so the delay is reliable even if timeScale changes.
            yield return new WaitForSecondsRealtime(delay);
        }

        StartZoneVisualSinkMotions(0f);
        delayedRingSinkRoutine = null;
    }

    private void StartZoneVisualSinkMotions(float additionalDelaySeconds)
    {
        if (roundTemplate == null || roundTemplate.TargetZones == null)
        {
            return;
        }

        float delay = Mathf.Max(0f, additionalDelaySeconds);
        for (int i = 0; i < roundTemplate.TargetZones.Length; i++)
        {
            if (roundTemplate.TargetZones[i] != null)
            {
                roundTemplate.TargetZones[i].StartVisualSink(delay);
            }
        }
    }

    private float GetGuaranteedRingSinkStartDelay()
    {
        // User requirement: always wait at least 2 seconds after pool completion.
        return Mathf.Max(2f, ringVisualSinkDelaySeconds);
    }

    private bool AreTargetZonesReadyForScoring()
    {
        if (!requireRingVisualsReadyBeforeScoring || roundTemplate == null || roundTemplate.TargetZones == null)
        {
            return true;
        }

        for (int i = 0; i < roundTemplate.TargetZones.Length; i++)
        {
            PoolPartyTargetZone zone = roundTemplate.TargetZones[i];
            if (zone != null && !zone.IsReadyForScoring)
            {
                return false;
            }
        }

        return true;
    }

    private void ReturnSphereToPoolStart(PoolPartyTargetZone zone, ExperimentSphere sphere, PoolPartyRoundDefinition round)
    {
        if (sphere == null || round == null || !spheresReturningToStart.Add(sphere))
        {
            return;
        }

        int roundIndex = sphere.RoundIndex >= 0 ? sphere.RoundIndex : CurrentRoundIndex;
        Transform startPoint = GetEffectiveStartPoint(roundIndex, round);
        if (startPoint == null)
        {
            spheresReturningToStart.Remove(sphere);
            return;
        }

        float returnDuration = round.FlyDurationSeconds;
        float returnArcHeight = round.FlyArcHeight;
        ApplyPagodaRoundFlightOverride(ref returnDuration, ref returnArcHeight);
        ApplyRoundFlightOverrides(ref returnDuration, ref returnArcHeight);
        ApplyEarlyReturnFlightOverrides(ref returnDuration, ref returnArcHeight);
        StartCoroutine(ReturnSphereToPoolStartRoutine(sphere, startPoint, returnDuration, returnArcHeight));
    }

    private void ApplyEarlyReturnFlightOverrides(ref float flyDuration, ref float flyArcHeight)
    {
        if (!overrideEarlyReturnFlightSettings)
        {
            return;
        }

        flyDuration = Mathf.Max(0.01f, earlyReturnFlyDurationSeconds);
        flyArcHeight = earlyReturnFlyArcHeight;
    }

    private void StartEarlyReturnMonitorIfNeeded(int roundIndex)
    {
        StopEarlyReturnMonitor();

        if (!returnEarlyThrownSphereToStart
            || !requireRingVisualsReadyBeforeScoring
            || roundIndex != 0
            || roundTemplate == null)
        {
            return;
        }

        earlyReturnMonitorRoutine = StartCoroutine(EarlyReturnMonitorRoutine(roundTemplate));
    }

    private void StopEarlyReturnMonitor()
    {
        if (earlyReturnMonitorRoutine == null)
        {
            return;
        }

        StopCoroutine(earlyReturnMonitorRoutine);
        earlyReturnMonitorRoutine = null;
    }

    private IEnumerator EarlyReturnMonitorRoutine(PoolPartyRoundDefinition round)
    {
        WaitForSeconds wait = new WaitForSeconds(Mathf.Max(0.01f, earlyReturnMonitorIntervalSeconds));

        while ((State == MiniGameState.Spawning || State == MiniGameState.Active) && CurrentRoundIndex == 0)
        {
            if (AreTargetZonesReadyForScoring())
            {
                break;
            }

            ExperimentSphere sphere = GetCurrentRoundOwnedSphere();
            Transform homeAnchor = GetEffectiveStartPoint(0, round);
            if (sphere != null
                && homeAnchor != null
                && !sphere.IsHeld
                && !meaningfulThrowCommittedThisRound
                && !spheresReturningToStart.Contains(sphere))
            {
                bool shouldReturn = ShouldReturnSphereToPagodaHome(sphere, homeAnchor);
                if (shouldReturn)
                {
                    invalidEarlyRoundOneSpheres.Add(sphere);
                    ReturnSphereToPoolStart(null, sphere, round);
                }
            }

            yield return wait;
        }

        earlyReturnMonitorRoutine = null;
    }

    private ExperimentSphere GetCurrentRoundOwnedSphere()
    {
        IReadOnlyList<ExperimentSphere> spheres = ActiveSpheres;
        for (int i = 0; i < spheres.Count; i++)
        {
            ExperimentSphere sphere = spheres[i];
            if (sphere != null && sphere.Owner == this && sphere.RoundIndex == CurrentRoundIndex)
            {
                return sphere;
            }
        }

        ExperimentSphere[] sceneSpheres = FindObjectsByType<ExperimentSphere>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < sceneSpheres.Length; i++)
        {
            ExperimentSphere sphere = sceneSpheres[i];
            if (sphere != null && sphere.Owner == this && sphere.RoundIndex == CurrentRoundIndex)
            {
                return sphere;
            }
        }

        return null;
    }

    private bool HasSphereLeftHomeAreaForMeaningfulThrow(ExperimentSphere sphere, Transform homeAnchor)
    {
        Vector3 toSphere = sphere.transform.position - homeAnchor.position;
        float horizontalDistance = new Vector2(toSphere.x, toSphere.z).magnitude;
        return horizontalDistance >= meaningfulThrowDistanceFromHomeThreshold;
    }

    private bool ShouldReturnSphereToPagodaHome(ExperimentSphere sphere, Transform homeAnchor)
    {
        Vector3 toSphere = sphere.transform.position - homeAnchor.position;
        float horizontalDistance = new Vector2(toSphere.x, toSphere.z).magnitude;
        if (horizontalDistance > earlyReturnDistanceFromPagodaThreshold)
        {
            return true;
        }

        return sphere.transform.position.y < homeAnchor.position.y - earlyReturnBelowPagodaThreshold;
    }

    private IEnumerator ReturnSphereToPoolStartRoutine(
        ExperimentSphere sphere,
        Transform startPoint,
        float returnDuration,
        float returnArcHeight)
    {
        if (sphere == null || startPoint == null)
        {
            spheresReturningToStart.Remove(sphere);
            yield break;
        }

        ExperimentSphereMouseDrag mouseDrag = sphere.GetComponent<ExperimentSphereMouseDrag>();
        bool restoreMouseDrag = mouseDrag != null && mouseDrag.enabled;
        if (mouseDrag != null)
        {
            mouseDrag.enabled = false;
        }

        sphere.SetInteractionEnabled(false, false);
        yield return FlySphereToStartPoint(sphere, startPoint, returnDuration, returnArcHeight);

        if (sphere != null)
        {
            sphere.SetInteractionEnabled(true, false);
            sphere.SetReleasePhysicsOverride(overrideSphereReleasePhysics, releasedSphereIsKinematic, releasedSphereUsesGravity);
            ApplyMouseDragReleasePhysics(sphere);
        }

        if (mouseDrag != null)
        {
            mouseDrag.enabled = restoreMouseDrag;
        }

        spheresReturningToStart.Remove(sphere);
        invalidEarlyRoundOneSpheres.Remove(sphere);
    }

    private void HandleScoredSphereExit(PoolPartyTargetZone zone, ExperimentSphere sphere)
    {
        if (sphere == null)
        {
            return;
        }

        if (!letScoredSphereFallThroughTarget)
        {
            zone?.SnapSphere(sphere);
            return;
        }

        sphere.PrepareForScoredDrop(scoredSphereEnableGravity);

        // Prevent any additional snap interactions while the sphere is dropping.
        sphere.SetSnapSuppressed(true);

        // Disable local colliders so the sphere can pass through the ring once scored.
        Collider[] colliders = sphere.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
            {
                colliders[i].enabled = false;
            }
        }

        // If the sphere is still mouse-held on trigger entry, stop drag control immediately.
        ExperimentSphereMouseDrag mouseDrag = sphere.GetComponent<ExperimentSphereMouseDrag>();
        if (mouseDrag != null)
        {
            mouseDrag.enabled = false;
        }

        Rigidbody body = sphere.GetComponent<Rigidbody>();
        if (body != null)
        {
            // Keep the explicit setting here for immediate response this frame.
            body.isKinematic = scoredSphereForceNonKinematic ? false : body.isKinematic;
            body.useGravity = scoredSphereEnableGravity;
            body.WakeUp();
        }

        // Guard against late release callbacks (mouse/manus) re-applying kinematic
        // settings right after scoring.
        StartCoroutine(EnforceScoredDropPhysicsForFrames(sphere, 8));

        StartCoroutine(DespawnScoredSphereAfterDelay(sphere, scoredSphereDisappearDelaySeconds));
    }

    private IEnumerator EnforceScoredDropPhysicsForFrames(ExperimentSphere sphere, int frameCount)
    {
        int remaining = Mathf.Max(1, frameCount);
        while (remaining-- > 0)
        {
            if (sphere == null)
            {
                yield break;
            }

            Rigidbody body = sphere.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.isKinematic = false;
                body.useGravity = scoredSphereEnableGravity;
                body.WakeUp();
            }

            yield return null;
        }
    }

    private IEnumerator DespawnScoredSphereAfterDelay(ExperimentSphere sphere, float delaySeconds)
    {
        if (delaySeconds > 0f)
        {
            yield return new WaitForSeconds(delaySeconds);
        }

        if (sphere != null)
        {
            Destroy(sphere.gameObject);
        }
    }
}
