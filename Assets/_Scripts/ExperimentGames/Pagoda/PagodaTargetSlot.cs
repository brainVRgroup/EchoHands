using UnityEngine;
using System.Collections.Generic;

public class PagodaTargetSlot : MonoBehaviour, IExperimentSphereSnapTarget
{
    [SerializeField] private Transform snapPoint;
    [SerializeField] private Renderer[] renderers;
    [SerializeField] private Collider[] interactionColliders;
    [SerializeField] private ExperimentSphereColor targetColor = ExperimentSphereColor.Red;

    private PagodaGameController owner;
    private float visualAlpha = 1f;
    private bool hasVisualColorOverride;
    private Color visualColorOverride = Color.white;
    private bool usingTransparentFadeOverride;
    private Material[][] cachedOriginalMaterials;
    private readonly List<Material> runtimeFadeMaterials = new List<Material>();

    public ExperimentSphere CurrentSphere { get; private set; }
    public ExperimentSphereColor TargetColor => targetColor;
    public Transform SnapPoint => snapPoint != null ? snapPoint : transform;
    public bool IsSolved => CurrentSphere != null && CurrentSphere.ColorId == targetColor;

    private void Awake()
    {
        EnsureRenderers();
        ApplyColor();
    }

    public void SetOwner(PagodaGameController controller)
    {
        owner = controller;
    }

    public void ClearState()
    {
        CurrentSphere = null;
    }

    public void RefreshVisuals()
    {
        ApplyColor();
    }

    public void SetTargetColor(ExperimentSphereColor color)
    {
        targetColor = color;
        ApplyColor();
    }

    public void SetVisualAlpha(float alpha)
    {
        visualAlpha = Mathf.Clamp01(alpha);
        ApplyPsychedelicFadeMultiplier();
        ApplyColor();
    }

    public void SetUseTransparentFadeOverride(bool enabled)
    {
        EnsureRenderers();

        if (enabled == usingTransparentFadeOverride)
        {
            return;
        }

        if (!enabled)
        {
            RestoreOriginalMaterials();
            usingTransparentFadeOverride = false;
            return;
        }

        if (renderers == null || renderers.Length == 0)
        {
            return;
        }

        cachedOriginalMaterials = new Material[renderers.Length][];

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
            {
                continue;
            }

            // Use runtime materials as the source so the fade override starts from
            // the exact visual state currently on screen (no first-frame pop).
            Material[] sourceMaterials = renderer.materials;
            cachedOriginalMaterials[i] = sourceMaterials;
            Material[] fadeMaterials = new Material[sourceMaterials.Length];

            for (int m = 0; m < sourceMaterials.Length; m++)
            {
                Material fadeMaterial = CreateTransparentFadeMaterial(sourceMaterials[m]);
                fadeMaterials[m] = fadeMaterial;
                if (fadeMaterial != null)
                {
                    runtimeFadeMaterials.Add(fadeMaterial);
                }
            }

            renderer.materials = fadeMaterials;
        }

        usingTransparentFadeOverride = true;
        ApplyColor();
    }

    public void SetVisualColorOverride(Color color)
    {
        hasVisualColorOverride = true;
        visualColorOverride = color;
        ApplyColor();
    }

    public void ClearVisualColorOverride()
    {
        hasVisualColorOverride = false;
        ApplyColor();
    }

    public Color GetResolvedTargetColor()
    {
        return ExperimentSphereColorLibrary.GetTargetColor(targetColor);
    }

    public void SetInteractionEnabled(bool enabled)
    {
        EnsureInteractionColliders();

        if (interactionColliders == null)
        {
            return;
        }

        for (int i = 0; i < interactionColliders.Length; i++)
        {
            if (interactionColliders[i] != null)
            {
                interactionColliders[i].enabled = enabled;
            }
        }
    }

    public bool CanAcceptSphere(ExperimentSphere sphere)
    {
        return sphere != null && (CurrentSphere == null || CurrentSphere == sphere);
    }

    public Transform GetSnapPoint(ExperimentSphere sphere)
    {
        return SnapPoint;
    }

    public void OnSphereSnapped(ExperimentSphere sphere)
    {
        CurrentSphere = sphere;
        owner?.EvaluateRoundState();
    }

    public void OnSphereReleased(ExperimentSphere sphere)
    {
        if (CurrentSphere == sphere)
        {
            CurrentSphere = null;
            owner?.EvaluateRoundState();
        }
    }

    private void ApplyColor()
    {
        EnsureRenderers();
        Color baseColor = hasVisualColorOverride
            ? visualColorOverride
            : ExperimentSphereColorLibrary.GetTargetColor(targetColor);
        Color color = baseColor;
        color.a *= visualAlpha;
        color.r *= visualAlpha;
        color.g *= visualAlpha;
        color.b *= visualAlpha;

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
            ConfigureMaterialSurfaceForAlpha(material, color.a);
            material.SetColor("_Color", color);
            material.SetColor("_BaseColor", color);
            if (material.HasProperty("_EffectOpacity"))
            {
                material.SetFloat("_EffectOpacity", color.a);
            }
        }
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

    private void EnsureInteractionColliders()
    {
        if (interactionColliders != null && interactionColliders.Length > 0)
        {
            return;
        }

        interactionColliders = GetComponentsInChildren<Collider>(true);
    }

    private void ApplyPsychedelicFadeMultiplier()
    {
        PsychedelicFadeChannel slotChannel = GetComponent<PsychedelicFadeChannel>();
        if (slotChannel == null)
        {
            slotChannel = gameObject.AddComponent<PsychedelicFadeChannel>();
        }

        slotChannel.OpacityMultiplier = visualAlpha;

        EnsureRenderers();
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

            PsychedelicFadeChannel channel = renderer.GetComponent<PsychedelicFadeChannel>();
            if (channel == null)
            {
                channel = renderer.gameObject.AddComponent<PsychedelicFadeChannel>();
            }

            channel.OpacityMultiplier = visualAlpha;
        }
    }

    private void ConfigureMaterialSurfaceForAlpha(Material material, float alpha)
    {
        if (material == null)
        {
            return;
        }

        bool transparent = alpha < 0.999f;
        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", transparent ? 1f : 0f);
        }

        if (material.HasProperty("_Blend"))
        {
            material.SetFloat("_Blend", 0f);
        }

        if (material.HasProperty("_SrcBlend"))
        {
            material.SetFloat("_SrcBlend", transparent ? 5f : 1f); // SrcAlpha : One
        }

        if (material.HasProperty("_DstBlend"))
        {
            material.SetFloat("_DstBlend", transparent ? 10f : 0f); // OneMinusSrcAlpha : Zero
        }

        if (material.HasProperty("_ZWrite"))
        {
            material.SetFloat("_ZWrite", transparent ? 0f : 1f);
        }

        if (material.HasProperty("_AlphaClip"))
        {
            material.SetFloat("_AlphaClip", 0f);
        }

        material.renderQueue = transparent ? 3000 : -1;
    }

    private Material CreateTransparentFadeMaterial(Material sourceMaterial)
    {
        if (sourceMaterial == null)
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null)
            {
                return null;
            }

            Material fallback = new Material(litShader);
            fallback.SetColor("_BaseColor", Color.white);
            return fallback;
        }

        // Keep the same shader/properties to avoid visible material popping.
        return new Material(sourceMaterial);
    }

    private void RestoreOriginalMaterials()
    {
        if (renderers != null && cachedOriginalMaterials != null)
        {
            for (int i = 0; i < renderers.Length && i < cachedOriginalMaterials.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || cachedOriginalMaterials[i] == null)
                {
                    continue;
                }

                renderer.materials = cachedOriginalMaterials[i];
            }
        }

        for (int i = 0; i < runtimeFadeMaterials.Count; i++)
        {
            if (runtimeFadeMaterials[i] == null)
            {
                continue;
            }

            if (Application.isPlaying)
            {
                Destroy(runtimeFadeMaterials[i]);
            }
            else
            {
                DestroyImmediate(runtimeFadeMaterials[i]);
            }
        }

        runtimeFadeMaterials.Clear();
        cachedOriginalMaterials = null;
    }
}
