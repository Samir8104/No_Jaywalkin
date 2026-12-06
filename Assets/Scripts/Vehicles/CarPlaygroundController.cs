using UnityEngine;
using TMPro;

namespace NoJaywalking.Vehicles
{
    // Local input is deliberately a separate component, used only in the driving playground.
    public sealed class CarPlaygroundController : MonoBehaviour
    {
        public ArcadeCarController car;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;
        private bool _paused;
        public TMP_Text titleText, statusText;

        private void Start()
        {
            _spawnPosition = car.transform.position;
            _spawnRotation = car.transform.rotation;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                _paused = !_paused;
            }
            if (_paused)
            {
                car.SetInput(0, 0, true, 1);
                return;
            }
            car.SetInput(Input.GetAxisRaw("Vertical"), Input.GetAxisRaw("Horizontal"),
                Input.GetKey(KeyCode.Space), Input.GetKey(KeyCode.LeftShift) ? 1 : 0);
            if (Input.GetKeyDown(KeyCode.R) || car.transform.position.y < -15f)
            {
                ResetCar();
            }
        }

        public void ResetCar()
        {
            car.SetInput(0, 0, true);
            car.Body.linearVelocity = Vector3.zero;
            car.Body.angularVelocity = Vector3.zero;
            car.Body.position = _spawnPosition;
            car.Body.rotation = _spawnRotation;
            car.Body.Sleep();
            car.Body.WakeUp();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && car)
            {
                _paused = true;
                car.SetInput(0, 0, true, 1);
            }
        }

        private void OnDisable()
        {
            if (car)
            {
                car.SetInput(0, 0, true);
            }
        }

        private void LateUpdate()
        {
            if (!car)
            {
                return;
            }
            titleText.text = $"CAR PLAYGROUND   {car.SpeedKph:0} km/h";
            statusText.text = _paused ? "INPUT PAUSED — press Esc to drive" :
                car.HandbrakeApplied ? "HANDBRAKE" : $"Wheels on ground: {car.GroundedWheels}/4";
        }
    }
}
