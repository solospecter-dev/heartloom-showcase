using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PixelMyth.Controls
{
    /// <summary>Keyboard actions the player can rebind (Settings > Controls). Mouse and gamepad stay fixed.</summary>
    public enum BindAction { MoveUp, MoveDown, MoveLeft, MoveRight, Dash, Needle, Interact, Journal }

    /// <summary>
    /// Keyboard bindings, stored in settings.json as "Action=KeyCode" strings. Binding a key that another action already
    /// uses swaps the two, so no action is ever left unbound and no key does two things.
    /// </summary>
    public sealed class KeyBindings
    {
        public static readonly BindAction[] All = (BindAction[])Enum.GetValues(typeof(BindAction));
        private static readonly KeyCode[] Defaults = { KeyCode.W, KeyCode.S, KeyCode.A, KeyCode.D, KeyCode.Space, KeyCode.Q, KeyCode.E, KeyCode.J };
        private readonly KeyCode[] _keys = (KeyCode[])Defaults.Clone();

        public KeyCode Get(BindAction a) => _keys[(int)a];

        public void Set(BindAction a, KeyCode key)
        {
            if (!IsBindable(key)) return;
            int other = Array.IndexOf(_keys, key);
            if (other >= 0 && other != (int)a) _keys[other] = _keys[(int)a];   // swap: never two actions on one key
            _keys[(int)a] = key;
        }

        public void ResetToDefaults() { for (int i = 0; i < _keys.Length; i++) _keys[i] = Defaults[i]; }

        public bool IsDefault { get { for (int i = 0; i < _keys.Length; i++) if (_keys[i] != Defaults[i]) return false; return true; } }

        public void Load(string[] saved)
        {
            ResetToDefaults();
            if (saved == null) return;
            foreach (string s in saved)
            {
                if (string.IsNullOrEmpty(s)) continue;
                int eq = s.IndexOf('=');
                if (eq <= 0) continue;
                BindAction a; KeyCode k;
                if (Enum.TryParse(s.Substring(0, eq), out a) && Enum.TryParse(s.Substring(eq + 1), out k) && Enum.IsDefined(typeof(BindAction), a)) Set(a, k);
            }
        }

        public string[] Save()
        {
            var o = new string[_keys.Length];
            for (int i = 0; i < _keys.Length; i++) o[i] = All[i] + "=" + _keys[i];
            return o;
        }

        /// <summary>Keyboard keys only. Escape stays reserved for pause/back; mouse buttons and arrows have fixed roles.</summary>
        public static bool IsBindable(KeyCode k)
        {
            if (k == KeyCode.None || k == KeyCode.Escape) return false;
            if (k >= KeyCode.Mouse0) return false;                         // mouse + joystick ranges
            if (k == KeyCode.UpArrow || k == KeyCode.DownArrow || k == KeyCode.LeftArrow || k == KeyCode.RightArrow) return false;
            return true;
        }

        public static string Label(BindAction a)
        {
            switch (a)
            {
                case BindAction.MoveUp: return "Move up";
                case BindAction.MoveDown: return "Move down";
                case BindAction.MoveLeft: return "Move left";
                case BindAction.MoveRight: return "Move right";
                case BindAction.Needle: return "Needle Frenzy";
                case BindAction.Journal: return "Journal / map";
                default: return a.ToString();
            }
        }

        public static string KeyLabel(KeyCode k)
        {
            string s = k.ToString();
            if (s.StartsWith("Alpha")) return s.Substring(5);
            if (s.StartsWith("Keypad")) return "Num " + s.Substring(6);
            return s;
        }
    }

    /// <summary>
    /// Input abstraction. Compiles against whichever backend the project has active (New Input System preferred when both
    /// are enabled; this project currently uses the legacy Input Manager). Keyboard actions go through KeyBindings.
    /// Gamepad (fixed): left stick move, right stick aim, RB/RT attack, A dash, X interact, Y needle, Back journal, Start pause.
    /// On the legacy backend, the stick/trigger axes are the "PM_*" axes that Editor/PixelMythInputAxes.cs adds to the
    /// Input Manager; if they are missing, movement falls back to the default Horizontal/Vertical axes and aiming uses the mouse.
    /// </summary>
    public sealed class InputService
    {
        public KeyBindings Bindings { get; } = new KeyBindings();

        /// <summary>True while Settings is waiting for a key: Back/Pause are swallowed so Esc only cancels the capture.</summary>
        public bool Capturing { get; private set; }
        private int _captureEndFrame = -1;
        private bool SwallowBack => Capturing || Time.frameCount <= _captureEndFrame;

        public void BeginCapture() => Capturing = true;
        public void EndCapture() { Capturing = false; _captureEndFrame = Time.frameCount + 1; }

        /// <summary>A menu used Esc/B this frame: stop the pause menu from also reacting to the same press.</summary>
        public void SwallowBackThisFrame() { _captureEndFrame = Mathf.Max(_captureEndFrame, Time.frameCount); }

        /// <summary>The bindable key pressed this frame (call every frame while Capturing). Escape returns cancelled = true.</summary>
        public bool TryCaptureKey(out KeyCode key, out bool cancelled)
        {
            key = KeyCode.None; cancelled = false;
            if (Down(KeyCode.Escape)) { cancelled = true; return false; }
            foreach (KeyCode k in CaptureCandidates())
                if (Down(k)) { key = k; return true; }
            return false;
        }

        private static KeyCode[] _candidates;
        private static KeyCode[] CaptureCandidates()
        {
            if (_candidates != null) return _candidates;
            var list = new System.Collections.Generic.List<KeyCode>();
            foreach (KeyCode k in Enum.GetValues(typeof(KeyCode))) if (KeyBindings.IsBindable(k) && !list.Contains(k)) list.Add(k);
            return _candidates = list.ToArray();
        }

        // ---------------------------------------------------------------- actions

        public Vector2 Move
        {
            get
            {
                Vector2 v = Vector2.zero;
                if (Held(Bindings.Get(BindAction.MoveUp)) || Held(KeyCode.UpArrow)) v.y += 1f;
                if (Held(Bindings.Get(BindAction.MoveDown)) || Held(KeyCode.DownArrow)) v.y -= 1f;
                if (Held(Bindings.Get(BindAction.MoveRight)) || Held(KeyCode.RightArrow)) v.x += 1f;
                if (Held(Bindings.Get(BindAction.MoveLeft)) || Held(KeyCode.LeftArrow)) v.x -= 1f;
                Vector2 stick = LeftStick;
                if (stick.sqrMagnitude > 0.04f) v += stick;
                if (TouchInput.Visible) v += TouchInput.Move;           // Phase 17: on-screen stick
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        public Vector2 PointerScreenPosition
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                Mouse m = Mouse.current;
                return m != null ? m.position.ReadValue() : Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.mousePosition;
#else
                return Vector2.zero;
#endif
            }
        }

        public Vector2 AimWorld(Camera cam)
        {
            if (cam == null) return Vector2.zero;
            Vector2 p = PointerScreenPosition;
            Vector3 w = cam.ScreenToWorldPoint(new Vector3(p.x, p.y, Mathf.Abs(cam.transform.position.z)));
            return new Vector2(w.x, w.y);
        }

        public bool FireHeld
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                Mouse m = Mouse.current; Gamepad gp = Gamepad.current;
                return (m != null && m.leftButton.isPressed) || (gp != null && (gp.rightTrigger.ReadValue() > 0.3f || gp.rightShoulder.isPressed));
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetMouseButton(0) || Input.GetKey(KeyCode.JoystickButton5) || LegacyAxis("PM_RightTrigger") > 0.3f || (TouchInput.Visible && TouchInput.AttackHeld);
#else
                return false;
#endif
            }
        }

        /// <summary>Dash: bound key (Space), Left Shift unless Shift is bound to another action, gamepad A.</summary>
        public bool DashPressed => Down(Bindings.Get(BindAction.Dash)) || (Down(KeyCode.LeftShift) && !IsBound(KeyCode.LeftShift)) || PadDown(PadButton.South) || TouchInput.DashDown;

        public bool PausePressed => !SwallowBack && (Down(KeyCode.Escape) || PadDown(PadButton.Start) || TouchInput.PauseDown);

        /// <summary>Back/cancel for menus: Esc, gamepad B (east) or Start.</summary>
        public bool BackPressed => !SwallowBack && (Down(KeyCode.Escape) || PadDown(PadButton.East) || PadDown(PadButton.Start) || TouchInput.BackDown || TouchInput.PauseDown);

        /// <summary>Confirm/advance: Enter, Space, gamepad A.</summary>
        public bool ConfirmPressed => !Capturing && (Down(KeyCode.Return) || Down(KeyCode.KeypadEnter) || Down(KeyCode.Space) || PadDown(PadButton.South));

        /// <summary>Left mouse button went down this frame.</summary>
        public bool PrimaryClickPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                Mouse m = Mouse.current;
                return m != null && m.leftButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetMouseButtonDown(0) || TouchInput.TapDown;
#else
                return false;
#endif
            }
        }

        /// <summary>Needle Frenzy (World Stitch): bound key (Q), right mouse button, gamepad Y (north).</summary>
        public bool StitchPressed
        {
            get
            {
                if (Down(Bindings.Get(BindAction.Needle)) || PadDown(PadButton.North) || TouchInput.NeedleDown) return true;
#if ENABLE_INPUT_SYSTEM
                Mouse m = Mouse.current;
                return m != null && m.rightButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetMouseButtonDown(1);
#else
                return false;
#endif
            }
        }

        /// <summary>Interact: bound key (E) or gamepad X (west).</summary>
        public bool InteractPressed => Down(Bindings.Get(BindAction.Interact)) || PadDown(PadButton.West) || TouchInput.InteractDown;

        /// <summary>Journal / map: bound key (J), Tab, or gamepad Back/View.</summary>
        public bool JournalPressed => !Capturing && (Down(Bindings.Get(BindAction.Journal)) || (Down(KeyCode.Tab) && !IsBound(KeyCode.Tab)) || PadDown(PadButton.Select) || TouchInput.JournalDown);

        /// <summary>Gamepad right stick (aim). Zero when no pad is connected (or the legacy PM axes are missing).</summary>
        public Vector2 RightStick
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                Gamepad gp = Gamepad.current;
                return gp != null ? gp.rightStick.ReadValue() : Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
                Vector2 v = new Vector2(LegacyAxis("PM_RightX"), LegacyAxis("PM_RightY"));
                return v.sqrMagnitude > 0.04f ? v : Vector2.zero;
#else
                return Vector2.zero;
#endif
            }
        }

        /// <summary>True when any gamepad/joystick is connected (used for on-screen hints).</summary>
        public bool GamepadConnected
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Gamepad.current != null;
#elif ENABLE_LEGACY_INPUT_MANAGER
                foreach (string n in Input.GetJoystickNames()) if (!string.IsNullOrEmpty(n)) return true;
                return false;
#else
                return false;
#endif
            }
        }

        // ---------------------------------------------------------------- low level

        private bool IsBound(KeyCode k) { foreach (BindAction a in KeyBindings.All) if (Bindings.Get(a) == k) return true; return false; }

        private Vector2 LeftStick
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                Gamepad gp = Gamepad.current;
                return gp != null ? gp.leftStick.ReadValue() : Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
                if (HasLegacyAxis("PM_LeftX")) return new Vector2(LegacyAxis("PM_LeftX"), LegacyAxis("PM_LeftY"));
                // Fallback: the default axes also contain WASD/arrows, so they only apply while no key is held.
                return Bindings.IsDefault ? new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")) : Vector2.zero;
#else
                return Vector2.zero;
#endif
            }
        }

        private enum PadButton { South, East, West, North, Select, Start }

        private static bool PadDown(PadButton b)
        {
#if ENABLE_INPUT_SYSTEM
            Gamepad gp = Gamepad.current;
            if (gp == null) return false;
            switch (b)
            {
                case PadButton.South: return gp.buttonSouth.wasPressedThisFrame;
                case PadButton.East: return gp.buttonEast.wasPressedThisFrame;
                case PadButton.West: return gp.buttonWest.wasPressedThisFrame;
                case PadButton.North: return gp.buttonNorth.wasPressedThisFrame;
                case PadButton.Select: return gp.selectButton.wasPressedThisFrame;
                default: return gp.startButton.wasPressedThisFrame;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            switch (b)   // Xbox layout on Windows
            {
                case PadButton.South: return Input.GetKeyDown(KeyCode.JoystickButton0);
                case PadButton.East: return Input.GetKeyDown(KeyCode.JoystickButton1);
                case PadButton.West: return Input.GetKeyDown(KeyCode.JoystickButton2);
                case PadButton.North: return Input.GetKeyDown(KeyCode.JoystickButton3);
                case PadButton.Select: return Input.GetKeyDown(KeyCode.JoystickButton6);
                default: return Input.GetKeyDown(KeyCode.JoystickButton7);
            }
#else
            return false;
#endif
        }

        private static bool Held(KeyCode k)
        {
            if (k == KeyCode.None) return false;
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            Key key;
            return kb != null && TryToKey(k, out key) && kb[key].isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(k);
#else
            return false;
#endif
        }

        private static bool Down(KeyCode k)
        {
            if (k == KeyCode.None) return false;
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            Key key;
            return kb != null && TryToKey(k, out key) && kb[key].wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(k);
#else
            return false;
#endif
        }

#if ENABLE_INPUT_SYSTEM
        /// <summary>KeyCode (what settings store) to Input System Key. Names match except for the cases mapped here.</summary>
        private static bool TryToKey(KeyCode k, out Key key)
        {
            string n = k.ToString();
            if (n.StartsWith("Alpha")) n = "Digit" + n.Substring(5);
            else if (n.StartsWith("Keypad")) n = n == "KeypadEnter" ? "NumpadEnter" : "Numpad" + n.Substring(6);
            else if (n == "Return") n = "Enter";
            else if (n == "LeftControl") n = "LeftCtrl";
            else if (n == "RightControl") n = "RightCtrl";
            else if (n == "BackQuote") n = "Backquote";
            else if (n == "LeftCommand" || n == "LeftWindows") n = "LeftMeta";
            else if (n == "RightCommand" || n == "RightWindows") n = "RightMeta";
            if (Enum.TryParse(n, out key) && key != Key.None) return true;
            key = Key.None;
            return false;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER && !ENABLE_INPUT_SYSTEM
        private static readonly System.Collections.Generic.Dictionary<string, bool> AxisExists = new System.Collections.Generic.Dictionary<string, bool>();

        private static bool HasLegacyAxis(string name)
        {
            bool ok;
            if (AxisExists.TryGetValue(name, out ok)) return ok;
            try { Input.GetAxisRaw(name); ok = true; }
            catch (ArgumentException) { ok = false; }
            AxisExists[name] = ok;
            return ok;
        }

        private static float LegacyAxis(string name) => HasLegacyAxis(name) ? Input.GetAxisRaw(name) : 0f;
#endif
    }
}
