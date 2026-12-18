// MediaPipeHandTracker.cs
// ============================================================================
//  Gilla — Port Cardboard (Android)
//  Rastreamento de mãos pela CÂMERA TRASEIRA usando MediaPipe Hands
//  (plugin com.github.homuler.mediapipe).
//
//  *** ESTE É O ÚNICO ARQUIVO QUE FALA COM A API DO PLUGIN MEDIAPIPE. ***
//  Todo o resto do port (gestos, dispositivo XR, jogo) NÃO depende do
//  MediaPipe: consome apenas a struct HandFrame abaixo. Se a versão do
//  plugin mudar alguma assinatura, o ajuste é só aqui dentro.
//
//  Pipeline:
//    WebCamTexture (câmera traseira, baixa resolução)
//      -> TextureFramePool (Image do MediaPipe)
//      -> HandLandmarker (LIVE_STREAM, callback em thread separada)
//      -> HandFrame (21 pontos normalizados + mão esquerda/direita)
//
//  O callback do MediaPipe roda em BACKGROUND THREAD: aqui só gravamos
//  dados "plain" (sem Unity API). O GestureMapper lê no Update (main thread).
// ============================================================================

using System.Collections;
using Mediapipe;
using Mediapipe.Tasks.Core;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.HandLandmarker;
using UnityEngine;

namespace CardboardPort
{
    /// <summary>Uma mão detectada: 21 pontos em coordenadas normalizadas da
    /// imagem (x: 0=esquerda..1=direita, y: 0=topo..1=baixo, z: profundidade
    /// relativa ao pulso — negativo = mais perto da câmera).</summary>
    public struct HandFrame
    {
        public bool present;
        public bool isLeft;          // mão esquerda ANATÔMICA (do usuário)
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

        // Último resultado (escrito na thread do MediaPipe, lido na main thread).
        public HandFrame Left = new HandFrame();
        public HandFrame Right = new HandFrame();
        public volatile bool HasNewData;
        public bool IsRunning { get; private set; }

        WebCamTexture _webcam;
        HandLandmarker _landmarker;
        Mediapipe.Unity.Experimental.TextureFramePool _framePool;
        ImageProcessingOptions _imageProcessingOptions;
        Coroutine _loop;
        bool _running;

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
            if (_webcam != null) { _webcam.Stop(); _webcam = null; }
            if (_landmarker != null) { _landmarker.Close(); _landmarker = null; }
            if (_framePool != null) { _framePool.Dispose(); _framePool = null; }
        }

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
            yield return new WaitUntil(() => _webcam.isPlaying && _webcam.width > 0);
            Debug.Log($"[CardboardPort] Câmera: {_webcam.deviceName} {_webcam.width}x{_webcam.height}");

            // ---- 2) Modelo (StreamingAssets) ----------------------------
            yield return Mediapipe.Unity.AssetLoader.PrepareAssetAsync(modelFileName);

            // ---- 3) Task HandLandmarker (LIVE_STREAM) -------------------
            var baseOptions = new BaseOptions(
                BaseOptions.Delegate.CPU,
                modelAssetPath: modelFileName);
            var options = new HandLandmarkerOptions(
                baseOptions: baseOptions,
                runningMode: RunningMode.LIVE_STREAM,
                numHands: 2,
                resultCallback: OnHandLandmarkDetectionOutput);
            _landmarker = HandLandmarker.CreateFromOptions(options, Mediapipe.Unity.GpuManager.GpuResources);

            _framePool = new Mediapipe.Unity.Experimental.TextureFramePool(
                _webcam.width, _webcam.height, TextureFormat.RGBA32, 10);
            _imageProcessingOptions = new ImageProcessingOptions(rotationDegrees: 0);

            Debug.Log("[CardboardPort] MediaPipe HandLandmarker pronto.");

            // ---- 4) Loop de detecção ------------------------------------
            while (_running)
            {
                if (_webcam != null && _webcam.didUpdateThisFrame)
                {
                    using (var image = _framePool.Acquire())
                    {
                        image.CopyTextureToTexture(_webcam);
                        _landmarker.DetectAsync(image, GetTimestampMillis(), _imageProcessingOptions);
                    }
                }
                yield return null;
            }
        }

        // Chamado pela thread do MediaPipe (background). NÃO chamar Unity API aqui.
        void OnHandLandmarkDetectionOutput(HandLandmarkerResult result, Image image, long timestamp)
        {
            var left = new HandFrame();
            var right = new HandFrame();

            if (result != null && result.handLandmarks != null)
            {
                for (int i = 0; i < result.handLandmarks.Count; i++)
                {
                    var frame = new HandFrame { present = true };
                    var pts = result.handLandmarks[i].landmarks;
                    frame.points = new Vector3[pts.Count];
                    for (int j = 0; j < pts.Count; j++)
                        frame.points[j] = new Vector3(pts[j].x, pts[j].y, pts[j].z);

                    if (result.handedness != null && i < result.handedness.Count
                        && result.handedness[i].categories.Count > 0)
                    {
                        var cat = result.handedness[i].categories[0];
                        frame.isLeft = cat.categoryName == "Left";
                        frame.confidence = cat.score;
                    }

                    if (frame.isLeft) left = frame; else right = frame;
                }
            }

            Left = left;
            Right = right;
            HasNewData = true;
        }

        static long GetTimestampMillis() => (long)(Time.time * 1000.0);
    }
}
