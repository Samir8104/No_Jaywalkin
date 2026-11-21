using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace NoJaywalking.Prototype
{
    // Runs once across menu/match scene changes. No additional controller DLL is shipped.
    public sealed class DeckControllerSupport : MonoBehaviour
    {
        private WindowsXInputReader _reader;
        private XInputGamepadBridge _bridge;
        private string _reportPath;
        private float _nextReport;
        private bool _receivedInput;
        private PrototypeMatch _match;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            if (!PrototypePresentation.IsSteamDeck && !PrototypeSession.HasFlag("-input-diagnostics"))
            {
                return;
            }
            var root = new GameObject("Deck Controller Support");
            DontDestroyOnLoad(root);
            root.AddComponent<DeckControllerSupport>();
        }

        private void Awake()
        {
            try
            {
                _reportPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "ControllerDiagnostics.log");
                File.WriteAllText(_reportPath, "No Jaywalking controller report\n");
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                _reportPath = null;
            }
            if (PrototypePresentation.IsSteamDeck)
            {
                // Gamescope/overlay focus changes must not disable the input devices.
                // The match's pause state still controls whether gameplay accepts input.
                Application.runInBackground = true;
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                _reader = new WindowsXInputReader();
                _bridge = new XInputGamepadBridge(_reader.Read);
                InputSystem.onBeforeUpdate += Poll;
            }
            InputSystem.onDeviceChange += DeviceChanged;
            InputSystem.onEvent += InputEvent;
            SceneManager.sceneLoaded += SceneLoaded;
            Report($"Started deck={PrototypePresentation.IsSteamDeck} platform={Application.platform} " +
                $"background={InputSystem.settings.backgroundBehavior} gamepads={Gamepad.all.Count} " +
                $"build={Application.buildGUID} unity={Application.unityVersion} " +
                $"SteamAppId={Environment.GetEnvironmentVariable("SteamAppId")} SteamGameId={Environment.GetEnvironmentVariable("SteamGameId")}");
            foreach (var device in InputSystem.devices)
            {
                DeviceChanged(device, InputDeviceChange.Added);
            }
            foreach (var device in InputSystem.GetUnsupportedDevices())
            {
                Report("Unrecognized device: " + device.ToJson());
            }
        }

        private void Poll()
        {
            if (InputState.currentUpdateType == InputUpdateType.Dynamic)
            {
                _bridge.Poll();
            }
        }

        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _match = FindFirstObjectByType<PrototypeMatch>();
            Report("Scene=" + scene.name);
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextReport)
            {
                return;
            }
            _nextReport = Time.unscaledTime + 5;
            var status = new StringBuilder($"focused={Application.isFocused} gamepads={Gamepad.all.Count} receivedGamepadEvents={_receivedInput}");
            foreach (var gamepad in Gamepad.all)
            {
                status.Append($" | {gamepad.layout} enabled={gamepad.enabled} left={gamepad.leftStick.ReadValue()} right={gamepad.rightStick.ReadValue()} " +
                    $"LT={gamepad.leftTrigger.ReadValue():F2} RT={gamepad.rightTrigger.ReadValue():F2} " +
                    $"A={gamepad.buttonSouth.isPressed} X={gamepad.buttonWest.isPressed} Start={gamepad.startButton.isPressed}");
            }
            if (_reader != null)
            {
                status.Append(" | Native XInput: " + _reader.Status);
            }
            if (_match)
            {
                status.Append($" | match={_match.Frame.phase} slot={_match.LocalSlot} paused={_match.Paused}");
                if (_match.LocalPawn)
                {
                    status.Append($" role={_match.LocalPawn.State.role} alive={_match.LocalPawn.State.alive}");
                }
            }
            Report(status.ToString());
        }

        private void DeviceChanged(InputDevice device, InputDeviceChange change)
        {
            Report($"Device {change}: name={device.name} layout={device.layout} interface={device.description.interfaceName} " +
                $"product={device.description.product} enabled={device.enabled} native={device.native}");
        }

        private void InputEvent(InputEventPtr inputEvent, InputDevice device)
        {
            if (!_receivedInput && device is Gamepad && (inputEvent.IsA<StateEvent>() || inputEvent.IsA<DeltaStateEvent>()))
            {
                _receivedInput = true;
                Report("First gamepad state received from " + device.name);
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            Report("Focus changed: " + focused);
        }

        private void Report(string message)
        {
            var line = $"DECK_INPUT {DateTime.UtcNow:O} {message}";
            Debug.Log(line);
            if (_reportPath != null)
            {
                try
                {
                    File.AppendAllText(_reportPath, line + Environment.NewLine);
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
                {
                    _reportPath = null;
                }
            }
        }

        private void OnDestroy()
        {
            InputSystem.onBeforeUpdate -= Poll;
            InputSystem.onDeviceChange -= DeviceChanged;
            InputSystem.onEvent -= InputEvent;
            SceneManager.sceneLoaded -= SceneLoaded;
            _bridge?.Dispose();
        }
    }
}
