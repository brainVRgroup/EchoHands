using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class PoolPartyTargetZone : MonoBehaviour
{
    private static readonly string[] FadeColorPropertyCandidates =
    {
        "_BaseColor",
        "_Color",
        "_TintColor"
    };

    private static readonly string[] FadeAlphaPropertyCandidates =
    {
        "_Alpha",
        "_Opacity",
        "_SurfaceOpacity",
        "_Transparency",
        "_Fade"
    };

    private struct VisualMaterialFadeState
    {
        public Renderer renderer;
        public int materialIndex;
        public string colorPropertyName;
        public Color baseColor;
        public string alphaPropertyName;
        public float baseAlpha;
    }

    [SerializeField] private Transform landingPoint;
    [SerializeField] private Renderer[] renderers;
    [SerializeField] private ExperimentSphereColor zoneColor = ExperimentSphereColor.Red;
    [SerializeField] private bool colorizeRenderersFromZone = true;
    [Header("Ring Visual Motion")]
    [SerializeField] private bool animateVisualMotion = true;
    [SerializeField] private Transform[] visualMotionRoots;
    [SerializeField] private float appearStartYOffset = -0.15f;
    [SerializeField, Min(0.01f)] private float appearDurationSeconds = 0.8f;
    [SerializeField, Min(0f)] private float appearOvershootHeight = 0.03f;
    [SerializeField, Min(0.01f)] private float appearSettleDurationSeconds = 0.2f;
    [SerializeField, Min(0f)] private float bobAmplitude = 0.02f;
    [SerializeField, Min(0f)] private float bobSpeed = 1.7f;
    [SerializeField, Min(0f)] private float bobBlendInSeconds = 0.25f;
    [SerializeField] private bool randomizeBobPhase;
    [Header("Ring Mesh Fade")]
    [SerializeField] private bool fadeRingMeshesOnAppear = true;
    [SerializeField, Range(0f, 1f)] private float appearStartOpacity = 0f;
    [SerializeField, Min(0.01f)] private float appearOpacityDurationSeconds = 1.4f;
    [SerializeField, Min(0.1f)] private float appearOpacityEasePower = 2f;
    [SerializeField] private bool hideRingMeshesUntilRevealStart = true;
    [Header("Ring Exit Motion")]
    [SerializeField] private bool animateVisualSinkOnGameComplete = true;
    [SerializeField] private float sinkEndYOffset = -1.1f;
    [SerializeField, Min(0.01f)] private float sinkDurationSeconds = 3f;
    [SerializeField] private bool sinkAffectsOpacity = false;
    [SerializeField, Range(0f, 1f)] private float sinkEndOpacity = 0f;
    [SerializeField, Min(0.01f)] private float sinkOpacityDurationSeconds = 0.8f;
    [SerializeField, Min(0.1f)] private float sinkOpacityEasePower = 1.4f;
    [SerializeField] private bool disableRenderersAfterSink = false;

    private PoolPartyGameController owner;
    private readonly List<Transform> resolvedVisualRoots = new List<Transform>();
    private readonly List<Vector3> baseLocalPositions = new List<Vector3>();
    private readonly List<Renderer> resolvedVisualRenderers = new List<Renderer>();
    private readonly List<VisualMaterialFadeState> visualMaterialFadeStates = new List<VisualMaterialFadeState>();
    private Coroutine visualMotionRoutine;
    private MaterialPropertyBlock propertyBlock;
    private float currentMeshOpacity = 1f;
    private bool visualsReadyForScoring = true;

    public ExperimentSphereColor ZoneColor => zoneColor;
    public Transform LandingPoint => landingPoint != null ? landingPoint : transform;
    public bool IsReadyForScoring => !animateVisualMotion || visualsReadyForScoring;

    private void Awake()
    {
        EnsureRenderers();
        ApplyColor();
        visualsReadyForScoring = !animateVisualMotion;
    }

    public void SetOwner(PoolPartyGameController controller)
    {
        owner = controller;
    }

    public void StartVisualMotion(float startDelaySeconds)
    {
        visualsReadyForScoring = !animateVisualMotion;
        if (!animateVisualMotion)
        {
            return;
        }

        ResolveVisualMotionRoots();
        if (resolvedVisualRoots.Count == 0)
        {
            visualsReadyForScoring = true;
            return;
        }

        StopVisualMotion(false);
        CaptureBaseVisualPositions();
        CaptureVisualRenderersAndFadeState();
        visualMotionRoutine = StartCoroutine(VisualMotionRoutine(Mathf.Max(0f, startDelaySeconds)));
    }

    public void StopVisualMotion(bool resetToBase)
    {
        visualsReadyForScoring = !animateVisualMotion;
        if (visualMotionRoutine != null)
        {
            StopCoroutine(visualMotionRoutine);
            visualMotionRoutine = null;
        }

        if (resetToBase)
        {
            ResetVisualsToBasePositions();
        }

        ClearVisualFadeOverrides();
        SetVisualRenderersEnabled(true);
    }

    public void RefreshVisuals()
    {
        ApplyColor();
    }

    public float GetVisualSinkDurationHint()
    {
        if (!animateVisualSinkOnGameComplete)
        {
            return 0f;
        }

        float motionDuration = Mathf.Max(0f, sinkDurationSeconds);
        if (!sinkAffectsOpacity)
        {
            return motionDuration;
        }

        return Mathf.Max(motionDuration, Mathf.Max(0f, sinkOpacityDurationSeconds));
    }

    public void StartVisualSink(float startDelaySeconds)
    {
        visualsReadyForScoring = false;
        if (!animateVisualSinkOnGameComplete)
        {
            return;
        }

        ResolveVisualMotionRoots();
        if (resolvedVisualRoots.Count == 0)
        {
            return;
        }

        if (baseLocalPositions.Count != resolvedVisualRoots.Count)
        {
            CaptureBaseVisualPositions();
        }

        if (resolvedVisualRenderers.Count == 0)
        {
            CaptureVisualRenderersAndFadeState();
        }

        if (visualMotionRoutine != null)
        {
            StopCoroutine(visualMotionRoutine);
            visualMotionRoutine = null;
        }

        SetVisualRenderersEnabled(true);
        visualMotionRoutine = StartCoroutine(VisualSinkRoutine(Mathf.Max(0f, startDelaySeconds)));
    }

    public void ForceHideForOperatorSkip()
    {
        visualsReadyForScoring = false;
        if (visualMotionRoutine != null)
        {
            StopCoroutine(visualMotionRoutine);
            visualMotionRoutine = null;
        }

        ResolveVisualMotionRoots();
        if (resolvedVisualRoots.Count > 0)
        {
            if (baseLocalPositions.Count != resolvedVisualRoots.Count)
            {
                CaptureBaseVisualPositions();
            }

            OffsetVisuals(sinkEndYOffset);
        }

        CaptureVisualRenderersAndFadeState();
        SetVisualMeshOpacity(sinkAffectsOpacity ? sinkEndOpacity : 0f);
        SetVisualRenderersEnabled(false);
    }

    public void SnapSphere(ExperimentSphere sphere)
    {
        if (sphere == null)
        {
            return;
        }

        Rigidbody body = sphere.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }

        sphere.transform.SetPositionAndRotation(LandingPoint.position, LandingPoint.rotation);
    }

    public void HandleSphereEntered(ExperimentSphere sphere)
    {
        if (sphere == null)
        {
            return;
        }

        owner?.HandleZoneEntered(this, sphere);
    }

    private void ApplyColor()
    {
        if (!colorizeRenderersFromZone)
        {
            return;
        }

        EnsureRenderers();
        Color color = ExperimentSphereColorLibrary.GetTargetColor(zoneColor);

        if (renderers == null)
        {
            return;
        }

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
            {
                continue;
            }

            Material material = renderer.material;
            material.SetColor("_Color", color);
            material.SetColor("_BaseColor", color);
        }
    }

    private IEnumerator VisualMotionRoutine(float startDelaySeconds)
    {
        bool shouldHideUntilReveal = hideRingMeshesUntilRevealStart && startDelaySeconds > 0.01f;
        if (shouldHideUntilReveal)
        {
            SetVisualRenderersEnabled(false);
        }

        if (startDelaySeconds > 0f)
        {
            yield return new WaitForSeconds(startDelaySeconds);
        }

        OffsetVisuals(appearStartYOffset);
        SetVisualMeshOpacity(appearStartOpacity);
        if (shouldHideUntilReveal)
        {
            SetVisualRenderersEnabled(true);
        }

        float riseDuration = Mathf.Max(0.01f, appearDurationSeconds);
        float settleDuration = Mathf.Max(0.01f, appearSettleDurationSeconds);
        float opacityDuration = Mathf.Max(0.01f, appearOpacityDurationSeconds);
        float elapsed = 0f;
        float opacityElapsed = 0f;

        while (elapsed < riseDuration)
        {
            float t = Mathf.Clamp01(elapsed / riseDuration);
            float eased = EaseOutCubic(t);
            float yOffset = Mathf.Lerp(appearStartYOffset, appearOvershootHeight, eased);
            OffsetVisuals(yOffset);
            SetVisualMeshOpacity(EvaluateOpacity(opacityElapsed, opacityDuration));
            elapsed += Time.deltaTime;
            opacityElapsed += Time.deltaTime;
            yield return null;
        }

        OffsetVisuals(appearOvershootHeight);

        elapsed = 0f;
        while (elapsed < settleDuration)
        {
            float t = Mathf.Clamp01(elapsed / settleDuration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            float yOffset = Mathf.Lerp(appearOvershootHeight, 0f, eased);
            OffsetVisuals(yOffset);
            SetVisualMeshOpacity(EvaluateOpacity(opacityElapsed, opacityDuration));
            elapsed += Time.deltaTime;
            opacityElapsed += Time.deltaTime;
            yield return null;
        }

        OffsetVisuals(0f);
        SetVisualMeshOpacity(1f);
        visualsReadyForScoring = true;

        float phase = randomizeBobPhase ? Random.value * Mathf.PI * 2f : 0f;
        float bobElapsed = 0f;

        while (true)
        {
            float blend = bobBlendInSeconds <= 0f
                ? 1f
                : Mathf.Clamp01(bobElapsed / bobBlendInSeconds);
            blend = Mathf.SmoothStep(0f, 1f, blend);

            float bobOffset = Mathf.Sin((bobElapsed * bobSpeed) + phase) * bobAmplitude * blend;
            OffsetVisuals(bobOffset);
            bobElapsed += Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator VisualSinkRoutine(float startDelaySeconds)
    {
        if (startDelaySeconds > 0f)
        {
            yield return new WaitForSeconds(startDelaySeconds);
        }

        if (resolvedVisualRoots.Count == 0 || baseLocalPositions.Count == 0)
        {
            visualMotionRoutine = null;
            yield break;
        }

        float startOffset = resolvedVisualRoots[0].localPosition.y - baseLocalPositions[0].y;
        float motionDuration = Mathf.Max(0.01f, sinkDurationSeconds);
        float opacityDuration = Mathf.Max(0.01f, sinkOpacityDurationSeconds);
        float startOpacity = currentMeshOpacity;
        float elapsed = 0f;

        while (elapsed < motionDuration)
        {
            float t = Mathf.Clamp01(elapsed / motionDuration);
            float moveEase = Mathf.SmoothStep(0f, 1f, t);
            float yOffset = Mathf.Lerp(startOffset, sinkEndYOffset, moveEase);
            OffsetVisuals(yOffset);

            if (sinkAffectsOpacity)
            {
                float opacityT = Mathf.Clamp01(elapsed / opacityDuration);
                float opacityEase = 1f - Mathf.Pow(opacityT, Mathf.Max(0.1f, sinkOpacityEasePower));
                float opacity = Mathf.Lerp(sinkEndOpacity, startOpacity, opacityEase);
                SetVisualMeshOpacity(opacity);
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        OffsetVisuals(sinkEndYOffset);
        if (sinkAffectsOpacity)
        {
            SetVisualMeshOpacity(sinkEndOpacity);
        }
        else
        {
            SetVisualMeshOpacity(startOpacity);
        }

        if (sinkAffectsOpacity && disableRenderersAfterSink && sinkEndOpacity <= 0.001f)
        {
            SetVisualRenderersEnabled(false);
        }

        visualMotionRoutine = null;
    }

    private float EvaluateOpacity(float elapsed, float duration)
    {
        float t = duration <= 0.01f ? 1f : Mathf.Clamp01(elapsed / duration);
        float eased = Mathf.Pow(t, Mathf.Max(0.1f, appearOpacityEasePower));
        return Mathf.Lerp(appearStartOpacity, 1f, eased);
    }

    private static float EaseOutCubic(float t)
    {
        float clamped = Mathf.Clamp01(t);
        float oneMinusT = 1f - clamped;
        return 1f - (oneMinusT * oneMinusT * oneMinusT);
    }

    private void ResolveVisualMotionRoots()
    {
        resolvedVisualRoots.Clear();

        if (visualMotionRoots != null && visualMotionRoots.Length > 0)
        {
            for (int i = 0; i < visualMotionRoots.Length; i++)
            {
                if (visualMotionRoots[i] != null)
                {
                    resolvedVisualRoots.Add(visualMotionRoots[i]);
                }
            }
        }

        if (resolvedVisualRoots.Count > 0)
        {
            return;
        }

        Transform namedRoot = transform.Find("RingVisual");
        if (namedRoot != null)
        {
            resolvedVisualRoots.Add(namedRoot);
            return;
        }

        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child == null)
            {
                continue;
            }

            string childName = child.name ?? string.Empty;
            if (childName.IndexOf("ring", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                resolvedVisualRoots.Add(child);
            }
        }
    }

    private void CaptureBaseVisualPositions()
    {
        baseLocalPositions.Clear();
        for (int i = 0; i < resolvedVisualRoots.Count; i++)
        {
            baseLocalPositions.Add(resolvedVisualRoots[i].localPosition);
        }
    }

    private void CaptureVisualRenderersAndFadeState()
    {
        resolvedVisualRenderers.Clear();
        visualMaterialFadeStates.Clear();

        for (int i = 0; i < resolvedVisualRoots.Count; i++)
        {
            Transform root = resolvedVisualRoots[i];
            if (root == null)
            {
                continue;
            }

            Renderer[] childRenderers = root.GetComponentsInChildren<Renderer>(true);
            for (int j = 0; j < childRenderers.Length; j++)
            {
                Renderer renderer = childRenderers[j];
                if (renderer == null || resolvedVisualRenderers.Contains(renderer))
                {
                    continue;
                }

                resolvedVisualRenderers.Add(renderer);
                CacheRendererFadeState(renderer);
            }
        }
    }

    private void CacheRendererFadeState(Renderer renderer)
    {
        if (renderer == null)
        {
            return;
        }

        Material[] materials = renderer.sharedMaterials;
        for (int i = 0; i < materials.Length; i++)
        {
            Material material = materials[i];
            if (material == null)
            {
                continue;
            }

            string colorPropertyName = FindFirstExistingProperty(material, FadeColorPropertyCandidates);
            string alphaPropertyName = FindFirstExistingProperty(material, FadeAlphaPropertyCandidates);

            Color baseColor = Color.white;
            if (!string.IsNullOrEmpty(colorPropertyName))
            {
                baseColor = material.GetColor(colorPropertyName);
            }

            float baseAlpha = 1f;
            if (!string.IsNullOrEmpty(alphaPropertyName))
            {
                baseAlpha = material.GetFloat(alphaPropertyName);
            }

            visualMaterialFadeStates.Add(new VisualMaterialFadeState
            {
                renderer = renderer,
                materialIndex = i,
                colorPropertyName = colorPropertyName,
                baseColor = baseColor,
                alphaPropertyName = alphaPropertyName,
                baseAlpha = baseAlpha
            });
        }
    }

    private static string FindFirstExistingProperty(Material material, string[] candidates)
    {
        if (material == null || candidates == null)
        {
            return null;
        }

        for (int i = 0; i < candidates.Length; i++)
        {
            string candidate = candidates[i];
            if (!string.IsNullOrEmpty(candidate) && material.HasProperty(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private void SetVisualMeshOpacity(float opacity)
    {
        if (!fadeRingMeshesOnAppear || visualMaterialFadeStates.Count == 0)
        {
            return;
        }

        float clamped = Mathf.Clamp01(opacity);
        currentMeshOpacity = clamped;
        if (propertyBlock == null)
        {
            propertyBlock = new MaterialPropertyBlock();
        }

        for (int i = 0; i < visualMaterialFadeStates.Count; i++)
        {
            VisualMaterialFadeState state = visualMaterialFadeStates[i];
            if (state.renderer == null)
            {
                continue;
            }

            propertyBlock.Clear();
            state.renderer.GetPropertyBlock(propertyBlock, state.materialIndex);

            if (!string.IsNullOrEmpty(state.colorPropertyName))
            {
                Color color = state.baseColor;
                color.a = state.baseColor.a * clamped;
                propertyBlock.SetColor(state.colorPropertyName, color);
            }

            if (!string.IsNullOrEmpty(state.alphaPropertyName))
            {
                propertyBlock.SetFloat(state.alphaPropertyName, state.baseAlpha * clamped);
            }

            state.renderer.SetPropertyBlock(propertyBlock, state.materialIndex);
        }
    }

    private void ClearVisualFadeOverrides()
    {
        if (!fadeRingMeshesOnAppear || resolvedVisualRenderers.Count == 0)
        {
            return;
        }

        for (int i = 0; i < resolvedVisualRenderers.Count; i++)
        {
            Renderer renderer = resolvedVisualRenderers[i];
            if (renderer == null)
            {
                continue;
            }

            int materialCount = renderer.sharedMaterials != null ? renderer.sharedMaterials.Length : 0;
            for (int m = 0; m < materialCount; m++)
            {
                renderer.SetPropertyBlock(null, m);
            }
        }
    }

    private void SetVisualRenderersEnabled(bool enabled)
    {
        if (resolvedVisualRenderers.Count == 0)
        {
            return;
        }

        for (int i = 0; i < resolvedVisualRenderers.Count; i++)
        {
            Renderer renderer = resolvedVisualRenderers[i];
            if (renderer != null)
            {
                renderer.enabled = enabled;
            }
        }
    }

    private void OffsetVisuals(float yOffset)
    {
        for (int i = 0; i < resolvedVisualRoots.Count; i++)
        {
            if (resolvedVisualRoots[i] == null || i >= baseLocalPositions.Count)
            {
                continue;
            }

            Vector3 basePosition = baseLocalPositions[i];
            resolvedVisualRoots[i].localPosition = new Vector3(basePosition.x, basePosition.y + yOffset, basePosition.z);
        }
    }

    private void ResetVisualsToBasePositions()
    {
        if (resolvedVisualRoots.Count == 0 || baseLocalPositions.Count == 0)
        {
            return;
        }

        for (int i = 0; i < resolvedVisualRoots.Count; i++)
        {
            if (resolvedVisualRoots[i] == null || i >= baseLocalPositions.Count)
            {
                continue;
            }

            resolvedVisualRoots[i].localPosition = baseLocalPositions[i];
        }
    }

    private void OnDisable()
    {
        StopVisualMotion(true);
    }

    private void EnsureRenderers()
    {
        if (renderers != null && renderers.Length > 0)
        {
            return;
        }

        Renderer renderer = GetComponentInChildren<Renderer>();
        if (renderer != null)
        {
            renderers = new[] { renderer };
        }
    }
}
