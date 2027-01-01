using UnityEngine;

public enum ExperimentSphereColor
{
    Red,
    Green,
    Blue,
    Yellow,
    Orange,
    Purple,
    White
}

public static class ExperimentSphereColorLibrary
{
    private static readonly Color[] DefaultColors =
    {
        new Color(0.86f, 0.19f, 0.19f),
        new Color(0.21f, 0.71f, 0.31f),
        new Color(0.22f, 0.45f, 0.91f),
        new Color(0.95f, 0.82f, 0.16f),
        new Color(0.95f, 0.50f, 0.15f),
        new Color(0.60f, 0.31f, 0.84f),
        Color.white
    };

    private static readonly Color[] RuntimeSphereColors = (Color[])DefaultColors.Clone();
    private static readonly Color[] RuntimeTargetColors = (Color[])DefaultColors.Clone();

    public static Color GetColor(ExperimentSphereColor colorId)
    {
        // Backward-compatible helper used by older scripts.
        return GetSphereColor(colorId);
    }

    public static Color GetSphereColor(ExperimentSphereColor colorId)
    {
        int index = (int)colorId;
        if (index < 0 || index >= RuntimeSphereColors.Length)
        {
            return Color.white;
        }

        return RuntimeSphereColors[index];
    }

    public static Color GetTargetColor(ExperimentSphereColor colorId)
    {
        int index = (int)colorId;
        if (index < 0 || index >= RuntimeTargetColors.Length)
        {
            return Color.white;
        }

        return RuntimeTargetColors[index];
    }

    public static void ResetToDefaults()
    {
        for (int i = 0; i < DefaultColors.Length; i++)
        {
            RuntimeSphereColors[i] = DefaultColors[i];
            RuntimeTargetColors[i] = DefaultColors[i];
        }
    }

    public static void SetColor(ExperimentSphereColor colorId, Color color)
    {
        // Backward-compatible helper: apply to both palettes.
        SetSphereColor(colorId, color);
        SetTargetColor(colorId, color);
    }

    public static void SetSphereColor(ExperimentSphereColor colorId, Color color)
    {
        int index = (int)colorId;
        if (index < 0 || index >= RuntimeSphereColors.Length)
        {
            return;
        }

        RuntimeSphereColors[index] = color;
    }

    public static void SetTargetColor(ExperimentSphereColor colorId, Color color)
    {
        int index = (int)colorId;
        if (index < 0 || index >= RuntimeTargetColors.Length)
        {
            return;
        }

        RuntimeTargetColors[index] = color;
    }

    public static void SetPrimaryColors(Color colorA, Color colorB, Color colorC)
    {
        // Backward-compatible helper: apply to both palettes.
        SetSpherePrimaryColors(colorA, colorB, colorC);
        SetTargetPrimaryColors(colorA, colorB, colorC);
    }

    public static void SetSpherePrimaryColors(Color colorA, Color colorB, Color colorC)
    {
        SetSphereColor(ExperimentSphereColor.Red, colorA);
        SetSphereColor(ExperimentSphereColor.Green, colorB);
        SetSphereColor(ExperimentSphereColor.Blue, colorC);
    }

    public static void SetTargetPrimaryColors(Color colorA, Color colorB, Color colorC)
    {
        SetTargetColor(ExperimentSphereColor.Red, colorA);
        SetTargetColor(ExperimentSphereColor.Green, colorB);
        SetTargetColor(ExperimentSphereColor.Blue, colorC);
    }
}
