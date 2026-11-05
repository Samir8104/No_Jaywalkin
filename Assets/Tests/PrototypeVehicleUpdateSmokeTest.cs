#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Linq;
using NoJaywalking.Prototype;
using NoJaywalking.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PrototypeVehicleUpdateSmokeTest : MonoBehaviour
{
    private PrototypeMatch _match;
    private ArcadeCarController _car;
    private float _turn;
    private float _radius;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        if (!PrototypeSession.HasFlag("-prototype-vehicle-update-test")) return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "ParkingLot") new GameObject("Vehicle update checks").AddComponent<PrototypeVehicleUpdateSmokeTest>();
        };
    }

    private IEnumerator Start()
    {
        var checks = new System.Collections.Generic.Stack<IEnumerator>();
        checks.Push(Checks());
        while (checks.Count > 0)
        {
            object current;
            try
            {
                var next = checks.Peek();
                if (!next.MoveNext()) { checks.Pop(); continue; }
                current = next.Current;
                if (current is IEnumerator nested) { checks.Push(nested); continue; }
            }
            catch (Exception exception)
            {
                Debug.LogError("PROTOTYPE_VEHICLE_UPDATE_FAIL: " + exception);
                Application.Quit(1);
                yield break;
            }
            yield return current;
        }
        Debug.Log("PROTOTYPE_VEHICLE_UPDATE_PASS: randomized obstacle-free spawns, 28m separation, stiff high-speed turning, impact particles and cleanup.");
        Application.Quit(0);
    }

    private IEnumerator Checks()
    {
        _match = FindFirstObjectByType<PrototypeMatch>();
        while (!_match.LocalPawn) yield return null;
        while (_match.Frame.phase != MatchPhase.Playing) yield return null;
        _match.enabled = false;
        _car = _match.LocalPawn.car;
        foreach (var pawn in _match.Pawns)
        {
            if (!pawn) continue;
            pawn.character.enabled = false;
            pawn.car.Body.isKinematic = true;
        }
        var planner = new PrototypeSpawnPlanner();
        var quadrants = new bool[4];
        var highest = float.MinValue;
        var lowest = float.MaxValue;
        var nearest = float.MaxValue;
        Vector3? previous = null;
        for (var layout = 0; layout < 40; layout++)
        {
            planner.Clear();
            var poses = new Pose[8];
            for (var slot = 0; slot < 8; slot++)
            {
                var role = slot < 4 ? PlayerRole.Pedestrian : PlayerRole.Driver;
                poses[slot] = planner.Pick(role);
                var position = poses[slot].position;
                Require(Mathf.Abs(position.x) < 75 && Mathf.Abs(position.z) < 58, "A spawn was outside the map.");
                Require(planner.IsClear(position, poses[slot].rotation, role), "A spawn overlapped an obstacle.");
                quadrants[(position.x < 0 ? 0 : 1) + (position.z < 0 ? 0 : 2)] = true;
                highest = Mathf.Max(highest, position.y);
                lowest = Mathf.Min(lowest, position.y);
                if (slot >= 4)
                {
                    for (var ped = 0; ped < 4; ped++)
                    {
                        var distance = Vector2.Distance(new Vector2(position.x, position.z), new Vector2(poses[ped].position.x, poses[ped].position.z));
                        nearest = Mathf.Min(nearest, distance);
                        Require(distance >= 27.99f, "A car spawned too close to a pedestrian: " + distance);
                    }
                }
            }
            if (previous.HasValue) Require(Vector3.Distance(previous.Value, poses[0].position) > .1f, "Spawns repeated between layouts.");
            previous = poses[0].position;
        }
        Require(quadrants.All(value => value) && highest - lowest > 5, "Spawns did not cover the map's regions and heights.");
        Debug.Log($"VEHICLE_UPDATE_SPAWNS layouts=40 players=8 nearestCarPedestrian={nearest:F2} heightRange={lowest:F2}..{highest:F2}");

        _car.Body.isKinematic = false;
        _car.Body.interpolation = RigidbodyInterpolation.None;
        // Exercise the HUD against real acceleration and braking, without feeding fake pawn velocity.
        ResetCar();
        typeof(PrototypeMatch).GetProperty("Paused").SetValue(_match,false);
        _car.SetInput(1,0);
        yield return new WaitForSeconds(2);
        var hud = FindFirstObjectByType<PrototypeHud>();
        Require(_car.Speed > 3 && hud.SpeedMph > 6 && Mathf.Abs(hud.SpeedMph-_car.Speed*2.2369363f) < .5f,
            "The HUD speed did not follow actual vehicle acceleration.");
        var movingMph = hud.SpeedMph;
        PrototypeUiPreview.Save(_match.gameCamera,hud.DrawUi,"prototype-driving-hud-preview.png");
        _car.SetInput(0,0,true,1);
        yield return new WaitForSeconds(2);
        Require(hud.SpeedMph < movingMph*.35f,"Braking did not reduce the displayed speed.");
        Debug.Log($"VEHICLE_HUD_PASS acceleratingMph={movingMph:F2} brakingMph={hud.SpeedMph:F2}");
        // Compare the actual PhysX trajectory against the previous top-speed lock.
        yield return MeasureTurn(22, 12);
        var previousFastTurn = _turn;
        yield return MeasureTurn(22, -1);
        var newFastTurn = _turn;
        var fastRadius = _radius;
        Require(previousFastTurn > 8 && newFastTurn > 2 && newFastTurn < previousFastTurn * .8f,
            $"Fast turning did not become stiffer: old={previousFastTurn:F2}, new={newFastTurn:F2}");
        yield return MeasureTurn(7, -1);
        Require(_radius < fastRadius * .6f, "Slow driving did not retain a tighter turning circle than fast driving.");
        Debug.Log($"VEHICLE_UPDATE_TURN oldFast={previousFastTurn:F2} newFast={newFastTurn:F2} fastRadius={fastRadius:F2} slowRadius={_radius:F2}");
        _car.lowSpeedSteering = 24;
        _car.highSpeedSteering = 5;

        var hitCount = 0;
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.GetComponent<Renderer>().sharedMaterial = GameObject.Find("Parking surface").GetComponent<Renderer>().sharedMaterial;
        wall.transform.position = new Vector3(0, 1.5f, 10);
        wall.transform.localScale = new Vector3(8, 3, .6f);
        _car.Impact += impact => { if (impact.Target.gameObject == wall) hitCount++; };
        // Use the same host collision path as a real game, with only the match loop paused.
        ResetCar();
        yield return new WaitForSeconds(1);
        _car.Body.linearVelocity = Vector3.forward * 18;
        _car.SetInput(.5f, 0);
        var deadline = Time.realtimeSinceStartup + 4;
        while (hitCount == 0 && Time.realtimeSinceStartup < deadline) yield return new WaitForFixedUpdate();
        Require(hitCount > 0 && _match.ImpactEffectsCount > 0, "A real crash did not trigger impact effects.");
        var systems = FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Where(p => p.transform.parent && p.transform.parent.name == "Vehicle impact burst").ToArray();
        Require(systems.Length >= 2 && systems.Sum(p => p.particleCount) >= 10, "Impact burst did not emit sparks and debris.");
        Require(systems.All(p => p.GetComponent<Renderer>().sharedMaterial.shader.isSupported), "Impact material was missing or unsupported in the build.");
        yield return new WaitForSeconds(.08f);
        PrototypePreview.Save(_match.gameCamera, "vehicle-impact-preview.png", new Vector3(4, 3, 6), new Vector3(0, .8f, 9));
        _car.SetInput(0, 0, true);
        yield return new WaitForSeconds(2);
        Require(!GameObject.Find("Vehicle impact burst"), "Impact particles did not clean themselves up.");
        Destroy(wall);
    }

    private IEnumerator MeasureTurn(float speed, float lockAngle)
    {
        ResetCar();
        _car.lowSpeedSteering = lockAngle < 0 ? 24 : lockAngle;
        _car.highSpeedSteering = lockAngle < 0 ? 5 : lockAngle;
        yield return new WaitForSeconds(1.5f);
        _car.Body.linearVelocity = Vector3.forward * speed;
        _car.SetInput(.3f, 1);
        yield return new WaitForSeconds(.85f);
        _turn = Vector3.SignedAngle(Vector3.forward, _car.transform.forward, Vector3.up);
        _radius = new Vector2(_car.Body.position.x, _car.Body.position.z).magnitude /
            (2 * Mathf.Sin(Mathf.Abs(_turn) * Mathf.Deg2Rad * .5f));
        if (lockAngle < 0) Require(Vector3.Dot(_car.transform.up, Vector3.up) > .85f && _car.GroundedWheels >= 2, "An ordinary turn overturned the car or lost the road.");
    }

    private void ResetCar()
    {
        _car.SetInput(0, 0);
        _car.SetBoost(false);
        _match.LocalPawn.Teleport(new Vector3(0, .9f, 0), Quaternion.identity);
        Physics.SyncTransforms();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
