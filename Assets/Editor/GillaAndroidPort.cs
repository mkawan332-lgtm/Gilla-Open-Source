// Android port helper: one menu prepares every Player Setting the phone build needs, and the
// other builds the APK. Menu: Gilla > Android.
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class GillaAndroidPort
{
    [MenuItem("Gilla/Android/Aplicar configurações de port")]
    public static void ApplySettings()
    {
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        // Tela sempre na horizontal (paisagem), nos dois sentidos; retrato desligado.
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.Android.forceSDCardPermission = false;
        Debug.Log("[Gilla Android] Configurações aplicadas: Android ARM64, IL2CPP (já ativo no projeto), minSdk 26, tela travada na horizontal.");
    }

    [MenuItem("Gilla/Android/Build APK")]
    public static void BuildApk()
    {
        ApplySettings();
        List<string> scenes = new List<string>();
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
        {
            if (s.enabled) scenes.Add(s.path);
        }
        if (scenes.Count == 0)
        {
            Debug.LogError("[Gilla Android] Nenhuma cena no Build Settings (Loading.unity e Main.unity).");
            return;
        }
        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes.ToArray(),
            locationPathName = "Gilla-Android.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
        {
            Debug.Log("[Gilla Android] APK pronto: " + report.summary.outputPath + " (" + (report.summary.totalSize / 1048576f).ToString("F0") + " MB)");
        }
        else
        {
            Debug.LogError("[Gilla Android] Build falhou: " + report.summary.result + " — veja os erros no Console.");
        }
    }
}
#endif
