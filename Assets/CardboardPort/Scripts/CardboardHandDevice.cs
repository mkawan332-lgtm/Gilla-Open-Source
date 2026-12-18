// CardboardHandDevice.cs
// ============================================================================
//  Gilla — Port Cardboard (Android)
//  Dispositivos XR "mão esquerda / mão direita" alimentados pelo rastreamento
//  de mãos da câmera traseira.
//
//  POR QUE ESTE ARQUIVO EXISTE
//  ---------------------------
//  O jogo original lê entrada de duas formas:
//    1) InputDevice.TryGetFeatureValue(CommonUsages.trigger / grip /
//       primaryButton / secondaryButton / primary2DAxis ...)   -> botões
//    2) Transforms de mão/cabeça do rig XR (locomoção Gorilla Tag) -> poses
//
//  Em vez de reescrever qualquer script do jogo, este arquivo cria dois
//  dispositivos XR (Input System) que expõem EXATAMENTE os mesmos canais.
//  Assim, InputDevices.GetDeviceAtXRNode(XRNode.LeftHand) passa a retornar
//  a mão rastreada, e TODOS os scripts originais (GillaHands, HandPoser,
//  GillaSticks, MonsterPlayer, ShopStand etc.) funcionam sem nenhuma alteração.
//
//  NENHUM script original foi modificado. Este arquivo é 100% novo.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.XR;
using UnityEngine.Scripting;
using UnityEngine.XR;

namespace CardboardPort
{
    /// <summary>
    /// Classe base de uma "mão" virtual. Herdar de XRController dá de graça
    /// todos os controles (trigger, grip, botões, stick, pose, trackingState),
    /// que são exatamente os que o jogo lê.
    /// </summary>
    public abstract class CardboardHandDeviceBase : XRController
    {
        /// <summary>Empurra pose (posição/rotação em metros, espaço de tracking).</summary>
        public void SetPose(Vector3 position, Quaternion rotation, bool tracked)
        {
            InputSystem.QueueDeltaStateEvent(devicePosition, position);
            InputSystem.QueueDeltaStateEvent(deviceRotation, rotation);
            InputSystem.QueueDeltaStateEvent(isTracked, tracked);
            InputSystem.QueueDeltaStateEvent(
                trackingState,
                tracked
                    ? (int)(InputTrackingState.Position | InputTrackingState.Rotation)
                    : (int)InputTrackingState.None);
        }

        /// <summary>Empurra botões/eixos (valores já mapeados a partir dos gestos).</summary>
        public void SetButtons(float trigger, float grip, bool primary, bool secondary, Vector2 stick)
        {
            InputSystem.QueueDeltaStateEvent(this.trigger, trigger);
            InputSystem.QueueDeltaStateEvent(this.grip, grip);
            InputSystem.QueueDeltaStateEvent(primaryButton, primary);
            InputSystem.QueueDeltaStateEvent(secondaryButton, secondary);
            InputSystem.QueueDeltaStateEvent(primary2DAxis, stick);
        }
    }

    // A "commonUsage" LeftHand/RightHand é o que faz XRController.leftHand e
    // InputDevices.GetDeviceAtXRNode(XRNode.LeftHand) encontrarem o dispositivo.
    [Preserve, InputControlLayout(displayName = "Cardboard Left Hand", commonUsages = new[] { "XR", "LeftHand" })]
    public class CardboardLeftHandDevice : CardboardHandDeviceBase { }

    [Preserve, InputControlLayout(displayName = "Cardboard Right Hand", commonUsages = new[] { "XR", "RightHand" })]
    public class CardboardRightHandDevice : CardboardHandDeviceBase { }

    /// <summary>
    /// Cria/registra os dois dispositivos e oferece o ponto único de escrita
    /// usado pelo GestureMapper / TouchHandDriver.
    /// </summary>
    public static class CardboardHandDevices
    {
        public static CardboardLeftHandDevice Left;
        public static CardboardRightHandDevice Right;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void RegisterLayouts()
        {
            InputSystem.RegisterLayout<CardboardLeftHandDevice>(
                matches: new InputDeviceMatcher().WithProduct("Cardboard Left Hand"));
            InputSystem.RegisterLayout<CardboardRightHandDevice>(
                matches: new InputDeviceMatcher().WithProduct("Cardboard Right Hand"));
        }

        /// <summary>Chamado pelo bootstrap. Seguro chamar mais de uma vez.</summary>
        public static void Initialize()
        {
            if (Left == null)
                Left = Create<CardboardLeftHandDevice>("Cardboard Left Hand", InputDeviceCharacteristics.Left);
            if (Right == null)
                Right = Create<CardboardRightHandDevice>("Cardboard Right Hand", InputDeviceCharacteristics.Right);
        }

        static T Create<T>(string product, InputDeviceCharacteristics hand) where T : CardboardHandDeviceBase
        {
            // O descritor diz ao subsistema XR (ponte p/ InputDevices legado):
            //  - quais características o dispositivo tem (mão esquerda/direita)
            //  - quais features ele expõe e de que tipo
            // Os tipos abaixo seguem o mapeamento oficial do XR SDK:
            //   devicePosition -> Axis3D, deviceRotation -> Rotation,
            //   trigger/grip -> Axis1D, botões -> Binary, stick -> Axis2D,
            //   isTracked -> Binary, trackingState -> DiscreteStates (uint).
            var descriptor = new XRDeviceDescriptor
            {
                deviceName = product,
                manufacturer = "CardboardPort",
                serialNumber = product,
                characteristics = InputDeviceCharacteristics.TrackedDevice
                                  | InputDeviceCharacteristics.HeldInHand
                                  | hand,
                inputFeatures = new List<XRFeatureDescriptor>
                {
                    new XRFeatureDescriptor { name = "devicePosition",  featureType = FeatureType.Axis3D },
                    new XRFeatureDescriptor { name = "deviceRotation",  featureType = FeatureType.Rotation },
                    new XRFeatureDescriptor { name = "trigger",         featureType = FeatureType.Axis1D },
                    new XRFeatureDescriptor { name = "grip",            featureType = FeatureType.Axis1D },
                    new XRFeatureDescriptor { name = "primaryButton",   featureType = FeatureType.Binary },
                    new XRFeatureDescriptor { name = "secondaryButton", featureType = FeatureType.Binary },
                    new XRFeatureDescriptor { name = "primary2DAxis",   featureType = FeatureType.Axis2D },
                    new XRFeatureDescriptor { name = "isTracked",       featureType = FeatureType.Binary },
                    new XRFeatureDescriptor { name = "trackingState",   featureType = FeatureType.DiscreteStates },
                }
            };

            var description = new InputDeviceDescription
            {
                product = product,
                manufacturer = "CardboardPort",
                capabilities = descriptor.ToJson()
            };

            return (T)InputSystem.AddDevice(description);
        }

        // ---- API pública usada pelo mapeamento de gestos -------------------

        public static void SetLeftPose(Vector3 p, Quaternion r, bool tracked)
        {
            if (Left != null) Left.SetPose(p, r, tracked);
        }

        public static void SetRightPose(Vector3 p, Quaternion r, bool tracked)
        {
            if (Right != null) Right.SetPose(p, r, tracked);
        }

        public static void SetLeftButtons(float trigger, float grip, bool primary, bool secondary, Vector2 stick)
        {
            if (Left != null) Left.SetButtons(trigger, grip, primary, secondary, stick);
        }

        public static void SetRightButtons(float trigger, float grip, bool primary, bool secondary, Vector2 stick)
        {
            if (Right != null) Right.SetButtons(trigger, grip, primary, secondary, stick);
        }
    }
}
