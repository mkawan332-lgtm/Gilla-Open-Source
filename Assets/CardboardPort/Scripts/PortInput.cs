// PortInput.cs
// ============================================================================
//  Gilla — Port Cardboard (Android)
//  PONTO ÚNICO de entrada do jogo. Os scripts originais leem entrada por
//  UnityEngine.XR.InputDevices.GetDeviceAtXRNode(...) + device.TryGetFeatureValue
//  (~36 arquivos). Este arquivo fornece a MESMA superfície de API, porém:
//
//    - XRNode.Head  -> repassa para o dispositivo LEGADO real (o plugin
//                      Google Cardboard fornece a cabeça via subsistema XR
//                      nativo — funciona sem alteração);
//    - XRNode.LeftHand / RightHand -> serve o estado das "mãos" do port
//                      (MediaPipe + gestos, gravados em PortInput.Left/Right
//                      pelo GestureMapper / TouchHandDriver).
//
//  Assim, TODOS os scripts originais funcionam sem reescrever sua lógica;
//  a adaptação de entrada fica concentrada no port.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace CardboardPort
{
    /// <summary>Estado de uma "mão" virtual, no mesmo espaço do devicePosition
    /// legado (espaço local do rig Player — o mesmo que o TrackedPose lê).</summary>
    public struct PortHandState
    {
        public bool everSeen;     // já recebeu pose ao menos uma vez (=> isValid)
        public bool tracked;      // rastreando agora (ou dentro da graça)
        public Vector3 position;
        public Quaternion rotation;
        public float trigger;
        public float grip;
        public bool primary;
        public bool secondary;
        public Vector2 stick;     // sem thumbstick no modo mãos (zero)
    }

    /// <summary>Estado global escrito pelos drivers do port e lido pelo shim.</summary>
    public static class PortInput
    {
        public static PortHandState Left;
        public static PortHandState Right;

        public static void SetLeft(Vector3 pos, Quaternion rot, bool tracked,
            float trigger, float grip, bool primary, bool secondary, Vector2 stick)
        {
            var st = Left;
            st.everSeen = true;
            st.tracked = tracked;
            st.position = pos;
            st.rotation = rot;
            st.trigger = trigger;
            st.grip = grip;
            st.primary = primary;
            st.secondary = secondary;
            st.stick = stick;
            Left = st;
        }

        public static void SetRight(Vector3 pos, Quaternion rot, bool tracked,
            float trigger, float grip, bool primary, bool secondary, Vector2 stick)
        {
            var st = Right;
            st.everSeen = true;
            st.tracked = tracked;
            st.position = pos;
            st.rotation = rot;
            st.trigger = trigger;
            st.grip = grip;
            st.primary = primary;
            st.secondary = secondary;
            st.stick = stick;
            Right = st;
        }

        /// <summary>Pose da cabeça no espaço LOCAL do rig (= espaço que o
        /// TrackedPose grava em head.localPosition). Fonte: a transform da
        /// Camera.main (filha do Head). Fallback: dispositivo XR legado.</summary>
        public static bool TryGetHeadLocalPose(out Vector3 pos, out Quaternion rot)
        {
            var cam = Camera.main;
            Transform head = cam != null ? cam.transform.parent : null;
            if (head != null)
            {
                pos = head.localPosition;
                rot = head.localRotation;
                return true;
            }
            if (cam != null)
            {
                pos = cam.transform.position;
                rot = cam.transform.rotation;
                return true;
            }
            var d = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (d.isValid &&
                d.TryGetFeatureValue(CommonUsages.devicePosition, out pos) &&
                d.TryGetFeatureValue(CommonUsages.deviceRotation, out rot))
            {
                return true;
            }
            pos = Vector3.zero;
            rot = Quaternion.identity;
            return false;
        }
    }

    /// <summary>
    /// Fachada com a mesma superfície de UnityEngine.XR.InputDevice usada pelos
    /// scripts originais (isValid, TryGetFeatureValue dos 5 tipos usados,
    /// SendHapticImpulse). Struct, como o tipo original.
    /// </summary>
    public struct PortInputDevice
    {
        public enum Kind : byte { Invalid = 0, Real = 1, Hand = 2 }

        public Kind kind;
        public XRNode node;                       // usado quando kind == Hand
        private UnityEngine.XR.InputDevice _real; // usado quando kind == Real

        public static PortInputDevice MakeReal(UnityEngine.XR.InputDevice d)
        {
            return new PortInputDevice { kind = Kind.Real, _real = d };
        }

        public static PortInputDevice MakeHand(XRNode n)
        {
            return new PortInputDevice { kind = Kind.Hand, node = n };
        }

        public bool isValid
        {
            get
            {
                switch (kind)
                {
                    case Kind.Real: return _real.isValid;
                    case Kind.Hand:
                        return node == XRNode.LeftHand
                            ? PortInput.Left.everSeen
                            : PortInput.Right.everSeen;
                    default: return false;
                }
            }
        }

        private PortHandState HandState
        {
            get { return node == XRNode.LeftHand ? PortInput.Left : PortInput.Right; }
        }

        // ---- bool: isTracked / primaryButton / secondaryButton / userPresence
        public bool TryGetFeatureValue(InputFeatureUsage<bool> usage, out bool value)
        {
            if (kind == Kind.Real) return _real.TryGetFeatureValue(usage, out value);
            if (kind == Kind.Hand)
            {
                var st = HandState;
                if (usage.name == CommonUsages.isTracked.name) { value = st.tracked; return true; }
                if (usage.name == CommonUsages.primaryButton.name) { value = st.primary; return true; }
                if (usage.name == CommonUsages.secondaryButton.name) { value = st.secondary; return true; }
            }
            value = false;
            return false;
        }

        // ---- float: trigger / grip
        public bool TryGetFeatureValue(InputFeatureUsage<float> usage, out float value)
        {
            if (kind == Kind.Real) return _real.TryGetFeatureValue(usage, out value);
            if (kind == Kind.Hand)
            {
                var st = HandState;
                if (usage.name == CommonUsages.trigger.name) { value = st.trigger; return true; }
                if (usage.name == CommonUsages.grip.name) { value = st.grip; return true; }
            }
            value = 0f;
            return false;
        }

        // ---- Vector2: primary2DAxis (thumbstick — zero no modo só-mãos)
        public bool TryGetFeatureValue(InputFeatureUsage<Vector2> usage, out Vector2 value)
        {
            if (kind == Kind.Real) return _real.TryGetFeatureValue(usage, out value);
            if (kind == Kind.Hand)
            {
                if (usage.name == CommonUsages.primary2DAxis.name)
                {
                    value = HandState.stick;
                    return true;
                }
            }
            value = Vector2.zero;
            return false;
        }

        // ---- Vector3: devicePosition
        public bool TryGetFeatureValue(InputFeatureUsage<Vector3> usage, out Vector3 value)
        {
            if (kind == Kind.Real) return _real.TryGetFeatureValue(usage, out value);
            if (kind == Kind.Hand)
            {
                if (usage.name == CommonUsages.devicePosition.name)
                {
                    value = HandState.position;
                    return true;
                }
            }
            value = Vector3.zero;
            return false;
        }

        // ---- Quaternion: deviceRotation
        public bool TryGetFeatureValue(InputFeatureUsage<Quaternion> usage, out Quaternion value)
        {
            if (kind == Kind.Real) return _real.TryGetFeatureValue(usage, out value);
            if (kind == Kind.Hand)
            {
                if (usage.name == CommonUsages.deviceRotation.name)
                {
                    value = HandState.rotation;
                    return true;
                }
            }
            value = Quaternion.identity;
            return false;
        }

        // ---- Haptics: o celular não tem vibração por canal XR; no-op seguro.
        public bool SendHapticImpulse(uint channel, float amplitude, float duration)
        {
            if (kind == Kind.Real) return _real.SendHapticImpulse(channel, amplitude, duration);
            return false;
        }
    }

    /// <summary>Substituto de UnityEngine.XR.InputDevices para o port.</summary>
    public static class PortInputDevices
    {
        public static PortInputDevice GetDeviceAtXRNode(XRNode node)
        {
            if (node == XRNode.LeftHand) return PortInputDevice.MakeHand(XRNode.LeftHand);
            if (node == XRNode.RightHand) return PortInputDevice.MakeHand(XRNode.RightHand);
            if (node == XRNode.Head)
                return PortInputDevice.MakeReal(
                    UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.Head));
            return default(PortInputDevice); // inválido (olhos, etc.)
        }

        public static int GetDevicesWithCharacteristics(
            InputDeviceCharacteristics characteristics, List<PortInputDevice> inputDevices)
        {
            int n = 0;
            if ((characteristics & InputDeviceCharacteristics.Left) != 0)
            {
                inputDevices.Add(PortInputDevice.MakeHand(XRNode.LeftHand));
                n++;
            }
            if ((characteristics & InputDeviceCharacteristics.Right) != 0)
            {
                inputDevices.Add(PortInputDevice.MakeHand(XRNode.RightHand));
                n++;
            }
            return n;
        }
    }
}
