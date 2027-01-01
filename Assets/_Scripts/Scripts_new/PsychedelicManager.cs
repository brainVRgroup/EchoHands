using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections;
using System.Collections.Generic;

public class PsychedelicFadeChannel : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float opacityMultiplier = 1f;

    public float OpacityMultiplier
    {
        get => opacityMultiplier;
        set => opacityMultiplier = Mathf.Clamp01(value);
    }
}

public class PsychedelicManager : MonoBehaviour
{
    private sealed class PoolRuntimeMaterialState
    {
        public Material material;
        public int slotIndex;
        public Color baseColor = Color.white;
        public bool hasBaseColor;
        public Color color = Color.white;
        public bool hasColor;
        public Color emissionColor = Color.black;
        public bool hasEmissionColor;
        public Vector2 baseMapOffset;
        public bool hasBaseMap;
        public Vector2 mainTexOffset;
        public bool hasMainTex;
    }

    public bool autoStartTrip = false;
    public Renderer[] pagodaRenderers;
    public Renderer[] pulsingRenderers;

    [Header("--- Materials ---")]
    public Material fullScreenMat;
    public Material pagodaMat;
    public Material floorMat;

    [Header("--- Global Control ---")]
    [Range(0, 1)] public float currentIntensity = 0f;
    public float rampUpDuration = 5.0f;
    public float rampDownDuration = 2.0f;

    [Header("--- Success Glow ---")]
    [Range(0, 1)] public float successGlowIntensity = 0f; // New variable for the flash
    public float maxSuccessEmission = 5.0f; // How bright the pagoda gets

    [Header("--- Pagoda Settings (Statue) ---")]
    public float pagodaMaxColor = 0.4f;
    public float pagodaMaxOpacity = 1.0f;

    [Header("--- Pulse Settings (Table / Statues) ---")]
    [Range(0f, 1f)] public float pulseMinColorStrength = 0.3f;
    [Range(0f, 1f)] public float pulseMaxColorStrength = 0.9f;
    [Min(0.01f)] public float pulseCyclesPerSecond = 0.1f;

    [Header("--- Floor Settings (Ground) ---")]
    public float floorMaxColor = 0.8f;
    public float floorMaxOpacity = 1.0f;
    public float floorPulseMinSpiralScale = 300f;
    public float floorPulseMaxSpiralScale = 420f;

    [Header("--- Floor Runtime Binding ---")]
    [SerializeField] private bool bindFloorRenderersAtRuntime = true;

    [Header("--- Pool Surface (Runtime Pulse) ---")]
    [SerializeField] private bool enablePoolSurfacePulse = true;
    [SerializeField] private bool bindPoolSurfaceAtRuntime = true;
    [SerializeField] private string poolSurfaceObjectName = "SM_Floor_exterior5";
    public Color poolSurfaceMinTint = new Color(0.98f, 1f, 1f, 1f);
    public Color poolSurfaceMaxTint = new Color(0.82f, 0.95f, 1f, 1f);
    [Range(0f, 1f)] public float poolSurfaceOilBlend = 0.45f;
    [Range(0f, 1f)] public float poolSurfaceOilSaturation = 0.24f;
    [Min(0.01f)] public float poolSurfaceOilHueSpeed = 0.045f;
    [Min(0f)] public float poolSurfaceOilHueSpan = 0.18f;
    [Min(0f)] public float poolSurfaceDriftAmplitude = 0.01f;
    [Min(0.01f)] public float poolSurfaceDriftSpeed = 0.18f;

    [Header("--- Full Screen Settings (Screen Warp) ---")]
    public float screenMaxWarp = 0.15f;

    [Header("--- Post Processing (Breathing Vignette) ---")]
    [SerializeField] private bool enableBreathingVignette = true;
    [SerializeField] private Volume globalVolume;
    public Color vignettePulseColor = new Color(0.05f, 0.02f, 0.08f, 1f);
    [Range(0f, 1f)] public float vignettePulseMinIntensity = 0.26f;
    [Range(0f, 1f)] public float vignettePulseMaxIntensity = 0.4f;
    [Range(0f, 1f)] public float vignettePulseMinSmoothness = 0.32f;
    [Range(0f, 1f)] public float vignettePulseMaxSmoothness = 0.48f;

    [Header("--- Runtime Safety Pass ---")]
    [SerializeField] private bool enableSceneFadeChannelSafetyPass = true;
    [SerializeField, Min(0.05f)] private float sceneFadePassIntervalSeconds = 0.2f;

    private Coroutine currentRoutine;
    private float nextSceneFadePassTime;
    private readonly List<Material> floorRuntimeMaterials = new List<Material>();
    private readonly List<PoolRuntimeMaterialState> poolRuntimeMaterials = new List<PoolRuntimeMaterialState>();
    private VolumeProfile runtimeVolumeProfile;
    private Vignette runtimeVignette;
    private float baseVignetteIntensity = 0.2f;
    private float baseVignetteSmoothness = 0.2f;
    private Color baseVignetteColor = Color.black;

    private void Awake()
    {
        CacheFloorRuntimeMaterials();
        CachePoolRuntimeMaterials();
        SetupRuntimePostProcessing();

        if (autoStartTrip)
        {
            StartTrip();
        }
    }

    void OnDisable()
    {
        currentIntensity = 0f;
        successGlowIntensity = 0f;
        UpdateMaterials();
        ResetPoolRuntimeMaterials();
        ResetRuntimePostProcessing();
    }

    private void OnDestroy()
    {
        if (runtimeVolumeProfile != null)
        {
            Destroy(runtimeVolumeProfile);
            runtimeVolumeProfile = null;
        }
    }

    void Update()
    {
        UpdateMaterials();
    }

    void UpdateMaterials()
    {
        if (fullScreenMat != null)
            fullScreenMat.SetFloat("_WarpIntensity", currentIntensity * screenMaxWarp);

        if (floorMat != null)
        {
            float floorColorStrength = currentIntensity * floorMaxColor;
            float floorEffectOpacity = currentIntensity * floorMaxOpacity;
            float floorSpiralScale = GetFloorPulseSpiralScale();

            floorMat.SetFloat("_ColorStrength", floorColorStrength);
            floorMat.SetFloat("_EffectOpacity", floorEffectOpacity);
            if (floorMat.HasProperty("_SpiralScale"))
            {
                floorMat.SetFloat("_SpiralScale", floorSpiralScale);
            }

            ApplyFloorRuntimeMaterials(floorColorStrength, floorEffectOpacity, floorSpiralScale);
        }

        UpdatePoolSurfaceMaterials();

        for (int i = 0; i < pagodaRenderers.Length; i++)
        {
            if (pagodaRenderers[i] != null)
            {
                float fadeMultiplier = GetFadeMultiplier(pagodaRenderers[i]);
                ApplyRendererPsychedelia(pagodaRenderers[i], fadeMultiplier, false);
            }
        }

        for (int i = 0; i < pulsingRenderers.Length; i++)
        {
            if (pulsingRenderers[i] != null)
            {
                float fadeMultiplier = GetFadeMultiplier(pulsingRenderers[i]);
                ApplyRendererPsychedelia(pulsingRenderers[i], fadeMultiplier, true);
            }
        }

        // Runtime safety pass: apply fade multiplier to any renderer/channel pair,
        // even if it is not listed in pagodaRenderers.
        if (enableSceneFadeChannelSafetyPass && Time.unscaledTime >= nextSceneFadePassTime)
        {
            ApplySceneFadeChannels();
            nextSceneFadePassTime = Time.unscaledTime + Mathf.Max(0.05f, sceneFadePassIntervalSeconds);
        }

        UpdateBreathingVignette();
    }

    public void StartTrip()
    {
        if (currentRoutine != null) StopCoroutine(currentRoutine);
        currentRoutine = StartCoroutine(RampIntensity(1.0f, rampUpDuration, 0f));
    }

    public void StopTrip()
    {
        if (currentRoutine != null) StopCoroutine(currentRoutine);
        // We set the success glow to 1.0 immediately when the trip stops
        currentRoutine = StartCoroutine(RampIntensity(0.0f, rampDownDuration, 1.0f));
    }

    IEnumerator RampIntensity(float targetIntensity, float duration, float targetGlow)
    {
        float startIntensity = currentIntensity;
        float startGlow = successGlowIntensity;
        float time = 0;

        while (time < duration)
        {
            currentIntensity = Mathf.Lerp(startIntensity, targetIntensity, time / duration);
            successGlowIntensity = Mathf.Lerp(startGlow, 0f, time / duration); // Glow always fades to 0

            // If we just started the "StopTrip", snap the glow to max immediately
            if (targetGlow > 0 && time == 0) successGlowIntensity = targetGlow;

            time += Time.deltaTime;
            yield return null;
        }
        currentIntensity = targetIntensity;
        successGlowIntensity = 0f;
    }

    private void ApplySceneFadeChannels()
    {
        PsychedelicFadeChannel[] channels = FindObjectsByType<PsychedelicFadeChannel>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < channels.Length; i++)
        {
            PsychedelicFadeChannel channel = channels[i];
            if (channel == null)
            {
                continue;
            }

            float fadeMultiplier = Mathf.Clamp01(channel.OpacityMultiplier);

            Renderer directRenderer = channel.GetComponent<Renderer>();
            if (directRenderer != null)
            {
                ApplyRendererFade(directRenderer, fadeMultiplier);
                continue;
            }

            Renderer[] childRenderers = channel.GetComponentsInChildren<Renderer>(true);
            for (int j = 0; j < childRenderers.Length; j++)
            {
                if (childRenderers[j] != null)
                {
                    ApplyRendererFade(childRenderers[j], fadeMultiplier);
                }
            }
        }
    }

    private void ApplyRendererFade(Renderer renderer, float fadeMultiplier)
    {
        if (renderer == null)
        {
            return;
        }

        ApplyRendererPsychedelia(renderer, fadeMultiplier, IsPulsingRenderer(renderer));
    }

    private void ApplyRendererPsychedelia(Renderer renderer, float fadeMultiplier, bool usePulseColorStrength)
    {
        if (renderer == null)
        {
            return;
        }

        Material material = renderer.material;
        if (material == null)
        {
            return;
        }

        if (material.HasProperty("_ColorStrength"))
        {
            material.SetFloat("_ColorStrength", GetTargetColorStrength(usePulseColorStrength) * fadeMultiplier);
        }

        if (material.HasProperty("_EffectOpacity"))
        {
            material.SetFloat("_EffectOpacity", currentIntensity * pagodaMaxOpacity * fadeMultiplier);
        }

        if (material.HasProperty("_EmissionColor"))
        {
            Color glow = Color.white * (successGlowIntensity * maxSuccessEmission * fadeMultiplier);
            material.SetColor("_EmissionColor", glow);
            material.EnableKeyword("_EMISSION");
        }
    }

    private float GetTargetColorStrength(bool usePulseColorStrength)
    {
        if (!usePulseColorStrength)
        {
            return currentIntensity * pagodaMaxColor;
        }

        float pulseT = (Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f * Mathf.Max(0.01f, pulseCyclesPerSecond)) + 1f) * 0.5f;
        float pulsedStrength = Mathf.Lerp(pulseMinColorStrength, pulseMaxColorStrength, pulseT);
        return pulsedStrength * Mathf.Clamp01(currentIntensity);
    }

    private float GetFloorPulseSpiralScale()
    {
        float pulseT = (Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f * Mathf.Max(0.01f, pulseCyclesPerSecond)) + 1f) * 0.5f;
        return Mathf.Lerp(floorPulseMinSpiralScale, floorPulseMaxSpiralScale, pulseT);
    }

    private bool IsPulsingRenderer(Renderer renderer)
    {
        if (renderer == null || pulsingRenderers == null)
        {
            return false;
        }

        for (int i = 0; i < pulsingRenderers.Length; i++)
        {
            if (pulsingRenderers[i] == renderer)
            {
                return true;
            }
        }

        return false;
    }

    private float GetFadeMultiplier(Renderer renderer)
    {
        float fadeMultiplier = 1f;
        PsychedelicFadeChannel fadeChannel = renderer.GetComponent<PsychedelicFadeChannel>();
        if (fadeChannel == null)
        {
            fadeChannel = renderer.GetComponentInParent<PsychedelicFadeChannel>();
        }

        if (fadeChannel == null)
        {
            fadeChannel = renderer.GetComponentInChildren<PsychedelicFadeChannel>();
        }

        if (fadeChannel != null)
        {
            fadeMultiplier = Mathf.Clamp01(fadeChannel.OpacityMultiplier);
        }

        return fadeMultiplier;
    }

    private void CacheFloorRuntimeMaterials()
    {
        floorRuntimeMaterials.Clear();

        if (!bindFloorRenderersAtRuntime || floorMat == null)
        {
            return;
        }

        Renderer[] sceneRenderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < sceneRenderers.Length; i++)
        {
            Renderer renderer = sceneRenderers[i];
            if (renderer == null)
            {
                continue;
            }

            Material[] sharedMaterials = renderer.sharedMaterials;
            if (sharedMaterials == null || sharedMaterials.Length == 0)
            {
                continue;
            }

            bool usesFloorMaterial = false;
            for (int j = 0; j < sharedMaterials.Length; j++)
            {
                if (sharedMaterials[j] == floorMat)
                {
                    usesFloorMaterial = true;
                    break;
                }
            }

            if (!usesFloorMaterial)
            {
                continue;
            }

            Material runtimeMaterial = renderer.material;
            if (runtimeMaterial != null && !floorRuntimeMaterials.Contains(runtimeMaterial))
            {
                floorRuntimeMaterials.Add(runtimeMaterial);
            }
        }
    }

    private void ApplyFloorRuntimeMaterials(float floorColorStrength, float floorEffectOpacity, float floorSpiralScale)
    {
        if (!bindFloorRenderersAtRuntime)
        {
            return;
        }

        if (floorRuntimeMaterials.Count == 0)
        {
            CacheFloorRuntimeMaterials();
        }

        for (int i = floorRuntimeMaterials.Count - 1; i >= 0; i--)
        {
            Material runtimeMaterial = floorRuntimeMaterials[i];
            if (runtimeMaterial == null)
            {
                floorRuntimeMaterials.RemoveAt(i);
                continue;
            }

            if (runtimeMaterial.HasProperty("_ColorStrength"))
            {
                runtimeMaterial.SetFloat("_ColorStrength", floorColorStrength);
            }

            if (runtimeMaterial.HasProperty("_EffectOpacity"))
            {
                runtimeMaterial.SetFloat("_EffectOpacity", floorEffectOpacity);
            }

            if (runtimeMaterial.HasProperty("_SpiralScale"))
            {
                runtimeMaterial.SetFloat("_SpiralScale", floorSpiralScale);
            }
        }
    }

    private void CachePoolRuntimeMaterials()
    {
        poolRuntimeMaterials.Clear();

        if (!enablePoolSurfacePulse || !bindPoolSurfaceAtRuntime || string.IsNullOrWhiteSpace(poolSurfaceObjectName))
        {
            return;
        }

        Renderer[] sceneRenderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < sceneRenderers.Length; i++)
        {
            Renderer renderer = sceneRenderers[i];
            if (renderer == null || renderer.gameObject == null || renderer.gameObject.name != poolSurfaceObjectName)
            {
                continue;
            }

            Material[] runtimeMaterials = renderer.materials;
            for (int j = 0; j < runtimeMaterials.Length; j++)
            {
                Material runtimeMaterial = runtimeMaterials[j];
                if (runtimeMaterial == null)
                {
                    continue;
                }

                PoolRuntimeMaterialState state = new PoolRuntimeMaterialState
                {
                    material = runtimeMaterial,
                    slotIndex = j,
                    hasBaseColor = runtimeMaterial.HasProperty("_BaseColor"),
                    hasColor = runtimeMaterial.HasProperty("_Color"),
                    hasEmissionColor = runtimeMaterial.HasProperty("_EmissionColor"),
                    hasBaseMap = runtimeMaterial.HasProperty("_BaseMap"),
                    hasMainTex = runtimeMaterial.HasProperty("_MainTex"),
                };

                if (state.hasBaseColor)
                {
                    state.baseColor = runtimeMaterial.GetColor("_BaseColor");
                }

                if (state.hasColor)
                {
                    state.color = runtimeMaterial.GetColor("_Color");
                }

                if (state.hasEmissionColor)
                {
                    state.emissionColor = runtimeMaterial.GetColor("_EmissionColor");
                }

                if (state.hasBaseMap)
                {
                    state.baseMapOffset = runtimeMaterial.GetTextureOffset("_BaseMap");
                }

                if (state.hasMainTex)
                {
                    state.mainTexOffset = runtimeMaterial.GetTextureOffset("_MainTex");
                }

                poolRuntimeMaterials.Add(state);
            }
        }
    }

    private void UpdatePoolSurfaceMaterials()
    {
        if (!enablePoolSurfacePulse)
        {
            return;
        }

        if (poolRuntimeMaterials.Count == 0)
        {
            CachePoolRuntimeMaterials();
        }

        if (poolRuntimeMaterials.Count == 0)
        {
            return;
        }

        float tripBlend = Mathf.Clamp01(currentIntensity);
        float pulseT = (Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f * Mathf.Max(0.01f, pulseCyclesPerSecond)) + 1f) * 0.5f;
        Color pulsedTint = Color.Lerp(poolSurfaceMinTint, poolSurfaceMaxTint, pulseT);
        for (int i = poolRuntimeMaterials.Count - 1; i >= 0; i--)
        {
            PoolRuntimeMaterialState state = poolRuntimeMaterials[i];
            if (state == null || state.material == null)
            {
                poolRuntimeMaterials.RemoveAt(i);
                continue;
            }

            Material material = state.material;
            float phaseOffset = state.slotIndex * 1.618f;
            float hueBase = Mathf.Repeat((Time.unscaledTime * Mathf.Max(0.01f, poolSurfaceOilHueSpeed)) + phaseOffset * 0.021f, 1f);
            Color oilTintA = Color.HSVToRGB(hueBase, Mathf.Clamp01(poolSurfaceOilSaturation), 1f);
            Color oilTintB = Color.HSVToRGB(Mathf.Repeat(hueBase + poolSurfaceOilHueSpan, 1f), Mathf.Clamp01(poolSurfaceOilSaturation), 1f);
            Color oilTint = Color.Lerp(oilTintA, oilTintB, pulseT);
            Color visibleTint = Color.Lerp(pulsedTint, oilTint, Mathf.Clamp01(poolSurfaceOilBlend));
            Color animatedTint = Color.Lerp(Color.white, visibleTint, tripBlend);

            if (state.hasBaseColor)
            {
                material.SetColor("_BaseColor", state.baseColor * animatedTint);
            }

            if (state.hasColor)
            {
                material.SetColor("_Color", state.color * animatedTint);
            }

            if (state.hasEmissionColor)
            {
                material.SetColor("_EmissionColor", state.emissionColor);
                material.DisableKeyword("_EMISSION");
            }

            Vector2 drift = new Vector2(
                Mathf.Sin(Time.unscaledTime * Mathf.Max(0.01f, poolSurfaceDriftSpeed) + phaseOffset),
                Mathf.Cos(Time.unscaledTime * Mathf.Max(0.01f, poolSurfaceDriftSpeed) + phaseOffset * 0.5f)) * (poolSurfaceDriftAmplitude * tripBlend);

            if (state.hasBaseMap)
            {
                material.SetTextureOffset("_BaseMap", state.baseMapOffset + drift);
            }

            if (state.hasMainTex)
            {
                material.SetTextureOffset("_MainTex", state.mainTexOffset + drift);
            }
        }
    }

    private void ResetPoolRuntimeMaterials()
    {
        for (int i = poolRuntimeMaterials.Count - 1; i >= 0; i--)
        {
            PoolRuntimeMaterialState state = poolRuntimeMaterials[i];
            if (state == null || state.material == null)
            {
                poolRuntimeMaterials.RemoveAt(i);
                continue;
            }

            Material material = state.material;

            if (state.hasBaseColor)
            {
                material.SetColor("_BaseColor", state.baseColor);
            }

            if (state.hasColor)
            {
                material.SetColor("_Color", state.color);
            }

            if (state.hasEmissionColor)
            {
                material.SetColor("_EmissionColor", state.emissionColor);
            }

            if (state.hasBaseMap)
            {
                material.SetTextureOffset("_BaseMap", state.baseMapOffset);
            }

            if (state.hasMainTex)
            {
                material.SetTextureOffset("_MainTex", state.mainTexOffset);
            }
        }
    }

    private void SetupRuntimePostProcessing()
    {
        if (!enableBreathingVignette)
        {
            return;
        }

        if (globalVolume == null)
        {
            Volume[] sceneVolumes = FindObjectsByType<Volume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < sceneVolumes.Length; i++)
            {
                if (sceneVolumes[i] != null && sceneVolumes[i].isGlobal)
                {
                    globalVolume = sceneVolumes[i];
                    break;
                }
            }
        }

        if (globalVolume == null)
        {
            return;
        }

        VolumeProfile sourceProfile = globalVolume.profile != null ? globalVolume.profile : globalVolume.sharedProfile;
        if (sourceProfile == null)
        {
            return;
        }

        runtimeVolumeProfile = Instantiate(sourceProfile);
        runtimeVolumeProfile.name = sourceProfile.name + " (Runtime)";
        globalVolume.profile = runtimeVolumeProfile;

        if (runtimeVolumeProfile.TryGet(out runtimeVignette))
        {
            baseVignetteIntensity = runtimeVignette.intensity.value;
            baseVignetteSmoothness = runtimeVignette.smoothness.value;
            baseVignetteColor = runtimeVignette.color.value;
        }
    }

    private void ResetRuntimePostProcessing()
    {
        if (runtimeVignette == null)
        {
            return;
        }

        runtimeVignette.intensity.Override(baseVignetteIntensity);
        runtimeVignette.smoothness.Override(baseVignetteSmoothness);
        runtimeVignette.color.Override(baseVignetteColor);
    }

    private void UpdateBreathingVignette()
    {
        if (!enableBreathingVignette || runtimeVignette == null)
        {
            return;
        }

        float pulseT = (Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f * Mathf.Max(0.01f, pulseCyclesPerSecond)) + 1f) * 0.5f;
        float targetIntensity = Mathf.Lerp(vignettePulseMinIntensity, vignettePulseMaxIntensity, pulseT);
        float targetSmoothness = Mathf.Lerp(vignettePulseMinSmoothness, vignettePulseMaxSmoothness, pulseT);
        float tripBlend = Mathf.Clamp01(currentIntensity);

        runtimeVignette.intensity.Override(Mathf.Lerp(baseVignetteIntensity, targetIntensity, tripBlend));
        runtimeVignette.smoothness.Override(Mathf.Lerp(baseVignetteSmoothness, targetSmoothness, tripBlend));
        runtimeVignette.color.Override(Color.Lerp(baseVignetteColor, vignettePulseColor, tripBlend));
    }
}
