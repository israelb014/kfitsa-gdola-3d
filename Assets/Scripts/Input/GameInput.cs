using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Kfitsa3D
{
    public enum DeviceKind { Keyboard, PlayStation, Xbox, Gamepad, Touch }

    /// All player input. Actions are built in code (New Input System); touch controls write into the same state.
    /// Default layout: ✕/A jump, □/X action, R2·L2 crouch / ground pound, L1·R3 camera reset, Options pause.
    [DefaultExecutionOrder(-100)]
    public class GameInput : MonoBehaviour
    {
        public static GameInput I { get; private set; }
        public static event Action<DeviceKind> DeviceChanged;

        public DeviceKind Kind { get; private set; } = DeviceKind.Keyboard;
        public bool GamepadConnected => Gamepad.all.Count > 0;

        // Per-frame state read by gameplay
        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }          // degrees this frame (already sensitivity-scaled)
        public bool JumpDown, JumpHeld, ActionDown, ActionHeld, CrouchDown, CrouchHeld, CamResetDown, PauseDown;
        public bool TouchDriven => Kind == DeviceKind.Touch;
        public bool AnyGameplayDown => JumpDown || ActionDown || CrouchDown;

        // Touch overlay feeds these each frame
        [NonSerialized] public Vector2 touchMove, touchLook;
        [NonSerialized] public bool touchJump, touchJumpHeld, touchAction, touchActionHeld, touchCrouch, touchCrouchHeld, touchCam, touchPause;
        public float LastTouchTime { get; private set; } = -99f;

        InputAction move, look, lookMouse, jump, action, crouch, camReset, pause;
        public InputActionMap Map { get; private set; }

        public static void Create()
        {
            if (I) return;
            var go = new GameObject("GameInput"); DontDestroyOnLoad(go); go.AddComponent<GameInput>();
        }

        void Awake()
        {
            I = this;
            Map = new InputActionMap("Gameplay");
            move = Map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            move.AddBinding("<Gamepad>/leftStick");
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow").With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            look = Map.AddAction("Look", InputActionType.Value, expectedControlLayout: "Vector2");
            look.AddBinding("<Gamepad>/rightStick");
            lookMouse = Map.AddAction("LookMouse", InputActionType.Value, expectedControlLayout: "Vector2");
            lookMouse.AddBinding("<Mouse>/delta");
            jump = Map.AddAction("Jump", InputActionType.Button);
            jump.AddBinding("<Gamepad>/buttonSouth"); jump.AddBinding("<Gamepad>/buttonEast"); jump.AddBinding("<Keyboard>/space"); jump.AddBinding("<Keyboard>/z");
            action = Map.AddAction("Action", InputActionType.Button);
            // action = run while held (side-scroller): □/X or △/Y, Shift, X, E, left mouse
            action.AddBinding("<Gamepad>/buttonWest"); action.AddBinding("<Gamepad>/buttonNorth"); action.AddBinding("<Keyboard>/leftShift"); action.AddBinding("<Keyboard>/rightShift");
            action.AddBinding("<Keyboard>/x"); action.AddBinding("<Keyboard>/e"); action.AddBinding("<Mouse>/leftButton");
            crouch = Map.AddAction("Crouch", InputActionType.Button);
            crouch.AddBinding("<Gamepad>/rightTrigger").WithInteraction("press(pressPoint=0.4)");
            crouch.AddBinding("<Gamepad>/leftTrigger").WithInteraction("press(pressPoint=0.4)");
            crouch.AddBinding("<Keyboard>/c"); crouch.AddBinding("<Mouse>/rightButton");
            camReset = Map.AddAction("CamReset", InputActionType.Button);
            camReset.AddBinding("<Gamepad>/leftShoulder"); camReset.AddBinding("<Gamepad>/rightStickPress");
            camReset.AddBinding("<Mouse>/middleButton"); camReset.AddBinding("<Keyboard>/q");
            pause = Map.AddAction("Pause", InputActionType.Button);
            pause.AddBinding("<Gamepad>/start"); pause.AddBinding("<Keyboard>/escape"); pause.AddBinding("<Keyboard>/p");
            Map.Enable();
            InputSystem.onDeviceChange += OnDeviceChange;
            InputSystem.onEvent += OnAnyEvent;
            if (Gamepad.current != null) SetKind(KindOf(Gamepad.current));
            else if (Application.isMobilePlatform) SetKind(DeviceKind.Touch);
        }

        void OnDestroy()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
            InputSystem.onEvent -= OnAnyEvent;
        }

        void OnDeviceChange(InputDevice d, InputDeviceChange c)
        {
            if (d is Gamepad g && (c == InputDeviceChange.Added || c == InputDeviceChange.Reconnected)) SetKind(KindOf(g));
            if (d is Gamepad && (c == InputDeviceChange.Removed || c == InputDeviceChange.Disconnected) && Gamepad.all.Count == 0)
                SetKind(Application.isMobilePlatform ? DeviceKind.Touch : DeviceKind.Keyboard);
        }

        /// Switch glyphs to whatever device was actually used last (ignores stick noise).
        void OnAnyEvent(InputEventPtr e, InputDevice d)
        {
            if (!e.IsA<StateEvent>() && !e.IsA<DeltaStateEvent>()) return;
            if (d is Gamepad g)
            {
                if (Kind == DeviceKind.Keyboard || Kind == DeviceKind.Touch || KindOf(g) != Kind)
                    foreach (var c in e.EnumerateChangedControls(d, .5f))
                        if (c is UnityEngine.InputSystem.Controls.ButtonControl || c.parent is UnityEngine.InputSystem.Controls.StickControl) { SetKind(KindOf(g)); break; }
            }
            else if (d is Keyboard && Kind != DeviceKind.Keyboard)
            {
                foreach (var _ in e.EnumerateChangedControls(d, .5f)) { SetKind(DeviceKind.Keyboard); break; }
            }
            else if (d is Mouse && Kind != DeviceKind.Keyboard && Kind != DeviceKind.Touch && !Application.isMobilePlatform)
            {
                foreach (var c in e.EnumerateChangedControls(d, 3f)) { if (c.name == "delta" || c is UnityEngine.InputSystem.Controls.ButtonControl) { SetKind(DeviceKind.Keyboard); break; } }
            }
        }

        public static DeviceKind KindOf(InputDevice d)
        {
            if (d == null) return DeviceKind.Keyboard;
            var desc = (d.description.manufacturer + " " + d.description.product + " " + d.description.interfaceName + " " + d.name + " " + d.layout).ToLowerInvariant();
            if (d is UnityEngine.InputSystem.DualShock.DualShockGamepad || desc.Contains("dualsense") || desc.Contains("dualshock") ||
                desc.Contains("sony") || desc.Contains("playstation") || desc.Contains("054c") || desc.Contains("wireless controller") || desc.Contains("ps5") || desc.Contains("ps4"))
                return DeviceKind.PlayStation;
            if (d is UnityEngine.InputSystem.XInput.XInputController || desc.Contains("xbox") || desc.Contains("xinput") || desc.Contains("045e") || desc.Contains("microsoft"))
                return DeviceKind.Xbox;
            return DeviceKind.Gamepad;
        }

        void SetKind(DeviceKind k)
        {
            if (k == Kind) return;
            Kind = k; DeviceChanged?.Invoke(k);
            Debug.Log($"INPUT device={k} pads=[{string.Join(", ", System.Linq.Enumerable.Select(Gamepad.all, g => g.name + ":" + KindOf(g)))}]");
        }

        public void NoteTouch()
        {
            LastTouchTime = Time.unscaledTime;
            if (!GamepadConnected) SetKind(DeviceKind.Touch);
        }

        void Update()
        {
            var s = Game.Save != null ? Game.Save.settings : null;
            float sens = s != null ? s.camSensitivity : 1f;
            bool invX = s != null && s.invertX, invY = s != null && s.invertY;

            Vector2 m = move.ReadValue<Vector2>() + touchMove;
            // radial dead zone + response curve for analog feel
            float mag = m.magnitude;
            m = mag < .12f ? Vector2.zero : m / mag * Mathf.Min(1f, (mag - .12f) / .8f);
            Move = m;

            Vector2 stick = look.ReadValue<Vector2>();
            if (stick.magnitude < .15f) stick = Vector2.zero;
            Vector2 lk = stick * new Vector2(200f, 120f) * Time.unscaledDeltaTime;   // deg per second at full tilt
            bool locked = Cursor.lockState == CursorLockMode.Locked || Application.isMobilePlatform;
            if (locked && Time.timeScale > 0) lk += lookMouse.ReadValue<Vector2>() * .12f;
            lk += touchLook;
            lk *= sens;
            if (invX) lk.x = -lk.x;
            if (invY) lk.y = -lk.y;
            Look = lk;

            JumpDown = jump.WasPressedThisFrame() || touchJump;
            JumpHeld = jump.IsPressed() || touchJumpHeld;
            ActionDown = action.WasPressedThisFrame() || touchAction;
            ActionHeld = action.IsPressed() || touchAction || touchActionHeld;
            CrouchDown = crouch.WasPressedThisFrame() || touchCrouch;
            CrouchHeld = crouch.IsPressed() || touchCrouchHeld;
            CamResetDown = camReset.WasPressedThisFrame() || touchCam;
            PauseDown = pause.WasPressedThisFrame() || touchPause;
            touchJump = touchAction = touchCrouch = touchCam = touchPause = false;
            touchLook = Vector2.zero;
        }

        /// UI helpers so menus can be driven by any device.
        public bool UISubmit() => (Gamepad.current?.buttonSouth.wasPressedThisFrame ?? false) || (Keyboard.current?.enterKey.wasPressedThisFrame ?? false) || (Keyboard.current?.spaceKey.wasPressedThisFrame ?? false);
        public bool UICancel() => (Gamepad.current?.buttonEast.wasPressedThisFrame ?? false) || (Keyboard.current?.escapeKey.wasPressedThisFrame ?? false);
    }
}
