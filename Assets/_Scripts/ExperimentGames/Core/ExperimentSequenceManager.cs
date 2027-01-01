using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Manus.Haptics;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ExperimentSequenceManager : MonoBehaviour
{
    private enum OperatorControlState
    {
        Running,
        Paused,
        EmergencyStopped
    }

    public enum SequenceLaunchMode
    {
        FullSequence = 0,
        PagodaOnly = 1,
        PoolPartyOnly = 2,
        ColumnBalanceOnly = 3
    }

    [Serializable]
    private struct PrimaryPalette
    {
        [ColorUsage(true, true)] public Color colorA;
        [ColorUsage(true, true)] public Color colorB;
        [ColorUsage(true, true)] public Color colorC;
    }

    [SerializeField] private MiniGameController[] games;
    [SerializeField] private bool playOnStart = true;
    [SerializeField, HideInInspector] private float nextGameDelaySeconds = 2f;
    [Header("Shared UI")]
    [SerializeField] private TMP_Text roundWonText;
    [SerializeField] private TMP_Text gameWonText;
    [SerializeField] private TMP_FontAsset popupFontOverride;
    [SerializeField] private string roundWonMessage = "NEXT ROUND";
    [SerializeField] private string gameWonMessage = "TASK COMPLETE";
    [SerializeField, Min(0f)] private float taskCompleteHoldSeconds = 2.5f;
    [SerializeField, Min(0f)] private float sharedNextRoundDelaySeconds = 2f;
    [SerializeField] private Vector2 roundWonTextPositionOffset = new Vector2(0f, 0.15f);
    [SerializeField] private Vector2 gameWonTextPositionOffset = new Vector2(0f, 0.15f);
    [Header("Color Palettes")]
    [SerializeField] private bool overridePrimaryColors = true;
    [SerializeField] private bool useSeparateTargetPalette = true;
    [SerializeField] private PrimaryPalette spherePrimaryPalette = new PrimaryPalette
    {
        colorA = new Color(0.86f, 0.19f, 0.19f),
        colorB = new Color(0.21f, 0.71f, 0.31f),
        colorC = new Color(0.22f, 0.45f, 0.91f)
    };
    [SerializeField] private PrimaryPalette targetPrimaryPalette = new PrimaryPalette
    {
        colorA = new Color(0.86f, 0.19f, 0.19f),
        colorB = new Color(0.21f, 0.71f, 0.31f),
        colorC = new Color(0.22f, 0.45f, 0.91f)
    };
    [Header("Legacy Palette (backward compatibility)")]
    [SerializeField] private PrimaryPalette primaryPalette = new PrimaryPalette
    {
        colorA = new Color(0.86f, 0.19f, 0.19f),
        colorB = new Color(0.21f, 0.71f, 0.31f),
        colorC = new Color(0.22f, 0.45f, 0.91f)
    };
    [Header("Operator Control")]
    [SerializeField] private bool enableOperatorControls = true;
    [SerializeField] private KeyCode pauseToggleKey = KeyCode.P;
    [SerializeField] private KeyCode emergencyStopKey = KeyCode.Escape;
    [SerializeField] private Canvas operatorOverlayCanvas;
    [SerializeField] private TMP_FontAsset operatorOverlayFontOverride;
    [SerializeField, TextArea] private string pauseOverlayMessage = "Please wait";
    [SerializeField, TextArea] private string emergencyOverlayMessage = "Session paused.\nPlease stay still.";
    [SerializeField, Min(0.1f)] private float operatorSkipOverlayDurationSeconds = 1f;
    [SerializeField] private Color operatorOverlayBackgroundColor = new Color(0f, 0f, 0f, 0.84f);
    [SerializeField] private Color operatorOverlayTextColor = Color.white;
    [SerializeField] private bool enableDebugLogs = true;
    [SerializeField, HideInInspector] private bool palettesInitialized;

    private readonly List<RoundTelemetryRecord> telemetry = new List<RoundTelemetryRecord>();
    private readonly Dictionary<HandHaptics, bool> handHapticsEnabledStates = new Dictionary<HandHaptics, bool>();

    private static ExperimentSequenceManager current;
    private static FieldInfo handHapticsEnabledField;

    private Coroutine transitionRoutine;
    private Coroutine operatorSkipRoutine;
    private readonly List<int> activeGameOrder = new List<int>();
    private int activeGameIndex = -1;
    private int activeGameOrderPosition = -1;
    private float cachedTimeScale = 1f;
    private SequenceLaunchMode currentLaunchMode = SequenceLaunchMode.FullSequence;
    private OperatorControlState operatorControlState = OperatorControlState.Running;
    private bool externalHoldActive;
    private string externalHoldMessage = string.Empty;
    private bool operatorRuntimeApplied;
    private GameObject operatorOverlayRoot;
    private CanvasGroup operatorOverlayCanvasGroup;
    private Image operatorOverlayBackground;
    private TMP_Text operatorOverlayText;
    private bool sharedPopupPositionsCached;
    private Vector2 baseRoundWonTextAnchoredPosition;
    private Vector2 baseGameWonTextAnchoredPosition;
    private bool transientOperatorOverlayActive;
    private string transientOperatorOverlayMessage = string.Empty;

    public event Action SequenceCompleted;

    public int TotalScore { get; private set; }
    public IReadOnlyList<RoundTelemetryRecord> Telemetry => telemetry;
    public string CurrentGameId => GetCurrentGame()?.GameId ?? string.Empty;
    public bool CanOperatorSkipCurrentGame => operatorSkipRoutine == null && GetCurrentGame() != null;
    public static bool IsOperatorInputLocked => current != null && current.ShouldLockGameplay();
    public static bool IsEmergencyStopActive => current != null && current.operatorControlState == OperatorControlState.EmergencyStopped;

    private void Awake()
    {
        current = this;
        EnsurePaletteInitialization();
        ApplySharedPalette();
        ApplySharedUi();

        if (games == null)
        {
            return;
        }

        for (int i = 0; i < games.Length; i++)
        {
            if (games[i] == null)
            {
                continue;
            }

            games[i].RoundResolved += HandleRoundResolved;
            games[i].GameCompleted += HandleGameCompleted;
            games[i].DeactivateGame();
        }
    }

    private void Update()
    {
        if (!enableOperatorControls)
        {
            return;
        }

        if (Input.GetKeyDown(emergencyStopKey))
        {
            ToggleEmergencyStop();
            return;
        }

        if (Input.GetKeyDown(pauseToggleKey))
        {
            TogglePause();
        }
    }

    private void OnDestroy()
    {
        if (games == null)
        {
            if (operatorSkipRoutine != null)
            {
                StopCoroutine(operatorSkipRoutine);
                operatorSkipRoutine = null;
            }

            HideTransientParticipantOverlay();
            RestoreOperatorRuntimeStateIfNeeded();
            if (current == this)
            {
                current = null;
            }

            return;
        }

        for (int i = 0; i < games.Length; i++)
        {
            if (games[i] == null)
            {
                continue;
            }

            games[i].RoundResolved -= HandleRoundResolved;
            games[i].GameCompleted -= HandleGameCompleted;
        }

        if (operatorSkipRoutine != null)
        {
            StopCoroutine(operatorSkipRoutine);
            operatorSkipRoutine = null;
        }

        HideTransientParticipantOverlay();
        RestoreOperatorRuntimeStateIfNeeded();
        if (current == this)
        {
            current = null;
        }
    }

    private void Start()
    {
        ApplySharedUi();

        if (playOnStart)
        {
            BeginSequence();
        }
    }

    //private void OnValidate()
    //{
    //    EnsurePaletteInitialization();
    //    ApplySharedPalette();
    //    ApplySharedUi();
    //}

    [ContextMenu("Begin Sequence")]
    public void BeginSequence()
    {
        BeginSequence(SequenceLaunchMode.FullSequence);
    }

    public void BeginSequence(SequenceLaunchMode launchMode)
    {
        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }

        if (operatorSkipRoutine != null)
        {
            StopCoroutine(operatorSkipRoutine);
            operatorSkipRoutine = null;
        }

        HideTransientParticipantOverlay();

        if (games == null)
        {
            SequenceCompleted?.Invoke();
            return;
        }

        for (int i = 0; i < games.Length; i++)
        {
            if (games[i] != null)
            {
                games[i].DeactivateGame();
            }
        }

        ResetPoolPartyCarryoverState();
        telemetry.Clear();
        TotalScore = 0;
        activeGameIndex = -1;
        activeGameOrderPosition = -1;
        currentLaunchMode = launchMode;
        BuildActiveGameOrder(launchMode);
        ApplySharedPalette();
        ApplySharedUi();
        PrepareStandaloneLaunchState(launchMode);

        if (activeGameOrder.Count == 0)
        {
            Log($"Sequence launch mode '{currentLaunchMode}' has no configured game.");
            SequenceCompleted?.Invoke();
            return;
        }

        Log($"Sequence started in {currentLaunchMode} mode.");
        ActivateNextGame();
    }

    [ContextMenu("Abort Sequence")]
    public void AbortSequence()
    {
        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }

        if (operatorSkipRoutine != null)
        {
            StopCoroutine(operatorSkipRoutine);
            operatorSkipRoutine = null;
        }

        HideTransientParticipantOverlay();

        if (games != null)
        {
            for (int i = 0; i < games.Length; i++)
            {
                if (games[i] != null)
                {
                    games[i].DeactivateGame();
                }
            }
        }

        activeGameIndex = -1;
        activeGameOrderPosition = -1;
        activeGameOrder.Clear();
        currentLaunchMode = SequenceLaunchMode.FullSequence;
        ResetPoolPartyCarryoverState();
        Log("Sequence aborted.");
    }

    public void SetAutoStartEnabled(bool enabled)
    {
        playOnStart = enabled;
    }

    public bool TryStartOperatorSkipCurrentGame(out string gameId)
    {
        gameId = string.Empty;

        if (operatorSkipRoutine != null)
        {
            return false;
        }

        MiniGameController currentGame = GetCurrentGame();
        if (currentGame == null)
        {
            return false;
        }

        gameId = currentGame.GameId;
        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }

        operatorSkipRoutine = StartCoroutine(OperatorSkipCurrentGameRoutine(currentGame));
        Log($"Operator skip requested for '{gameId}'.");
        return true;
    }

    public void SetExternalHold(bool active, string message = null)
    {
        if (message != null)
        {
            externalHoldMessage = message;
        }
        else if (string.IsNullOrWhiteSpace(externalHoldMessage))
        {
            externalHoldMessage = pauseOverlayMessage;
        }

        if (externalHoldActive == active)
        {
            ApplyOperatorOverlayState();
            return;
        }

        bool wasLocked = ShouldLockGameplay();
        externalHoldActive = active;
        bool willBeLocked = ShouldLockGameplay();

        ApplyRuntimeLockTransition(wasLocked, willBeLocked);
        ApplyOperatorOverlayState();
        Log($"External hold {(active ? "enabled" : "disabled")}.");
    }

    private void HandleRoundResolved(MiniGameController game, RoundTelemetryRecord record)
    {
        telemetry.Add(record.Clone());
        TotalScore += Mathf.Max(0, record.pointsAwarded);
        Log($"Telemetry recorded for {record.gameId} round {record.roundIndex + 1}. Total score: {TotalScore}.");
        ApplyRoundResolvedUiMessage(game, record);
    }

    private void ApplyRoundResolvedUiMessage(MiniGameController game, RoundTelemetryRecord record)
    {
        string message = roundWonMessage;
        if (game is PoolPartyGameController && record != null && !record.primaryObjectiveAchieved)
        {
            message = "NEXT ROUND";
        }

        ApplySharedText(roundWonText, message);
    }

    private void HandleGameCompleted(MiniGameController game)
    {
        PassPagodaMiddleColorToPool(game);

        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
        }

        float delay = Mathf.Max(0f, taskCompleteHoldSeconds);
        if (game is PoolPartyGameController poolGame)
        {
            delay = Mathf.Max(delay, poolGame.GetCompletionTransitionDelayHint());
        }

        transitionRoutine = StartCoroutine(BeginNextGameAfterDelay(delay));
    }

    private IEnumerator BeginNextGameAfterDelay(float delaySeconds)
    {
        yield return new WaitForSeconds(Mathf.Max(0f, delaySeconds));
        ActivateNextGame();
    }

    private void ActivateNextGame(bool deactivateCurrentGame = true)
    {
        if (deactivateCurrentGame && activeGameIndex >= 0 && activeGameIndex < games.Length && games[activeGameIndex] != null)
        {
            games[activeGameIndex].DeactivateGame();
        }

        activeGameOrderPosition++;

        if (activeGameOrderPosition >= activeGameOrder.Count)
        {
            activeGameIndex = -1;
            Log($"Sequence complete. Final total score: {TotalScore}.");
            SequenceCompleted?.Invoke();
            return;
        }

        activeGameIndex = activeGameOrder[activeGameOrderPosition];
        if (games[activeGameIndex] != null)
        {
            Log($"Activating game {activeGameOrderPosition + 1}/{activeGameOrder.Count}: {games[activeGameIndex].GameId}.");
            games[activeGameIndex].ActivateGame();
        }
        else
        {
            ActivateNextGame();
        }
    }

    private void Log(string message)
    {
        if (!enableDebugLogs)
        {
            return;
        }

        Debug.Log($"[Sequence] {message}", this);
    }

    private void ApplySharedPalette()
    {
        EnsurePaletteInitialization();
        ExperimentSphereColorLibrary.ResetToDefaults();

        if (overridePrimaryColors)
        {
            ExperimentSphereColorLibrary.SetSpherePrimaryColors(
                spherePrimaryPalette.colorA,
                spherePrimaryPalette.colorB,
                spherePrimaryPalette.colorC);

            PrimaryPalette targetPalette = useSeparateTargetPalette ? targetPrimaryPalette : spherePrimaryPalette;
            ExperimentSphereColorLibrary.SetTargetPrimaryColors(
                targetPalette.colorA,
                targetPalette.colorB,
                targetPalette.colorC);
        }

        if (games == null)
        {
            return;
        }

        for (int i = 0; i < games.Length; i++)
        {
            if (games[i] != null)
            {
                games[i].ApplySharedPalette();
            }
        }

        // Scene-wide safety refresh so palette edits in Inspector always update
        // visual targets even if some references are stale or disabled.
        RefreshScenePaletteVisuals();
    }

    private void ApplySharedUi()
    {
        roundWonMessage = "NEXT ROUND";
        gameWonMessage = "TASK COMPLETE";
        ApplySharedText(roundWonText, roundWonMessage);
        ApplySharedText(gameWonText, gameWonMessage);
        ApplySharedPopupSettings();
    }

    private void ApplySharedText(TMP_Text target, string message)
    {
        if (target == null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(message))
        {
            target.text = message;
        }

        if (popupFontOverride != null && target.font != popupFontOverride)
        {
            target.font = popupFontOverride;
        }
    }

    private void ApplySharedPopupSettings()
    {
        ApplySharedNextRoundDelay();
        ApplySharedPopupTextPositions();
    }

    private void ApplySharedNextRoundDelay()
    {
        if (games == null)
        {
            return;
        }

        float delaySeconds = Mathf.Max(0f, sharedNextRoundDelaySeconds);
        for (int i = 0; i < games.Length; i++)
        {
            if (games[i] != null)
            {
                games[i].SetNextRoundDelaySeconds(delaySeconds);
            }
        }
    }

    private void ApplySharedPopupTextPositions()
    {
        CacheSharedPopupTextPositions();
        ApplyPopupTextOffset(roundWonText, baseRoundWonTextAnchoredPosition, roundWonTextPositionOffset);
        ApplyPopupTextOffset(gameWonText, baseGameWonTextAnchoredPosition, gameWonTextPositionOffset);
    }

    private void CacheSharedPopupTextPositions()
    {
        if (sharedPopupPositionsCached)
        {
            return;
        }

        baseRoundWonTextAnchoredPosition = roundWonText != null
            ? roundWonText.rectTransform.anchoredPosition
            : Vector2.zero;
        baseGameWonTextAnchoredPosition = gameWonText != null
            ? gameWonText.rectTransform.anchoredPosition
            : Vector2.zero;
        sharedPopupPositionsCached = true;
    }

    private static void ApplyPopupTextOffset(TMP_Text target, Vector2 baseAnchoredPosition, Vector2 offset)
    {
        if (target == null)
        {
            return;
        }

        RectTransform rectTransform = target.rectTransform;
        if (rectTransform == null)
        {
            return;
        }

        rectTransform.anchoredPosition = baseAnchoredPosition + offset;
    }
    private static void RefreshScenePaletteVisuals()
    {
        PagodaTargetSlot[] slots = FindObjectsByType<PagodaTargetSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null)
            {
                slots[i].RefreshVisuals();
            }
        }

        PoolPartyTargetZone[] zones = FindObjectsByType<PoolPartyTargetZone>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < zones.Length; i++)
        {
            if (zones[i] != null)
            {
                zones[i].RefreshVisuals();
            }
        }

        ExperimentSphere[] spheres = FindObjectsByType<ExperimentSphere>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < spheres.Length; i++)
        {
            if (spheres[i] != null)
            {
                spheres[i].SetColor(spheres[i].ColorId);
            }
        }
    }

    private void EnsurePaletteInitialization()
    {
        if (palettesInitialized)
        {
            return;
        }

        spherePrimaryPalette = primaryPalette;
        targetPrimaryPalette = primaryPalette;
        palettesInitialized = true;
    }

    private void BuildActiveGameOrder(SequenceLaunchMode launchMode)
    {
        activeGameOrder.Clear();

        if (games == null)
        {
            return;
        }

        if (launchMode == SequenceLaunchMode.FullSequence)
        {
            for (int i = 0; i < games.Length; i++)
            {
                if (games[i] != null)
                {
                    activeGameOrder.Add(i);
                }
            }

            return;
        }

        switch (launchMode)
        {
            case SequenceLaunchMode.PagodaOnly:
                AddFirstGameIndex<PagodaGameController>();
                break;
            case SequenceLaunchMode.PoolPartyOnly:
                AddFirstGameIndex<PoolPartyGameController>();
                break;
            case SequenceLaunchMode.ColumnBalanceOnly:
                AddFirstGameIndex<ColumnBalanceGameController>();
                break;
        }
    }

    private void AddFirstGameIndex<T>() where T : MiniGameController
    {
        if (FindGame<T>(out int index) != null)
        {
            activeGameOrder.Add(index);
        }
    }

    private T FindGame<T>(out int index) where T : MiniGameController
    {
        index = -1;

        if (games == null)
        {
            return null;
        }

        for (int i = 0; i < games.Length; i++)
        {
            if (games[i] is T typedGame)
            {
                index = i;
                return typedGame;
            }
        }

        return null;
    }

    private void PrepareStandaloneLaunchState(SequenceLaunchMode launchMode)
    {
        if (launchMode != SequenceLaunchMode.PoolPartyOnly)
        {
            return;
        }

        PoolPartyGameController poolGame = FindGame<PoolPartyGameController>(out _);
        if (poolGame == null)
        {
            return;
        }

        if (poolGame.PrepareStandalonePagodaCarryoverForTesting(out ExperimentSphereColor carryoverColor))
        {
            Log($"Pool Party Only launch prepared randomized pagoda carryover '{carryoverColor}'.");
            return;
        }

        Log("Pool Party Only launch could not resolve a pagoda carryover anchor.");
    }

    private void ResetPoolPartyCarryoverState()
    {
        PoolPartyGameController poolGame = FindGame<PoolPartyGameController>(out _);
        if (poolGame != null)
        {
            poolGame.ClearForcedFirstRoundCarryover();
        }
    }

    private IEnumerator OperatorSkipCurrentGameRoutine(MiniGameController currentGame)
    {
        ShowTransientParticipantOverlay(string.IsNullOrWhiteSpace(pauseOverlayMessage) ? "Please wait" : pauseOverlayMessage);

        bool prepared = PrepareCurrentGameForOperatorSkip(currentGame);
        if (!prepared)
        {
            HideTransientParticipantOverlay();
            operatorSkipRoutine = null;
            yield break;
        }

        yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, operatorSkipOverlayDurationSeconds));

        HideTransientParticipantOverlay();
        operatorSkipRoutine = null;
        ActivateNextGame(deactivateCurrentGame: false);
    }

    private bool PrepareCurrentGameForOperatorSkip(MiniGameController currentGame)
    {
        if (currentGame == null)
        {
            return false;
        }

        switch (currentGame)
        {
            case PagodaGameController pagodaGame:
                return PreparePagodaForOperatorSkip(pagodaGame);
            case PoolPartyGameController poolGame:
                return PreparePoolPartyForOperatorSkip(poolGame);
            case ColumnBalanceGameController columnGame:
                return PrepareColumnBalanceForOperatorSkip(columnGame);
            default:
                currentGame.DeactivateGame();
                Log($"Operator skip used fallback deactivation for '{currentGame.GameId}'.");
                return true;
        }
    }

    private bool PreparePagodaForOperatorSkip(PagodaGameController pagodaGame)
    {
        if (pagodaGame == null)
        {
            return false;
        }

        if (!pagodaGame.TryPrepareOperatorSkipCarryover(
                out ExperimentSphereColor persistentColor,
                out PagodaTargetSlot persistentSlot,
                out ExperimentSphere persistentSphere))
        {
            Log("Operator skip failed to prepare Pagoda carryover.");
            return false;
        }

        PoolPartyGameController poolGame = FindGame<PoolPartyGameController>(out _);
        if (poolGame != null)
        {
            poolGame.SetForcedFirstRoundColor(persistentColor);
            poolGame.SetForcedFirstRoundSphere(persistentSphere);
            if (persistentSlot != null)
            {
                poolGame.SetPersistentPagodaSlot(persistentSlot);
            }

            poolGame.SetExternalRingVisualStartDelay(0f);
        }

        pagodaGame.DeactivateGame();
        Log($"Operator skip completed Pagoda using persistent color '{persistentColor}'.");
        return true;
    }

    private bool PreparePoolPartyForOperatorSkip(PoolPartyGameController poolGame)
    {
        if (poolGame == null)
        {
            return false;
        }

        poolGame.PrepareForOperatorSkip();
        poolGame.DeactivateGame();
        Log("Operator skip completed Pool Party.");
        return true;
    }

    private bool PrepareColumnBalanceForOperatorSkip(ColumnBalanceGameController columnGame)
    {
        if (columnGame == null)
        {
            return false;
        }

        columnGame.PrepareForOperatorSkip();
        columnGame.DeactivateGame();
        Log("Operator skip completed Column Balance.");
        return true;
    }

    private void PassPagodaMiddleColorToPool(MiniGameController completedGame)
    {
        if (!(completedGame is PagodaGameController pagodaGame))
        {
            return;
        }

        if (!pagodaGame.TryGetLastMiddleSlotColor(out ExperimentSphereColor middleColor))
        {
            return;
        }

        pagodaGame.EnsurePersistentSlotVisualState();
        pagodaGame.TryGetPersistentMiddleSphere(out ExperimentSphere middleSphere);
        pagodaGame.TryGetPersistentSlotAfterCompletion(out PagodaTargetSlot middleSlot);

        if (games == null)
        {
            return;
        }

        for (int i = 0; i < games.Length; i++)
        {
            if (games[i] is PoolPartyGameController poolGame)
            {
                poolGame.SetForcedFirstRoundColor(middleColor);
                poolGame.SetForcedFirstRoundSphere(middleSphere);
                if (middleSlot != null)
                {
                    poolGame.SetPersistentPagodaSlot(middleSlot);
                }
                float sideFadeTotal = pagodaGame.GetExpectedSideFadeTotalSeconds();
                float ringVisualDelay = Mathf.Max(0f, sideFadeTotal - Mathf.Max(0f, taskCompleteHoldSeconds));
                poolGame.SetExternalRingVisualStartDelay(ringVisualDelay);
                Log($"Passed Pagoda middle color '{middleColor}' to PoolParty round 1. Reuse sphere: {middleSphere != null}.");
                return;
            }
        }
    }

    private void TogglePause()
    {
        if (operatorControlState == OperatorControlState.EmergencyStopped)
        {
            return;
        }

        SetOperatorControlState(
            operatorControlState == OperatorControlState.Paused
                ? OperatorControlState.Running
                : OperatorControlState.Paused);
    }

    private void ToggleEmergencyStop()
    {
        SetOperatorControlState(
            operatorControlState == OperatorControlState.EmergencyStopped
                ? OperatorControlState.Running
                : OperatorControlState.EmergencyStopped);
    }

    private void SetOperatorControlState(OperatorControlState newState)
    {
        if (operatorControlState == newState)
        {
            return;
        }

        bool wasLocked = ShouldLockGameplay();
        operatorControlState = newState;
        bool willBeLocked = ShouldLockGameplay();

        ApplyRuntimeLockTransition(wasLocked, willBeLocked);

        ApplyOperatorOverlayState();
        Log($"Operator control state changed to {operatorControlState}.");
    }

    private bool ShouldLockGameplay()
    {
        return operatorControlState != OperatorControlState.Running || externalHoldActive;
    }

    private void ApplyRuntimeLockTransition(bool wasLocked, bool willBeLocked)
    {
        if (!wasLocked && willBeLocked)
        {
            cachedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            ApplyHandHapticsState(false);
            Time.timeScale = 0f;
            AudioListener.pause = true;
            operatorRuntimeApplied = true;
            return;
        }

        if (wasLocked && !willBeLocked)
        {
            RestoreOperatorRuntimeStateIfNeeded();
        }
    }

    private void RestoreOperatorRuntimeStateIfNeeded()
    {
        if (!operatorRuntimeApplied)
        {
            if (operatorOverlayRoot != null)
            {
                operatorOverlayRoot.SetActive(false);
            }

            return;
        }

        Time.timeScale = cachedTimeScale > 0f ? cachedTimeScale : 1f;
        AudioListener.pause = false;
        ApplyHandHapticsState(true);
        operatorRuntimeApplied = false;
        operatorControlState = OperatorControlState.Running;

        if (operatorOverlayRoot != null)
        {
            operatorOverlayRoot.SetActive(false);
        }
    }

    private void ApplyHandHapticsState(bool restore)
    {
        if (!restore)
        {
            handHapticsEnabledStates.Clear();
            HandHaptics[] hands = FindObjectsByType<HandHaptics>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < hands.Length; i++)
            {
                HandHaptics hand = hands[i];
                if (hand == null)
                {
                    continue;
                }

                handHapticsEnabledStates[hand] = ReadHandHapticsEnabled(hand);
                hand.UpdateHapticsEnabled(false);
            }

            return;
        }

        foreach (KeyValuePair<HandHaptics, bool> pair in handHapticsEnabledStates)
        {
            if (pair.Key == null)
            {
                continue;
            }

            pair.Key.UpdateHapticsEnabled(pair.Value);
        }

        handHapticsEnabledStates.Clear();
    }

    private static bool ReadHandHapticsEnabled(HandHaptics hand)
    {
        if (hand == null)
        {
            return false;
        }

        if (handHapticsEnabledField == null)
        {
            handHapticsEnabledField = typeof(HandHaptics).GetField("m_HapticsEnabled", BindingFlags.Instance | BindingFlags.NonPublic);
        }

        if (handHapticsEnabledField != null && handHapticsEnabledField.GetValue(hand) is bool enabled)
        {
            return enabled;
        }

        return true;
    }

    private void ApplyOperatorOverlayState()
    {
        if (!ShouldLockGameplay() && !transientOperatorOverlayActive)
        {
            if (operatorOverlayRoot != null)
            {
                operatorOverlayRoot.SetActive(false);
            }

            return;
        }

        EnsureOperatorOverlay();
        if (operatorOverlayRoot == null || operatorOverlayText == null)
        {
            return;
        }

        operatorOverlayRoot.SetActive(true);
        if (operatorOverlayCanvasGroup != null)
        {
            operatorOverlayCanvasGroup.alpha = 1f;
            operatorOverlayCanvasGroup.interactable = false;
            operatorOverlayCanvasGroup.blocksRaycasts = false;
        }

        if (!ShouldLockGameplay())
        {
            operatorOverlayText.text = string.IsNullOrWhiteSpace(transientOperatorOverlayMessage)
                ? pauseOverlayMessage
                : transientOperatorOverlayMessage;
        }
        else if (operatorControlState == OperatorControlState.EmergencyStopped)
        {
            operatorOverlayText.text = emergencyOverlayMessage;
        }
        else if (externalHoldActive)
        {
            operatorOverlayText.text = string.IsNullOrWhiteSpace(externalHoldMessage) ? pauseOverlayMessage : externalHoldMessage;
        }
        else
        {
            operatorOverlayText.text = pauseOverlayMessage;
        }

        if (operatorOverlayBackground != null)
        {
            Color backgroundColor = operatorOverlayBackgroundColor;
            if (operatorControlState == OperatorControlState.EmergencyStopped)
            {
                backgroundColor.a = Mathf.Clamp01(Mathf.Max(backgroundColor.a, 0.92f));
            }

            operatorOverlayBackground.color = backgroundColor;
        }
    }

    private void ShowTransientParticipantOverlay(string message)
    {
        transientOperatorOverlayMessage = message;
        transientOperatorOverlayActive = true;
        ApplyOperatorOverlayState();
    }

    private void HideTransientParticipantOverlay()
    {
        transientOperatorOverlayActive = false;
        transientOperatorOverlayMessage = string.Empty;
        ApplyOperatorOverlayState();
    }

    private void EnsureOperatorOverlay()
    {
        if (operatorOverlayRoot != null)
        {
            return;
        }

        Canvas targetCanvas = ResolveOperatorOverlayCanvas();
        if (targetCanvas == null)
        {
            return;
        }

        RectTransform parentRect = targetCanvas.GetComponent<RectTransform>();
        if (parentRect == null)
        {
            return;
        }

        operatorOverlayRoot = new GameObject("OperatorStatusOverlay", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        operatorOverlayRoot.layer = targetCanvas.gameObject.layer;
        operatorOverlayRoot.transform.SetParent(targetCanvas.transform, false);

        RectTransform overlayRect = operatorOverlayRoot.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;
        overlayRect.localScale = Vector3.one;

        operatorOverlayCanvasGroup = operatorOverlayRoot.GetComponent<CanvasGroup>();
        operatorOverlayBackground = operatorOverlayRoot.GetComponent<Image>();
        operatorOverlayBackground.color = operatorOverlayBackgroundColor;
        operatorOverlayBackground.raycastTarget = false;

        GameObject textObject = new GameObject("OperatorStatusText", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.layer = targetCanvas.gameObject.layer;
        textObject.transform.SetParent(operatorOverlayRoot.transform, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0.1f, 0.3f);
        textRect.anchorMax = new Vector2(0.9f, 0.7f);
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        textRect.localScale = Vector3.one;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSize = 0.7f;
        text.fontSizeMin = 0.1f;
        text.fontSizeMax = 72f;
        text.color = operatorOverlayTextColor;
        text.raycastTarget = false;
        text.text = pauseOverlayMessage;
        text.font = operatorOverlayFontOverride != null
            ? operatorOverlayFontOverride
            : popupFontOverride != null
                ? popupFontOverride
                : roundWonText != null
                    ? roundWonText.font
                    : gameWonText != null
                        ? gameWonText.font
                        : text.font;

        operatorOverlayText = text;
        operatorOverlayRoot.SetActive(false);
    }

    private Canvas ResolveOperatorOverlayCanvas()
    {
        if (operatorOverlayCanvas != null)
        {
            return operatorOverlayCanvas;
        }

        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < canvases.Length; i++)
        {
            if (canvases[i] != null && canvases[i].renderMode == RenderMode.WorldSpace)
            {
                operatorOverlayCanvas = canvases[i];
                return operatorOverlayCanvas;
            }
        }

        if (canvases.Length > 0)
        {
            operatorOverlayCanvas = canvases[0];
        }

        return operatorOverlayCanvas;
    }

    private MiniGameController GetCurrentGame()
    {
        if (games == null || activeGameIndex < 0 || activeGameIndex >= games.Length)
        {
            return null;
        }

        return games[activeGameIndex];
    }
}



