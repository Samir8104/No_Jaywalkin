using System;
using UnityEditor.Toolbars;
using UnityEngine;

namespace NoJaywalking.Vehicles
{
    [DisallowMultipleComponent, RequireComponent(typeof(Rigidbody))]
    public sealed class ArcadeCarController : MonoBehaviour
    {
        [Serializable]
        public sealed class Wheel
        {
            public WheelCollider collider;
            [Tooltip("An unrotated pivot. Put the tyre mesh beneath this pivot.")]
            public Transform visual;
        }

        [Header("Wheels: front left, front right, rear left, rear right")]
        public Wheel[] wheels = new Wheel[4];

        [Header("Power and braking")]
        [Min(0)] public float motorTorque = 3600f;
        [Min(1)] public float forwardTopSpeed = 28f;
        [Min(1)] public float reverseTopSpeed = 10f;
        [Min(0)] public float brakeTorque = 3000f;
        [Min(0)] public float handbrakeTorque = 5000f;
        [Min(0)] public float rollingResistance = 35f;

        [Header("Arcade handling")]
        [Range(1, 50)] public float lowSpeedSteering = 24f;
        [Range(1, 30)] public float highSpeedSteering = 5f;
        [Min(1)] public float steeringResponse = 65f;
        [Min(0)] public float antiRollForce = 5500f;
        [Min(0)] public float downforce = 1.8f;
        [Range(0.1f, 1f)] public float handbrakeRearGrip = 0.45f;
        public Vector3 centerOfMass = new Vector3(0, -0.25f, 0);

        [Header("Impacts")]
        [Min(0)] public float minimumImpactSpeed = 3f;
        public bool localImpactEffects = true;

        public Rigidbody Body { get; private set; }
        public float Speed => Body ? Body.linearVelocity.magnitude : 0;
        public float ForwardSpeed => Body ? Vector3.Dot(Body.linearVelocity, transform.forward) : 0;
        public float SpeedKph => Speed * 3.6f;
        public bool HandbrakeApplied => _handbrake;
        public int GroundedWheels { get; private set; }
        public bool SimulationEnabled { get; private set; } = true;
        public event Action<VehicleImpact> Impact;
        [SerializeField] GameObject carBody;
        private Material brakeLight;
        private float _throttle, _steering, _brake, _steerAngle;
        private bool _handbrake;
        private bool _boosting;
        private readonly float[] _sidewaysGrip = new float[4];
        private bool _configured;
        private float _nextImpactEffect;
        private bool isBraking = false;

        private void Awake()
        {
            Body = GetComponent<Rigidbody>();
            Body.centerOfMass = centerOfMass;
            Body.maxAngularVelocity = 7f;
            Body.solverIterations = 12;
            Body.solverVelocityIterations = 4;

            if (wheels == null || wheels.Length != 4)
            {
                Debug.LogError("A car needs four wheels in FL, FR, RL, RR order.", this);
                enabled = false;
                return;
            }
            for (var i = 0; i < wheels.Length; i++)
            {
                if (wheels[i]?.collider == null)
                {
                    Debug.LogError("Assign all four WheelColliders before driving this car.", this);
                    enabled = false;
                    return;
                }
                _sidewaysGrip[i] = wheels[i].collider.sidewaysFriction.stiffness;
            }
            wheels[0].collider.ConfigureVehicleSubsteps(5f, 8, 4);
            _configured = true;
            Renderer carRenderer = carBody.GetComponent<Renderer>();
            Material[] mats = carRenderer.materials;
            brakeLight = mats[4];
        }

        // Input is separate from physics so a seat, AI, or authoritative network driver
        // can feed the same car. Speeds are metres/second; torque is Newton-metres.
        public void SetInput(float throttle, float steering, bool handbrake = false, float brake = 0)
        {
            _throttle = float.IsFinite(throttle) ? Mathf.Clamp(throttle, -1f, 1f) : 0;
            _steering = float.IsFinite(steering) ? Mathf.Clamp(steering, -1f, 1f) : 0;
            _brake = float.IsFinite(brake) ? Mathf.Clamp01(brake) : 1;
            _handbrake = handbrake;
        }

        public void SetBoost(bool boosting) => _boosting = boosting;

        // Only the authority should simulate a networked car. Remote wheel presentation
        // can be supplied by the eventual replication component.
        public void SetSimulationEnabled(bool value)
        {
            SimulationEnabled = value;
            SetInput(0, 0, true);
            Body.isKinematic = !value;
            foreach (var wheel in wheels)
                if (wheel?.collider)
                {
                    wheel.collider.enabled = value;
                }
        }

        private void FixedUpdate()
        {
            if (!_configured || !SimulationEnabled || Body.isKinematic)
            {
                return;
            }

            var speed = ForwardSpeed;
            // Reduce lock early, then keep boosted cars at the same small steering limit.
            var speedFraction = Mathf.Clamp01(Speed / forwardTopSpeed);
            var steeringLimit = Mathf.Lerp(lowSpeedSteering, highSpeedSteering,
                1 - (1 - speedFraction) * (1 - speedFraction));
            _steerAngle = Mathf.MoveTowards(_steerAngle, _steering * steeringLimit,
                steeringResponse * Mathf.Lerp(1, .55f, speedFraction) * Time.fixedDeltaTime);

            // S brakes while travelling forward, then becomes reverse at walking speed.
            var changingDirection = Mathf.Abs(speed) > 0.65f && _throttle * speed < -0.05f;
            var serviceBrake = changingDirection ? Mathf.Max(_brake, Mathf.Abs(_throttle)) : _brake;
            if(serviceBrake <= 0)
            {
                brakeLight.EnableKeyword("_EMISSION");
                brakeLight.SetColor("_EmissionColor", Color.black);
            } 
            else
            {
                brakeLight.EnableKeyword("_EMISSION");
                brakeLight.SetColor("_EmissionColor", Color.red);
            }
                var limit = _throttle >= 0 ? forwardTopSpeed : reverseTopSpeed;
            if (_boosting && _throttle > 0)
            {
                limit *= 1.35f;
            }
            var power = Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(speed) / limit, 2));
            var torque = changingDirection || serviceBrake > 0.05f ? 0 : _throttle * motorTorque * power / 4f;
            if (_boosting && _throttle > 0)
            {
                torque *= 1.7f;
            }
            var idleBrake = Mathf.Abs(_throttle) < 0.01f ? (Speed < 0.4f ? 450f : rollingResistance) : 0;

            GroundedWheels = 0;
            for (var i = 0; i < wheels.Length; i++)
            {
                var wheel = wheels[i].collider;
                var rear = i >= 2;
                wheel.steerAngle = rear ? 0 : _steerAngle;
                wheel.motorTorque = _handbrake && rear ? 0 : torque;
                wheel.brakeTorque = Mathf.Max(Mathf.Max(serviceBrake * brakeTorque, idleBrake),
                    _handbrake && rear ? handbrakeTorque : 0);
                var friction = wheel.sidewaysFriction;
                friction.stiffness = _sidewaysGrip[i] * (_handbrake && rear ? handbrakeRearGrip : 1);
                wheel.sidewaysFriction = friction;
                if (wheel.isGrounded)
                {
                    GroundedWheels++;
                }
            }

            ApplyAntiRoll(wheels[0].collider, wheels[1].collider);
            ApplyAntiRoll(wheels[2].collider, wheels[3].collider);
            if (GroundedWheels >= 2)
            {
                Body.AddForce(-transform.up * (downforce * Speed * Speed), ForceMode.Force);
                if (_boosting && _throttle > 0)
                {
                    Body.AddForce(transform.forward * (Body.mass * 4.5f));
                }
            }
        }

        private void ApplyAntiRoll(WheelCollider left, WheelCollider right)
        {
            var leftGrounded = left.GetGroundHit(out var leftHit);
            var rightGrounded = right.GetGroundHit(out var rightHit);
            var leftTravel = leftGrounded ? SuspensionTravel(left, leftHit) : 1f;
            var rightTravel = rightGrounded ? SuspensionTravel(right, rightHit) : 1f;
            var force = (leftTravel - rightTravel) * antiRollForce;
            if (_boosting)
            {
                force *= 0.45f;
            }
            if (leftGrounded)
            {
                Body.AddForceAtPosition(left.transform.up * -force, left.transform.position);
            }
            if (rightGrounded)
            {
                Body.AddForceAtPosition(right.transform.up * force, right.transform.position);
            }
        }

        private static float SuspensionTravel(WheelCollider wheel, WheelHit hit)
        {
            var localContact = wheel.transform.InverseTransformPoint(hit.point) - wheel.center;
            return Mathf.Clamp01((-localContact.y - wheel.radius) / Mathf.Max(0.001f, wheel.suspensionDistance));
        }

        private void LateUpdate()
        {
            if (!_configured || !SimulationEnabled)
            {
                return;
            }
            foreach (var wheel in wheels)
            {
                if (!wheel.visual)
                {
                    continue;
                }
                wheel.collider.GetWorldPose(out var position, out var rotation);
                wheel.visual.SetPositionAndRotation(position, rotation);
            }
        }

        private void OnDisable()
        {
            SetInput(0, 0, true);
            _boosting = false;
            if (!_configured)
            {
                return;
            }
            foreach (var wheel in wheels)
            {
                wheel.collider.motorTorque = 0;
                wheel.collider.brakeTorque = handbrakeTorque;
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!SimulationEnabled || collision.contactCount == 0 ||
                collision.relativeVelocity.magnitude < minimumImpactSpeed)
            {
                return;
            }

            var contact = collision.GetContact(0);
            var impact = new VehicleImpact(this, collision.collider, contact.point, contact.normal,
                collision.relativeVelocity, collision.impulse);
            if (localImpactEffects && Time.time >= _nextImpactEffect)
            {
                _nextImpactEffect = Time.time + .15f;
                VehicleImpactEffects.Spawn(impact.Point, impact.Normal, impact.Speed);
            }
            Impact?.Invoke(impact);
            // The future pedestrian/ragdoll component can implement this interface.
            // No teams, damage, or ragdoll policy is baked into the driving controller.
            foreach (var behaviour in collision.collider.GetComponentsInParent<MonoBehaviour>())
                if (behaviour is IVehicleImpactReceiver receiver)
                {
                    receiver.OnVehicleImpact(impact);
                }
        }
    }
}
