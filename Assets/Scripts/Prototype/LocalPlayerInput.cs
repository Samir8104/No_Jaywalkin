using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NoJaywalking.Prototype
{
    public sealed class LocalPlayerInput : IDisposable
    {
        private readonly InputActionAsset _actions;
        private readonly InputAction _move, _look, _mouseLook, _jump, _interact;
        private readonly InputAction _steer, _throttle, _handbrake, _boost, _recover;
        private readonly InputAction _pause, _spectate;

        public LocalPlayerInput(InputActionAsset actions)
        {
            _actions = UnityEngine.Object.Instantiate(actions);
            _move = _actions.FindAction("Player/Move", true);
            _look = _actions.FindAction("Player/Look", true);
            _mouseLook = _actions.FindAction("Player/MouseLook", true);
            _jump = _actions.FindAction("Player/Jump", true);
            _interact = _actions.FindAction("Player/Interact", true);
            _pause = _actions.FindAction("Player/Pause", true);
            _spectate = _actions.FindAction("Player/Spectate", true);
            _steer = _actions.FindAction("Driving/Steer", true);
            _throttle = _actions.FindAction("Driving/Throttle", true);
            _handbrake = _actions.FindAction("Driving/Handbrake", true);
            _boost = _actions.FindAction("Driving/Boost", true);
            _recover = _actions.FindAction("Driving/Recover", true);
        }

        public bool PausePressed => _pause.WasPressedThisFrame();
        public bool SpectatePressed => _spectate.WasPressedThisFrame();
        public bool JumpPressed => _jump.WasPressedThisFrame();
        public bool InteractPressed => _interact.WasPressedThisFrame();

        public void Enable()
        {
            _actions.FindActionMap("Player", true).Enable();
            _actions.FindActionMap("Driving", true).Enable();
        }

        public void Disable() => _actions.Disable();

        public Vector2 ReadLookDelta(float deltaTime, float mouseSensitivity, float stickLookSpeed)
        {
            // Mouse delta is distance this frame. A stick specifies a turn rate.
            return _mouseLook.ReadValue<Vector2>() * mouseSensitivity
                + _look.ReadValue<Vector2>() * stickLookSpeed * deltaTime;
        }

        public DriveCommand ReadCommand(PlayerRole role)
        {
            if (role == PlayerRole.Driver)
            {
                return new DriveCommand
                {
                    horizontal = _steer.ReadValue<float>(),
                    vertical = _throttle.ReadValue<float>(),
                    handbrake = _handbrake.IsPressed(),
                    boost = _boost.IsPressed(),
                    recover = _recover.IsPressed()
                };
            }

            var movement = _move.ReadValue<Vector2>();
            return new DriveCommand
            {
                horizontal = movement.x,
                vertical = movement.y,
                interact = _interact.IsPressed()
            };
        }

        public void Dispose()
        {
            _actions.Disable();
            UnityEngine.Object.Destroy(_actions);
        }
    }
}
