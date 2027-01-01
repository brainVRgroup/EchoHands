using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PagodaGameController : MiniGameController
{
    private enum FadeCurve
    {
        Linear,
        SmoothStep
    }

    private static readonly ExperimentSphereColor[] PrimaryColorIds =
    {
        ExperimentSphereColor.Red,
        ExperimentSphereColor.Green,
        ExperimentSphereColor.Blue
    };

    [SerializeField] private ExperimentSphere spherePrefab;
    [SerializeField] private int roundCount = 1;
    [SerializeField] private PagodaRoundDefinition roundTemplate;
    [Header("Quick Flight Overrides")]
    [SerializeField] private bool overrideRoundFlightSettings = true;
    [SerializeField, Min(0.01f)] private float overriddenFlyDurationSeconds = 5f;
    [SerializeField] private float overriddenFlyArcHeight = 0.4f;
    [Header("Round Color Randomization")]
    [SerializeField] private bool randomizePrimarySlotColors = true;
    [SerializeField] private bool forceAllSlotsToChangeColorOnNextRound = true;
    [Header("Between-Round Visual Transition")]
    [SerializeField] private bool animateColorTransitionBetweenRounds = true;
    [SerializeField, Min(0f)] private float colorTransitionDurationSeconds = 1f;
    [Header("Post-Game Fade")]
    [SerializeField] private PagodaTargetSlot persistentSlotAfterCompletion;
    [SerializeField] private bool fadeSidePagodasAfterCompletion = true;
    [SerializeField] private bool startSideFadeImmediately;
    [SerializeField, Min(0f)] private float sideFadeStartDelaySeconds = 2f;
    [SerializeField, Min(0.05f)] private float sideFadeDurationSeconds = 1.5f;
    [SerializeField] private FadeCurve sideFadeCurve = FadeCurve.SmoothStep;
    [SerializeField] private bool disableSideInteractionsWhenFading = true;
    [SerializeField] private bool useScaleAssistForSideFade = true;
    [SerializeField, Range(0.01f, 1f)] private float sideFadeEndScaleMultiplier = 0.05f;
    [SerializeField, Min(0.1f)] private float sideOpacityFadeSharpness = 1f;

    private int pendingEntranceFlights;
    private bool hasLastMiddleSlotColor;
    private ExperimentSphereColor lastMiddleSlotColor = ExperimentSphereColor.Red;
    private bool keepEnvironmentActiveForOperatorSkip;
    private Coroutine sideFadeRoutine;
    private Coroutine colorTransitionRoutine;
    private readonly Dictionary<PagodaTargetSlot, Vector3> slotBaseScales = new Dictionary<PagodaTargetSlot, Vector3>();
    private readonly Dictionary<PagodaTargetSlot, Vector3> slotBaseLocalPositions = new Dictionary<PagodaTargetSlot, Vector3>();

    public override int RoundCount => Mathf.Max(0, roundCount);

    public bool TryGetLastMiddleSlotColor(out ExperimentSphereColor color)
    {
        color = lastMiddleSlotColor;
        return hasLastMiddleSlotColor;
    }

    public bool TryGetPersistentSlotAfterCompletion(out PagodaTargetSlot slot)
    {
        slot = null;

        List<PagodaTargetSlot> validSlots = GetValidSlots(roundTemplate);
        if (validSlots.Count == 0)
        {
            return false;
        }

        int middleIndex = GetPersistentSlotIndex(validSlots);
        if (middleIndex < 0 || middleIndex >= validSlots.Count || validSlots[middleIndex] == null)
        {
            return false;
        }

        slot = validSlots[middleIndex];
        return true;
    }

    public bool TryGetPersistentMiddleSphere(out ExperimentSphere sphere)
    {
        sphere = null;

        List<PagodaTargetSlot> validSlots = GetValidSlots(roundTemplate);
        if (validSlots.Count == 0)
        {
            return false;
        }

        int middleIndex = GetPersistentSlotIndex(validSlots);
        if (middleIndex < 0 || middleIndex >= validSlots.Count || validSlots[middleIndex] == null)
        {
            return false;
        }

        sphere = validSlots[middleIndex].CurrentSphere;
        return sphere != null;
    }

    public bool TryGetRoundFlightSettings(out float flyDurationSeconds, out float flyArcHeight)
    {
        flyDurationSeconds = 0.75f;
        flyArcHeight = 0.25f;

        if (roundTemplate == null)
        {
            return false;
        }

        flyDurationSeconds = roundTemplate.FlyDurationSeconds;
        flyArcHeight = roundTemplate.FlyArcHeight;
        ApplyRoundFlightOverrides(ref flyDurationSeconds, ref flyArcHeight);
        return true;
    }

    public float GetExpectedSideFadeTotalSeconds()
    {
        if (!fadeSidePagodasAfterCompletion)
        {
            return 0f;
        }

        float delay = startSideFadeImmediately ? 0f : Mathf.Max(0f, sideFadeStartDelaySeconds);
        float duration = Mathf.Max(0.05f, sideFadeDurationSeconds);
        return delay + duration;
    }

    public void EnsurePersistentSlotVisualState()
    {
        if (!hasLastMiddleSlotColor)
        {
            return;
        }

        List<PagodaTargetSlot> validSlots = GetValidSlots(roundTemplate);
        if (validSlots.Count == 0)
        {
            return;
        }

        int middleIndex = GetPersistentSlotIndex(validSlots);
        if (middleIndex < 0 || middleIndex >= validSlots.Count)
        {
            return;
        }

        PagodaTargetSlot middleSlot = validSlots[middleIndex];
        if (middleSlot == null)
        {
            return;
        }

        middleSlot.gameObject.SetActive(true);
        middleSlot.SetUseTransparentFadeOverride(false);
        middleSlot.SetTargetColor(lastMiddleSlotColor);
        middleSlot.SetVisualAlpha(1f);
        middleSlot.ClearVisualColorOverride();
        middleSlot.RefreshVisuals();
        middleSlot.SetInteractionEnabled(false);

        if (middleSlot.CurrentSphere != null)
        {
            middleSlot.CurrentSphere.SetVisualAlpha(1f);
            middleSlot.CurrentSphere.SetInteractionEnabled(false, false);
        }
    }

    public bool TryPrepareStandaloneCarryoverPresentation(ExperimentSphereColor persistentColor, out PagodaTargetSlot slot)
    {
        slot = null;
        AssignSlotOwners();
        RestoreSlotPresentation();

        List<PagodaTargetSlot> validSlots = GetValidSlots(roundTemplate);
        if (validSlots.Count == 0)
        {
            return false;
        }

        int middleIndex = GetPersistentSlotIndex(validSlots);
        if (middleIndex < 0 || middleIndex >= validSlots.Count)
        {
            return false;
        }

        slot = validSlots[middleIndex];
        if (slot == null)
        {
            return false;
        }

        for (int i = 0; i < validSlots.Count; i++)
        {
            PagodaTargetSlot candidate = validSlots[i];
            if (candidate == null)
            {
                continue;
            }

            DestroySlotSphere(candidate);
            candidate.ClearState();

            if (candidate == slot)
            {
                candidate.gameObject.SetActive(true);
                candidate.SetUseTransparentFadeOverride(false);
                candidate.SetTargetColor(persistentColor);
                candidate.SetVisualAlpha(1f);
                candidate.ClearVisualColorOverride();
                candidate.RefreshVisuals();
                candidate.SetInteractionEnabled(false);
                continue;
            }

            candidate.SetInteractionEnabled(false);
            candidate.gameObject.SetActive(false);
        }

        lastMiddleSlotColor = persistentColor;
        hasLastMiddleSlotColor = true;
        return true;
    }

    public bool TryPrepareOperatorSkipCarryover(
        out ExperimentSphereColor persistentColor,
        out PagodaTargetSlot persistentSlot,
        out ExperimentSphere persistentSphere)
    {
        persistentColor = lastMiddleSlotColor;
        persistentSlot = null;
        persistentSphere = null;

        if (spherePrefab == null || roundTemplate == null)
        {
            return false;
        }

        if (sideFadeRoutine != null)
        {
            StopCoroutine(sideFadeRoutine);
            sideFadeRoutine = null;
        }

        if (colorTransitionRoutine != null)
        {
            StopCoroutine(colorTransitionRoutine);
            colorTransitionRoutine = null;
        }

        CacheMiddleSlotColor();
        if (!hasLastMiddleSlotColor)
        {
            return false;
        }

        persistentColor = lastMiddleSlotColor;
        if (!TryPrepareStandaloneCarryoverPresentation(persistentColor, out persistentSlot) || persistentSlot == null)
        {
            return false;
        }

        Transform snapPoint = persistentSlot.SnapPoint != null ? persistentSlot.SnapPoint : persistentSlot.transform;
        persistentSphere = Instantiate(spherePrefab, snapPoint.position, snapPoint.rotation);
        persistentSphere.name = "PagodaOperatorSkipCarryoverSphere";
        persistentSphere.SetColor(persistentColor);
        persistentSphere.SetVisualAlpha(1f);
        persistentSphere.SetInteractionEnabled(false, false);
        persistentSphere.ForceSnapToTarget(persistentSlot);

        DestroyOwnedRoundSpheresForOperatorSkip();
        keepEnvironmentActiveForOperatorSkip = true;
        return true;
    }

    public void RestoreStandaloneCarryoverPresentation()
    {
        if (sideFadeRoutine != null)
        {
            StopCoroutine(sideFadeRoutine);
            sideFadeRoutine = null;
        }

        if (colorTransitionRoutine != null)
        {
            StopCoroutine(colorTransitionRoutine);
            colorTransitionRoutine = null;
        }

        keepEnvironmentActiveForOperatorSkip = false;
        AssignSlotOwners();
        RestoreSlotPresentation();

        if (roundTemplate == null || roundTemplate.Slots == null)
        {
            return;
        }

        for (int i = 0; i < roundTemplate.Slots.Length; i++)
        {
            if (roundTemplate.Slots[i] != null)
            {
                roundTemplate.Slots[i].ClearState();
            }
        }
    }

    protected override void OnGameActivated()
    {
        if (sideFadeRoutine != null)
        {
            StopCoroutine(sideFadeRoutine);
            sideFadeRoutine = null;
        }

        if (colorTransitionRoutine != null)
        {
            StopCoroutine(colorTransitionRoutine);
            colorTransitionRoutine = null;
        }

        AssignSlotOwners();
        RestoreSlotPresentation();
        hasLastMiddleSlotColor = false;
        keepEnvironmentActiveForOperatorSkip = false;
    }

    protected override bool ShouldKeepEnvironmentActiveOnDeactivate()
    {
        return keepEnvironmentActiveForOperatorSkip || State == MiniGameState.Complete || base.ShouldKeepEnvironmentActiveOnDeactivate();
    }

    protected override bool ShouldCleanupRoundObjectsOnDeactivate()
    {
        return State != MiniGameState.Complete;
    }

    protected override void OnGameDeactivated()
    {
        EnsurePersistentSlotVisualState();
    }

    public override void ApplySharedPalette()
    {
        AssignSlotOwners();

        if (roundTemplate == null || roundTemplate.Slots == null)
        {
            return;
        }

        for (int i = 0; i < roundTemplate.Slots.Length; i++)
        {
            if (roundTemplate.Slots[i] != null)
            {
                roundTemplate.Slots[i].RefreshVisuals();
            }
        }
    }

    protected override void OnRoundPrepared(int roundIndex)
    {
        PagodaRoundDefinition round = roundTemplate;
        if (round == null || round.Slots == null)
        {
            return;
        }

        List<PagodaTargetSlot> validSlots = GetValidSlots(round);
        Color[] previousColors = CaptureSlotColors(validSlots);

        if (randomizePrimarySlotColors)
        {
            AssignRandomSlotColors(round, roundIndex);
        }

        if (colorTransitionRoutine != null)
        {
            StopCoroutine(colorTransitionRoutine);
            colorTransitionRoutine = null;
        }

        if (roundIndex > 0 && animateColorTransitionBetweenRounds && colorTransitionDurationSeconds > 0f)
        {
            colorTransitionRoutine = StartCoroutine(AnimateSlotColorTransition(validSlots, previousColors));
        }
        else
        {
            for (int i = 0; i < validSlots.Count; i++)
            {
                validSlots[i].ClearVisualColorOverride();
                validSlots[i].RefreshVisuals();
            }
        }

        PagodaTargetSlot[] slots = round.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null)
            {
                slots[i].ClearState();
                slots[i].SetVisualAlpha(1f);
                slots[i].SetInteractionEnabled(true);
            }
        }
    }

    protected override void OnRoundTriggered(int roundIndex, RoundStartTrigger trigger)
    {
        PagodaRoundDefinition round = roundTemplate;
        if (round == null || spherePrefab == null)
        {
            MarkRoundReady();
            return;
        }

        List<PagodaTargetSlot> validSlots = GetValidSlots(round);
        if (validSlots.Count == 0)
        {
            MarkRoundReady();
            return;
        }

        ExperimentSphereColor[] slotColors = new ExperimentSphereColor[validSlots.Count];
        for (int i = 0; i < validSlots.Count; i++)
        {
            slotColors[i] = validSlots[i].TargetColor;
        }

        int[] mapping = BuildStartPointColorMapping(round, validSlots);
        pendingEntranceFlights = validSlots.Count;
        float flightDuration = round.FlyDurationSeconds;
        float flightArcHeight = round.FlyArcHeight;
        ApplyRoundFlightOverrides(ref flightDuration, ref flightArcHeight);

        for (int i = 0; i < validSlots.Count; i++)
        {
            Transform startPoint = GetStartPoint(round, i, validSlots[i].SnapPoint);
            Transform resetPoint = GetResetPoint(round, i, startPoint);
            Vector3 spawnPosition = validSlots[i].SnapPoint.position + Vector3.up * round.SpawnHeightOffset;
            Quaternion spawnRotation = Quaternion.identity;

            if (round.SphereSpawnPoint != null)
            {
                spawnPosition = round.SphereSpawnPoint.position;
                spawnRotation = round.SphereSpawnPoint.rotation;
            }
            else if (startPoint != null)
            {
                spawnPosition = startPoint.position + Vector3.up * round.SpawnHeightOffset;
                spawnRotation = startPoint.rotation;
            }

            ExperimentSphere sphere = Instantiate(spherePrefab, spawnPosition, spawnRotation);
            sphere.name = $"PagodaSphere_R{roundIndex + 1}_{i + 1}";
            RegisterSpawnedSphere(sphere, resetPoint);
            sphere.SetColor(slotColors[mapping[i]]);
            sphere.SetVisualAlpha(1f);
            sphere.SetInteractionEnabled(true);

            StartCoroutine(FlyPagodaSphereToStart(sphere, startPoint, flightDuration, flightArcHeight));
        }
    }

    protected override void OnRoundCompleted(int roundIndex)
    {
        if (roundIndex < RoundCount - 1)
        {
            return;
        }

        CacheMiddleSlotColor();
        EnsurePersistentSlotVisualState();
        BeginSideFadeTransition();
    }

    protected override void OnRoundCleanup(int roundIndex)
    {
        PagodaRoundDefinition round = roundTemplate;
        if (round == null || round.Slots == null)
        {
            return;
        }

        PagodaTargetSlot[] slots = round.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null)
            {
                slots[i].ClearState();
            }
        }
    }

    public void EvaluateRoundState()
    {
        if (State != MiniGameState.Active)
        {
            return;
        }

        PagodaRoundDefinition round = roundTemplate;
        if (round == null)
        {
            return;
        }

        List<PagodaTargetSlot> validSlots = GetValidSlots(round);
        if (validSlots.Count == 0)
        {
            return;
        }

        for (int i = 0; i < validSlots.Count; i++)
        {
            if (!validSlots[i].IsSolved)
            {
                return;
            }
        }

        int awardedPoints = Mathf.Max(round.MinimumPoints, round.PerfectPoints - (CurrentRoundResetCount * round.ResetPenalty));
        CompleteCurrentRound(awardedPoints, round.PerfectPoints, true, "Solved");
    }

    private void BeginSideFadeTransition()
    {
        if (!fadeSidePagodasAfterCompletion)
        {
            return;
        }

        if (sideFadeRoutine != null)
        {
            StopCoroutine(sideFadeRoutine);
        }

        sideFadeRoutine = StartCoroutine(FadeSidePagodasAndSpheres());
    }

    private IEnumerator FadeSidePagodasAndSpheres()
    {
        List<PagodaTargetSlot> validSlots = GetValidSlots(roundTemplate);
        if (validSlots.Count < 2)
        {
            yield break;
        }

        int middleIndex = GetPersistentSlotIndex(validSlots);
        List<PagodaTargetSlot> sideSlots = new List<PagodaTargetSlot>();

        for (int i = 0; i < validSlots.Count; i++)
        {
            PagodaTargetSlot slot = validSlots[i];
            if (slot == null)
            {
                continue;
            }

            if (i == middleIndex)
            {
                slot.SetUseTransparentFadeOverride(false);
                slot.SetVisualAlpha(1f);
                slot.SetInteractionEnabled(false);
                continue;
            }

            sideSlots.Add(slot);
        }

        if (sideSlots.Count == 0)
        {
            yield break;
        }

        Dictionary<PagodaTargetSlot, Vector3> sideSlotBaseScales = new Dictionary<PagodaTargetSlot, Vector3>(sideSlots.Count);
        Dictionary<ExperimentSphere, Vector3> sideSphereBaseScales = new Dictionary<ExperimentSphere, Vector3>(sideSlots.Count);
        for (int i = 0; i < sideSlots.Count; i++)
        {
            PagodaTargetSlot slot = sideSlots[i];
            if (slot == null)
            {
                continue;
            }

            sideSlotBaseScales[slot] = GetOrCacheSlotBaseScale(slot);

            if (slot.CurrentSphere != null && !sideSphereBaseScales.ContainsKey(slot.CurrentSphere))
            {
                sideSphereBaseScales[slot.CurrentSphere] = slot.CurrentSphere.transform.localScale;
            }
        }

        if (disableSideInteractionsWhenFading)
        {
            for (int i = 0; i < sideSlots.Count; i++)
            {
                PagodaTargetSlot slot = sideSlots[i];
                if (slot == null)
                {
                    continue;
                }

                slot.SetInteractionEnabled(false);
                if (slot.CurrentSphere != null)
                {
                    slot.CurrentSphere.SetInteractionEnabled(false, false);
                }
            }
        }

        float delay = startSideFadeImmediately ? 0f : Mathf.Max(0f, sideFadeStartDelaySeconds);
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        for (int i = 0; i < sideSlots.Count; i++)
        {
            PagodaTargetSlot slot = sideSlots[i];
            if (slot == null)
            {
                continue;
            }

            slot.SetUseTransparentFadeOverride(true);
            slot.SetVisualAlpha(1f);
        }

        float duration = Mathf.Max(0.05f, sideFadeDurationSeconds);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float normalized = Mathf.Clamp01(elapsed / duration);
            float fadeProgress = EvaluateFadeProgress(normalized);
            float alpha = 1f - fadeProgress;
            ApplySideFadeAlpha(sideSlots, alpha, sideSlotBaseScales, sideSphereBaseScales);
            elapsed += Time.deltaTime;
            yield return null;
        }

        ApplySideFadeAlpha(sideSlots, 0f, sideSlotBaseScales, sideSphereBaseScales);

        for (int i = 0; i < sideSlots.Count; i++)
        {
            PagodaTargetSlot slot = sideSlots[i];
            if (slot == null)
            {
                continue;
            }

            if (slot.CurrentSphere != null)
            {
                Destroy(slot.CurrentSphere.gameObject);
            }

            slot.ClearState();
            slot.gameObject.SetActive(false);
        }
    }

    private void ApplySideFadeAlpha(
        List<PagodaTargetSlot> sideSlots,
        float alpha,
        Dictionary<PagodaTargetSlot, Vector3> sideSlotBaseScales,
        Dictionary<ExperimentSphere, Vector3> sideSphereBaseScales)
    {
        float clampedAlpha = Mathf.Clamp01(alpha);
        float fadeProgress = 1f - clampedAlpha;
        float opacityAlpha = 1f - Mathf.Pow(fadeProgress, Mathf.Max(0.1f, sideOpacityFadeSharpness));
        opacityAlpha = Mathf.Clamp01(opacityAlpha);
        float clampedEndScale = Mathf.Clamp(sideFadeEndScaleMultiplier, 0.01f, 1f);
        float scaleMultiplier = useScaleAssistForSideFade
            ? Mathf.Lerp(clampedEndScale, 1f, clampedAlpha)
            : 1f;

        for (int i = 0; i < sideSlots.Count; i++)
        {
            PagodaTargetSlot slot = sideSlots[i];
            if (slot == null)
            {
                continue;
            }

            slot.SetVisualAlpha(opacityAlpha);
            if (sideSlotBaseScales != null && sideSlotBaseScales.TryGetValue(slot, out Vector3 slotBaseScale))
            {
                slot.transform.localScale = slotBaseScale * scaleMultiplier;
            }

            if (slot.CurrentSphere != null)
            {
                slot.CurrentSphere.SetVisualAlpha(opacityAlpha);
                if (sideSphereBaseScales != null && sideSphereBaseScales.TryGetValue(slot.CurrentSphere, out Vector3 sphereBaseScale))
                {
                    slot.CurrentSphere.transform.localScale = sphereBaseScale * scaleMultiplier;
                }
            }
        }
    }

    private void CacheMiddleSlotColor()
    {
        List<PagodaTargetSlot> validSlots = GetValidSlots(roundTemplate);
        if (validSlots.Count == 0)
        {
            return;
        }

        int middleIndex = GetPersistentSlotIndex(validSlots);
        lastMiddleSlotColor = validSlots[middleIndex].TargetColor;
        hasLastMiddleSlotColor = true;
    }

    private void DestroySlotSphere(PagodaTargetSlot slot)
    {
        if (slot == null || slot.CurrentSphere == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(slot.CurrentSphere.gameObject);
        }
        else
        {
            DestroyImmediate(slot.CurrentSphere.gameObject);
        }
    }

    private void DestroyOwnedRoundSpheresForOperatorSkip()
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

    private void RestoreSlotPresentation()
    {
        if (roundTemplate == null || roundTemplate.Slots == null)
        {
            return;
        }

        for (int i = 0; i < roundTemplate.Slots.Length; i++)
        {
            PagodaTargetSlot slot = roundTemplate.Slots[i];
            if (slot == null)
            {
                continue;
            }

            EnsureSlotHierarchyActive(slot.transform);
            slot.gameObject.SetActive(true);
            slot.SetUseTransparentFadeOverride(false);
            slot.transform.localPosition = GetOrCacheSlotBaseLocalPosition(slot);
            slot.transform.localScale = GetOrCacheSlotBaseScale(slot);
            slot.SetVisualAlpha(1f);
            slot.SetInteractionEnabled(true);
            slot.ClearVisualColorOverride();
            slot.RefreshVisuals();
        }
    }

    private void AssignRandomSlotColors(PagodaRoundDefinition round, int roundIndex)
    {
        List<PagodaTargetSlot> validSlots = GetValidSlots(round);
        if (validSlots.Count == 0)
        {
            return;
        }

        List<ExperimentSphereColor> previousColors = new List<ExperimentSphereColor>(validSlots.Count);
        for (int i = 0; i < validSlots.Count; i++)
        {
            previousColors.Add(validSlots[i].TargetColor);
        }

        List<ExperimentSphereColor> roundColors = BuildRoundPrimaryColorSet(validSlots.Count);
        if (roundIndex > 0 && forceAllSlotsToChangeColorOnNextRound)
        {
            roundColors = EnsurePerSlotColorChange(roundColors, previousColors);
        }

        for (int i = 0; i < validSlots.Count; i++)
        {
            validSlots[i].SetTargetColor(roundColors[i]);
        }

        int middleIndex = GetPersistentSlotIndex(validSlots);
        lastMiddleSlotColor = validSlots[middleIndex].TargetColor;
        hasLastMiddleSlotColor = true;
    }

    private int[] BuildStartPointColorMapping(PagodaRoundDefinition round, List<PagodaTargetSlot> slots)
    {
        int count = slots.Count;
        int[] forbidden = new int[count];

        for (int i = 0; i < count; i++)
        {
            Transform startPoint = GetStartPoint(round, i, slots[i].SnapPoint);
            Vector3 anchor = startPoint != null
                ? startPoint.position
                : slots[i].SnapPoint.position;
            forbidden[i] = FindNearestSlotIndex(anchor, slots);
        }

        int[] mapping = new int[count];
        for (int i = 0; i < count; i++)
        {
            mapping[i] = i;
        }

        if (count <= 1)
        {
            return mapping;
        }

        for (int attempt = 0; attempt < 64; attempt++)
        {
            Shuffle(mapping);
            if (IsMappingValid(mapping, forbidden))
            {
                return mapping;
            }
        }

        for (int shift = 1; shift < count; shift++)
        {
            for (int i = 0; i < count; i++)
            {
                mapping[i] = (i + shift) % count;
            }

            if (IsMappingValid(mapping, forbidden))
            {
                return mapping;
            }
        }

        // Fallback: ensure behavior stays deterministic even in degenerate layouts.
        return BuildDerangement(count);
    }

    private bool IsMappingValid(int[] mapping, int[] forbidden)
    {
        if (mapping == null || forbidden == null || mapping.Length != forbidden.Length)
        {
            return false;
        }

        for (int i = 0; i < mapping.Length; i++)
        {
            if (mapping[i] == forbidden[i])
            {
                return false;
            }
        }

        return true;
    }

    private int FindNearestSlotIndex(Vector3 position, List<PagodaTargetSlot> slots)
    {
        int bestIndex = 0;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < slots.Count; i++)
        {
            PagodaTargetSlot slot = slots[i];
            if (slot == null || slot.SnapPoint == null)
            {
                continue;
            }

            float sqrDistance = (slot.SnapPoint.position - position).sqrMagnitude;
            if (sqrDistance < bestDistance)
            {
                bestDistance = sqrDistance;
                bestIndex = i;
            }
        }

        return bestIndex;
    }

    private int GetPersistentSlotIndex(List<PagodaTargetSlot> slots)
    {
        if (slots == null || slots.Count == 0)
        {
            return 0;
        }

        if (persistentSlotAfterCompletion != null)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] == persistentSlotAfterCompletion)
                {
                    return i;
                }
            }
        }

        int pagodaTwoIndex = FindSlotByNameHeuristic(slots, "Pagoda (2)");
        if (pagodaTwoIndex >= 0)
        {
            return pagodaTwoIndex;
        }

        return GetMiddleSlotIndex(slots);
    }

    private int FindSlotByNameHeuristic(List<PagodaTargetSlot> slots, string preferredName)
    {
        if (slots == null || slots.Count == 0)
        {
            return -1;
        }

        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] == null)
            {
                continue;
            }

            string slotName = slots[i].name;
            if (string.IsNullOrWhiteSpace(slotName))
            {
                continue;
            }

            if (slotName.Equals(preferredName, System.StringComparison.OrdinalIgnoreCase)
                || slotName.EndsWith("(2)", System.StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private List<ExperimentSphereColor> BuildRoundPrimaryColorSet(int slotCount)
    {
        List<ExperimentSphereColor> colors = new List<ExperimentSphereColor>(PrimaryColorIds);
        Shuffle(colors);

        if (slotCount <= colors.Count)
        {
            return colors.GetRange(0, slotCount);
        }

        while (colors.Count < slotCount)
        {
            colors.Add(PrimaryColorIds[Random.Range(0, PrimaryColorIds.Length)]);
        }

        return colors;
    }

    private List<ExperimentSphereColor> EnsurePerSlotColorChange(List<ExperimentSphereColor> candidate, List<ExperimentSphereColor> previous)
    {
        if (candidate == null || previous == null || candidate.Count != previous.Count || candidate.Count <= 1)
        {
            return candidate;
        }

        if (IsPerSlotDifferent(candidate, previous))
        {
            return candidate;
        }

        // First try random reshuffles.
        List<ExperimentSphereColor> shuffled = new List<ExperimentSphereColor>(candidate);
        for (int attempt = 0; attempt < 24; attempt++)
        {
            Shuffle(shuffled);
            if (IsPerSlotDifferent(shuffled, previous))
            {
                return new List<ExperimentSphereColor>(shuffled);
            }
        }

        // Deterministic fallback: cyclic shift by 1.
        List<ExperimentSphereColor> rotated = new List<ExperimentSphereColor>(candidate.Count);
        for (int i = 0; i < candidate.Count; i++)
        {
            rotated.Add(candidate[(i + 1) % candidate.Count]);
        }

        if (IsPerSlotDifferent(rotated, previous))
        {
            return rotated;
        }

        // Last fallback: keep candidate if no perfect derangement exists.
        return candidate;
    }

    private bool IsPerSlotDifferent(List<ExperimentSphereColor> a, List<ExperimentSphereColor> b)
    {
        if (a == null || b == null || a.Count != b.Count)
        {
            return false;
        }

        for (int i = 0; i < a.Count; i++)
        {
            if (a[i] == b[i])
            {
                return false;
            }
        }

        return true;
    }

    private Color[] CaptureSlotColors(List<PagodaTargetSlot> slots)
    {
        Color[] colors = new Color[slots.Count];
        for (int i = 0; i < slots.Count; i++)
        {
            colors[i] = slots[i] != null
                ? slots[i].GetResolvedTargetColor()
                : Color.white;
        }

        return colors;
    }

    private IEnumerator AnimateSlotColorTransition(List<PagodaTargetSlot> slots, Color[] fromColors)
    {
        if (slots == null || fromColors == null || slots.Count == 0 || slots.Count != fromColors.Length)
        {
            yield break;
        }

        float duration = Mathf.Max(0.01f, colorTransitionDurationSeconds);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            float easedT = Mathf.SmoothStep(0f, 1f, t);

            for (int i = 0; i < slots.Count; i++)
            {
                PagodaTargetSlot slot = slots[i];
                if (slot == null)
                {
                    continue;
                }

                Color toColor = slot.GetResolvedTargetColor();
                slot.SetVisualColorOverride(Color.Lerp(fromColors[i], toColor, easedT));
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] == null)
            {
                continue;
            }

            slots[i].ClearVisualColorOverride();
            slots[i].RefreshVisuals();
        }

        colorTransitionRoutine = null;
    }

    private float EvaluateFadeProgress(float normalizedProgress)
    {
        float t = Mathf.Clamp01(normalizedProgress);
        return sideFadeCurve == FadeCurve.SmoothStep
            ? Mathf.SmoothStep(0f, 1f, t)
            : t;
    }

    private int GetMiddleSlotIndex(List<PagodaTargetSlot> slots)
    {
        int bestIndex = 0;
        float bestScore = float.MaxValue;

        for (int i = 0; i < slots.Count; i++)
        {
            PagodaTargetSlot slot = slots[i];
            if (slot == null)
            {
                continue;
            }

            Vector3 local = transform.InverseTransformPoint(slot.SnapPoint.position);
            float score = Mathf.Abs(local.x);
            if (score < bestScore)
            {
                bestScore = score;
                bestIndex = i;
            }
        }

        return bestIndex;
    }

    private void AssignSlotOwners()
    {
        if (roundTemplate == null || roundTemplate.Slots == null)
        {
            return;
        }

        for (int i = 0; i < roundTemplate.Slots.Length; i++)
        {
            if (roundTemplate.Slots[i] != null)
            {
                GetOrCacheSlotBaseScale(roundTemplate.Slots[i]);
                GetOrCacheSlotBaseLocalPosition(roundTemplate.Slots[i]);
                roundTemplate.Slots[i].SetOwner(this);
            }
        }
    }

    private Vector3 GetOrCacheSlotBaseScale(PagodaTargetSlot slot)
    {
        if (slot == null)
        {
            return Vector3.one;
        }

        if (!slotBaseScales.TryGetValue(slot, out Vector3 baseScale))
        {
            baseScale = slot.transform.localScale;
            slotBaseScales[slot] = baseScale;
        }

        return baseScale;
    }

    private Vector3 GetOrCacheSlotBaseLocalPosition(PagodaTargetSlot slot)
    {
        if (slot == null)
        {
            return Vector3.zero;
        }

        if (!slotBaseLocalPositions.TryGetValue(slot, out Vector3 baseLocalPosition))
        {
            baseLocalPosition = slot.transform.localPosition;
            slotBaseLocalPositions[slot] = baseLocalPosition;
        }

        return baseLocalPosition;
    }

    private static void EnsureSlotHierarchyActive(Transform slotTransform)
    {
        Transform cursor = slotTransform;
        while (cursor != null)
        {
            if (!cursor.gameObject.activeSelf)
            {
                cursor.gameObject.SetActive(true);
            }

            cursor = cursor.parent;
        }
    }

    private List<PagodaTargetSlot> GetValidSlots(PagodaRoundDefinition round)
    {
        List<PagodaTargetSlot> validSlots = new List<PagodaTargetSlot>();
        if (round == null || round.Slots == null)
        {
            return validSlots;
        }

        for (int i = 0; i < round.Slots.Length; i++)
        {
            if (round.Slots[i] != null)
            {
                validSlots.Add(round.Slots[i]);
            }
        }

        return validSlots;
    }

    private Transform GetStartPoint(PagodaRoundDefinition round, int index, Transform fallback)
    {
        if (round != null && round.StartPoints != null && index >= 0 && index < round.StartPoints.Length && round.StartPoints[index] != null)
        {
            return round.StartPoints[index];
        }

        return fallback;
    }

    private Transform GetResetPoint(PagodaRoundDefinition round, int index, Transform fallback)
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

    private IEnumerator FlyPagodaSphereToStart(ExperimentSphere sphere, Transform startPoint, float flyDuration, float flyArcHeight)
    {
        yield return FlySphereToStartPoint(sphere, startPoint, flyDuration, flyArcHeight);

        pendingEntranceFlights = Mathf.Max(0, pendingEntranceFlights - 1);
        if (State == MiniGameState.Spawning && pendingEntranceFlights == 0)
        {
            MarkRoundReady();
        }
    }

    private void ApplyRoundFlightOverrides(ref float flyDuration, ref float flyArcHeight)
    {
        if (!overrideRoundFlightSettings)
        {
            return;
        }

        flyDuration = Mathf.Max(0.01f, overriddenFlyDurationSeconds);
        flyArcHeight = overriddenFlyArcHeight;
    }

    private int[] BuildDerangement(int count)
    {
        int[] mapping = new int[count];

        if (count <= 1)
        {
            for (int i = 0; i < count; i++)
            {
                mapping[i] = i;
            }

            return mapping;
        }

        for (int i = 0; i < count; i++)
        {
            mapping[i] = i;
        }

        for (int attempt = 0; attempt < 32; attempt++)
        {
            Shuffle(mapping);

            bool isDerangement = true;
            for (int i = 0; i < count; i++)
            {
                if (mapping[i] == i)
                {
                    isDerangement = false;
                    break;
                }
            }

            if (isDerangement)
            {
                return mapping;
            }
        }

        for (int i = 0; i < count; i++)
        {
            mapping[i] = (i + 1) % count;
        }

        return mapping;
    }

    private void Shuffle(int[] values)
    {
        for (int i = values.Length - 1; i > 0; i--)
        {
            int swapIndex = Random.Range(0, i + 1);
            int temp = values[i];
            values[i] = values[swapIndex];
            values[swapIndex] = temp;
        }
    }

    private void Shuffle(List<ExperimentSphereColor> values)
    {
        for (int i = values.Count - 1; i > 0; i--)
        {
            int swapIndex = Random.Range(0, i + 1);
            ExperimentSphereColor temp = values[i];
            values[i] = values[swapIndex];
            values[swapIndex] = temp;
        }
    }
}
