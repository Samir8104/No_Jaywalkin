#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NoJaywalking.Prototype;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PrototypeSmokeTest : MonoBehaviour
{
    private PrototypeMatch _match;
    private readonly bool[,] _halves = new bool[4,3];
    private int _preparedHalf;
    private bool _sawKnockout;
    private bool _captured;
    private float _start;
    private bool _collisionPrepared;
    private bool _sawBoost, _sawRagdoll;
    private float _swapStarted = -1;
    private int _timedSwaps;
    private GameObject _impactWall;
    private PrototypePawn _boostFixture;
    private int _scoringRound, _roundStartRed, _roundStartBlue;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        if (!PrototypeSession.TestMode) return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "ParkingLot") new GameObject("Prototype integration checks").AddComponent<PrototypeSmokeTest>();
        };
    }

    private void Start() { _start = Time.realtimeSinceStartup; Time.timeScale = 3; StartCoroutine(Checks()); }

    private IEnumerator Checks()
    {
        _match = FindFirstObjectByType<PrototypeMatch>();
        while (!_match.LocalPawn || _match.Frame.phase == MatchPhase.Waiting)
        {
            if (Time.realtimeSinceStartup - _start > 35) { Fail("Players did not connect and start a match."); yield break; }
            yield return null;
        }
        while (_match.Frame.phase != MatchPhase.Finished)
        {
            var frame = _match.Frame;
            var pawn = _match.LocalPawn;
            if (frame.round >= 1 && frame.round <= 3)
            {
                if (pawn.State.round == frame.round && pawn.State.half == frame.half && frame.half is 1 or 2)
                {
                    _halves[frame.round,frame.half] = true;
                    foreach (var peer in _match.Pawns)
                    {
                        if (!peer || peer.State.round != frame.round || peer.State.half != frame.half) continue;
                        if (peer.State.role != MatchRules.Role(peer.State.team,frame.half))
                        { Fail("A role did not match its team/half."); yield break; }
                    }
                }
            }
            var halfKey = (frame.round-1)*2+frame.half;
            if (frame.half == 1 && _scoringRound != frame.round)
            {
                _scoringRound = frame.round;
                _roundStartRed = frame.redScore;
                _roundStartBlue = frame.blueScore;
            }
            if (frame.phase == MatchPhase.RoundOver && frame.half == 2)
            {
                var red = frame.redScore-_roundStartRed;
                var blue = frame.blueScore-_roundStartBlue;
                var winner = red == blue ? -1 : red > blue ? 0 : 1;
                if (frame.roundWinner != winner) { Fail("Round winner did not include points from both halves."); yield break; }
            }
            if (_match.Authority && frame.phase == MatchPhase.RoundOver && _swapStarted < 0)
            {
                if (frame.secondsLeft > 3.01f) { Fail("Swap pause exceeded three seconds."); yield break; }
                _swapStarted = Time.time;
            }
            if (_match.Authority && frame.phase == MatchPhase.Playing && _swapStarted >= 0)
            {
                var wait = Time.time - _swapStarted;
                if (wait < 2.8f || wait > 3.2f) { Fail($"Swap took {wait:F2}s instead of three seconds."); yield break; }
                _timedSwaps++;
                _swapStarted = -1;
            }
            if (_match.Authority && frame.phase == MatchPhase.Playing && _preparedHalf != halfKey)
            {
                _preparedHalf = halfKey;
                _collisionPrepared = false;
                PrepareRound(frame.round);
                if (halfKey == 1) PrepareImpact();
                Debug.Log($"PROTOTYPE_CHECK round={frame.round} half={frame.half} driverTeam={MatchRules.TeamName(frame.half-1)}");
            }
            if (_match.Authority && _boostFixture && _boostFixture.car.GroundedWheels >= 2)
            {
                // Exercise boost on a grounded car before parking it for the objective fixture.
                var command = _boostFixture.Input;
                command.vertical = 1;
                command.boost = true;
                command.handbrake = false;
                _boostFixture.Input = command;
                _boostFixture.Simulate(.2f, true);
                _boostFixture.car.SetBoost(false);
                _boostFixture.car.Body.constraints = RigidbodyConstraints.FreezeAll;
                Debug.Log($"PROTOTYPE_BOOST_SETUP fuel={_boostFixture.State.boostFuel:F2}");
                _boostFixture = null;
            }
            if (_match.Authority && frame.round == 2 && frame.phase == MatchPhase.Playing &&
                frame.secondsLeft < frame.roundDuration - 19.2f && !_collisionPrepared)
            {
                _collisionPrepared = true;
                PrepareCollision();
            }
            if (_match.Pawns.Any(p => p && !p.State.alive)) _sawKnockout = true;
            if (frame.phase == MatchPhase.Playing && frame.roundDuration-frame.secondsLeft < MatchRules.ObjectiveWarmup &&
                _match.Pawns.Any(p => p && p.State.objectiveProgress > 0))
            { Fail("An objective progressed during the first fifteen seconds."); yield break; }
            // Fuel consumption persists even when an accelerated boost pulse falls between remote snapshots.
            if (_match.Pawns.Any(p => p && p.State.role == PlayerRole.Driver && p.State.boostFuel < 3.99f)) _sawBoost = true;
            if (FindFirstObjectByType<BlockRagdoll>()) _sawRagdoll = true;
            if (PrototypeSession.HasFlag("-prototype-preview") && !_captured && frame.phase == MatchPhase.Playing && frame.secondsLeft < frame.roundDuration - 1)
            {
                _captured = true;
                ScreenCapture.CaptureScreenshot(Path.Combine(Directory.GetParent(Application.dataPath).FullName,"prototype-gameplay.png"));
                PrototypePreview.Save(_match.gameCamera, "prototype-parking-lot.png", new Vector3(86,76,-98), new Vector3(0,0,6));
            }
            if (Time.realtimeSinceStartup - _start > 100) { Fail("Three-round match did not finish."); yield break; }
            yield return null;
        }
        yield return new WaitForSecondsRealtime(.4f);
        for (var round = 1; round <= 3; round++) for (var half = 1; half <= 2; half++)
            if (!_halves[round,half]) { Fail($"Round {round}, half {half} was skipped."); yield break; }
        if (!_sawKnockout) { Fail("No knockout state was observed."); yield break; }
        if (!_sawBoost || !_sawRagdoll) { Fail($"Missing boost/ragdoll presentation: {_sawBoost}/{_sawRagdoll}"); yield break; }
        if (_match.ImpactEffectsCount == 0) { Fail("Collision effects were not received on this peer."); yield break; }
        if (_match.Authority && _timedSwaps != 5) { Fail("Not all five swaps had a single three-second pause."); yield break; }
        if (_match.Authority && (_match.ReceivedInputCount < 20 || _match.Knockouts == 0 || _match.CompletedObjectives == 0))
        { Fail($"Missing input/knockout/objective: {_match.ReceivedInputCount}/{_match.Knockouts}/{_match.CompletedObjectives}"); yield break; }
        if (_match.Frame.redScore <= 0 || _match.Frame.blueScore <= 0)
        { Fail($"Team scoring did not work: {_match.Frame.redScore}:{_match.Frame.blueScore}"); yield break; }
        var final = _match.Frame;
        if (final.redScore >= 100 || final.blueScore >= 100) { Fail("Scores were not scaled down."); yield break; }
        Debug.Log($"PROTOTYPE_MATCH_PASS authority={_match.Authority} rounds=3 halves=6 score={final.redScore}:{final.blueScore} " +
            $"inputs={_match.ReceivedInputCount} knockouts={_match.Knockouts} objectives={_match.CompletedObjectives} " +
            $"impacts={_match.ImpactEffectsCount} timedSwaps={_timedSwaps} role={_match.LocalPawn.State.role}");
        if (PrototypeSession.HasFlag("-prototype-preview"))
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(Directory.GetParent(Application.dataPath).FullName,"prototype-results.png"));
            yield return new WaitForSecondsRealtime(.5f);
        }
        // Let every peer receive the final state before shutting down the host.
        yield return new WaitForSecondsRealtime(_match.Authority ? 2 : .3f);
        Application.Quit(0);
    }

    private void PrepareRound(int round)
    {
        if (_impactWall) { _impactWall.SetActive(false); Destroy(_impactWall); }
        var drivers = _match.Pawns.Where(p => p && p.State.role == PlayerRole.Driver).ToArray();
        var pedestrians = _match.Pawns.Where(p => p && p.State.role == PlayerRole.Pedestrian).ToArray();
        foreach (var driver in drivers) driver.car.Body.constraints = RigidbodyConstraints.None;
        {
            foreach (var pedestrian in pedestrians)
            {
                var index = (pedestrian.State.slot + round) % 4;
                pedestrian.Teleport(_match.objectives[index].position + new Vector3(0,.05f,-1.9f),Quaternion.identity);
            }
            for (var i = 0; i < drivers.Length; i++)
            {
                var driver = drivers[i];
                var position = ParkingLotLayout.Ground(-66+i*3,-20,.7f);
                var target = pedestrians[0].transform.position;
                driver.Teleport(position,Quaternion.LookRotation(new Vector3(target.x-position.x,0,target.z-position.z)));
                driver.car.Body.constraints = RigidbodyConstraints.FreezeAll;
            }
        }
        if (round >= 2 && drivers.Length > 1)
        {
            _boostFixture = drivers[drivers.Length-1];
            _boostFixture.Teleport(new Vector3(0,.72f,0),Quaternion.identity);
            _boostFixture.car.Body.constraints = RigidbodyConstraints.None;
            _boostFixture.car.Body.WakeUp();
        }
    }

    private void PrepareImpact()
    {
        var driver = _match.Pawns.First(p => p && p.State.role == PlayerRole.Driver);
        _impactWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _impactWall.GetComponent<Renderer>().sharedMaterial = GameObject.Find("Parking surface").GetComponent<Renderer>().sharedMaterial;
        _impactWall.name = "Smoke test impact wall";
        _impactWall.transform.position = new Vector3(0, 1, 12);
        _impactWall.transform.localScale = new Vector3(8, 2, .6f);
        driver.car.Body.constraints = RigidbodyConstraints.None;
        driver.Teleport(new Vector3(0, .9f, 6), Quaternion.identity);
        driver.car.Body.linearVelocity = Vector3.forward * 18;
        driver.car.Impact += FreezeAfterImpact;
        void FreezeAfterImpact(NoJaywalking.Vehicles.VehicleImpact impact)
        {
            if (!impact.Target || impact.Target.gameObject != _impactWall) return;
            driver.car.Impact -= FreezeAfterImpact;
            driver.car.Body.constraints = RigidbodyConstraints.FreezeAll;
        }
    }

    private void PrepareCollision()
    {
        var drivers = _match.Pawns.Where(p => p && p.State.role == PlayerRole.Driver).ToArray();
        var pedestrians = _match.Pawns.Where(p => p && p.State.role == PlayerRole.Pedestrian).ToArray();
        foreach (var driver in drivers) driver.car.Body.constraints = RigidbodyConstraints.None;
        for (var i = 0; i < pedestrians.Length; i++)
            pedestrians[i].Teleport(new Vector3(0,.05f,-3+i*5),Quaternion.identity);
        drivers[0].Teleport(new Vector3(0,.72f,-6),Quaternion.identity);
        drivers[0].car.Body.linearVelocity = Vector3.forward * 15;
        for (var i = 1; i < drivers.Length; i++)
        {
            var position = new Vector3(-22 - i * 4, .72f, 2);
            drivers[i].Teleport(position, Quaternion.LookRotation(pedestrians[0].transform.position - position));
            drivers[i].car.Body.linearVelocity = drivers[i].car.transform.forward * 10;
        }
        Physics.SyncTransforms();
        Debug.Log($"PROTOTYPE_COLLISION_SETUP drivers={drivers.Length} pedestrians={pedestrians.Length}");
    }

    private static void Fail(string message)
    {
        Debug.LogError("PROTOTYPE_MATCH_FAIL: " + message);
        Application.Quit(1);
    }
}
#endif
