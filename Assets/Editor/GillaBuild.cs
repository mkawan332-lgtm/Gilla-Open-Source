// Editor-only: builds the Android APK (not part of the game) - flat screen, no VR.
// Menu: Gilla > Build Android APK. Or from the command line: -executeMethod GillaBuild.Apk
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class GillaBuild
{
    public const string Output = "Build/GillaRedux.apk"; // relative to the project folder

    [MenuItem("Gilla/Build Android APK")]
    public static void Apk()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Output));
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            Debug.Log("[GillaBuild] switching the project to Android (the first time re-imports assets and takes a while)");
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        }
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        // Graphics API padrao (Vulkan + OpenGL ES): o Vulkan exclusivo era exigencia do OpenXR no Quest.
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, true);
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.gillaredux.stripes");
        PlayerSettings.productName = "Gilla Redux";
        EditorUserBuildSettings.buildAppBundle = false;
        GillaLightmapSetup.Apply();

        var options = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = Output,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None,
        };
        Debug.Log("[GillaBuild] building " + string.Join(", ", options.scenes) + " -> " + Output);
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary s = report.summary;
        Debug.Log("[GillaBuild] result=" + s.result + " errors=" + s.totalErrors + " warnings=" + s.totalWarnings
            + " size=" + (s.totalSize / (1024 * 1024)) + "MB time=" + s.totalTime);
        if (s.result != BuildResult.Succeeded)
        {
            foreach (var step in report.steps)
                foreach (var m in step.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception)
                        Debug.LogError("[GillaBuild] " + step.name + ": " + m.content);
        }
        else
        {
            EditorUtility.RevealInFinder(Output);
        }
    }
}
