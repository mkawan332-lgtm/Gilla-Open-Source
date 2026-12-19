// Legacy XR input shim - replaces com.unity.modules.xr after OpenXR / Meta Quest removal.
//
// About 45 game scripts still ask the old VR runtime about the headset, hands and
// controllers (haptics, grips, tracked poses). The packages that used to answer were
// deleted, so this file answers for them: there is never a headset and never a device,
// which is exactly what the flat-screen desktop build already behaved like - every VR
// branch in the game stays dead, and the non-VR (mouse/keyboard, now touch) paths run.
//
// Haptics become a short, throttled phone buzz so gameplay feedback survives on Android.
using System.Collections.Generic;
using UnityEngine;

namespace UnityEngine.XR
{
    public static class XRSettings
    {
        // No XR loader can ever be active in this build.
        public static bool isDeviceActive { get { return false; } }
        public static bool enabled { get { return false; } }
        public static string loadedDeviceName { get { return string.Empty; } }
        public static float renderViewportScale { get { return 1f; } set { } }
    }

    // Values match the engine enum (scenes serialize TrackedPose.node as these ints).
    public enum XRNode
    {
        LeftEye = 0,
        RightEye = 1,
        CenterEye = 2,
        Head = 3,
        LeftHand = 4,
        RightHand = 5,
        GameController = 6,
        TrackingReference = 7,
        HardwareTracker = 8,
    }

    [System.Flags]
    public enum InputDeviceCharacteristics
    {
        None = 0,
        HeadMounted = 1,
        Camera = 2,
        HeldInHand = 4,
        HandTracking = 8,
        EyeTracking = 16,
        TrackedDevice = 32,
        Controller = 64,
        TrackingReference = 128,
        Left = 256,
        Right = 512,
        Simulated6DOF = 1024,
    }

    public struct InputFeatureUsage<T>
    {
        public string name;

        public InputFeatureUsage(string usageName)
        {
            name = usageName;
        }

        public static implicit operator InputFeatureUsage<T>(string usageName)
        {
            return new InputFeatureUsage<T>(usageName);
        }
    }

    // Always the default (invalid) device: isValid is false and every feature read fails,
    // so no code path can mistake this build for a headset.
    public struct InputDevice
    {
        public bool isValid { get { return false; } }

        public bool TryGetFeatureValue(InputFeatureUsage<bool> usage, out bool value)
        {
            value = false;
            return false;
        }

        public bool TryGetFeatureValue(InputFeatureUsage<float> usage, out float value)
        {
            value = 0f;
            return false;
        }

        public bool TryGetFeatureValue(InputFeatureUsage<Vector2> usage, out Vector2 value)
        {
            value = Vector2.zero;
            return false;
        }

        public bool TryGetFeatureValue(InputFeatureUsage<Vector3> usage, out Vector3 value)
        {
            value = Vector3.zero;
            return false;
        }

        public bool TryGetFeatureValue(InputFeatureUsage<Quaternion> usage, out Quaternion value)
        {
            value = Quaternion.identity;
            return false;
        }

        public bool SendHapticImpulse(uint channel, float amplitude, float duration)
        {
            PhoneBuzz(amplitude, duration);
            return false;
        }

        private static float lastBuzz = -10f;

        private static void PhoneBuzz(float amplitude, float duration)
        {
            if (amplitude < 0.1f || duration <= 0f)
            {
                return;
            }
            if (Time.unscaledTime - lastBuzz < 0.15f)
            {
                return;
            }
            lastBuzz = Time.unscaledTime;
            try
            {
                if (Application.isMobileDevice)
                {
                    Handheld.Vibrate();
                }
            }
            catch (System.Exception)
            {
                // No VIBRATE permission: feedback is optional, never fatal.
            }
        }
    }

    public static class InputDevices
    {
        public static InputDevice GetDeviceAtXRNode(XRNode node)
        {
            return default(InputDevice);
        }

        public static void GetDevicesWithCharacteristics(InputDeviceCharacteristics characteristics, List<InputDevice> inputDevices)
        {
            if (inputDevices != null)
            {
                inputDevices.Clear();
            }
        }

        public static void GetDevices(List<InputDevice> inputDevices)
        {
            if (inputDevices != null)
            {
                inputDevices.Clear();
            }
        }
    }

    public static class CommonUsages
    {
        public static InputFeatureUsage<bool> isTracked = new InputFeatureUsage<bool>("isTracked");
        public static InputFeatureUsage<bool> primaryButton = new InputFeatureUsage<bool>("primaryButton");
        public static InputFeatureUsage<bool> secondaryButton = new InputFeatureUsage<bool>("secondaryButton");
        public static InputFeatureUsage<bool> menuButton = new InputFeatureUsage<bool>("menuButton");
        public static InputFeatureUsage<bool> gripButton = new InputFeatureUsage<bool>("gripButton");
        public static InputFeatureUsage<bool> triggerButton = new InputFeatureUsage<bool>("triggerButton");
        public static InputFeatureUsage<float> grip = new InputFeatureUsage<float>("grip");
        public static InputFeatureUsage<float> trigger = new InputFeatureUsage<float>("trigger");
        public static InputFeatureUsage<Vector2> primary2DAxis = new InputFeatureUsage<Vector2>("primary2DAxis");
        public static InputFeatureUsage<Vector3> devicePosition = new InputFeatureUsage<Vector3>("devicePosition");
        public static InputFeatureUsage<Quaternion> deviceRotation = new InputFeatureUsage<Quaternion>("deviceRotation");
        public static InputFeatureUsage<Vector3> deviceVelocity = new InputFeatureUsage<Vector3>("deviceVelocity");
        public static InputFeatureUsage<Vector3> deviceAngularVelocity = new InputFeatureUsage<Vector3>("deviceAngularVelocity");
    }
}
