using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace NoJaywalking.Prototype
{
    // Feeds Windows/Proton XInput into the existing Input System bindings only
    // when Unity has not discovered an enabled gamepad. Menus use it too.
    internal sealed class XInputGamepadBridge : IDisposable
    {
        internal delegate bool ReadController(uint slot, out ControllerState state);
        private readonly ReadController _read;
        private Gamepad _gamepad;
        internal Gamepad Device => _gamepad;

        internal XInputGamepadBridge(ReadController read)
        {
            _read = read;
        }

        internal void Poll()
        {
            foreach (var gamepad in Gamepad.all)
            {
                if (gamepad != _gamepad && gamepad.enabled)
                {
                    RemoveDevice();
                    return;
                }
            }
            for (uint slot = 0; slot < 4; slot++)
            {
                if (!_read(slot, out var state))
                {
                    continue;
                }
                if (_gamepad == null)
                {
                    _gamepad = InputSystem.AddDevice<Gamepad>("SteamDeckXInput");
                    Debug.Log($"DECK_INPUT_FALLBACK connected XInput slot={slot}");
                }
                InputSystem.QueueStateEvent(_gamepad, Convert(state));
                return;
            }
            RemoveDevice();
        }

        private void RemoveDevice()
        {
            if (_gamepad != null)
            {
                InputSystem.RemoveDevice(_gamepad);
                _gamepad = null;
            }
        }

        public void Dispose()
        {
            RemoveDevice();
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct ControllerState
        {
            public uint packet;
            public ushort buttons;
            public byte leftTrigger, rightTrigger;
            public short leftX, leftY, rightX, rightY;
        }

        internal static GamepadState Convert(ControllerState state)
        {
            var result = new GamepadState
            {
                leftStick = new Vector2(Axis(state.leftX), Axis(state.leftY)),
                rightStick = new Vector2(Axis(state.rightX), Axis(state.rightY)),
                leftTrigger = state.leftTrigger / 255f,
                rightTrigger = state.rightTrigger / 255f
            };
            Add(0x0001, GamepadButton.DpadUp);
            Add(0x0002, GamepadButton.DpadDown);
            Add(0x0004, GamepadButton.DpadLeft);
            Add(0x0008, GamepadButton.DpadRight);
            Add(0x0010, GamepadButton.Start);
            Add(0x0020, GamepadButton.Select);
            Add(0x0040, GamepadButton.LeftStick);
            Add(0x0080, GamepadButton.RightStick);
            Add(0x0100, GamepadButton.LeftShoulder);
            Add(0x0200, GamepadButton.RightShoulder);
            Add(0x1000, GamepadButton.South);
            Add(0x2000, GamepadButton.East);
            Add(0x4000, GamepadButton.West);
            Add(0x8000, GamepadButton.North);
            return result;

            void Add(ushort mask, GamepadButton button)
            {
                if ((state.buttons & mask) != 0)
                {
                    result = result.WithButton(button);
                }
            }
        }

        private static float Axis(short value) => value < 0 ? value / 32768f : value / 32767f;
    }

    internal sealed class WindowsXInputReader
    {
        internal string Status { get; private set; } = "Not polled";
        private bool _unavailable;

        internal bool Read(uint slot, out XInputGamepadBridge.ControllerState state)
        {
            state = default;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (_unavailable)
            {
                return false;
            }
            try
            {
                var result = GetState(slot, out state);
                Status = result == 0 ? $"Controller connected at slot {slot}" : $"Slot {slot}: XInput result {result}";
                return result == 0;
            }
            catch (Exception exception) when (exception is DllNotFoundException || exception is EntryPointNotFoundException)
            {
                _unavailable = true;
                Status = "XInput unavailable: " + exception.GetType().Name;
                Debug.LogWarning("DECK_INPUT_FALLBACK " + Status);
            }
#endif
            return false;
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        private static extern uint GetState(uint slot, out XInputGamepadBridge.ControllerState state);
#endif
    }
}
