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

        // Celular nao tem runtime OpenXR: se o motor tentar inicializar o XR no
        // startup (antes de qualquer script), a app morre em tela preta. Desligar
        // aqui na build evita isso de vez; o modo VR do Quest nao e afetado
        // (aqui so mudamos a configuracao do Android).
        var xrAndroid = UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget
            .XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
        if (xrAndroid != null)
        {
            xrAndroid.InitManagerOnStart = false;
            EditorUtility.SetDirty(xrAndroid);
            AssetDatabase.SaveAssets();
            Debug.Log("[Gilla Android] XR (modo oculos) desligado para o build Android.");
        }

        // Icone do launcher: API nova da Unity 6 (SetPlatformIcons). Pastas res/
        // manuais travam o import em batchmode (comprovado em 2026-11-30), e
        // SetIconsForBuildTarget/IconKind nao existem mais nesta versao.
        var androidTarget = UnityEditor.Build.NamedBuildTarget.Android;
        int slotsSetados = 0;
        foreach (var kind in PlayerSettings.GetSupportedIconKinds(androidTarget))
        {
            var slots = PlayerSettings.GetPlatformIcons(androidTarget, kind);
            bool mudou = false;
            foreach (var slot in slots)
            {
                try
                {
                    if (slot.maxLayerCount >= 2)
                    {
                        // icone adaptativo (Android 8+): camada de fundo + de frente
                        var bg = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/GillaPort/icon_bg_" + slot.width + ".png");
                        var fg = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/GillaPort/icon_fg_" + slot.width + ".png");
                        if (bg == null || fg == null) continue;
                        if (slot.GetTexture(0) != null && slot.GetTexture(1) != null) continue;
                        slot.SetTextures(bg, fg);
                    }
                    else
                    {
                        var fg = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/GillaPort/icon_app_" + slot.width + ".png");
                        if (fg == null) continue;
                        if (slot.GetTexture() != null) continue;
                        slot.SetTexture(fg);
                    }
                    mudou = true;
                    slotsSetados++;
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[Gilla Android] slot de icone " + slot.width + ": " + e.Message);
                }
            }
            if (mudou) PlayerSettings.SetPlatformIcons(androidTarget, kind, slots);
        }
        Debug.Log("[Gilla Android] Slots de icone configurados: " + slotsSetados);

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
