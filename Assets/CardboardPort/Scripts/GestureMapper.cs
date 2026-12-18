// GestureMapper.cs
// ============================================================================
//  Gilla — Port Cardboard (Android)
//  Converte os 21 pontos do MediaPipe em pose + botões das "mãos" virtuais,
//  alimentando o PortInput (shim que os scripts originais leem via
//  InputDevices.GetDeviceAtXRNode).
//
//  MAPEAMENTO (pedido original):
//    pinça (polegar+indicador)  -> grip      (pegar/agarrar)
//    indicador apontado         -> trigger   (gatilho / usar / atacar)
//    mão aberta                 -> soltar    (grip = 0)
//    posição da mão no mundo    -> posição do controller
//    polegar+dedo médio (pinça)  -> primaryButton
//    polegar+anelar  (pinça)    -> secondaryButton
//    punho fechado              -> grip      (pegar alternativo)
//
//  A câmera NÃO mede profundidade real: x/y vêm da imagem 2D e o z do
//  MediaPipe é relativo. A "profundidade" da mão é estimada a partir dele
//  (limitada a um alcance confortável à frente do jogador). A locomoção
//  Gorilla Tag (empurrar com as mãos) funciona de forma aproximada — limitação
//  conhecida e aceita no escopo deste port.
//
//  A pose é composta com a cabeça (Camera.main.transform.parent = Head, no
//  mesmo espaço local que o TrackedPose grava), então as mãos acompanham o
//  giro de cabeça do Cardboard.
//
//  Inclui: suavização (filtro exponencial) e tratamento de perda de
//  rastreamento (mantém a última pose em vez de "teleportar" a mão).
// ============================================================================

using UnityEngine;

namespace CardboardPort
{
    public class GestureMapper : MonoBehaviour
    {
        [Header("Espaço de alcance das mãos (metros, à frente do jogador)")]
        public float reachX = 0.38f;        // metade da largura útil
        public float baseHeight = 1.05f;    // altura central das mãos
        public float reachY = 0.38f;        // metade da altura útil
        public float baseForward = 0.45f;   // distância central à frente
        public float zScale = 0.45f;        // quanto o z relativo modula a distância
        public float minForward = 0.15f;
        public float maxForward = 0.85f;

        [Header("Suavização (maior = mais suave, menor = mais responsivo)")]
        public float smoothing = 14f;

        [Header("Gestos (razões normalizadas pelo tamanho da mão)")]
        public float pinchThreshold = 0.32f;   // dist(polegar, indicador) / tamanho
        public float extendedThreshold = 0.72f; // dedo esticado
        public float foldedThreshold = 0.55f;   // dedo dobrado

        [Header("Perda de rastreamento")]
        public float lostGraceSeconds = 0.6f;  // segura a última pose por este tempo

        // Índices MediaPipe Hands
        const int WRIST = 0, THUMB_TIP = 4;
        const int INDEX_MCP = 5, INDEX_TIP = 8;
        const int MIDDLE_MCP = 9, MIDDLE_TIP = 12;
        const int RING_MCP = 13, RING_TIP = 16;
        const int PINKY_MCP = 17, PINKY_TIP = 20;

        MediaPipeHandTracker _tracker;

        // Estado por mão
        readonly HandState _left = new HandState();
        readonly HandState _right = new HandState();

        class HandState
        {
            public Vector3 smoothPos;
            public Quaternion smoothRot = Quaternion.identity;
            public bool hasPose;
            public float lastSeenTime = -10f;
            public bool tracked;
        }

        void Start()
        {
            _tracker = MediaPipeHandTracker.Instance;
        }

        void Update()
        {
            if (_tracker == null) _tracker = MediaPipeHandTracker.Instance;
            if (_tracker == null) return;

            float now = Time.time;
            bool headOk = PortInput.TryGetHeadLocalPose(out Vector3 headPos,
                                                        out Quaternion headRot);
            ProcessHand(_tracker.Left, _left, isLeftHand: true, now, headOk, headPos, headRot);
            ProcessHand(_tracker.Right, _right, isLeftHand: false, now, headOk, headPos, headRot);
        }

        void ProcessHand(HandFrame frame, HandState st, bool isLeftHand, float now,
                         bool headOk, Vector3 headPos, Quaternion headRot)
        {
            bool fresh = frame.present && frame.points != null && frame.points.Length == 21;

            if (fresh)
            {
                st.lastSeenTime = now;
                st.tracked = true;

                Vector3 targetPos = MapPosition(frame.points, headOk, headPos, headRot);
                Quaternion targetRot = MapRotation(frame.points, headOk, headRot);

                if (!st.hasPose)
                {
                    st.smoothPos = targetPos;
                    st.smoothRot = targetRot;
                    st.hasPose = true;
                }
                else
                {
                    float t = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
                    st.smoothPos = Vector3.Lerp(st.smoothPos, targetPos, t);
                    st.smoothRot = Quaternion.Slerp(st.smoothRot, targetRot, t);
                }

                ComputeGestures(frame.points, out float trigger, out float grip,
                                out bool primary, out bool secondary);

                Push(st, isLeftHand, trigger, grip, primary, secondary, tracked: true);
            }
            else
            {
                // Perda de rastreamento: mantém a ÚLTIMA pose (não zera).
                bool withinGrace = (now - st.lastSeenTime) <= lostGraceSeconds;
                if (st.hasPose)
                {
                    // Durante a graça, continua "tracked" com a última pose.
                    // Depois, marca como não-rastreado mas mantém a pose.
                    Push(st, isLeftHand, 0f, 0f, false, false, tracked: withinGrace);
                }
            }
        }

        void Push(HandState st, bool isLeftHand, float trigger, float grip,
                  bool primary, bool secondary, bool tracked)
        {
            Vector2 stick = Vector2.zero; // sem thumbstick no modo mãos
            if (isLeftHand)
            {
                PortInput.SetLeft(st.smoothPos, st.smoothRot, tracked,
                                  trigger, grip, primary, secondary, stick);
            }
            else
            {
                PortInput.SetRight(st.smoothPos, st.smoothRot, tracked,
                                   trigger, grip, primary, secondary, stick);
            }
        }

        // ---- Posição: imagem 2D -> espaço local do rig (Player) ----------
        // Composta com a cabeça: pos = headPos + headRot * delta, onde delta
        // é à frente da cabeça (+Z local) com deslocamentos laterais/verticais
        // vindos da imagem. headOk=false => apenas o delta (identidade).
        Vector3 MapPosition(Vector3[] p, bool headOk, Vector3 headPos, Quaternion headRot)
        {
            Vector3 wrist = p[WRIST];

            // Profundidade à frente (z relativo do MediaPipe: negativo = mais perto).
            float ahead = Mathf.Clamp(baseForward + wrist.z * zScale, minForward, maxForward);
            float depthScale = ahead / Mathf.Max(0.01f, baseForward);

            // Imagem: x 0=esq..1=dir -> lateral; y 0=topo..1=baixo -> vertical.
            float x = (wrist.x - 0.5f) * 2f * reachX * depthScale;
            float y = (0.5f - wrist.y) * 2f * reachY * depthScale;

            Vector3 delta = new Vector3(x, y, ahead); // +Z = à frente da cabeça
            if (headOk)
                return headPos + headRot * delta;
            return delta;
        }

        // ---- Rotação: direção do dedo médio vira o "apontar" da mão -------
        Quaternion MapRotation(Vector3[] p, bool headOk, Quaternion headRot)
        {
            Vector3 wrist = p[WRIST];
            Vector3 mcp = p[MIDDLE_MCP];
            Vector3 dir = new Vector3(mcp.x - wrist.x, wrist.y - mcp.y, 0f);
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.up;
            dir.Normalize();
            // Aponta a mão ao longo do dedo médio; compõe com a cabeça.
            Quaternion local = Quaternion.LookRotation(dir, Vector3.up);
            return headOk ? headRot * local : local;
        }

        // ---- Gestos --------------------------------------------------------
        void ComputeGestures(Vector3[] p, out float trigger, out float grip,
                             out bool primary, out bool secondary)
        {
            trigger = 0f; grip = 0f; primary = false; secondary = false;

            float handSize = Vector3.Distance(p[WRIST], p[MIDDLE_MCP]);
            if (handSize < 1e-5f) return;

            float pinchIndex = Vector3.Distance(p[THUMB_TIP], p[INDEX_TIP]) / handSize;
            float pinchMiddle = Vector3.Distance(p[THUMB_TIP], p[MIDDLE_TIP]) / handSize;
            float pinchRing = Vector3.Distance(p[THUMB_TIP], p[RING_TIP]) / handSize;

            bool indexExt = Ext(p, INDEX_MCP, INDEX_TIP, handSize);
            bool middleExt = Ext(p, MIDDLE_MCP, MIDDLE_TIP, handSize);
            bool ringExt = Ext(p, RING_MCP, RING_TIP, handSize);
            bool pinkyExt = Ext(p, PINKY_MCP, PINKY_TIP, handSize);

            bool pinching = pinchIndex < pinchThreshold;

            // Pegar: pinça OU punho fechado.
            bool fist = !indexExt && !middleExt && !ringExt && !pinkyExt;
            if (pinching || fist) grip = 1f;

            // Gatilho: indicador apontado e demais dobrados (sem pinça).
            if (indexExt && !middleExt && !ringExt && !pinkyExt && !pinching)
                trigger = 1f;

            // Botões extras por pinças com outros dedos.
            if (pinchMiddle < pinchThreshold) primary = true;
            if (pinchRing < pinchThreshold) secondary = true;

            // Mão aberta (todos esticados, sem pinça) = soltar: grip/trigger já 0.
        }

        bool Ext(Vector3[] p, int mcp, int tip, float handSize)
        {
            float r = Vector3.Distance(p[mcp], p[tip]) / handSize;
            return r > extendedThreshold;
        }
    }
}
