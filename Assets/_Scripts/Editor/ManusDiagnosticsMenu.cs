using UnityEditor;
using UnityEngine;
using Manus;

public static class ManusDiagnosticsMenu
{
    [MenuItem("Tools/Manus/Log SDK-Core Compatibility")]
    private static void LogSdkCoreCompatibility()
    {
        CoreSDK.ManusVersion sdkVersion;
        CoreSDK.ManusVersion coreVersion;
        bool areVersionsCompatible;

        CoreSDK.SDKReturnCode result = CoreSDK.GetVersionsAndCheckCompatibility(
            out sdkVersion,
            out coreVersion,
            out areVersionsCompatible);

        Debug.Log(
            $"[Manus Diagnostics] Result={result} | SDK='{FormatVersion(sdkVersion)}' | Core='{FormatVersion(coreVersion)}' | Compatible={areVersionsCompatible}");
    }

    private static string FormatVersion(CoreSDK.ManusVersion version)
    {
        return string.IsNullOrWhiteSpace(version.versionInfo)
            ? "<empty>"
            : version.versionInfo.Trim();
    }
}