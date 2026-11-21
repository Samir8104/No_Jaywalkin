using NoJaywalking.Vehicles;
using TMPro;
using UnityEngine;

namespace NoJaywalking.Prototype
{
    public sealed class PrototypePawn : MonoBehaviour
    {
        public CharacterController character;
        public Transform model;
        public Transform leftLeg, rightLeg, leftArm, rightArm;
        public Material redMaterial, blueMaterial;
        public ArcadeCarController car;
        public PawnFrame State;
        public DriveCommand Input;
        public float LastInputTime, VerticalSpeed, LastSpeed;
        public uint LastJump, LastInteract;
        public Vector3 PreviousCarPosition;
        public bool Authority { get; private set; }
        public BlockRagdoll Ragdoll { get; private set; }
        public float KnockoutTime { get; private set; }
        public const float JumpSpeed = 4.5f;
        public const float Gravity = 22;
        private Vector3 _targetPosition;
        private Quaternion _targetRotation;
        private bool _hasFrame;
        private int _lastRound = -1, _lastHalf = -1;
        private uint _lastTick;
        private bool _wasAlive;
        private float _receivedAt;
        private bool _recoverConsumed;
        private bool _presentationSet;
        private bool _presentedAlive, _presentedActive;
        private PlayerRole _presentedRole;
        private int _presentedTeam = -1;
        private string _presentedName;
        private PrototypeMatch _match;
        private Renderer[] _bodyRenderers;
        private Renderer[] _carRenderers;
        private Material[][] _carMaterials;
        private readonly Vector3[] _wheelPositions = new Vector3[4];
        private readonly Quaternion[] _wheelRotations = new Quaternion[4];
        public TextMeshProUGUI usernameText; 

        public void Initialize(PrototypeMatch match, bool authority, GameObject carPrefab)
        {
            _match = match;
            Authority = authority;
            PrototypePhysics.SetPedestrian(gameObject);
            _bodyRenderers = model.GetComponentsInChildren<Renderer>();
            car = Instantiate(carPrefab).GetComponent<ArcadeCarController>();
            // Renderer.materials creates instances and an array. Cache these once,
            // rather than doing that work on every replicated snapshot.
            _carRenderers = car.GetComponentsInChildren<Renderer>(true);
            _carMaterials = new Material[_carRenderers.Length][];
            for (var i = 0; i < _carRenderers.Length; i++)
            {
                _carMaterials[i] = _carRenderers[i].materials;
            }
            PrototypePhysics.SetVehicle(car.gameObject);
            car.name = "Driver car";
            car.localImpactEffects = false;
            car.SetSimulationEnabled(authority);
            if (!authority)
            {
                car.Body.interpolation = RigidbodyInterpolation.None;
            }
            car.Impact += impact =>
            {
                if (!Authority || !State.alive || State.role != PlayerRole.Driver)
                {
                    return;
                }
                _match.ReportImpact(this, impact);
                var victim = impact.Target.GetComponentInParent<PrototypePawn>();
                if (victim)
                {
                    _match.TryKnockout(this, victim, impact.Speed, impact.Point);
                }
            };
            character.enabled = false;
            car.gameObject.SetActive(false);

        }

        public void BeginRound(int round, int half, PlayerRole role, Vector3 position, Quaternion rotation)
        {
            State.round = round;
            State.half = half;
            State.role = role;
            State.alive = true;
            State.boostFuel = 4;
            State.objective = -1;
            State.objectiveProgress = State.recoveryProgress = 0;
            State.position = position;
            State.rotation = rotation;
            State.velocity = Vector3.zero;
            State.knockoutVelocity = Vector3.zero;
            State.knockoutPoint = Vector3.zero;
            
            Ragdoll = null;
            KnockoutTime = float.NegativeInfinity;
            Input = default;
            _recoverConsumed = false;
            VerticalSpeed = 0;
            LastSpeed = 0;
            LastInputTime = Time.unscaledTime;
            SetPresentation(true);
            Teleport(position, rotation);
            _wasAlive = true;
            _lastRound = round;
            _lastHalf = half;
        }

        private void SetPresentation(bool alive) 
        {
            if (_presentationSet && _presentedAlive == alive && _presentedActive == State.active &&
                _presentedRole == State.role && _presentedTeam == State.team && _presentedName == State.playerName)
            {
                return;
            }
            var teamChanged = !_presentationSet || _presentedTeam != State.team;
            _presentationSet = true;
            _presentedAlive = alive;
            _presentedActive = State.active;
            _presentedRole = State.role;
            _presentedTeam = State.team;
            _presentedName = State.playerName;
            var driver = State.role == PlayerRole.Driver;
            if (usernameText)
            {
                usernameText.text = State.playerName;
            }

            model.gameObject.SetActive(!driver && alive);
            character.enabled = Authority && !driver && alive;
            car.gameObject.SetActive(driver && State.active);
            if (!teamChanged)
            {
                return;
            }
            var material = State.team == 0 ? redMaterial : blueMaterial;
            foreach (var renderer in _bodyRenderers)
                if (renderer.gameObject.name != "Face")
                {
                    Outline outline = renderer.gameObject.GetComponent<Outline>();
                    if (outline)
                    {
                        outline.enabled = true;
                        // Keep the existing black outline when team materials change.
                        outline.OutlineColor = new Color32(0, 0, 0, 255);
                    }
         
                    renderer.sharedMaterial = material;
                }
            foreach (var materials in _carMaterials)
            {
                if (materials.Length > 0 && materials[0])
                {
                    materials[0].color = material.color;
                }
            }
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            character.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            if (State.role == PlayerRole.Driver)
            {
                car.Body.position = position;
                car.Body.rotation = rotation;
                if (Authority)
                {
                    car.Body.linearVelocity = Vector3.zero;
                    car.Body.angularVelocity = Vector3.zero;
                }
            }
            character.enabled = Authority && State.alive && State.role == PlayerRole.Pedestrian;
            PreviousCarPosition = position;
        }

        public void Simulate(float dt, bool playing)
        {
            if (!Authority || !State.active)
            {
                return;
            }
            if (State.role == PlayerRole.Driver)
            {
                var command = playing && State.alive ? Input : default;
                car.SetInput(command.vertical, command.horizontal, command.handbrake || !playing);
                var boosting = playing && command.boost && command.vertical > 0 && State.boostFuel > 0 && car.GroundedWheels >= 2;
                car.SetBoost(boosting);
                State.boosting = boosting;
                if (boosting)
                {
                    State.boostFuel = Mathf.Max(0, State.boostFuel - dt);
                }
                if (!command.recover)
                {
                    _recoverConsumed = false;
                }
                if (playing && command.recover && !_recoverConsumed)
                {
                    State.recoveryProgress += dt / 1.5f;
                    if (State.recoveryProgress >= 1)
                    {
                        Teleport(car.transform.position + Vector3.up * 1.5f, Quaternion.Euler(0, car.transform.eulerAngles.y, 0));
                        State.recoveryProgress = 0;
                        _recoverConsumed = true;
                        State.boostFuel = Mathf.Max(0, State.boostFuel - 1);
                    }
                }
                else
                {
                    State.recoveryProgress = 0;
                }
                transform.SetPositionAndRotation(car.transform.position, car.transform.rotation);
                State.velocity = car.Body.linearVelocity;
                LastSpeed = car.Speed;
            }
            else if (State.alive && character.enabled)
            {
                var command = playing ? Input : default;
                transform.rotation = Quaternion.Euler(0, command.yaw, 0);
                var direction = Vector3.ClampMagnitude(new Vector3(command.horizontal, 0, command.vertical), 1);
                if (character.isGrounded && VerticalSpeed < 0)
                {
                    VerticalSpeed = -2;
                }
                if (command.jumpSequence != LastJump)
                {
                    LastJump = command.jumpSequence;
                    if (playing && character.isGrounded)
                    {
                        VerticalSpeed = JumpSpeed;
                    }
                }
                VerticalSpeed -= Gravity * dt;
                var velocity = transform.TransformDirection(direction) * 6.5f + Vector3.up * VerticalSpeed;
                character.Move(velocity * dt);
                State.velocity = character.velocity;
            }
            State.position = transform.position;
            State.rotation = transform.rotation;
        }

        public PawnFrame Capture(uint tick)
        {
            State.tick = tick;
            if (State.role == PlayerRole.Driver)
            {
                for (var i = 0; i < 4; i++)
                {
                    car.wheels[i].collider.GetWorldPose(out var position, out var rotation);
                    _wheelPositions[i] = car.transform.InverseTransformPoint(position);
                    _wheelRotations[i] = Quaternion.Inverse(car.transform.rotation) * rotation;
                }
                State.wheel0 = _wheelPositions[0];
                State.wheel1 = _wheelPositions[1];
                State.wheel2 = _wheelPositions[2];
                State.wheel3 = _wheelPositions[3];
                State.spin0 = _wheelRotations[0];
                State.spin1 = _wheelRotations[1];
                State.spin2 = _wheelRotations[2];
                State.spin3 = _wheelRotations[3];
            }
            return State;
        }

        public void Receive(PawnFrame frame)
        {
            if (_hasFrame && frame.tick <= _lastTick)
            {
                return;
            }
            _lastTick = frame.tick;
            _receivedAt = Time.unscaledTime;
            var reset = !_hasFrame || frame.round != _lastRound || frame.half != _lastHalf || State.role != frame.role;
            var death = _hasFrame && _wasAlive && !frame.alive && !reset;
            State = frame;
            SetPresentation(frame.alive);
            _targetPosition = frame.position;
            _targetRotation = frame.rotation;
            if (reset || Vector3.Distance(transform.position, frame.position) > 12)
            {
                Teleport(frame.position, frame.rotation);
                if (State.role == PlayerRole.Driver)
                {
                    ApplyRemoteWheels(1);
                }
            }
            if (death)
            {
                Teleport(frame.position,frame.rotation);
                SpawnRagdoll(frame.knockoutVelocity);
            }
            _hasFrame = true;
            _lastRound = frame.round;
            _lastHalf = frame.half;
            _wasAlive = frame.alive;
        }

        public void Knockout(Vector3 velocity, Vector3? impactPoint = null)
        {
            if (!State.alive)
            {
                return;
            }
            State.alive = false;
            State.knockoutPoint = impactPoint ?? transform.position + Vector3.up*.95f;
            State.knockoutVelocity = velocity;
            State.objectiveProgress = 0;
            SetPresentation(false);
            SpawnRagdoll(velocity);
        }

        private void SpawnRagdoll(Vector3 velocity)
        {
            KnockoutTime = Time.unscaledTime;
            Ragdoll = BlockRagdoll.Spawn(transform.position, transform.rotation,
                State.team == 0 ? redMaterial : blueMaterial, velocity, State.knockoutPoint, State.velocity, model);
        }

        public void HideLocalBody(bool hide)
        {
            foreach (var renderer in _bodyRenderers) renderer.enabled = !hide;
        }

        private void Update()
        {
            if (!Authority && _hasFrame)
            {
                var localDriver = _match && _match.LocalPawn == this && State.role == PlayerRole.Driver;
                var blend = 1 - Mathf.Exp(-(localDriver ? 40 : 18) * Time.unscaledDeltaTime);
                // Briefly continue the last authoritative velocity between updates.
                // Stop extrapolating after 100 ms so a dropped connection cannot
                // send the visible car drifting indefinitely.
                var position = _targetPosition;
                if (localDriver && State.alive && _match.Frame.phase == MatchPhase.Playing)
                {
                    position += State.velocity * Mathf.Clamp(Time.unscaledTime - _receivedAt, 0, .1f);
                }
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, position, blend),
                    Quaternion.Slerp(transform.rotation, _targetRotation, blend));
                if (State.role == PlayerRole.Driver)
                {
                    car.transform.SetPositionAndRotation(transform.position, transform.rotation);
                    ApplyRemoteWheels(blend);
                }
            }
            if (State.alive && State.role == PlayerRole.Pedestrian)
            {
                var stride = Mathf.Sin(Time.time * 12) * Mathf.Clamp01(new Vector2(State.velocity.x, State.velocity.z).magnitude / 6.5f) * 25;
                leftLeg.localRotation = Quaternion.Euler(stride, 0, 0);
                rightLeg.localRotation = Quaternion.Euler(-stride, 0, 0);
                leftArm.localRotation = Quaternion.Euler(-stride, 0, 0);
                rightArm.localRotation = Quaternion.Euler(stride, 0, 0);
            }
        }

        private void ApplyRemoteWheels(float blend)
        {
            _wheelPositions[0] = State.wheel0;
            _wheelPositions[1] = State.wheel1;
            _wheelPositions[2] = State.wheel2;
            _wheelPositions[3] = State.wheel3;
            _wheelRotations[0] = State.spin0;
            _wheelRotations[1] = State.spin1;
            _wheelRotations[2] = State.spin2;
            _wheelRotations[3] = State.spin3;
            for (var i = 0; i < car.wheels.Length; i++)
            {
                var visual = car.wheels[i].visual;
                if (!visual)
                {
                    continue;
                }
                // Snapshots use the car root's coordinates. Imported wheel meshes
                // can have a different, scaled parent, so apply the pose in world space.
                var position = car.transform.TransformPoint(_wheelPositions[i]);
                var rotation = car.transform.rotation * _wheelRotations[i];
                visual.SetPositionAndRotation(Vector3.Lerp(visual.position, position, blend),
                    Quaternion.Slerp(visual.rotation, rotation, blend));
            }
        }

        private void OnDestroy()
        {
            if (car)
            {
                Destroy(car.gameObject);
            }
            if (_carMaterials != null)
            {
                foreach (var materials in _carMaterials)
                {
                    foreach (var material in materials)
                    {
                        Destroy(material);
                    }
                }
            }
        }
    }
}
