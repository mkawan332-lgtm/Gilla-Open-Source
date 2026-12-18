// CardboardPortBootstrap.cs
// ============================================================================
//  Gilla — Port Cardboard (Android)
//  Ponto de entrada do port: cria os dispositivos de mão, pede permissão de
//  câmera, ajusta a qualidade para celulares intermediários (Poco) e liga o
//  rastreamento + calibração.
//
//  Coloque este componente (e os demais do port) numa GameObject na cena
//  inicial (Loading). Ele NÃO altera nenhum objeto do jogo original.
// ============================================================================

using System.Collections;
using UnityEngine;

namespace CardboardPort
{
    public class CardboardPortBootstrap : MonoBehaviour
    {
        // Auto-inicialização: cria o GameObject do port ANTES da cena carregar,
        // sem precisar editar nenhuma cena do jogo original.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AutoInit()
        {
            if (FindObjectOfType<CardboardPortBootstrap>() != null) return;
            var go = new GameObject("CardboardPort");
            go.AddComponent<CardboardPortBootstrap>();
        }

        [Header("Modo de entrada")]
        [Tooltip("Se true, usa o rastreamento de mãos (MediaPipe). Se false, usa o driver de toque (teste).")]
        public bool useHandTracking = true;

        [Header("Qualidade (celulares intermediários)")]
        public int targetFrameRate = 60;
        public float renderScale = 0.85f;

        MediaPipeHandTracker _tracker;
        GestureMapper _gestureMapper;
        TouchHandDriver _touchDriver;
        CalibrationScreen _calibration;

        IEnumerator Start()
        {
            // 1) Dispositivos XR das mãos (o jogo passa a enxergá-los).
            CardboardHandDevices.Initialize();

            // 2) Qualidade / desempenho.
            Application.targetFrameRate = targetFrameRate;
            QualitySettings.vSyncCount = 0; // o Cardboard controla o vsync
            Debug.Log($"[CardboardPort] targetFrameRate={targetFrameRate}, renderScale={renderScale}");

            // 3) Permissão de câmera (Android).
            if (!Application.isEditor)
            {
                var op = Application.RequestUserAuthorization(UserAuthorization.WebCam);
                yield return op;
                if (op.isValid && op.denied)
                {
                    Debug.LogError("[CardboardPort] Permissão de câmera negada. Sem câmera, o rastreamento de mãos não funciona.");
                }
            }

            // 4) Monta os componentes do port.
            _tracker = gameObject.AddComponent<MediaPipeHandTracker>();
            _gestureMapper = gameObject.AddComponent<GestureMapper>();
            _touchDriver = gameObject.AddComponent<TouchHandDriver>();
            _calibration = gameObject.AddComponent<CalibrationScreen>();

            // 5) Liga a entrada escolhida.
            if (useHandTracking)
            {
                _touchDriver.enabled_ = false;
                _tracker.StartTracking();
            }
            else
            {
                _gestureMapper.enabled = false;
                _tracker.StopTracking();
                _touchDriver.enabled_ = true;
            }

            Debug.Log("[CardboardPort] Bootstrap pronto. Aguardando calibração...");
        }
    }
}
