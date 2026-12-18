// MediaPipeHandTracker.cs
// ============================================================================
//  Gilla — Port Cardboard (Android)
//  Rastreamento de mãos pela CÂMERA TRASEIRA usando MediaPipe Hands
//  (plugin com.github.homuler.mediapipe v0.16.3 — API verificada).
//
//  *** ESTE É O ÚNICO ARQUIVO QUE FALA COM A API DO PLUGIN MEDIAPIPE. ***
//  Todo o resto do port (gestos, shim de entrada, jogo) NÃO depende do
//  MediaPipe: consome apenas a struct HandFrame abaixo.
//
//  Pipeline (padrão do sample oficial PoseLandmarkerRunner, modo CPU):
//    WebCamTexture (câmera traseira, baixa resolução)
//      -> TextureFramePool.ReadTextureOnCPU -> BuildCPUImage
//      -> HandLandmarker (LIVE_STREAM, callback)
//      -> HandFrame (21 pontos normalizados já em orientação correta)
//
//  O callback pode rodar fora da main thread: aqui só gravamos dados "plain"
//  (sem Unity API). O GestureMapper lê no Update (main thread).
// ============================================================================

using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using Mediapipe;
using Mediapipe.Tasks.Core;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.HandLandmarker;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

namespace CardboardPort
{
    /// <summary>Uma mão detectada: 21 pontos normalizados já rotacionados para
    /// "cima" da imagem (x: 0=esquerda..1=direita do usuário, y: 0=topo..1=baixo,
    /// z: profundidade relativa — negativo = mais perto da câmera).</summary>
    public struct HandFrame
    {
        public bool present;
        public bool isLeft;          // mão esquerda ANATÔMICA do usuário
        public float confidence;
        public Vector3[] points;     // 21 pontos (índices MediaPipe)
    }

    public class MediaPipeHandTracker : MonoBehaviour
    {
        public static MediaPipeHandTracker Instance;

        [Header("Câmera (baixa resolução p/ economizar CPU)")]
        public int cameraWidth = 640;
        public int cameraHeight = 480;
        public int cameraFps = 30;

        [Header("Modelo")]
        public string modelFileName = "hand_landmarker.task"; // em StreamingAssets

        [Header("Orientação da imagem")]
        [Tooltip("O vídeo da câmera traseira chega rotacionado (retrato). " +
                 "Se as mãos aparecerem rotacionadas 90°, desmarque esta opção.")]
        public bool rotateImage = true;
        [Tooltip("MediaPipe assume imagem espelhada (front camera). Com a " +
                 "traseira (não espelhada) os rótulos Left/Right vêm trocados.")]
        public bool swapHandedness = true;

        // Último resultado (pode ser escrito fora da main thread).
        public HandFrame Left;
        public HandFrame Right;
        public volatile bool HasNewData;
        public bool IsRunning { get; private set; }

        WebCamTexture _webcam;
        HandLandmarker _landmarker;
        Mediapipe.Unity.Experimental.TextureFramePool _framePool;
        ImageProcessingOptions _imageProcessingOptions;
        Coroutine _loop;
        bool _running;
        int _cachedRotation; // angle da webcam (lido na main thread, gravado no loop)
        readonly Stopwatch _clock = Stopwatch.StartNew();

        void Awake() { Instance = this; }

        public void StartTracking()
        {
            if (_running) return;
            _running = true;
            IsRunning = true;
            _loop = StartCoroutine(Run());
        }

        public void StopTracking()
        {
            _running = false;
            IsRunning = false;
            if (_loop != null) StopCoroutine(_loop);
            _loop = null;
            if (_webcam != null) { _webcam.Stop(); _webcam = null; }
            if (_landmarker != null) { _landmarker.Close(); _landmarker = null; }
            if (_framePool != null) { _framePool.Dispose(); _framePool = null; }
        }

        void OnDestroy() { StopTracking(); }

        IEnumerator Run()
        {
            // ---- 1) Câmera traseira -------------------------------------
            var devices = WebCamTexture.devices;
            if (devices.Length == 0)
            {
                Debug.LogError("[CardboardPort] Nenhuma câmera encontrada.");
                yield break;
            }
            // Prefere a traseira (isFrontFacing == false): com o celular no
            // Cardboard, ela aponta para frente e enxerga as mãos do usuário.
            string camName = devices[0].name;
            foreach (var d in devices)
                if (!d.isFrontFacing) { camName = d.name; break; }

            _webcam = new WebCamTexture(camName, cameraWidth, cameraHeight, cameraFps);
            _webcam.Play();
            yield return new WaitUntil(() => _webcam.isPlaying && _webcam.width > 16);
            Debug.Log($"[CardboardPort] Câmera: {_webcam.deviceName} " +
                      $"{_webcam.width}x{_webcam.height} rot={_webcam.videoRotationAngle}");

            // ---- 2) Modelo: copia de StreamingAssets p/ persistentDataPath
            //         (no Android o StreamingAssets fica dentro do APK; o
            //         MediaPipe precisa de um CAMINHO DE ARQUIVO real).
            string modelPath = Application.streamingAssetsPath + "/" + modelFileName;
            if (modelPath.Contains("://")) // Android: jar:file://...
            {
                string dest = System.IO.Path.Combine(
                    Application.persistentDataPath, modelFileName);
                using (var req = UnityWebRequest.Get(modelPath))
                {
                    yield return req.SendWebRequest();
                    if (req.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogError($"[CardboardPort] Falha ao baixar modelo: {req.error}");
                        yield break;
                    }
                    System.IO.File.WriteAllBytes(dest, req.downloadHandler.data);
                }
                modelPath = dest;
            }
            else if (!System.IO.File.Exists(modelPath))
            {
                Debug.LogError($"[CardboardPort] Modelo não encontrado: {modelPath}");
                yield break;
            }

            // ---- 3) Task HandLandmarker (LIVE_STREAM, CPU) ---------------
            var baseOptions = new BaseOptions(
                BaseOptions.Delegate.CPU,
                modelAssetPath: modelPath);
            var options = new HandLandmarkerOptions(
                baseOptions: baseOptions,
                runningMode: RunningMode.LIVE_STREAM,
                numHands: 2,
                resultCallback: OnHandLandmarkDetectionOutput);
            _landmarker = HandLandmarker.CreateFromOptions(options);

            _framePool = new Mediapipe.Unity.Experimental.TextureFramePool(
                _webcam.width, _webcam.height, TextureFormat.RGBA32, 10);
            // rotationDegrees sempre 0 (a rotação do vídeo tratada aqui embaixo).
            _imageProcessingOptions = new ImageProcessingOptions(rotationDegrees: 0);

            Debug.Log("[CardboardPort] MediaPipe HandLandmarker pronto.");

            // ---- 4) Loop de detecção (padrão do sample oficial) ----------
            var waitForEndOfFrame = new WaitForEndOfFrame();
            while (_running)
            {
                yield return waitForEndOfFrame;
                if (_webcam == null || !_webcam.didUpdateThisFrame) continue;
                if (_framePool == null) continue;
                _cachedRotation = _webcam.videoRotationAngle;

                if (!_framePool.TryGetTextureFrame(out var textureFrame))
                    continue; // pool ocupado; tenta no próximo frame

                textureFrame.ReadTextureOnCPU(_webcam, flipHorizontally: false,
                                              flipVertically: false);
                var image = textureFrame.BuildCPUImage();
                textureFrame.Release();

                _landmarker.DetectAsync(image, _clock.ElapsedMilliseconds,
                                        _imageProcessingOptions);
            }
        }

        // Pode rodar fora da main thread: só grava dados plain.
        void OnHandLandmarkDetectionOutput(HandLandmarkerResult result, Image image,
                                           long timestamp)
        {
            var left = new HandFrame();
            var right = new HandFrame();

            if (result.handLandmarks != null)
            {
                for (int i = 0; i < result.handLandmarks.Count; i++)
                {
                    var lm = result.handLandmarks[i].landmarks;
                    if (lm == null || lm.Count < 21) continue;

                    var frame = new HandFrame { present = true };
                    frame.points = new Vector3[21];
                    for (int j = 0; j < 21; j++)
                        frame.points[j] = ToUpright(lm[j].x, lm[j].y, lm[j].z);

                    if (result.handedness != null && i < result.handedness.Count &&
                        result.handedness[i].categories != null &&
                        result.handedness[i].categories.Count > 0)
                    {
                        var cat = result.handedness[i].categories[0];
                        bool mpLeft = cat.categoryName == "Left";
                        frame.isLeft = swapHandedness ? !mpLeft : mpLeft;
                        frame.confidence = cat.score;
                    }
                    else
                    {
                        frame.isLeft = false;
                    }

                    if (frame.isLeft) left = frame; else right = frame;
                }
            }

            Left = left;
            Right = right;
            HasNewData = true;
        }

        // Converte coordenadas normalizadas do textura (possible rotacionada)
        // para "cima": x 0..1 esquerda->direita do usuário, y 0..1 topo->baixo.
        Vector3 ToUpright(float x, float y, float z)
        {
            if (rotateImage)
            {
                int angle = _cachedRotation;
                if (angle != 0)
                {
                    // Rotaciona o conteúdo CCW pelo ângulo (y-up centrado).
                    float rad = angle * Mathf.Deg2Rad;
                    float cx = x - 0.5f;
                    float cy = 0.5f - y; // y-up
                    float rx = cx * Mathf.Cos(rad) - cy * Mathf.Sin(rad);
                    float ry = cx * Mathf.Sin(rad) + cy * Mathf.Cos(rad);
                    x = rx + 0.5f;
                    y = 0.5f - ry;
                }
            }
            return new Vector3(x, y, z);
        }
    }
}
