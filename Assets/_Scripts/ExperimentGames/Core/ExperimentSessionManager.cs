using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Manus.Interaction;
using Manus.Skeletons;
using UnityEngine;
using UnityEngine.SceneManagement;

    [DefaultExecutionOrder(-10000)]
    public class ExperimentSessionManager : MonoBehaviour
    {
        private const string LogPrefix = "[SessionManager]";
        private const string MainSceneName = "MainScene";

    private enum SessionType
    {
        Participant = 0,
        PilotTest = 1,
        ReplacementRetest = 2
    }

    [Serializable]
    private sealed class CounterbalanceState
    {
        public int nextParticipantSlot = 0;
    }

    [Serializable]
    private sealed class SessionLogStore
    {
        public List<SessionRecord> records = new List<SessionRecord>();
    }

    [Serializable]
    private sealed class BlockLogStore
    {
        public List<BlockRecord> records = new List<BlockRecord>();
    }

    [Serializable]
    private sealed class SessionRecord
    {
        public string recordId;
        public string sessionId;
        public string sessionType;
        public string assignedOrder;
        public int counterbalanceSlot;
        public bool advancedCounterbalance;
        public string replacementForSessionId;
        public string status;
        public string startedAtUtc;
        public string endedAtUtc;
        public int totalScore;
        public int telemetryCount;
        public int configuredBlockCount;
        public int completedBlockCount;
        public int delayAMilliseconds;
        public int delayBMilliseconds;
        public int delayCMilliseconds;
        public string sceneName;
        public string appVersion;
        public string notes;
    }

    [Serializable]
    private sealed class BlockRecord
    {
        public string recordId;
        public string sessionRecordId;
        public string sessionId;
        public int blockIndex;
        public int attemptIndex;
        public string conditionCode;
        public int delayMilliseconds;
        public string status;
        public string startedAtUtc;
        public string endedAtUtc;
        public int totalScore;
        public int telemetryCount;
        public string sceneName;
        public string notes;
    }

    private static readonly string[] OrderCodes = { "ABC", "ACB", "BAC", "BCA", "CAB", "CBA" };
    private static readonly string[] ConditionCodes = { "A", "B", "C" };
    private static readonly string[] PilotLaunchModeLabels = { "Full Sequence", "Pagoda Only", "Pool Party Only", "Column Balance Only" };
    private static ExperimentSessionManager instance;

    private SessionType sessionType = SessionType.Participant;
    private CounterbalanceState counterbalanceState;
    private SessionLogStore logStore;
    private BlockLogStore blockLogStore;
    private ExperimentSequenceManager sequenceManager;
    private SessionRecord activeRecord;
    private BlockRecord activeBlockRecord;
    private string sessionIdInput = string.Empty;
    private string replacementForSessionIdInput = string.Empty;
    private string notesInput = string.Empty;
    private string statusMessage = string.Empty;
    private string persistenceWarningMessage = string.Empty;
    private string mediumDelayInput = "300";
    private string highDelayInput = "600";
    private bool pilotSingleBlockOnly;
    private bool panelVisible = true;
    private bool sessionRunning;
    private bool awaitingNextBlock;
    private bool awaitingFinalization;
    private bool pendingBlockLaunch;
    private int selectedManualOrderIndex;
    private int selectedPilotConditionIndex;
    private int currentBlockIndex;
    private Vector2 panelScroll;
    private GUIStyle wrappedBoxStyle;
    private bool hasPrintedLogPaths;
    private Coroutine pendingSequenceRoutine;
    private ExperimentSequenceManager.SequenceLaunchMode pilotLaunchMode = ExperimentSequenceManager.SequenceLaunchMode.FullSequence;
    private ExperimentSequenceManager.SequenceLaunchMode currentBlockLaunchMode = ExperimentSequenceManager.SequenceLaunchMode.FullSequence;
    private readonly Dictionary<int, int> blockAttemptCounts = new Dictionary<int, int>();

    private const string ParticipantWaitMessage = "Please wait";
    private const KeyCode OperatorPanelToggleKey = KeyCode.F1;
    private const KeyCode OperatorSkipCurrentGameKey = KeyCode.F8;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null)
        {
            return;
        }

        GameObject managerObject = new GameObject(nameof(ExperimentSessionManager));
        instance = managerObject.AddComponent<ExperimentSessionManager>();
        DontDestroyOnLoad(managerObject);
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        LoadPersistentState();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void Start()
    {
        ResolveSequenceManager();
        PrintLogPathsIfNeeded();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        UnsubscribeSequenceManager();
    }

    private void OnApplicationQuit()
    {
        if (activeBlockRecord != null)
        {
            FinalizeActiveBlock("AppClosed");
        }

        if (activeRecord != null && string.IsNullOrWhiteSpace(activeRecord.endedAtUtc))
        {
            activeRecord.status = "AppClosed";
            activeRecord.endedAtUtc = DateTime.UtcNow.ToString("o");
            RecalculateActiveSessionAggregate();
            SavePersistentState();
        }
    }

    private void Update()
    {
        if (sequenceManager == null)
        {
            return;
        }

        if (sessionRunning && Input.GetKeyDown(OperatorPanelToggleKey))
        {
            panelVisible = !panelVisible;
            ApplyParticipantHoldState();
            return;
        }

        if (sessionRunning && activeBlockRecord != null && Input.GetKeyDown(OperatorSkipCurrentGameKey))
        {
            RequestOperatorSkipCurrentGame(closeOperatorPanelFirst: true);
        }
    }

    private void OnGUI()
    {
        if (sequenceManager == null)
        {
            return;
        }

        if (sessionRunning && !panelVisible)
        {
            GUI.Box(new Rect(12f, 12f, 170f, 28f), "F1 Operator Panel");
            return;
        }

        if (!panelVisible)
        {
            return;
        }

        EnsureGuiStyles();
        float panelWidth = Mathf.Min(640f, Mathf.Max(500f, Screen.width * 0.38f));
        float panelHeight = Mathf.Min(780f, Screen.height - 32f);
        GUILayout.BeginArea(new Rect(16f, 16f, panelWidth, panelHeight), GUI.skin.window);
        panelScroll = GUILayout.BeginScrollView(panelScroll, false, true);

        GUILayout.Label("Operator Session Panel", GUI.skin.label);
        GUILayout.Space(6f);

        if (!string.IsNullOrWhiteSpace(statusMessage))
        {
            GUILayout.Label(statusMessage, GUI.skin.box);
            GUILayout.Space(6f);
        }

        if (!string.IsNullOrWhiteSpace(persistenceWarningMessage))
        {
            GUILayout.Label(persistenceWarningMessage, wrappedBoxStyle);
            GUILayout.Space(6f);
        }

        DrawSessionTypeSection();
        GUILayout.Space(6f);
        DrawAssignmentSection();
        GUILayout.Space(6f);
        DrawDelaySection();
        GUILayout.Space(6f);
        DrawLoggingSection();
        GUILayout.Space(8f);
        DrawControlSection();

        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void DrawSessionTypeSection()
    {
        GUILayout.Label("Session Type");
        SessionType newType = (SessionType)GUILayout.Toolbar((int)sessionType, new[] { "Participant", "Pilot/Test", "Replacement" });
        if (newType != sessionType)
        {
            sessionType = newType;
            if (sessionType == SessionType.PilotTest && string.IsNullOrWhiteSpace(sessionIdInput))
            {
                sessionIdInput = GeneratePilotSessionId();
            }
        }

        GUILayout.Space(4f);
        GUILayout.Label(sessionType == SessionType.Participant ? "Participant ID" : "Session ID");
        sessionIdInput = GUILayout.TextField(sessionIdInput ?? string.Empty);

        if (sessionType == SessionType.PilotTest)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Pilot/Test sessions do not advance the participant counterbalance.", wrappedBoxStyle);
            if (GUILayout.Button("New Test ID", GUILayout.Width(110f)))
            {
                sessionIdInput = GeneratePilotSessionId();
            }
            GUILayout.EndHorizontal();
        }

        if (sessionType == SessionType.ReplacementRetest)
        {
            GUILayout.Label("Replacement For Session ID");
            replacementForSessionIdInput = GUILayout.TextField(replacementForSessionIdInput ?? string.Empty);
        }
    }

    private void DrawAssignmentSection()
    {
        GUILayout.Label("Assignment");
        string nextParticipantOrder = GetOrderForSlot(counterbalanceState.nextParticipantSlot);
        GUILayout.Label($"Next Participant Slot: {counterbalanceState.nextParticipantSlot + 1}");

        if (sessionType == SessionType.Participant)
        {
            GUILayout.Label($"Auto Assigned Order: {nextParticipantOrder}", GUI.skin.box);
            selectedManualOrderIndex = Array.IndexOf(OrderCodes, nextParticipantOrder);
            if (selectedManualOrderIndex < 0)
            {
                selectedManualOrderIndex = 0;
            }
        }
        else
        {
            GUILayout.Label("Manual Order");
            selectedManualOrderIndex = GUILayout.SelectionGrid(selectedManualOrderIndex, OrderCodes, 3);
        }

        GUILayout.Label($"Selected Order: {ResolveAssignedOrder()}");
    }

    private void DrawDelaySection()
    {
        GUILayout.Label("Delay Profiles");
        GUILayout.BeginVertical(GUI.skin.box);
        GUILayout.Label("A = 0 ms");

        GUILayout.BeginHorizontal();
        GUILayout.Label("B =", GUILayout.Width(22f));
        mediumDelayInput = GUILayout.TextField(mediumDelayInput ?? "300", GUILayout.Width(90f));
        GUILayout.Label("ms");
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        GUILayout.Label("C =", GUILayout.Width(22f));
        highDelayInput = GUILayout.TextField(highDelayInput ?? "600", GUILayout.Width(90f));
        GUILayout.Label("ms");
        GUILayout.EndHorizontal();

        if (sessionType == SessionType.PilotTest)
        {
            GUILayout.Space(6f);
            pilotSingleBlockOnly = GUILayout.Toggle(pilotSingleBlockOnly, "Single Block Only");
            if (pilotSingleBlockOnly)
            {
                GUILayout.Label("Pilot/Test Condition");
                selectedPilotConditionIndex = GUILayout.SelectionGrid(selectedPilotConditionIndex, ConditionCodes, 3);
            }

            GUILayout.Space(6f);
            GUILayout.Label("Pilot/Test Launch Mode");
            pilotLaunchMode = (ExperimentSequenceManager.SequenceLaunchMode)GUILayout.SelectionGrid(
                (int)pilotLaunchMode,
                PilotLaunchModeLabels,
                2);
        }

        GUILayout.EndVertical();

        if (activeRecord != null)
        {
            string conditionCode = ResolveConditionCodeForDisplay();
            GUILayout.Label(
                $"Current Block: {Mathf.Min(GetConfiguredBlockCount(), currentBlockIndex + 1)}/{GetConfiguredBlockCount()} | " +
                $"Condition: {conditionCode} | Delay: {GetDelayMillisecondsForCondition(conditionCode)} ms",
                wrappedBoxStyle);
        }
    }

    private void DrawLoggingSection()
    {
        GUILayout.Label("Logging");
        GUILayout.Label($"Log Directory:\n{RootDirectory}", wrappedBoxStyle);
        GUILayout.Label("Notes");
        notesInput = GUILayout.TextArea(notesInput ?? string.Empty, GUILayout.MinHeight(90f));
    }

    private void DrawControlSection()
    {
        if (activeRecord == null && !sessionRunning && !awaitingNextBlock && !awaitingFinalization)
        {
            if (GUILayout.Button("Start Session", GUILayout.Height(32f)))
            {
                StartSession();
            }

            return;
        }

        if (sessionRunning && activeBlockRecord != null)
        {
            GUILayout.Label(
                $"Running: {activeRecord.sessionId} | Block {currentBlockIndex + 1}/{GetConfiguredBlockCount()} | " +
                $"Condition {activeBlockRecord.conditionCode} ({activeBlockRecord.delayMilliseconds} ms)",
                GUI.skin.box);
            if (!string.IsNullOrWhiteSpace(sequenceManager.CurrentGameId))
            {
                GUILayout.Label($"Current Game: {sequenceManager.CurrentGameId}", wrappedBoxStyle);
            }

            if (GUILayout.Button("Skip Current Game (F8)", GUILayout.Height(30f)))
            {
                RequestOperatorSkipCurrentGame(closeOperatorPanelFirst: true);
            }

            if (GUILayout.Button("Resume Session", GUILayout.Height(30f)))
            {
                panelVisible = false;
                ApplyParticipantHoldState();
            }

            if (GUILayout.Button("Abort Session", GUILayout.Height(30f)))
            {
                AbortActiveSession();
            }

            return;
        }

        if (awaitingNextBlock && activeRecord != null)
        {
            GUILayout.Label(
                $"Block {currentBlockIndex + 1}/{GetConfiguredBlockCount()} complete. Current accepted score: {activeRecord.totalScore} | " +
                $"Accepted telemetry: {activeRecord.telemetryCount}",
                GUI.skin.box);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Start Next Block", GUILayout.Height(34f)))
            {
                currentBlockIndex++;
                LaunchCurrentBlock(reloadScene: true);
            }

            if (GUILayout.Button("Repeat Block", GUILayout.Height(34f)))
            {
                LaunchCurrentBlock(reloadScene: true);
            }

            GUILayout.EndHorizontal();

            if (GUILayout.Button("Abort Session", GUILayout.Height(30f)))
            {
                AbortActiveSession();
            }

            return;
        }

        if (awaitingFinalization && activeRecord != null)
        {
            GUILayout.Label(
                $"All configured blocks finished. Total Score: {activeRecord.totalScore} | Accepted telemetry: {activeRecord.telemetryCount}",
                GUI.skin.box);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Mark Complete", GUILayout.Height(34f)))
            {
                FinalizeActiveSession("Completed");
            }

            if (GUILayout.Button("Mark Invalid", GUILayout.Height(34f)))
            {
                FinalizeActiveSession("Invalid");
            }

            GUILayout.EndHorizontal();

            if (GUILayout.Button("Repeat Last Block", GUILayout.Height(30f)))
            {
                LaunchCurrentBlock(reloadScene: true);
            }
        }
    }

    private void HandleSceneLoaded(Scene _, LoadSceneMode __)
    {
        ResolveSequenceManager();
    }

    private void EnsureGuiStyles()
    {
        if (wrappedBoxStyle == null)
        {
            wrappedBoxStyle = new GUIStyle(GUI.skin.box)
            {
                wordWrap = true,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(6, 6, 6, 6)
            };
        }
    }

    private void ResolveSequenceManager()
    {
        UnsubscribeSequenceManager();
        sequenceManager = FindAnyObjectByType<ExperimentSequenceManager>(FindObjectsInactive.Include);
        if (sequenceManager == null)
        {
            return;
        }

        sequenceManager.SetAutoStartEnabled(false);
        sequenceManager.SequenceCompleted += HandleSequenceCompleted;
        ApplyParticipantHoldState();
        PrintLogPathsIfNeeded();

        if (pendingBlockLaunch)
        {
            QueueSequenceStart();
        }
    }

    private void UnsubscribeSequenceManager()
    {
        if (sequenceManager == null)
        {
            return;
        }

        sequenceManager.SequenceCompleted -= HandleSequenceCompleted;
        sequenceManager = null;
    }

    private void HandleSequenceCompleted()
    {
        if (activeRecord == null || activeBlockRecord == null)
        {
            return;
        }

        FinalizeActiveBlock("Completed");
        RecalculateActiveSessionAggregate();
        SavePersistentState();

        sessionRunning = false;
        panelVisible = true;

        if (currentBlockIndex >= GetConfiguredBlockCount() - 1)
        {
            awaitingNextBlock = false;
            awaitingFinalization = true;
            statusMessage = $"All blocks finished for {activeRecord.sessionId}. Mark the session as complete or invalid.";
        }
        else
        {
            awaitingNextBlock = true;
            awaitingFinalization = false;
            string nextCondition = ResolveConditionCodeForBlock(currentBlockIndex + 1);
            statusMessage =
                $"Block {currentBlockIndex + 1}/{GetConfiguredBlockCount()} finished. " +
                $"Next block: {currentBlockIndex + 2}/{GetConfiguredBlockCount()} ({nextCondition}, {GetDelayMillisecondsForCondition(nextCondition)} ms).";
        }

        ApplyParticipantHoldState();
    }

    private void StartSession()
    {
        string resolvedSessionId = ResolveSessionIdForStart();
        if (string.IsNullOrWhiteSpace(resolvedSessionId))
        {
            statusMessage = "Enter a session ID before starting.";
            return;
        }

        int delayA = 0;
        int delayB = ParseDelayMilliseconds(ref mediumDelayInput, 300);
        int delayC = ParseDelayMilliseconds(ref highDelayInput, 600);
        string assignedOrder = ResolveAssignedOrder();
        int counterbalanceSlot = -1;
        bool advancedCounterbalance = false;

        if (sessionType == SessionType.Participant)
        {
            counterbalanceSlot = counterbalanceState.nextParticipantSlot + 1;
            counterbalanceState.nextParticipantSlot++;
            advancedCounterbalance = true;
        }

        activeRecord = new SessionRecord
        {
            recordId = Guid.NewGuid().ToString("N"),
            sessionId = resolvedSessionId.Trim(),
            sessionType = sessionType.ToString(),
            assignedOrder = assignedOrder,
            counterbalanceSlot = counterbalanceSlot,
            advancedCounterbalance = advancedCounterbalance,
            replacementForSessionId = sessionType == SessionType.ReplacementRetest ? replacementForSessionIdInput.Trim() : string.Empty,
            status = "Running",
            startedAtUtc = DateTime.UtcNow.ToString("o"),
            endedAtUtc = string.Empty,
            totalScore = 0,
            telemetryCount = 0,
            configuredBlockCount = GetConfiguredBlockCount(),
            completedBlockCount = 0,
            delayAMilliseconds = delayA,
            delayBMilliseconds = delayB,
            delayCMilliseconds = delayC,
            sceneName = MainSceneName,
            appVersion = Application.version,
            notes = notesInput ?? string.Empty
        };

        logStore.records.Add(activeRecord);
        blockAttemptCounts.Clear();
        currentBlockIndex = 0;
        awaitingNextBlock = false;
        SavePersistentState();
        LaunchCurrentBlock(reloadScene: true);
    }

    private void AbortActiveSession()
    {
        if (activeRecord == null)
        {
            return;
        }

        if (sequenceManager != null)
        {
            sequenceManager.AbortSequence();
        }

        if (activeBlockRecord != null)
        {
            FinalizeActiveBlock("Aborted");
        }

        FinalizeActiveSession("Aborted");
    }

    private void FinalizeActiveSession(string finalStatus)
    {
        if (activeRecord == null)
        {
            return;
        }

        if (pendingSequenceRoutine != null)
        {
            StopCoroutine(pendingSequenceRoutine);
            pendingSequenceRoutine = null;
        }

        pendingBlockLaunch = false;
        ExperimentInteractionLatencyManager.ClearDelay();
        RecalculateActiveSessionAggregate();
        activeRecord.status = finalStatus;
        activeRecord.endedAtUtc = DateTime.UtcNow.ToString("o");
        activeRecord.notes = notesInput ?? string.Empty;
        activeRecord.replacementForSessionId = sessionType == SessionType.ReplacementRetest
            ? replacementForSessionIdInput.Trim()
            : activeRecord.replacementForSessionId;
        activeRecord.totalScore = sequenceManager != null ? sequenceManager.TotalScore : activeRecord.totalScore;
        activeRecord.telemetryCount = sequenceManager != null && sequenceManager.Telemetry != null
            ? sequenceManager.Telemetry.Count
            : activeRecord.telemetryCount;

        SavePersistentState();

        statusMessage = $"Session '{activeRecord.sessionId}' saved as {finalStatus}.";
        activeRecord = null;
        activeBlockRecord = null;
        sessionRunning = false;
        awaitingNextBlock = false;
        awaitingFinalization = false;
        panelVisible = true;
        notesInput = string.Empty;
        replacementForSessionIdInput = string.Empty;
        blockAttemptCounts.Clear();
        currentBlockIndex = 0;

        ApplyParticipantHoldState();
    }

    private void ApplyParticipantHoldState()
    {
        if (sequenceManager == null)
        {
            return;
        }

        sequenceManager.SetExternalHold(panelVisible, ParticipantWaitMessage);
    }

    private void RequestOperatorSkipCurrentGame(bool closeOperatorPanelFirst)
    {
        if (!sessionRunning || activeBlockRecord == null || sequenceManager == null)
        {
            statusMessage = "Skip is only available while a block is running.";
            return;
        }

        bool panelWasVisible = panelVisible;
        if (closeOperatorPanelFirst && panelVisible)
        {
            panelVisible = false;
            ApplyParticipantHoldState();
        }

        if (!sequenceManager.TryStartOperatorSkipCurrentGame(out string gameId))
        {
            if (closeOperatorPanelFirst && panelWasVisible)
            {
                panelVisible = true;
                ApplyParticipantHoldState();
            }

            statusMessage = "Skip is not available right now.";
            return;
        }

        string resolvedGameId = string.IsNullOrWhiteSpace(gameId) ? "UnknownGame" : gameId;
        string note = $"{DateTime.UtcNow:o} Operator skip requested for {resolvedGameId}.";
        AppendOperatorNote(note);
        statusMessage = $"Operator skip requested for {resolvedGameId}.";
        SavePersistentState();
    }

    private void LaunchCurrentBlock(bool reloadScene)
    {
        if (activeRecord == null)
        {
            return;
        }

        string conditionCode = ResolveConditionCodeForBlock(currentBlockIndex);
        int delayMilliseconds = GetDelayMillisecondsForCondition(conditionCode);
        int attemptIndex = RegisterBlockAttempt(currentBlockIndex);
        currentBlockLaunchMode = ResolveLaunchModeForCurrentBlock();

        activeBlockRecord = new BlockRecord
        {
            recordId = Guid.NewGuid().ToString("N"),
            sessionRecordId = activeRecord.recordId,
            sessionId = activeRecord.sessionId,
            blockIndex = currentBlockIndex,
            attemptIndex = attemptIndex,
            conditionCode = conditionCode,
            delayMilliseconds = delayMilliseconds,
            status = "Running",
            startedAtUtc = DateTime.UtcNow.ToString("o"),
            endedAtUtc = string.Empty,
            totalScore = 0,
            telemetryCount = 0,
            sceneName = MainSceneName,
            notes = notesInput ?? string.Empty
        };

        if (blockLogStore.records == null)
        {
            blockLogStore.records = new List<BlockRecord>();
        }

        blockLogStore.records.Add(activeBlockRecord);
        sessionRunning = true;
        panelVisible = false;
        awaitingNextBlock = false;
        awaitingFinalization = false;
        pendingBlockLaunch = true;
        statusMessage =
            $"Launching block {currentBlockIndex + 1}/{GetConfiguredBlockCount()} " +
            $"for {activeRecord.sessionId}: condition {conditionCode} ({delayMilliseconds} ms), attempt {attemptIndex}, " +
            $"mode {GetLaunchModeLabel(currentBlockLaunchMode)}.";

        ExperimentInteractionLatencyManager.ConfigureDelay(delayMilliseconds, conditionCode);
        SavePersistentState();
        ApplyParticipantHoldState();

        if (reloadScene)
        {
            SceneManager.LoadScene(MainSceneName);
            return;
        }

        QueueSequenceStart();
    }

    private void QueueSequenceStart()
    {
        if (!pendingBlockLaunch || sequenceManager == null)
        {
            return;
        }

        if (pendingSequenceRoutine != null)
        {
            StopCoroutine(pendingSequenceRoutine);
        }

        pendingSequenceRoutine = StartCoroutine(BeginSequenceNextFrame());
    }

    private IEnumerator BeginSequenceNextFrame()
    {
        yield return null;
        pendingSequenceRoutine = null;

        if (!pendingBlockLaunch || sequenceManager == null)
        {
            yield break;
        }

        pendingBlockLaunch = false;
        ApplyParticipantHoldState();
        sequenceManager.BeginSequence(currentBlockLaunchMode);
    }

    private int RegisterBlockAttempt(int blockIndex)
    {
        if (!blockAttemptCounts.TryGetValue(blockIndex, out int attemptIndex))
        {
            attemptIndex = 0;
        }

        attemptIndex++;
        blockAttemptCounts[blockIndex] = attemptIndex;
        return attemptIndex;
    }

    private void FinalizeActiveBlock(string status)
    {
        if (activeBlockRecord == null)
        {
            return;
        }

        activeBlockRecord.status = status;
        activeBlockRecord.endedAtUtc = DateTime.UtcNow.ToString("o");
        activeBlockRecord.notes = notesInput ?? string.Empty;
        activeBlockRecord.totalScore = sequenceManager != null ? sequenceManager.TotalScore : activeBlockRecord.totalScore;
        activeBlockRecord.telemetryCount = sequenceManager != null && sequenceManager.Telemetry != null
            ? sequenceManager.Telemetry.Count
            : activeBlockRecord.telemetryCount;
        activeBlockRecord = null;
    }

    private void RecalculateActiveSessionAggregate()
    {
        if (activeRecord == null)
        {
            return;
        }

        int totalScore = 0;
        int telemetryCount = 0;
        int completedBlockCount = 0;
        Dictionary<int, BlockRecord> latestCompletedBlocks = new Dictionary<int, BlockRecord>();

        if (blockLogStore.records != null)
        {
            for (int i = 0; i < blockLogStore.records.Count; i++)
            {
                BlockRecord blockRecord = blockLogStore.records[i];
                if (blockRecord == null ||
                    !string.Equals(blockRecord.sessionRecordId, activeRecord.recordId, StringComparison.Ordinal) ||
                    !string.Equals(blockRecord.status, "Completed", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                latestCompletedBlocks[blockRecord.blockIndex] = blockRecord;
            }
        }

        foreach (KeyValuePair<int, BlockRecord> pair in latestCompletedBlocks)
        {
            totalScore += Mathf.Max(0, pair.Value.totalScore);
            telemetryCount += Mathf.Max(0, pair.Value.telemetryCount);
            completedBlockCount++;
        }

        activeRecord.totalScore = totalScore;
        activeRecord.telemetryCount = telemetryCount;
        activeRecord.completedBlockCount = completedBlockCount;
    }

    private void AppendOperatorNote(string note)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            return;
        }

        notesInput = AppendNoteText(notesInput, note);
        if (activeRecord != null)
        {
            activeRecord.notes = AppendNoteText(activeRecord.notes, note);
        }

        if (activeBlockRecord != null)
        {
            activeBlockRecord.notes = AppendNoteText(activeBlockRecord.notes, note);
        }
    }

    private static string AppendNoteText(string existingNotes, string note)
    {
        if (string.IsNullOrWhiteSpace(existingNotes))
        {
            return note;
        }

        return $"{existingNotes}\n{note}";
    }

    private string ResolveSessionIdForStart()
    {
        if (sessionType == SessionType.PilotTest)
        {
            if (string.IsNullOrWhiteSpace(sessionIdInput))
            {
                sessionIdInput = GeneratePilotSessionId();
            }

            return sessionIdInput;
        }

        return sessionIdInput;
    }

    private string ResolveAssignedOrder()
    {
        return sessionType == SessionType.Participant
            ? GetOrderForSlot(counterbalanceState.nextParticipantSlot)
            : OrderCodes[Mathf.Clamp(selectedManualOrderIndex, 0, OrderCodes.Length - 1)];
    }

    private string ResolveConditionCodeForBlock(int blockIndex)
    {
        if (sessionType == SessionType.PilotTest && pilotSingleBlockOnly)
        {
            return ConditionCodes[Mathf.Clamp(selectedPilotConditionIndex, 0, ConditionCodes.Length - 1)];
        }

        string assignedOrder = activeRecord != null ? activeRecord.assignedOrder : ResolveAssignedOrder();
        if (string.IsNullOrWhiteSpace(assignedOrder))
        {
            return "A";
        }

        int clampedIndex = Mathf.Clamp(blockIndex, 0, assignedOrder.Length - 1);
        return assignedOrder[clampedIndex].ToString();
    }

    private string ResolveConditionCodeForDisplay()
    {
        if (activeBlockRecord != null)
        {
            return activeBlockRecord.conditionCode;
        }

        return ResolveConditionCodeForBlock(currentBlockIndex);
    }

    private int GetConfiguredBlockCount()
    {
        return sessionType == SessionType.PilotTest && pilotSingleBlockOnly ? 1 : ConditionCodes.Length;
    }

    private ExperimentSequenceManager.SequenceLaunchMode ResolveLaunchModeForCurrentBlock()
    {
        return sessionType == SessionType.PilotTest
            ? pilotLaunchMode
            : ExperimentSequenceManager.SequenceLaunchMode.FullSequence;
    }

    private static string GetLaunchModeLabel(ExperimentSequenceManager.SequenceLaunchMode launchMode)
    {
        switch (launchMode)
        {
            case ExperimentSequenceManager.SequenceLaunchMode.PagodaOnly:
                return "Pagoda Only";
            case ExperimentSequenceManager.SequenceLaunchMode.PoolPartyOnly:
                return "Pool Party Only";
            case ExperimentSequenceManager.SequenceLaunchMode.ColumnBalanceOnly:
                return "Column Balance Only";
            default:
                return "Full Sequence";
        }
    }

    private int GetDelayMillisecondsForCondition(string conditionCode)
    {
        if (string.Equals(conditionCode, "C", StringComparison.OrdinalIgnoreCase))
        {
            return ParseDelayMilliseconds(ref highDelayInput, 600);
        }

        if (string.Equals(conditionCode, "B", StringComparison.OrdinalIgnoreCase))
        {
            return ParseDelayMilliseconds(ref mediumDelayInput, 300);
        }

        return 0;
    }

    private static string GetOrderForSlot(int slotIndex)
    {
        if (OrderCodes.Length == 0)
        {
            return "ABC";
        }

        int wrappedIndex = ((slotIndex % OrderCodes.Length) + OrderCodes.Length) % OrderCodes.Length;
        return OrderCodes[wrappedIndex];
    }

    private static string GeneratePilotSessionId()
    {
        return $"TEST_{DateTime.Now:yyyyMMdd_HHmmss}";
    }

    private static int ParseDelayMilliseconds(ref string input, int fallback)
    {
        if (!int.TryParse(input, out int parsed) || parsed < 0)
        {
            parsed = fallback;
        }

        input = parsed.ToString();
        return parsed;
    }

    private void LoadPersistentState()
    {
        Directory.CreateDirectory(RootDirectory);
        counterbalanceState = LoadJson(CounterbalanceStatePath, new CounterbalanceState());
        logStore = LoadJson(SessionLogJsonPath, new SessionLogStore());
        blockLogStore = LoadJson(BlockLogJsonPath, new BlockLogStore());
        persistenceWarningMessage = string.Empty;

        if (logStore.records == null)
        {
            logStore.records = new List<SessionRecord>();
        }

        if (blockLogStore.records == null)
        {
            blockLogStore.records = new List<BlockRecord>();
        }

        TryWriteCsv();
        PrintLogPathsIfNeeded(force: true);
    }

    private void SavePersistentState()
    {
        Directory.CreateDirectory(RootDirectory);
        persistenceWarningMessage = string.Empty;
        TryWriteText(CounterbalanceStatePath, JsonUtility.ToJson(counterbalanceState, true), "counterbalance JSON");
        TryWriteText(SessionLogJsonPath, JsonUtility.ToJson(logStore, true), "session log JSON");
        TryWriteText(BlockLogJsonPath, JsonUtility.ToJson(blockLogStore, true), "block log JSON");
        TryWriteCsv();
        PrintLogPathsIfNeeded(force: true);
    }

    private T LoadJson<T>(string path, T fallback) where T : class
    {
        try
        {
            if (!File.Exists(path))
            {
                return fallback;
            }

            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
            {
                return fallback;
            }

            T loaded = JsonUtility.FromJson<T>(json);
            return loaded ?? fallback;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SessionManager] Failed to load '{path}': {ex.Message}", this);
            return fallback;
        }
    }

    private void TryWriteText(string path, string contents, string label)
    {
        try
        {
            File.WriteAllText(path, contents);
        }
        catch (Exception ex)
        {
            RegisterPersistenceWarning($"Failed to write {label}. {ex.Message}");
            Debug.LogWarning($"[SessionManager] Failed to write {label} '{path}': {ex.Message}", this);
        }
    }

    private void TryWriteCsv()
    {
        try
        {
            WriteSessionCsv();
            WriteBlockCsv();
        }
        catch (Exception ex)
        {
            RegisterPersistenceWarning($"Failed to write CSV. Close any app using the log files and try again. {ex.Message}");
            Debug.LogWarning($"{LogPrefix} Failed to write CSV logs: {ex.Message}", this);
        }
    }

    private void RegisterPersistenceWarning(string warning)
    {
        if (string.IsNullOrWhiteSpace(warning))
        {
            return;
        }

        persistenceWarningMessage = string.IsNullOrWhiteSpace(persistenceWarningMessage)
            ? warning
            : $"{persistenceWarningMessage}\n{warning}";
    }

    private void WriteSessionCsv()
    {
        using StreamWriter writer = new StreamWriter(SessionLogCsvPath, false);
        writer.WriteLine(
            "record_id,session_id,session_type,assigned_order,counterbalance_slot,advanced_counterbalance,replacement_for_session_id," +
            "status,completed_successfully,started_at_utc,ended_at_utc,total_score,telemetry_count,configured_block_count,completed_block_count," +
            "delay_a_ms,delay_b_ms,delay_c_ms,scene_name,app_version,notes");

        if (logStore.records == null)
        {
            return;
        }

        for (int i = 0; i < logStore.records.Count; i++)
        {
            SessionRecord record = logStore.records[i];
            if (record == null)
            {
                continue;
            }

            bool completedSuccessfully = string.Equals(record.status, "Completed", StringComparison.OrdinalIgnoreCase);
            writer.WriteLine(string.Join(",",
                EscapeCsv(record.recordId),
                EscapeCsv(record.sessionId),
                EscapeCsv(record.sessionType),
                EscapeCsv(record.assignedOrder),
                record.counterbalanceSlot.ToString(),
                record.advancedCounterbalance ? "TRUE" : "FALSE",
                EscapeCsv(record.replacementForSessionId),
                EscapeCsv(record.status),
                completedSuccessfully ? "TRUE" : "FALSE",
                EscapeCsv(record.startedAtUtc),
                EscapeCsv(record.endedAtUtc),
                record.totalScore.ToString(),
                record.telemetryCount.ToString(),
                record.configuredBlockCount.ToString(),
                record.completedBlockCount.ToString(),
                record.delayAMilliseconds.ToString(),
                record.delayBMilliseconds.ToString(),
                record.delayCMilliseconds.ToString(),
                EscapeCsv(record.sceneName),
                EscapeCsv(record.appVersion),
                EscapeCsv(record.notes)));
        }
    }

    private void WriteBlockCsv()
    {
        using StreamWriter writer = new StreamWriter(BlockLogCsvPath, false);
        writer.WriteLine(
            "record_id,session_record_id,session_id,block_index,attempt_index,condition_code,delay_ms,status,completed_successfully," +
            "started_at_utc,ended_at_utc,total_score,telemetry_count,scene_name,notes");

        if (blockLogStore.records == null)
        {
            return;
        }

        for (int i = 0; i < blockLogStore.records.Count; i++)
        {
            BlockRecord record = blockLogStore.records[i];
            if (record == null)
            {
                continue;
            }

            bool completedSuccessfully = string.Equals(record.status, "Completed", StringComparison.OrdinalIgnoreCase);
            writer.WriteLine(string.Join(",",
                EscapeCsv(record.recordId),
                EscapeCsv(record.sessionRecordId),
                EscapeCsv(record.sessionId),
                (record.blockIndex + 1).ToString(),
                record.attemptIndex.ToString(),
                EscapeCsv(record.conditionCode),
                record.delayMilliseconds.ToString(),
                EscapeCsv(record.status),
                completedSuccessfully ? "TRUE" : "FALSE",
                EscapeCsv(record.startedAtUtc),
                EscapeCsv(record.endedAtUtc),
                record.totalScore.ToString(),
                record.telemetryCount.ToString(),
                EscapeCsv(record.sceneName),
                EscapeCsv(record.notes)));
        }
    }

    private static string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "\"\"";
        }

        string escaped = value.Replace("\"", "\"\"");
        return $"\"{escaped}\"";
    }

    private void PrintLogPathsIfNeeded(bool force = false)
    {
        if (hasPrintedLogPaths && !force)
        {
            return;
        }

        Debug.Log(
            $"{LogPrefix} Log directory: {RootDirectory}\n" +
            $"{LogPrefix} Session CSV: {SessionLogCsvPath}\n" +
            $"{LogPrefix} Block CSV: {BlockLogCsvPath}\n" +
            $"{LogPrefix} Session JSON: {SessionLogJsonPath}\n" +
            $"{LogPrefix} Block JSON: {BlockLogJsonPath}\n" +
            $"{LogPrefix} Counterbalance JSON: {CounterbalanceStatePath}",
            this);

        hasPrintedLogPaths = true;
    }

    private string RootDirectory => Path.Combine(Application.persistentDataPath, "ExperimentAdmin");
    private string CounterbalanceStatePath => Path.Combine(RootDirectory, "counterbalance_state.json");
    private string SessionLogJsonPath => Path.Combine(RootDirectory, "session_log.json");
private string SessionLogCsvPath => Path.Combine(RootDirectory, "session_log.csv");
private string BlockLogJsonPath => Path.Combine(RootDirectory, "block_log.json");
private string BlockLogCsvPath => Path.Combine(RootDirectory, "block_log.csv");
}

[DefaultExecutionOrder(-9990)]
public sealed class ExperimentInteractionLatencyManager : MonoBehaviour
{
    private const string LogPrefix = "[Latency]";

    private static ExperimentInteractionLatencyManager instance;

    [SerializeField] private bool enableDebugLogs = true;

    private int currentDelayMilliseconds;
    private string currentConditionCode = "A";
    private bool installationPending = true;

    public static ExperimentInteractionLatencyManager Instance => instance;
    public static int CurrentDelayMilliseconds => instance != null ? instance.currentDelayMilliseconds : 0;
    public static string CurrentConditionCode => instance != null ? instance.currentConditionCode : "A";
    public static float CurrentDelaySeconds => Mathf.Max(0f, CurrentDelayMilliseconds) * 0.001f;
    public static bool HasActiveDelay => CurrentDelayMilliseconds > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null)
        {
            return;
        }

        GameObject managerObject = new GameObject(nameof(ExperimentInteractionLatencyManager));
        instance = managerObject.AddComponent<ExperimentInteractionLatencyManager>();
        DontDestroyOnLoad(managerObject);
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void Start()
    {
        InstallOnActiveScene();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    public static void ConfigureDelay(int delayMilliseconds, string conditionCode)
    {
        if (instance == null)
        {
            Bootstrap();
        }

        instance.ApplyConfiguration(delayMilliseconds, conditionCode);
    }

    public static void ClearDelay()
    {
        ConfigureDelay(0, "A");
    }

    public static bool ShouldFreezeDelayedHands()
    {
        return ExperimentSequenceManager.IsOperatorInputLocked;
    }

    private void ApplyConfiguration(int delayMilliseconds, string conditionCode)
    {
        currentDelayMilliseconds = Mathf.Max(0, delayMilliseconds);
        currentConditionCode = string.IsNullOrWhiteSpace(conditionCode) ? "A" : conditionCode.Trim().ToUpperInvariant();
        installationPending = true;
        InstallOnActiveScene();
        Log($"Configured combined interaction delay to {currentDelayMilliseconds} ms for condition {currentConditionCode}.");
    }

    private void HandleSceneLoaded(Scene _, LoadSceneMode __)
    {
        installationPending = true;
        InstallOnActiveScene();
    }

    private void InstallOnActiveScene()
    {
        if (!installationPending)
        {
            return;
        }

        installationPending = false;

        Skeleton[] skeletons = FindObjectsByType<Skeleton>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        int trackedCount = 0;
        int disabledLegacyCount = 0;

        for (int i = 0; i < skeletons.Length; i++)
        {
            Skeleton skeleton = skeletons[i];
            if (!IsInteractiveHandSkeleton(skeleton))
            {
                continue;
            }

            ExperimentDelayedHierarchyPose delayComponent = skeleton.GetComponent<ExperimentDelayedHierarchyPose>();
            if (delayComponent != null)
            {
                delayComponent.enabled = false;
                disabledLegacyCount++;
            }

            trackedCount++;
        }

        Log($"Using buffered Manus hand delay on {trackedCount} active hand skeleton(s) in scene '{SceneManager.GetActiveScene().name}'. Disabled {disabledLegacyCount} legacy transform-delay component(s).");
    }

    private static bool IsInteractiveHandSkeleton(Skeleton skeleton)
    {
        if (skeleton == null || !skeleton.isLocalPlayer || !skeleton.gameObject.activeInHierarchy)
        {
            return false;
        }

        if (skeleton.GetComponentInChildren<ExperimentHandGrabber>(true) != null)
        {
            return true;
        }

        if (skeleton.GetComponentInChildren<InteractionHand>(true) != null)
        {
            return true;
        }

        if (skeleton.skeletonData?.nodes == null)
        {
            return false;
        }

        for (int i = 0; i < skeleton.skeletonData.nodes.Count; i++)
        {
            Node node = skeleton.skeletonData.nodes[i];
            string nodeName = node?.nodeName;
            if (string.IsNullOrWhiteSpace(nodeName))
            {
                continue;
            }

            string lowered = nodeName.ToLowerInvariant();
            if (lowered.Contains("hand"))
            {
                return true;
            }
        }

        return false;
    }

    private void Log(string message)
    {
        if (!enableDebugLogs)
        {
            return;
        }

        Debug.Log($"{LogPrefix} {message}", this);
    }
}

[DisallowMultipleComponent]
[DefaultExecutionOrder(10000)]
public sealed class ExperimentDelayedHierarchyPose : MonoBehaviour
{
    private sealed class PoseFrame
    {
        public float time;
        public Vector3[] positions;
        public Quaternion[] rotations;
        public Vector3[] scales;

        public PoseFrame(int transformCount)
        {
            positions = new Vector3[transformCount];
            rotations = new Quaternion[transformCount];
            scales = new Vector3[transformCount];
        }
    }

    private readonly List<PoseFrame> frames = new List<PoseFrame>(64);
    private readonly Stack<PoseFrame> framePool = new Stack<PoseFrame>(16);

    private Skeleton ownerSkeleton;
    private Transform[] trackedTransforms = Array.Empty<Transform>();
    private int lastDelayMilliseconds = -1;

    public void Bind(Skeleton skeleton)
    {
        ownerSkeleton = skeleton;
        RebuildTrackedTransformList();
        ResetDelayState();
        enabled = true;
    }

    private void LateUpdate()
    {
        if (ownerSkeleton == null)
        {
            ownerSkeleton = GetComponent<Skeleton>();
            if (ownerSkeleton == null)
            {
                enabled = false;
                return;
            }
        }

        if (trackedTransforms == null || trackedTransforms.Length == 0)
        {
            RebuildTrackedTransformList();
            if (trackedTransforms.Length == 0)
            {
                return;
            }
        }

        int delayMilliseconds = ExperimentInteractionLatencyManager.CurrentDelayMilliseconds;
        if (delayMilliseconds != lastDelayMilliseconds)
        {
            lastDelayMilliseconds = delayMilliseconds;
            ResetDelayState();
        }

        if (ExperimentInteractionLatencyManager.ShouldFreezeDelayedHands())
        {
            ResetDelayState();
            return;
        }

        if (delayMilliseconds <= 0)
        {
            ClearFrameHistory();
            return;
        }

        CaptureCurrentPose(Time.unscaledTime);
        ApplyDelayedPose(Time.unscaledTime - (delayMilliseconds * 0.001f));
        PruneHistory(Time.unscaledTime - Mathf.Max(1.25f, (delayMilliseconds * 0.001f) + 0.25f));
    }

    private void RebuildTrackedTransformList()
    {
        if (ownerSkeleton != null &&
            ownerSkeleton.skeletonData != null &&
            ownerSkeleton.skeletonData.nodes != null &&
            ownerSkeleton.skeletonData.nodes.Count > 0)
        {
            List<Transform> orderedTransforms = new List<Transform>(ownerSkeleton.skeletonData.nodes.Count + 8);
            HashSet<Transform> seenTransforms = new HashSet<Transform>();
            Transform skeletonRoot = ownerSkeleton.transform;

            for (int i = 0; i < ownerSkeleton.skeletonData.nodes.Count; i++)
            {
                Node node = ownerSkeleton.skeletonData.nodes[i];
                AddTrackedTransformWithAncestors(node?.unityTransform, skeletonRoot, orderedTransforms, seenTransforms);
            }

            trackedTransforms = orderedTransforms.ToArray();
        }
        else
        {
            trackedTransforms = GetComponentsInChildren<Transform>(true);
        }

        ClearFrameHistory();
    }

    private static void AddTrackedTransformWithAncestors(
        Transform candidate,
        Transform skeletonRoot,
        List<Transform> orderedTransforms,
        HashSet<Transform> seenTransforms)
    {
        if (candidate == null || skeletonRoot == null)
        {
            return;
        }

        if (candidate != skeletonRoot && !candidate.IsChildOf(skeletonRoot))
        {
            return;
        }

        Transform parent = candidate.parent;
        if (parent != null && parent != skeletonRoot.parent)
        {
            AddTrackedTransformWithAncestors(parent, skeletonRoot, orderedTransforms, seenTransforms);
        }

        if (ShouldIgnoreTrackedTransform(candidate))
        {
            return;
        }

        if (seenTransforms.Add(candidate))
        {
            orderedTransforms.Add(candidate);
        }
    }

    private static bool ShouldIgnoreTrackedTransform(Transform candidate)
    {
        if (candidate == null)
        {
            return true;
        }

        return candidate.name.EndsWith("_Fake", StringComparison.Ordinal);
    }

    private void ResetDelayState()
    {
        ClearFrameHistory();
    }

    private void ClearFrameHistory()
    {
        for (int i = 0; i < frames.Count; i++)
        {
            framePool.Push(frames[i]);
        }

        frames.Clear();
    }

    private void CaptureCurrentPose(float timestamp)
    {
        PoseFrame frame = RentFrame();
        frame.time = timestamp;

        for (int i = 0; i < trackedTransforms.Length; i++)
        {
            Transform trackedTransform = trackedTransforms[i];
            frame.positions[i] = trackedTransform.localPosition;
            frame.rotations[i] = trackedTransform.localRotation;
            frame.scales[i] = trackedTransform.localScale;
        }

        frames.Add(frame);
    }

    private PoseFrame RentFrame()
    {
        if (framePool.Count > 0)
        {
            PoseFrame pooled = framePool.Pop();
            if (pooled.positions.Length == trackedTransforms.Length)
            {
                return pooled;
            }
        }

        return new PoseFrame(trackedTransforms.Length);
    }

    private void ApplyDelayedPose(float targetTime)
    {
        if (frames.Count == 0)
        {
            return;
        }

        if (frames.Count == 1 || targetTime <= frames[0].time)
        {
            ApplyFrame(frames[0]);
            return;
        }

        PoseFrame newer = frames[frames.Count - 1];
        if (targetTime >= newer.time)
        {
            ApplyFrame(newer);
            return;
        }

        PoseFrame older = frames[0];
        newer = frames[1];

        for (int i = 1; i < frames.Count; i++)
        {
            newer = frames[i];
            if (newer.time >= targetTime)
            {
                older = frames[i - 1];
                break;
            }
        }

        float span = Mathf.Max(0.0001f, newer.time - older.time);
        float t = Mathf.Clamp01((targetTime - older.time) / span);

        for (int i = 0; i < trackedTransforms.Length; i++)
        {
            Transform trackedTransform = trackedTransforms[i];
            trackedTransform.localPosition = Vector3.LerpUnclamped(older.positions[i], newer.positions[i], t);
            trackedTransform.localRotation = Quaternion.SlerpUnclamped(older.rotations[i], newer.rotations[i], t);
            trackedTransform.localScale = Vector3.LerpUnclamped(older.scales[i], newer.scales[i], t);
        }
    }

    private void ApplyFrame(PoseFrame frame)
    {
        for (int i = 0; i < trackedTransforms.Length; i++)
        {
            Transform trackedTransform = trackedTransforms[i];
            trackedTransform.localPosition = frame.positions[i];
            trackedTransform.localRotation = frame.rotations[i];
            trackedTransform.localScale = frame.scales[i];
        }
    }

    private void PruneHistory(float minimumTime)
    {
        while (frames.Count > 2 && frames[1].time <= minimumTime)
        {
            PoseFrame frame = frames[0];
            frames.RemoveAt(0);
            framePool.Push(frame);
        }
    }
}
