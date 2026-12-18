// CalibrationScreen.cs
// ============================================================================
//  Gilla — Port Cardboard (Android)
//  Tela de calibração exibida no início: orienta o usuário a posicionar as
//  mãos na frente da câmera traseira e confirma quando o rastreamento está
//  funcionando, antes de entrar no jogo.
//
//  É um Canvas em Screen Space (renderizado igual nos dois olhos), simples e
//  sem dependências. O botão "Começar" pode ser tocado na tela ou confirmado
//  automaticamente quando as duas mãos são detectadas.
// ============================================================================

using UnityEngine;
using UnityEngine.UI;

namespace CardboardPort
{
    public class CalibrationScreen : MonoBehaviour
    {
        public static CalibrationScreen Instance;

        [Header("UI (opcional — se vazio, cria uma UI mínima)")]
        public Text statusText;
        public Button startButton;
        public GameObject panel;

        public bool Calibrated { get; private set; }

        MediaPipeHandTracker _tracker;
        float _bothHandsTime;

        void Awake()
        {
            Instance = this;
            if (panel == null) BuildMinimalUI();
            if (startButton != null) startButton.onClick.AddListener(Confirm);
            gameObject.SetActive(true);
        }

        void Start()
        {
            _tracker = MediaPipeHandTracker.Instance;
        }

        void Update()
        {
            if (Calibrated) return;

            bool left = _tracker != null && _tracker.Left.present;
            bool right = _tracker != null && _tracker.Right.present;

            if (statusText != null)
            {
                if (left && right) statusText.text = "Mãos detectadas! Toque em Começar.";
                else if (left || right) statusText.text = "Uma mão detectada. Mostre a outra mão.";
                else statusText.text = "Aponte as mãos para a câmera traseira do celular.";
            }

            // Confirmação automática após 1,2s com as duas mãos visíveis.
            if (left && right)
            {
                _bothHandsTime += Time.deltaTime;
                if (_bothHandsTime > 1.2f) Confirm();
            }
            else _bothHandsTime = 0f;
        }

        public void Confirm()
        {
            if (Calibrated) return;
            Calibrated = true;
            Debug.Log("[CardboardPort] Calibração concluída.");
            if (panel != null) panel.SetActive(false);
            gameObject.SetActive(false);
        }

        void BuildMinimalUI()
        {
            // Canvas simples em Screen Space (mesmo nos dois olhos).
            var canvasGo = new GameObject("CalibrationCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();
            canvasGo.transform.SetParent(transform, false);

            panel = new GameObject("Panel");
            panel.transform.SetParent(canvasGo.transform, false);
            var bg = panel.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.75f);
            var rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

            var title = MakeText(panel.transform, "GILLA — Cardboard", 42, new Vector2(0, 120));
            var info = MakeText(panel.transform,
                "Coloque o celular no suporte Cardboard.\nA câmera traseira vai rastrear suas mãos.\n\nAponte as mãos para a câmera traseira.", 24, new Vector2(0, 20));
            statusText = MakeText(panel.transform, "...", 22, new Vector2(0, -90));

            var btnGo = new GameObject("StartButton");
            btnGo.transform.SetParent(panel.transform, false);
            var btnRt = btnGo.AddComponent<RectTransform>();
            btnRt.anchorMin = btnRt.anchorMax = new Vector2(0.5f, 0f);
            btnRt.offsetMin = new Vector2(-140, 40);
            btnRt.offsetMax = new Vector2(140, 110);
            var btnImg = btnGo.AddComponent<Image>();
            btnImg.color = new Color(0.2f, 0.6f, 0.3f, 1f);
            startButton = btnGo.AddComponent<Button>();
            var label = MakeText(btnGo.transform, "Começar", 28, Vector2.zero);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            label.rectTransform.offsetMin = new Vector2(-100, -20);
            label.rectTransform.offsetMax = new Vector2(100, 20);
        }

        Text MakeText(Transform parent, string content, int size, Vector2 anchoredPos)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(-400, -60);
            rt.offsetMax = new Vector2(400, 60);
            rt.anchoredPosition = anchoredPos;
            var text = go.AddComponent<Text>();
            text.text = content;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return text;
        }
    }
}
