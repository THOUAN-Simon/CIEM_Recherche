// =====================================================================================
//  InputCompat — lecture clavier/souris et boutons de manettes XR,
//  compatible "Input System" (nouveau) ET "Input Manager" (ancien).
//  Aucune configuration nécessaire : les #if sont gérés par Unity
//  (Project Settings > Player > Active Input Handling).
// =====================================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
// Alias ciblés : importer tout UnityEngine.InputSystem crée des conflits de noms
// avec UnityEngine.XR (InputDevice, CommonUsages…).
using Key = UnityEngine.InputSystem.Key;
using Keyboard = UnityEngine.InputSystem.Keyboard;
using Mouse = UnityEngine.InputSystem.Mouse;
#endif
using XRInputDevice = UnityEngine.XR.InputDevice;
using XRCommonUsages = UnityEngine.XR.CommonUsages;

namespace RotationExperiment
{
    /// <summary>Clavier / souris pour l'expérimentateur et le mode test sur PC.</summary>
    public static class KeyboardCompat
    {
#if ENABLE_INPUT_SYSTEM
        private static readonly Dictionary<KeyCode, Key> Cache = new Dictionary<KeyCode, Key>();

        private static bool TryMap(KeyCode code, out Key key)
        {
            if (Cache.TryGetValue(code, out key)) return key != Key.None;
            key = Key.None;
            string name = code.ToString();
            // Par nom (l'ordre des enums diffère : dans l'Input System, Digit0 vient APRÈS Digit9).
            if (code >= KeyCode.Alpha0 && code <= KeyCode.Alpha9) Enum.TryParse("Digit" + (code - KeyCode.Alpha0), out key);
            else if (code >= KeyCode.Keypad0 && code <= KeyCode.Keypad9) Enum.TryParse("Numpad" + (code - KeyCode.Keypad0), out key);
            else if (code == KeyCode.Return) key = Key.Enter;
            else if (code == KeyCode.KeypadEnter) key = Key.NumpadEnter;
            else if (code == KeyCode.KeypadPlus) key = Key.NumpadPlus;
            else if (code == KeyCode.KeypadMinus) key = Key.NumpadMinus;
            else if (code == KeyCode.Plus || code == KeyCode.Equals) key = Key.Equals;
            else if (code == KeyCode.LeftControl) key = Key.LeftCtrl;
            else if (code == KeyCode.RightControl) key = Key.RightCtrl;
            else if (!Enum.TryParse(name, out key)) key = Key.None;
            Cache[code] = key;
            return key != Key.None;
        }
#endif

        public static bool GetKeyDown(KeyCode code)
        {
            if (code == KeyCode.None) return false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && TryMap(code, out var key)) return kb[key].wasPressedThisFrame;
            return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(code);
#else
            return false;
#endif
        }

        public static bool GetKey(KeyCode code)
        {
            if (code == KeyCode.None) return false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && TryMap(code, out var key)) return kb[key].isPressed;
            return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(code);
#else
            return false;
#endif
        }

        /// <summary>0 = gauche, 1 = droit, 2 = milieu.</summary>
        public static bool GetMouseButton(int button)
        {
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            if (m == null) return false;
            switch (button)
            {
                case 0: return m.leftButton.isPressed;
                case 1: return m.rightButton.isPressed;
                default: return m.middleButton.isPressed;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButton(button);
#else
            return false;
#endif
        }

        /// <summary>Position de la souris en pixels écran.</summary>
        public static Vector2 MousePosition
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                return m != null ? m.position.ReadValue() : Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.mousePosition;
#else
                return Vector2.zero;
#endif
            }
        }
    }

    /// <summary>Boutons des manettes Quest lus via l'API XR native d'Unity (fonctionne avec OpenXR et le plugin Oculus).</summary>
    public enum ControllerButton
    {
        [InspectorName("Gâchette latérale (Grip)")] Grip = 0,
        [InspectorName("Gâchette index (Trigger)")] Trigger = 1,
        [InspectorName("Bouton A / X (primary)")] Primary = 2,
        [InspectorName("Bouton B / Y (secondary)")] Secondary = 3,
        [InspectorName("Clic du joystick")] ThumbstickClick = 4,
        [InspectorName("Bouton Menu (gauche)")] Menu = 5,
    }

    public static class XRControllerInput
    {
        private static readonly List<XRInputDevice> Buffer = new List<XRInputDevice>();

        /// <summary>Retourne la manette physique gauche/droite (exclut les "devices" générés par le hand tracking).</summary>
        public static XRInputDevice GetController(HandSide side)
        {
            var chars = InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.HeldInHand |
                        (side == HandSide.Left ? InputDeviceCharacteristics.Left : InputDeviceCharacteristics.Right);
            Buffer.Clear();
            InputDevices.GetDevicesWithCharacteristics(chars, Buffer);
            foreach (var d in Buffer)
            {
                if (!d.isValid) continue;
                if ((d.characteristics & InputDeviceCharacteristics.HandTracking) != 0) continue;
                return d;
            }
            return default;
        }

        public static bool IsControllerConnected(HandSide side)
        {
            var d = GetController(side);
            if (!d.isValid) return false;
            if (d.TryGetFeatureValue(XRCommonUsages.isTracked, out bool tracked)) return tracked;
            return true;
        }

        /// <summary>Valeur analogique 0..1 pour Grip/Trigger, 0 ou 1 pour les boutons.</summary>
        public static float ReadValue(HandSide side, ControllerButton button)
        {
            var d = GetController(side);
            if (!d.isValid) return 0f;
            switch (button)
            {
                case ControllerButton.Grip:
                    if (d.TryGetFeatureValue(XRCommonUsages.grip, out float g)) return g;
                    return d.TryGetFeatureValue(XRCommonUsages.gripButton, out bool gb) && gb ? 1f : 0f;
                case ControllerButton.Trigger:
                    if (d.TryGetFeatureValue(XRCommonUsages.trigger, out float t)) return t;
                    return d.TryGetFeatureValue(XRCommonUsages.triggerButton, out bool tb) && tb ? 1f : 0f;
                case ControllerButton.Primary:
                    return d.TryGetFeatureValue(XRCommonUsages.primaryButton, out bool p) && p ? 1f : 0f;
                case ControllerButton.Secondary:
                    return d.TryGetFeatureValue(XRCommonUsages.secondaryButton, out bool s) && s ? 1f : 0f;
                case ControllerButton.ThumbstickClick:
                    return d.TryGetFeatureValue(XRCommonUsages.primary2DAxisClick, out bool c) && c ? 1f : 0f;
                case ControllerButton.Menu:
                    return d.TryGetFeatureValue(XRCommonUsages.menuButton, out bool m) && m ? 1f : 0f;
            }
            return 0f;
        }

        public static bool SendHaptic(HandSide side, float amplitude, float durationSec)
        {
            var d = GetController(side);
            return d.isValid && d.SendHapticImpulse(0u, Mathf.Clamp01(amplitude), durationSec);
        }
    }

    /// <summary>Détection de front montant avec hystérésis (évite les rebonds sur les gâchettes analogiques).</summary>
    [Serializable]
    public class HysteresisButton
    {
        [Range(0.05f, 1f)] public float pressThreshold = 0.6f;
        [Range(0f, 0.95f)] public float releaseThreshold = 0.35f;

        public bool IsPressed { get; private set; }
        public bool PressedThisFrame { get; private set; }
        public bool ReleasedThisFrame { get; private set; }

        public void Update(float value)
        {
            bool before = IsPressed;
            if (!IsPressed && value >= pressThreshold) IsPressed = true;
            else if (IsPressed && value <= releaseThreshold) IsPressed = false;
            PressedThisFrame = !before && IsPressed;
            ReleasedThisFrame = before && !IsPressed;
        }

        public void Reset()
        {
            IsPressed = PressedThisFrame = ReleasedThisFrame = false;
        }
    }
}
