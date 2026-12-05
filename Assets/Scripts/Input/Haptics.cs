using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kfitsa3D
{
    /// Vibration and the DualSense / DualShock light bar, wherever the platform supports them.
    /// Gamepads: Input System motor commands (Windows, Linux HID, Android where available).
    /// Browser: Gamepad API vibrationActuator via a small jslib. Phone without a controller: the phone's vibrator.
    public class Haptics : MonoBehaviour
    {
        public static Haptics I { get; private set; }
        float stopAt, low, high;
        Color bar = new Color(.18f, .8f, .44f);
        Gamepad lastPad;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void KfVibrate(float weak, float strong, int ms);
#endif

        public static void Create()
        {
            if (I) return;
            var go = new GameObject("Haptics"); DontDestroyOnLoad(go); go.AddComponent<Haptics>();
        }

        void Awake() { I = this; }

        static bool Enabled => Game.Save == null || Game.Save.settings.vibration;

        /// low = weak (high-frequency) motor, high = strong motor, both 0..1.
        public static void Pulse(float lowMotor, float highMotor, float seconds)
        {
            if (!I || !Enabled) return;
            I.Play(lowMotor, highMotor, seconds);
        }

        public static void Light() => Pulse(.25f, .05f, .06f);
        public static void Medium() => Pulse(.45f, .3f, .1f);
        public static void Heavy() => Pulse(.7f, .9f, .22f);

        void Play(float l, float h, float sec)
        {
            var pad = Gamepad.current;
            if (pad != null)
            {
                low = Mathf.Max(low, l); high = Mathf.Max(high, h);
                stopAt = Mathf.Max(stopAt, Time.unscaledTime + sec);
                try { pad.SetMotorSpeeds(low, high); } catch { }
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            try { KfVibrate(l, h, Mathf.RoundToInt(sec * 1000)); } catch { }
#endif
#if UNITY_ANDROID && !UNITY_EDITOR
            if (pad == null && sec >= .08f && h >= .3f) PhoneVibrate(Mathf.RoundToInt(sec * 600));
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static void PhoneVibrate(int ms)
        {
            try
            {
                if (vibrator == null)
                {
                    using var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    var act = up.GetStatic<AndroidJavaObject>("currentActivity");
                    vibrator = act.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                vibrator?.Call("vibrate", (long)ms);
            }
            catch { Handheld.Vibrate(); }
        }
#endif

        /// Light bar colour of the level (PlayStation pads that expose it).
        public static void SetLightBar(Color c)
        {
            if (!I) return;
            I.bar = c; I.ApplyBar(Gamepad.current);
        }

        void ApplyBar(Gamepad pad)
        {
            if (pad is UnityEngine.InputSystem.DualShock.DualShockGamepad ds)
            {
                try { ds.SetLightBarColor(bar); } catch { }
            }
        }

        void Update()
        {
            var pad = Gamepad.current;
            if (pad != lastPad) { lastPad = pad; ApplyBar(pad); }
            if (stopAt > 0 && Time.unscaledTime >= stopAt)
            {
                stopAt = 0; low = high = 0;
                foreach (var g in Gamepad.all) { try { g.SetMotorSpeeds(0, 0); } catch { } }
            }
        }

        void OnApplicationPause(bool p) { if (p) StopAll(); }
        void OnDestroy() => StopAll();
        static void StopAll()
        {
            foreach (var g in Gamepad.all) { try { g.ResetHaptics(); } catch { } }
        }
    }
}
