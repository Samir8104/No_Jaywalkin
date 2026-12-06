using System;
using System.Collections;
using System.Collections.Generic;
using PurrNet;
using PurrNet.Transports;
using NoJaywalking.Vehicles;
using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NoJaywalking
{
    [DefaultExecutionOrder(-50)]
    public sealed partial class GameManager : NetworkBehaviour
    {
        public GameObject pedestrianPrefab, carPrefab;
        public Transform[] objectives;
        public Camera gameCamera;
        public float roundSeconds = 90, countdownSeconds = 5, intermissionSeconds = 3;
        [Min(0)] public float mouseSensitivity = 0.2f;
        [Min(0)] public float stickLookSpeed = 180;
        public MatchFrame Frame { get; private set; } // the match frame is a snapshot of the current match, it includes a bunch of stuff such as seconds left, etc
        public PawnController[] Pawns { get; } = new PawnController[MatchRules.MaxPlayers]; // Pawns are the players of the match, they could be the AI or real players.
        public int LocalSlot { get; private set; } = -1; // local slot is the slot the players are assigned in the pawns array
        public PawnController LocalPawn => LocalSlot >= 0 ? Pawns[LocalSlot] : null; // Look up the players model once a slot has been assigned
        public bool Authority => _authority;
        public bool Paused { get; private set; }

        public void Resume()
        {
            Paused = false;
            _pausedForFocus = false;
        }
        public int ReceivedInputCount { get; private set; }
        public int Knockouts { get; private set; }
        public int CompletedObjectives { get; private set; }
        public int ImpactEffectsCount { get; private set; }
        public string Notice => Frame.notice;
        public float DisplaySecondsLeft
        {
            get
            {
                if (Frame.phase == MatchPhase.Waiting)
                {
                    return Frame.roundDuration;
                }
                if (Frame.phase == MatchPhase.Finished)
                {
                    return 0;
                }
                var elapsed = _authority ? Mathf.Clamp(Time.time-Time.fixedTime,0,Time.fixedDeltaTime)
                    : Mathf.Max(0,Time.time-_receivedMatchTime);
                return Mathf.Max(0,Frame.secondsLeft-elapsed);
            }
        }
        private bool _authority;
        private readonly Dictionary<PlayerID, int> _slots = new();
        //Overlaps and sweep hits detect the collisions between cars and plrs
        private readonly Collider[] _overlaps = new Collider[32]; 
        private readonly RaycastHit[] _sweepHits = new RaycastHit[32];

        // all of this is for ensuring the multiplayer works
        // _nextInput controls when the game sends a command, inputSequence numbers them
        private uint _tick, _inputSequence, _jumpSequence, _interactSequence;
        private float _nextSend, _nextInput, _survivalClock, _yaw, _pitch;

        // spawns for the players 
        private readonly SpawnPlanner _spawns = new();
        // creates an array of float values which stores the earliest time that a players car can trigger another crash effect
        // basically it prevents duplicate effects from lagging
        private readonly float[] _nextImpactEffects = new float[MatchRules.MaxPlayers];
        private int _roundRedStart, _roundBlueStart;
        private float _receivedMatchTime;
        private LocalPlayerInput _localInput;
        private bool _pausedForFocus;

        private void Awake()
        {
            _localInput = new LocalPlayerInput(InputSystem.actions);
            
            // PurrNet discovers this match as part of the arena scene.
            Frame = new MatchFrame { phase = MatchPhase.Waiting, notice = "Waiting for players", roundDuration = roundSeconds };
            if (gameCamera)
            {
                _chaseCamera = gameCamera.GetComponent<CarFollowCameraController>() ?? gameCamera.gameObject.AddComponent<CarFollowCameraController>(); // get the camera script READY
            }
            if (GameSessionManager.TestMode)
            {
                roundSeconds = 22;
                countdownSeconds = 0.6f;
            }
            for (var i = 0; i < objectives.Length; i++) // prep the objectvies 
                if (objectives[i])
                {
                    (objectives[i].GetComponent<ObjectiveBeaconController>() ??
                        objectives[i].gameObject.AddComponent<ObjectiveBeaconController>()).Initialize(this, i);
                }
        }

        private void OnEnable()
        {
            _localInput.Enable();
        }

        private void OnDisable()
        {
            _localInput.Disable();
        }

        protected override void OnDestroy()
        {
            _localInput?.Dispose();
            base.OnDestroy();
        }

        protected override void OnSpawned(bool asServer)
        {
            Debug.Log($"PROTOTYPE_MATCH_SPAWN side={(asServer ? "server" : "client")} scene={gameObject.scene.name}");
            if (asServer)
            {
                _authority = true; // allows the host to run the match simulation
                networkManager.onPlayerLeft += PlayerLeft;
            }
            else
            {
                StartCoroutine(RegisterWhenReady());// Assigns a player slot to client when ready
            }
        }

        private IEnumerator RegisterWhenReady()
        {
            while (networkManager && !networkManager.isLocalPlayerReady) yield return null;
            if (networkManager)
            {
                RegisterServer(GameSessionManager.DisplayName);
            }
        }

        protected override void OnDespawned(bool asServer) // runs when the session is shut down
        {
            if (asServer && networkManager)
            {
                networkManager.onPlayerLeft -= PlayerLeft;
            }
        }

        public void StartPractice()
        {
            _authority = true;
            LocalSlot = 0;
            AddPawn(0, 0, GameSessionManager.DisplayName, false);
            AddPawn(1, 1, "Bot 1", true);
            AddPawn(2, 0, "Bot 2", true);
            AddPawn(3, 1, "Bot 3", true);
            BeginHalf(1, 1);
        }

        [ServerRpc(requireOwnership: false)]
        private void RegisterServer(string playerName, RPCInfo info = default)
        {
            //Checks whether the network ID has an assigned pawn... this prevents a player from having 2 bodies
            if (_slots.TryGetValue(info.sender, out var existing))
            {
                AssignSlot(info.sender, existing);
                return;
            }
            var slot = Array.FindIndex(Pawns, pawn => !pawn);
            if (slot < 0)
            {
                return;
            }
            var name = string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName.Trim();
            name = name.Replace("<", "").Replace(">", "").Replace("\n", " ").Replace("\r", " ");
            if (name.Length > 20)
            {
                name = name.Substring(0, 20);
            }
            var count0 = CountTeam(0);
            var count1 = CountTeam(1);
            var team = count0 <= count1 ? 0 : 1;
            _slots.Add(info.sender, slot);
            AddPawn(slot, team, name, false);
            AssignSlot(info.sender, slot);
            Debug.Log($"PROTOTYPE_PLAYER_REGISTERED slot={slot} players={_slots.Count}");
            if (Frame.phase == MatchPhase.Waiting && _slots.Count >= 2)
            {
                BeginHalf(1, 1);
            }
            BroadcastAll(); // shares a snapshot of the games values at that moment
            // so like if a team has X amount of points, how much time is left, etc.
        }

        [TargetRpc]
        private void AssignSlot(PlayerID player, int slot) { LocalSlot = slot; }

        private void AddPawn(int slot, int team, string playerName, bool bot)
        {
            var pawn = Instantiate(pedestrianPrefab).GetComponent<PawnController>();
            pawn.name = playerName;
            pawn.Initialize(this, _authority, carPrefab); // calls the pawns initialize function to set it up
            pawn.State = new PawnFrame { slot = slot, active = true, team = team, playerName = playerName, bot = bot, objective = -1 };
            Pawns[slot] = pawn;
            var role = Frame.round > 0 ? MatchRules.Role(team, Frame.half) : PlayerRole.Pedestrian; // Assign the role of pedestrian or driver to the player, defaults to pedestrian when a round has not started yet.
            var pose = _authority ? PickSpawn(pawn, role) : new Pose(Vector3.zero, Quaternion.identity); // pick the spawn
            pawn.BeginRound(Frame.round, Frame.half, role, pose.position, pose.rotation);
            if (Frame.phase is MatchPhase.Playing or MatchPhase.RoundOver) // if SOMEHOW a new player was able to join midround, then dont spawn them in until the next round
            {
                pawn.State.alive = false;
                pawn.character.enabled = false;
                pawn.model.gameObject.SetActive(false);
            }
        }

        private void PlayerLeft(PlayerID player, bool asServer)
        {
            if (PurrNet.Utils.ApplicationContext.isQuitting || GameSessionManager.ReturningToMenu ||
                !asServer || !isServer || !_slots.TryGetValue(player, out var slot))
            {
                return;
            }
            _slots.Remove(player);
            Destroy(Pawns[slot].gameObject);
            Pawns[slot] = null;
            RemovePawn(slot);
            if (_slots.Count < 2 && Frame.phase != MatchPhase.Finished)
            {
                var frame = Frame;
                frame.phase = MatchPhase.Waiting;
                frame.round = frame.half = frame.redScore = frame.blueScore = 0;
                frame.notice = "Waiting for another player";
                Frame = frame;
            }
            BroadcastAll();
        }

        [ObserversRpc]
        // despawn someone when they leave the game
        private void RemovePawn(int slot)
        {
            if (_authority || slot < 0 || slot >= Pawns.Length)
            {
                return;
            }
            if (Pawns[slot])
            {
                Destroy(Pawns[slot].gameObject);
            }
            Pawns[slot] = null;
        }

        private int CountTeam(int team)
        {
            var count = 0;
            foreach (var pawn in Pawns)
            {
                if (pawn && pawn.State.team == team)
                {
                    count++;
                }
            }
            return count;
        }

        private Pose PickSpawn(PawnController pawn, PlayerRole role) // pick a spawn ensuring that cars and ppl are far away from each other
        {
            _spawns.Clear();
            foreach (var other in Pawns)
                if (other && other != pawn && other.State.active && other.State.alive)
                {
                    _spawns.Reserve(other.transform.position, other.State.role);
                }
            return _spawns.Pick(role);
        }

        private void BeginHalf(int round, int half, bool initialCountdown = true)
        {
            foreach (var ragdoll in FindObjectsByType<RagdollController>(FindObjectsSortMode.None)) Destroy(ragdoll.gameObject);
            GameObject[] props = GameObject.FindGameObjectsWithTag("PhysicsProp");
            foreach(GameObject prop in props)
            {
                if(prop != null)
                {
                    ResettableProp PropReset = prop.GetComponent<ResettableProp>();
                    if(PropReset != null) // I LOVE STUPID NULL CHECKS
                    {
                        PropReset.ResetProp();

                    }
                }

            }
            Array.Clear(_cooldowns, 0, _cooldowns.Length);
            _survivalClock = 0;
            var frame = Frame;
            frame.round = round;
            frame.half = half;
            if (half == 1)
            {
                _roundRedStart = frame.redScore;
                _roundBlueStart = frame.blueScore;
            }
            // this whole block of code just sets the variables for the match frame
            frame.roundWinner = -1;
            frame.phase = initialCountdown ? MatchPhase.Countdown : MatchPhase.Playing; // reminder for myself, the ? : basically means, if the condition is true, use the value after the ?
            frame.secondsLeft = initialCountdown ? countdownSeconds : roundSeconds;
            frame.roundDuration = roundSeconds;
            frame.notice = "";
            frame.revision++;
            Frame = frame;
            _spawns.Clear();
            // Reserve pedestrians first so every car is placed relative to their new spawns.
            for (var pass = 0; pass < 2; pass++) foreach (var pawn in Pawns)
            {
                if (!pawn)
                {
                    continue;
                }
                var role = MatchRules.Role(pawn.State.team, half);
                if ((role == PlayerRole.Pedestrian ? 0 : 1) != pass)
                {
                    continue;
                }
                var pose = _spawns.Pick(role);
                pawn.BeginRound(round, half, role, pose.position, pose.rotation);
            }
            BroadcastAll();
        }

        public void Rematch() // TODO: Change teams every rematch
        {
            if (!_authority || Frame.phase != MatchPhase.Finished)
            {
                return;
            }
            var frame = Frame;
            frame.redScore = frame.blueScore = 0;
            Frame = frame;
            Knockouts = CompletedObjectives = 0;
            BeginHalf(1, 1);
        }

        private void Update()
        {
            if (_localInput.PausePressed)
            {
                Paused = !Paused;
                _pausedForFocus = false;
            }
            if (_localInput.SpectatePressed)
            {
                _spectateSlot++;
            }
            var playingLocally = LocalPawn && Frame.phase == MatchPhase.Playing && LocalPawn.State.alive && !Paused;
            var lockCursor = playingLocally || (ShowingDeathView && !Paused);
            Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursor;
            if (playingLocally && LocalPawn.State.role == PlayerRole.Pedestrian)
            {
                var look = _localInput.ReadLookDelta(Time.unscaledDeltaTime, mouseSensitivity, stickLookSpeed);
                _yaw += look.x;
                _pitch = Mathf.Clamp(_pitch - look.y, -80, 80);
            }
            var pedestrian = playingLocally && LocalPawn.State.role == PlayerRole.Pedestrian;
            if (pedestrian && _localInput.JumpPressed)
            {
                _jumpSequence++;
            }
            if (pedestrian && _localInput.InteractPressed)
            {
                _interactSequence++;
            }

            // Local authority consumes input every frame. Remote input bypasses the
            // networking tick queue and is sent at up to 60 Hz.
            if (LocalPawn && (_authority || Time.unscaledTime >= _nextInput))
            {
                _nextInput = Time.unscaledTime + 1f / 60;
                var command = playingLocally ? _localInput.ReadCommand(LocalPawn.State.role) : default;
                command.sequence = ++_inputSequence;
                command.yaw = _yaw;
                command.jumpSequence = _jumpSequence;
                command.interactSequence = _interactSequence;
                if (GameSessionManager.TestMode)
                {
                    command = BotController.ReadCommand(LocalPawn, Pawns, objectives, _cooldowns, Frame.round, TimingMarker);
                    command.sequence = _inputSequence;
                }
                if (_authority)
                {
                    ApplyInput(LocalSlot, command);
                }
                else if (isSpawned)
                {
                    InputServer(command);
                }
            }
            if (_authority && Time.unscaledTime >= _nextSend)
            {
                _nextSend = Time.unscaledTime + 1f / 30;
                BroadcastAll();
            }
        }

        [ServerRpc(requireOwnership: false, channel: Channel.Unreliable, immediate: true)]
        // this function ensures that each movement a client does is sent to the host
        private void InputServer(DriveCommand command, RPCInfo info = default)
        {
            if (_slots.TryGetValue(info.sender, out var slot))
            {
                ApplyInput(slot, command);
            }
        }

        // Apply input saves the command to the respective paw
        private void ApplyInput(int slot, DriveCommand command)
        {
            var pawn = Pawns[slot];
            if (!pawn || command.sequence <= pawn.Input.sequence)
            {
                return;
            }
            command.horizontal = float.IsFinite(command.horizontal) ? Mathf.Clamp(command.horizontal, -1, 1) : 0;
            command.vertical = float.IsFinite(command.vertical) ? Mathf.Clamp(command.vertical, -1, 1) : 0;
            command.yaw = float.IsFinite(command.yaw) ? Mathf.Repeat(command.yaw, 360) : 0;
            pawn.Input = command;
            pawn.LastInputTime = Time.unscaledTime;
            ReceivedInputCount++;
        }

        private void FixedUpdate()
        {
            if (!_authority) // only run this on the host/server
            {
                return;
            }
            var dt = Time.fixedDeltaTime;
            var playing = Frame.phase == MatchPhase.Playing;
            foreach (var pawn in Pawns)
            {
                if (!pawn)
                {
                    continue;
                }
                if (pawn.State.bot)
                {
                    pawn.Input = BotController.ReadCommand(pawn, Pawns, objectives, _cooldowns, Frame.round, TimingMarker);
                }
                else if (Time.unscaledTime - pawn.LastInputTime > 0.4f) // checks whether its been 0.4 seconds since the host accepted an input from client
                {
                    // this is for preventing a client from lagging like crazy. For example if a player is holding down W and then has a lag spike, the player wont move forward forever
                    var stale = pawn.Input;
                    stale.horizontal = stale.vertical = 0;
                    stale.interact = stale.boost = stale.recover = false;
                    stale.handbrake = true;
                    pawn.Input = stale;
                }
                if (playing && pawn.State.role == PlayerRole.Driver)
                {
                    CheckCarContacts(pawn);
                }
                pawn.Simulate(dt, playing); // turns the saved inputs into actual physical inputs
                if (playing && pawn.State.role == PlayerRole.Pedestrian && pawn.State.alive)
                {
                    UpdateObjective(pawn, dt);
                }
                if (pawn.transform.position.y < -12 && pawn.State.alive) // if somehow a player fell thru the map, kill them if they are a pedestrian, respawn them if they are a car
                {
                    if (pawn.State.role == PlayerRole.Driver)
                    {
                        var pose = PickSpawn(pawn, PlayerRole.Driver);
                        pawn.Teleport(pose.position, pose.rotation);
                    }
                    else
                    {
                        Eliminate(pawn, Vector3.up * 4);
                    }
                }
            }
            for (var i = 0; i < _cooldowns.Length; i++) _cooldowns[i] = Mathf.Max(0, _cooldowns[i] - dt); // loops through any payphones that are on cooldown, then subtracts delta time from its tiemr
            var frame = Frame;
            if (frame.phase == MatchPhase.Countdown) // subtracts dt from the initial countdown timer
            {
                frame.secondsLeft -= dt;
                if (frame.secondsLeft <= 0)
                {
                    frame.phase = MatchPhase.Playing;
                    frame.secondsLeft = roundSeconds;
                    frame.notice = "";
                }
            }
            else if (frame.phase == MatchPhase.RoundOver) 
            {

                frame.secondsLeft -= dt; // end half sets the secondsLeft timer to 3 seconds for the intermission
                
                if (frame.secondsLeft <= 0)
                {
                    Frame = frame;
                    if (frame.half < MatchRules.Halves)
                    {
                        BeginHalf(frame.round, frame.half + 1, false);
                    }
                    else if (frame.round < MatchRules.Rounds)
                    {
                        BeginHalf(frame.round + 1, 1, false);
                    }
                    else // all rounds have been played, game is over
                    {
                        frame.phase = MatchPhase.Finished;
                        frame.notice = frame.redScore == frame.blueScore ? "Draw" :
                            MatchRules.TeamName(frame.redScore > frame.blueScore ? 0 : 1) + " wins";
                        Frame = frame;
                    }
                    return;
                }
            }
            else if (frame.phase == MatchPhase.Playing)
            {
                frame.secondsLeft -= dt;
                Frame = frame;
                _survivalClock += dt; 
                if (_survivalClock >= MatchRules.SurvivalInterval) // every 30 seconds, each living person earns 1 point for their team
                {
                    _survivalClock -= MatchRules.SurvivalInterval;
                    foreach (var pawn in Pawns)
                        if (pawn && pawn.State.alive && pawn.State.role == PlayerRole.Pedestrian)
                        {
                            Award(pawn.State.team, MatchRules.SurvivalPoints);
                        }
                }
                var alive = 0;
                foreach (var pawn in Pawns) // this loop checks how many pedestrians are alive rn
                {
                    if (pawn && pawn.State.alive && pawn.State.role == PlayerRole.Pedestrian)
                    {
                        alive++;
                    }
                }
                if (alive == 0)
                {
                    EndHalf(DriverTeam(), "All pedestrians eliminated");
                    return;
                }
                if (frame.secondsLeft <= 0)
                {
                    EndHalf(1 - DriverTeam(), "Time expired");
                    return;
                }
                return;
            }
            Frame = frame;
        }

        private int DriverTeam() => Frame.half - 1;

        private void EndHalf(int winner, string message)
        {

            Award(winner, MatchRules.HalfWinPoints);
            var frame = Frame;
            frame.phase = MatchPhase.RoundOver;
            frame.halfWinner = winner;
            if (frame.half == MatchRules.Halves)
            {
                var red = frame.redScore - _roundRedStart;
                var blue = frame.blueScore - _roundBlueStart;
                frame.roundWinner = red == blue ? -1 : red > blue ? 0 : 1;
            }
            frame.secondsLeft = intermissionSeconds;
            frame.notice = message;
            Frame = frame;
            BroadcastAll();
        }

        private void Award(int team, int points)
        {
            var frame = Frame;
            if (team == 0)
            {
                frame.redScore += points;
            }
            else
            {
                frame.blueScore += points;
            }
            Frame = frame;
        }

        public void ReportImpact(PawnController driver, VehicleImpact impact)
        {
            if (!_authority || Frame.phase != MatchPhase.Playing || Time.time < _nextImpactEffects[driver.State.slot])
            {
                return;
            }
            _nextImpactEffects[driver.State.slot] = Time.time + .15f;
            // play the particle effects for when a car hits something
            if (GameSessionManager.Practice)
            {
                PlayImpact(impact.Point, impact.Normal, impact.Speed);
            }
            else if (isSpawned && isServer)
            {
                ReceiveImpact(impact.Point, impact.Normal, impact.Speed);
            }
        }

        [ObserversRpc]
        private void ReceiveImpact(Vector3 position, Vector3 normal, float speed) => PlayImpact(position, normal, speed);

        private void PlayImpact(Vector3 position, Vector3 normal, float speed)
        {
            if (!this || GameSessionManager.ReturningToMenu || PurrNet.Utils.ApplicationContext.isQuitting)
            {
                return;
            }
            VehicleImpactEffects.Spawn(position, normal, speed);
            ImpactEffectsCount++;
        }

        private void CheckCarContacts(PawnController driver)
        {
            var car = driver.car;
            var speed = Mathf.Max(car.Speed, driver.LastSpeed);
            var center = car.transform.position + Vector3.up * .5f;
            if (speed > 4.5f) // cars have to be moving fast in order for them to knockout someone
            {
                var count = Physics.OverlapBoxNonAlloc(center, new Vector3(1.03f, .7f, 2.12f), _overlaps, // find all overlaps within the cars collisions
                    car.transform.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (var i = 0; i < count; i++)
                {
                    var victim = _overlaps[i].GetComponentInParent<PawnController>();
                    if (victim) // yes i call them victims
                    {
                        TryKnockout(driver, victim, speed);
                    }
                }
                var delta = car.transform.position - driver.PreviousCarPosition;
                if (delta.magnitude > .02f && delta.magnitude < 10)
                {
                    count = Physics.BoxCastNonAlloc(driver.PreviousCarPosition + Vector3.up * .5f,
                        new Vector3(.98f, .65f, 2f), delta.normalized, _sweepHits, car.transform.rotation,
                        delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    for (var i = 0; i < count; i++)
                    {
                        var victim = _sweepHits[i].collider.GetComponentInParent<PawnController>();
                        if (victim)
                        {
                            TryKnockout(driver, victim, speed, _sweepHits[i].point);
                        }
                    }
                }
            }
            driver.PreviousCarPosition = car.transform.position;
        }

        public void TryKnockout(PawnController driver, PawnController victim, float speed, Vector3? impactPoint = null)
        {
            if (!_authority || Frame.phase != MatchPhase.Playing || speed < 4.5f || driver == victim ||
                !driver.State.alive || !victim.State.alive || driver.State.role != PlayerRole.Driver ||
                victim.State.role != PlayerRole.Pedestrian || driver.State.team == victim.State.team)
            {
                return;
            }
            var velocity = driver.car.Body.linearVelocity;
            if (velocity.sqrMagnitude < 4)
            {
                velocity = driver.car.transform.forward * speed;
            }
            var towardCar = Vector3.ProjectOnPlane(driver.car.transform.position-victim.transform.position,Vector3.up).normalized;
            var contact = impactPoint ?? victim.transform.position + Vector3.up*.85f + towardCar*.3f;
            // Transfer momentum into the articulated body without applying a braking impulse to the car.
            var launch = victim.State.velocity*.25f + velocity*.72f + Vector3.up*Mathf.Clamp(speed*.10f,.5f,2.5f);
            Eliminate(victim,launch,contact);
            Award(driver.State.team, MatchRules.KnockoutPoints);
            var frame = Frame;
            frame.notice = driver.State.playerName + " eliminated " + victim.State.playerName;
            Frame = frame;
            Knockouts++;
            BroadcastAll();
        }

        private void Eliminate(PawnController victim, Vector3 velocity, Vector3? impactPoint = null) => victim.Knockout(velocity,impactPoint);

        private void BroadcastAll()
        {
            if (!_authority)
            {
                return;
            }
            var frame = Frame;
            frame.objective0 = _cooldowns[0]; frame.objective1 = _cooldowns[1];
            frame.objective2 = _cooldowns[2]; frame.objective3 = _cooldowns[3];
            Frame = frame;
            var tick = ++_tick;
            if (!GameSessionManager.Practice && isSpawned && isServer)
            {
                ReceiveMatch(frame);
                foreach (var pawn in Pawns)
                {
                    if (pawn)
                    {
                        ReceivePawn(pawn.Capture(tick));
                    }
                }
            }
            else
            {
                foreach (var pawn in Pawns)
                {
                    if (pawn)
                    {
                        pawn.Capture(tick);
                    }
                }
            }
        }

        [ObserversRpc(bufferLast: true)]
        private void ReceiveMatch(MatchFrame frame)
        {
            if (!this || !isActiveAndEnabled || _authority || PurrNet.Utils.ApplicationContext.isQuitting || GameSessionManager.ReturningToMenu)
            {
                return;
            }
            if (frame.round != Frame.round || frame.half != Frame.half)
            {
                foreach (var ragdoll in FindObjectsByType<RagdollController>(FindObjectsSortMode.None)) Destroy(ragdoll.gameObject);
            }
            Frame = frame;
            _receivedMatchTime = Time.time;
        }

        [ObserversRpc(channel: Channel.Unreliable, immediate: true)]
        private void ReceivePawn(PawnFrame frame)
        {
            if (!this || !isActiveAndEnabled || PurrNet.Utils.ApplicationContext.isQuitting || GameSessionManager.ReturningToMenu ||
                _authority || frame.slot < 0 || frame.slot >= Pawns.Length)
            {
                return;
            }
            if (!Pawns[frame.slot])
            {
                AddPawn(frame.slot, frame.team, frame.playerName, frame.bot);
            }
            Pawns[frame.slot].Receive(frame);
        }

    }
}
