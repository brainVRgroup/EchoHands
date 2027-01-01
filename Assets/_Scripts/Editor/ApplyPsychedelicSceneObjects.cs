using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ApplyPsychedelicSceneObjects
{
    private const string ScenePath = "Assets/_Scenes/MainScene.unity";
    private const string BaseMaterialPath = "Assets/Materials_new/PsychedelicFragments_Material.mat";
    private const string OutputFolder = "Assets/Materials_new/PsychedelicObjects";

    private static readonly string[] TargetRootNames =
    {
        "SM_WoodBox_10",
        "Lever_GRP",
        "SM_Stone_Statue_2",
        "SM_Stone_Statue_01",
        "RingVisual",
        "RingVisual (1)",
        "RingVisual (2)"
    };

    [MenuItem("Tools/Psychedelic/Apply Scene Objects")]
    public static void ApplyFromMenu()
    {
        ApplyInternal();
    }

    public static void ApplyBatchMode()
    {
        ApplyInternal();
    }

    private static void ApplyInternal()
    {
        try
        {
            EnsureFolder(OutputFolder);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                throw new InvalidOperationException($"Could not open scene at '{ScenePath}'.");
            }

            Material baseMaterial = AssetDatabase.LoadAssetAtPath<Material>(BaseMaterialPath);
            if (baseMaterial == null)
            {
                throw new InvalidOperationException($"Could not load base material at '{BaseMaterialPath}'.");
            }

            PsychedelicManager manager = FindActiveManager();
            if (manager == null)
            {
                throw new InvalidOperationException("Could not find active PsychadelicManager in MainScene.");
            }

            List<Renderer> targetRenderers = new List<Renderer>();
            foreach (string targetRootName in TargetRootNames)
            {
                Transform[] matches = FindSceneTransformsByName(targetRootName);
                if (matches.Length == 0)
                {
                    Debug.LogWarning($"[PsychedelicSetup] No scene object named '{targetRootName}' was found.");
                    continue;
                }

                foreach (Transform match in matches)
                {
                    targetRenderers.AddRange(ProcessTargetRoot(match, baseMaterial));
                }
            }

            AddRenderersToManager(manager, targetRenderers);

            EditorUtility.SetDirty(manager);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);

            Debug.Log($"[PsychedelicSetup] Applied psychedelic materials to {targetRenderers.Count} renderer(s).");
        }
        catch (Exception ex)
        {
            Debug.LogError($"[PsychedelicSetup] Failed: {ex}");
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }

            throw;
        }

        if (Application.isBatchMode)
        {
            EditorApplication.Exit(0);
        }
    }

    private static IEnumerable<Renderer> ProcessTargetRoot(Transform root, Material baseMaterial)
    {
        HashSet<Renderer> processedRenderers = new HashSet<Renderer>();

        PsychedelicFadeChannel fadeChannel = root.GetComponent<PsychedelicFadeChannel>();
        if (fadeChannel == null)
        {
            fadeChannel = root.gameObject.AddComponent<PsychedelicFadeChannel>();
            EditorUtility.SetDirty(root.gameObject);
        }

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null)
            {
                continue;
            }

            Material[] sourceMaterials = renderer.sharedMaterials;
            if (sourceMaterials == null || sourceMaterials.Length == 0)
            {
                continue;
            }

            Material[] updatedMaterials = (Material[])sourceMaterials.Clone();
            bool changed = false;

            for (int materialIndex = 0; materialIndex < sourceMaterials.Length; materialIndex++)
            {
                Material sourceMaterial = sourceMaterials[materialIndex];
                if (sourceMaterial == null)
                {
                    continue;
                }

                Material newMaterial = CreateConfiguredMaterial(baseMaterial, sourceMaterial, root, renderer, materialIndex);
                updatedMaterials[materialIndex] = newMaterial;
                changed = true;
            }

            if (changed)
            {
                renderer.sharedMaterials = updatedMaterials;
                EditorUtility.SetDirty(renderer);
                processedRenderers.Add(renderer);
            }
        }

        return processedRenderers;
    }

    private static Material CreateConfiguredMaterial(Material baseMaterial, Material sourceMaterial, Transform root, Renderer renderer, int materialIndex)
    {
        string sourceAssetPath = AssetDatabase.GetAssetPath(sourceMaterial);
        if (!string.IsNullOrEmpty(sourceAssetPath) &&
            sourceAssetPath.Replace("\\", "/").StartsWith(OutputFolder + "/", StringComparison.OrdinalIgnoreCase))
        {
            return sourceMaterial;
        }

        string sourceName = sourceMaterial.name;
        string rendererName = renderer.gameObject.name;
        string fileName = BuildMaterialFileName(root.name, rendererName, sourceName, materialIndex);
        string materialPath = Path.Combine(OutputFolder, fileName).Replace("\\", "/");
        Material existingMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        Material newMaterial = existingMaterial != null ? existingMaterial : new Material(baseMaterial);
        newMaterial.name = Path.GetFileNameWithoutExtension(materialPath);

        CopyTextureProperty(sourceMaterial, newMaterial, new[] { "_BaseMap", "_MainTex" }, "_MainTexture");
        CopyTextureProperty(sourceMaterial, newMaterial, new[] { "_BaseMap", "_MainTex" }, "_OriginalTexture");
        CopyTextureProperty(sourceMaterial, newMaterial, new[] { "_BumpMap", "_NormalMap" }, "_NormalMap");

        Texture mainTexture = GetFirstTexture(sourceMaterial, "_BaseMap", "_MainTex");
        if (mainTexture != null)
        {
            Vector2 scale = GetTextureScale(sourceMaterial, "_BaseMap", "_MainTex");
            Vector2 offset = GetTextureOffset(sourceMaterial, "_BaseMap", "_MainTex");
            newMaterial.SetTextureScale("_MainTexture", scale);
            newMaterial.SetTextureOffset("_MainTexture", offset);
            newMaterial.SetTextureScale("_OriginalTexture", scale);
            newMaterial.SetTextureOffset("_OriginalTexture", offset);
        }

        Texture normalTexture = GetFirstTexture(sourceMaterial, "_BumpMap", "_NormalMap");
        if (normalTexture != null)
        {
            Vector2 normalScale = GetTextureScale(sourceMaterial, "_BumpMap", "_NormalMap");
            Vector2 normalOffset = GetTextureOffset(sourceMaterial, "_BumpMap", "_NormalMap");
            newMaterial.SetTextureScale("_NormalMap", normalScale);
            newMaterial.SetTextureOffset("_NormalMap", normalOffset);
        }

        if (existingMaterial == null)
        {
            AssetDatabase.CreateAsset(newMaterial, materialPath);
        }
        else
        {
            EditorUtility.SetDirty(newMaterial);
        }

        string sourcePathLabel = string.IsNullOrEmpty(sourceAssetPath) ? "<embedded or scene material>" : sourceAssetPath;
        Debug.Log($"[PsychedelicSetup] Created '{materialPath}' from '{sourcePathLabel}' for '{GetHierarchyPath(renderer.transform)}'.");

        return newMaterial;
    }

    private static void AddRenderersToManager(PsychedelicManager manager, IEnumerable<Renderer> newRenderers)
    {
        HashSet<Renderer> uniqueRenderers = new HashSet<Renderer>(manager.pagodaRenderers ?? Array.Empty<Renderer>());
        foreach (Renderer renderer in newRenderers)
        {
            if (renderer != null)
            {
                uniqueRenderers.Add(renderer);
            }
        }

        manager.pagodaRenderers = uniqueRenderers.ToArray();
    }

    private static PsychedelicManager FindActiveManager()
    {
        PsychedelicManager[] managers = UnityEngine.Object.FindObjectsByType<PsychedelicManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        return managers.FirstOrDefault(manager => manager != null && manager.gameObject.name == "PsychadelicManager")
            ?? managers.FirstOrDefault(manager => manager != null && manager.gameObject.activeInHierarchy)
            ?? managers.FirstOrDefault();
    }

    private static Transform[] FindSceneTransformsByName(string exactName)
    {
        return UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(transform => transform != null
                && transform.gameObject.scene.IsValid()
                && transform.name == exactName)
            .ToArray();
    }

    private static void CopyTextureProperty(Material sourceMaterial, Material targetMaterial, IEnumerable<string> sourceCandidates, string targetProperty)
    {
        if (!targetMaterial.HasProperty(targetProperty))
        {
            return;
        }

        Texture texture = GetFirstTexture(sourceMaterial, sourceCandidates.ToArray());
        if (texture != null)
        {
            targetMaterial.SetTexture(targetProperty, texture);
        }
    }

    private static Texture GetFirstTexture(Material material, params string[] propertyNames)
    {
        foreach (string propertyName in propertyNames)
        {
            if (material.HasProperty(propertyName))
            {
                Texture texture = material.GetTexture(propertyName);
                if (texture != null)
                {
                    return texture;
                }
            }
        }

        return null;
    }

    private static Vector2 GetTextureScale(Material material, params string[] propertyNames)
    {
        foreach (string propertyName in propertyNames)
        {
            if (material.HasProperty(propertyName))
            {
                return material.GetTextureScale(propertyName);
            }
        }

        return Vector2.one;
    }

    private static Vector2 GetTextureOffset(Material material, params string[] propertyNames)
    {
        foreach (string propertyName in propertyNames)
        {
            if (material.HasProperty(propertyName))
            {
                return material.GetTextureOffset(propertyName);
            }
        }

        return Vector2.zero;
    }

    private static string GetHierarchyPath(Transform transform)
    {
        List<string> names = new List<string>();
        Transform current = transform;
        while (current != null)
        {
            names.Add(current.name);
            current = current.parent;
        }

        names.Reverse();
        return string.Join("_", names);
    }

    private static string BuildMaterialFileName(string rootName, string rendererName, string sourceName, int materialIndex)
    {
        string shortRoot = ShortenToken(SanitizeFileName(rootName), 36);
        string shortRenderer = ShortenToken(SanitizeFileName(rendererName), 36);
        string shortSource = ShortenToken(SanitizeFileName(sourceName), 48);
        return $"{shortRoot}_{shortRenderer}_{materialIndex}_{shortSource}.mat";
    }

    private static string ShortenToken(string token, int maxLength)
    {
        if (string.IsNullOrEmpty(token) || token.Length <= maxLength)
        {
            return token;
        }

        return token.Substring(0, maxLength);
    }

    private static string SanitizeFileName(string value)
    {
        char[] invalidChars = Path.GetInvalidFileNameChars();
        string sanitized = new string(value.Select(ch => invalidChars.Contains(ch) ? '_' : ch).ToArray());
        sanitized = sanitized.Replace(" ", "_").Replace("(", "").Replace(")", "");
        return sanitized;
    }

    private static void EnsureFolder(string assetFolderPath)
    {
        string[] parts = assetFolderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }

            current = next;
        }
    }
}
