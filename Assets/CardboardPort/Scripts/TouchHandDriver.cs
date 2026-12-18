// TouchHandDriver.cs
// ============================================================================
//  Gilla — Port Cardboard (Android)
//  Driver ALTERNATIVO de mãos via toque/mouse.
//
//  Serve para: (a) testar o jogo sem depender do MediaPipe; (b) fallback caso
//  o rastreamento por câmera falhe. NÃO substitui o rastreamento de mãos —
//  é só um modo de teste/auxílio.
//
//  Controles:
//    - Toque/esquerda do mouse: mão ESQUERDA (arrastar move; segurar = grip)
//    - Toque direita / botão direito do mouse: mão DIREITA
//    - Dois toques na mesma metade: grip daquela mão
//    - Toque rápido (tap): trigger daquela mão
// ============================================================================

using UnityEngine;

namespace CardboardPort
{
    public class TouchHandDriver : MonoBehaviour
    {
        public bool enabled_ = true;

        [Header("Mapeamento toque -> pose")]
        public float reachX = 0.38f;
        public float baseHeight = 1.05f;
        public float reachY = 0.38f;
        public float forward = 0.45f;

        readonly Vector3[] _pos = new Vector3[2];
        readonly bool[] _active = new bool[2];
        readonly bool[] _grip = new bool[2];
        readonly bool[] _triggerPulse = new bool[2];
        readonly float[] _touchStart = new float[2];

        void Update()
        {
            if (!enabled_) return;

            // Reseta pulsos de trigger
            _triggerPulse[0] = _triggerPulse[1] = false;

            HandlePointer(0, isMouse: true);
            HandleTouches();

            for (int h = 0; h < 2; h++)
            {
                if (!_active[h]) continue;
                Quaternion rot = Quaternion.identity;
                float trigger = _triggerPulse[h] ? 1f : 0f;
                float grip = _grip[h] ? 1f : 0f;
                if (h == 0)
                {
                    CardboardHandDevices.SetLeftPose(_pos[h], rot, true);
                    CardboardHandDevices.SetLeftButtons(trigger, grip, false, false, Vector2.zero);
                }
                else
                {
                    CardboardHandDevices.SetRightPose(_pos[h], rot, true);
                    CardboardHandDevices.SetRightButtons(trigger, grip, false, false, Vector2.zero);
                }
            }
        }

        void HandlePointer(int hand, bool isMouse)
        {
            // Mouse (útil no editor): botão esquerdo = mão esquerda, direito = direita.
            if (Input.GetMouseButtonDown(0)) { _active[0] = true; _grip[0] = true; }
            if (Input.GetMouseButtonUp(0)) { _active[0] = false; _grip[0] = false; }
            if (Input.GetMouseButtonDown(1)) { _active[1] = true; _grip[1] = true; }
            if (Input.GetMouseButtonUp(1)) { _active[1] = false; _grip[1] = false; }

            if (_active[0] && Input.mousePosition.x < Screen.width * 0.5f)
                _pos[0] = ScreenToPose(Input.mousePosition);
            if (_active[1] && Input.mousePosition.x >= Screen.width * 0.5f)
                _pos[1] = ScreenToPose(Input.mousePosition);
        }

        void HandleTouches()
        {
            foreach (var t in Input.touches)
            {
                int hand = t.position.x < Screen.width * 0.5f ? 0 : 1;
                switch (t.phase)
                {
                    case TouchPhase.Began:
                        _active[hand] = true;
                        _pos[hand] = ScreenToPose(t.position);
                        _touchStart[hand] = Time.time;
                        break;
                    case TouchPhase.Moved:
                    case TouchPhase.Stationary:
                        _pos[hand] = ScreenToPose(t.position);
                        // Segurar parado por um instante = grip.
                        _grip[hand] = (Time.time - _touchStart[hand]) > 0.25f;
                        break;
                    case TouchPhase.Ended:
                    case TouchPhase.Canceled:
                        // Toque rápido = trigger; soltar = fim do grip.
                        if ((Time.time - _touchStart[hand]) <= 0.25f) _triggerPulse[hand] = true;
                        _active[hand] = false;
                        _grip[hand] = false;
                        break;
                }
            }
        }

        Vector3 ScreenToPose(Vector2 screen)
        {
            float nx = screen.x / Screen.width;   // 0..1
            float ny = screen.y / Screen.height;  // 0..1 (baixo..cima)
            float x = (nx - 0.5f) * 2f * reachX;
            float y = baseHeight + (ny - 0.5f) * 2f * reachY;
            return new Vector3(x, y, -forward);
        }
    }
}
