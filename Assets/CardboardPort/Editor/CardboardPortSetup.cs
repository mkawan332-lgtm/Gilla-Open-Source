// CardboardPortSetup.cs  (EDITOR ONLY)
// ============================================================================
//  Gilla — Port Cardboard (Android)
//  Configura o projeto automaticamente ao abrir no Unity (e no build CI):
//
//    1) Build target = Android.
//    2) XR Plugin Management (Android): usa o Google Cardboard XR Plugin
//       como provedor (renderização estéreo + giroscópio), removendo o
//       OpenXR/Meta do caminho.
//    3) PlayerSettings de Android: API mínima 24, câmera, etc.
//
//  O Meta XR SDK já foi removido do Packages/manifest.json (não é usado por
//  nenhum script/cena do jogo — verificado). Este script só mexe em XR.
//
//  Roda via [InitializeOnLoad] (abre o projeto) — funciona no build em CI
//  (game-ci abre o projeto em batchmode antes de compilar).
// ============================================================================

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Management;

namespace CardboardPort.Editor
{
    [InitializeOnLoad]
    public static class CardboardPortSetup
    {
        static CardboardPortSetup()
        {
            // Executa direto (robusto em CI: delayCall pode ser perdido se um
            // novo domain reload ocorrer antes do tick) e de novo no próximo
            // tick, caso os pacotes ainda estejam sendo resolvidos.
            Apply();
            EditorApplication.delayCall += Apply;
        }

        [UnityEditor.Callbacks.DidReloadScripts]
        static void OnScriptsReloaded()
        {
            Apply();
        }

        static bool _appliedThisDomain;

        static void Apply()
        {
            if (_appliedThisDomain) return;
            try
            {
                // Garante que estamos configurando o Android.
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                {
                    EditorUserBuildSettings.SwitchActiveBuildTarget(
                        BuildTargetGroup.Android, BuildTarget.Android);
                }

                ConfigureXRProviders();
                ConfigureAndroidPlayerSettings();
                Debug.Log("[CardboardPort][Setup] Configuração XR/Android aplicada.");
                _appliedThisDomain = true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[CardboardPort][Setup] Falha ao configurar: {e.Message}\n{e.StackTrace}");
            }
        }

        // ------------------------------------------------------------------
        // XR Plugin Management: Cardboard como provedor no Android.
        // ------------------------------------------------------------------
        static void ConfigureXRProviders()
        {
            var generalSettings = XRGeneralSettings.Instance;
            var manager = generalSettings != null ? generalSettings.Manager : null;
            if (manager == null)
            {
                Debug.LogWarning("[CardboardPort][Setup] XRManagerSettings não encontrado; " +
                                 "verifique Edit > Project Settings > XR Plug-in Management.");
                return;
            }

            // Localiza o loader do Cardboard entre os tipos XRLoader disponíveis
            // (sem depender do nome exato da classe do plugin).
            Type cardboardLoaderType = FindLoaderType("Cardboard");
            if (cardboardLoaderType == null)
            {
                Debug.LogError("[CardboardPort][Setup] Loader 'Cardboard' não encontrado. " +
                               "O pacote com.google.xr.cardboard foi instalado? " +
                               "Verifique o Packages/manifest.json.");
                return;
            }

            // Monta a nova lista de loaders: só o Cardboard (remove OpenXR/Meta).
            var loaders = new List<XRLoader>();
            var cardboardLoader = CreateLoaderAsset(cardboardLoaderType);
            if (cardboardLoader != null) loaders.Add(cardboardLoader);

            SetManagerLoaders(manager, loaders);
            Debug.Log("[CardboardPort][Setup] Provedor XR (Android) = Cardboard. OpenXR removido.");
        }

        static Type FindLoaderType(string namePart)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = asm.GetTypes(); } catch { continue; }
                foreach (var t in types)
                {
                    if (t == null || !typeof(XRLoader).IsAssignableFrom(t) || t.IsAbstract) continue;
                    string full = t.Namespace != null ? t.Namespace + "." + t.Name : t.Name;
                    if (full.IndexOf(namePart, StringComparison.OrdinalIgnoreCase) >= 0)
                        return t;
                }
            }
            return null;
        }

        static XRLoader CreateLoaderAsset(Type loaderType)
        {
            // Reusa um asset existente do mesmo tipo, se houver.
            string[] guids = AssetDatabase.FindAssets($"t:{loaderType.FullName}");
            if (guids.Length > 0)
            {
                string existingPath = AssetDatabase.GUIDToAssetPath(guids[0]);
                var existing = AssetDatabase.LoadAssetAtPath<XRLoader>(existingPath);
                if (existing != null) return existing;
            }
            // Senão, cria um novo asset de loader.
            var loader = (XRLoader)ScriptableObject.CreateInstance(loaderType);
            string dir = "Assets/XR/Settings";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/XR", "Settings");
            string path = AssetDatabase.GenerateUniqueAssetPath(dir + "/CardboardLoader.asset");
            AssetDatabase.CreateAsset(loader, path);
            AssetDatabase.SaveAssets();
            return loader;
        }

        static void SetManagerLoaders(XRManagerSettings manager, List<XRLoader> loaders)
        {
            // O XRManagerSettings guarda os loaders num campo serializado.
            // Ajustamos via SerializedObject (API pública e estável).
            var so = new SerializedObject(manager);
            var prop = so.FindProperty("m_Loaders");
            if (prop == null || !prop.isArray)
            {
                Debug.LogError("[CardboardPort][Setup] Campo 'm_Loaders' não encontrado no XRManagerSettings.");
                return;
            }
            prop.arraySize = loaders.Count;
            for (int i = 0; i < loaders.Count; i++)
            {
                var el = prop.GetArrayElementAtIndex(i);
                el.objectReferenceValue = loaders[i];
            }
            so.ApplyModifiedProperties();
            manager.InitializeLoader();
        }

        // ------------------------------------------------------------------
        // PlayerSettings (Android)
        // ------------------------------------------------------------------
        static void ConfigureAndroidPlayerSettings()
        {
            // minSdk: o projeto já usa 29 (ProjectSettings) e o SDK Cardboard
            // exige >= 26 — NÃO baixar para 24 (o manifest merger do Gradle
            // falha: "minSdkVersion cannot be smaller than 26 declared in
            // library [:GfxPluginCardboard:]").
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.useCustomKeystore = false; // debug keystore (uso pessoal)
            // Só ARM64 (Poco/modernos): APK menor e build mais rápido.
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            Debug.Log("[CardboardPort][Setup] Android: minSdk=projeto(29), target=auto, arch=ARM64.");
        }
    }
}
#endif
