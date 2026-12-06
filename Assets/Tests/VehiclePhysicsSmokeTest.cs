#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using NoJaywalking.Vehicles;
using UnityEngine;

// Opt-in integration checks against the actual PhysX vehicle in the built playground.
// Launch a development playground with -vehicle-smoke-test. No Steam/editor is needed.
public sealed class VehiclePhysicsSmokeTest : MonoBehaviour
{
    private ArcadeCarController _car;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-vehicle-smoke-test") < 0) return;
        new GameObject("Vehicle physics verification").AddComponent<VehiclePhysicsSmokeTest>();
    }

    private void Start() => StartCoroutine(RunGuarded());

    private IEnumerator RunGuarded()
    {
        var checks = Checks();
        while (true)
        {
            object current;
            try
            {
                if (!checks.MoveNext()) break;
                current = checks.Current;
            }
            catch (Exception exception)
            {
                Debug.LogError("VEHICLE_PHYSICS_FAIL: " + exception);
                Application.Quit(1);
                yield break;
            }
            yield return current;
        }
        Debug.Log("VEHICLE_PHYSICS_PASS: suspension, acceleration, steering, braking, reverse, handbrake, wheel visuals, and impact callback.");
        Application.Quit(0);
    }

    private IEnumerator Checks()
    {
        _car = FindFirstObjectByType<ArcadeCarController>();
        Require(_car, "Car prefab was not present in the playground.");
        FindFirstObjectByType<CarPlaygroundController>().enabled = false;
        Application.runInBackground = true;
        Time.timeScale = 3;

        Reset();
        yield return new WaitForSeconds(2);
        Require(_car.GroundedWheels == 4, "The resting car must stand on all four wheels.");
        var wheel = _car.wheels[0].collider;
        wheel.GetWorldPose(out var restPosition, out _);
        var travel = -wheel.transform.InverseTransformPoint(restPosition).y;
        Require(travel > 0.01f && travel < wheel.suspensionDistance - 0.01f,
            "Suspension must settle within its travel, not at a limit: " + travel);

        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-vehicle-preview") >= 0)
            SavePreview();

        var start = _car.transform.position;
        var initialWheelRotation = _car.wheels[0].visual.rotation;
        _car.SetInput(1, 0);
        yield return new WaitForSeconds(4);
        Debug.Log($"VEHICLE_CHECK acceleration: speed={_car.ForwardSpeed:F2}, distance={_car.transform.position.z - start.z:F2}");
        Require(_car.ForwardSpeed > 10 && _car.transform.position.z - start.z > 20, "The car did not accelerate forward.");
        Require(Mathf.Abs(wheel.rpm) > 30, "The wheels did not rotate under power.");
        Require(Quaternion.Angle(initialWheelRotation, _car.wheels[0].visual.rotation) > 1, "Visual wheels did not rotate.");
        wheel.GetWorldPose(out var currentPosition, out _);
        Require(Vector3.Distance(currentPosition, _car.wheels[0].visual.position) < 0.7f, "Wheel visual did not follow its suspension.");

        _car.SetInput(0, 0, false, 1);
        yield return new WaitForSeconds(2.5f);
        Require(_car.Speed < 1.5f, "Service brakes did not stop the car: " + _car.Speed);
        _car.SetInput(-1, 0);
        yield return new WaitForSeconds(3);
        Require(_car.ForwardSpeed < -3, "Reverse did not engage after stopping.");

        Reset();
        yield return new WaitForSeconds(1.5f);
        _car.SetInput(1, 0);
        yield return new WaitForSeconds(2);
        var beforeTurn = _car.transform.forward;
        _car.SetInput(0.6f, 0.75f);
        yield return new WaitForSeconds(1.2f);
        Require(Vector3.SignedAngle(beforeTurn, _car.transform.forward, Vector3.up) > 8, "Steering did not turn the vehicle right.");
        Require(Vector3.Dot(_car.transform.up, Vector3.up) > 0.8f, "The car rolled over during an ordinary turn.");

        var beforeHandbrake = _car.Speed;
        _car.SetInput(0, 1, true);
        yield return new WaitForSeconds(0.8f);
        Require(_car.wheels[2].collider.brakeTorque > _car.wheels[0].collider.brakeTorque,
            "Handbrake must lock the rear axle.");
        Require(_car.wheels[2].collider.sidewaysFriction.stiffness < wheel.sidewaysFriction.stiffness,
            "Handbrake must loosen rear grip.");
        Require(_car.Speed < beforeHandbrake, "Handbrake did not slow the car.");
        _car.SetInput(0, 0);
        yield return new WaitForSeconds(0.2f);
        Require(Mathf.Approximately(_car.wheels[2].collider.sidewaysFriction.stiffness, wheel.sidewaysFriction.stiffness),
            "Rear grip did not return when the handbrake was released.");

        Reset();
        yield return new WaitForSeconds(1.5f);
        var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        crate.name = "Verification impact target";
        crate.transform.position = new Vector3(-40, 0.7f, -14);
        crate.transform.localScale = Vector3.one * 1.4f;
        var crateBody = crate.AddComponent<Rigidbody>();
        crateBody.mass = 40;
        var impacts = 0;
        _car.Impact += impact => { if (impact.Target.gameObject == crate) impacts++; };
        _car.SetInput(1, 0);
        yield return new WaitForSeconds(3);
        Require(impacts > 0, "A collision did not emit the future ragdoll impact hook.");
        Require(Vector3.Distance(crate.transform.position, new Vector3(-40, 0.7f, -14)) > 1,
            "The car did not physically push the impact target.");

        Reset(new Vector3(-16, 0.9f, 2));
        yield return new WaitForSeconds(1.5f);
        _car.SetInput(0.5f, 0);
        var minTravel = float.MaxValue;
        var maxTravel = float.MinValue;
        for (var i = 0; i < 180; i++)
        {
            yield return new WaitForFixedUpdate();
            wheel.GetWorldPose(out var position, out _);
            var suspension = -wheel.transform.InverseTransformPoint(position).y;
            minTravel = Mathf.Min(minTravel, suspension);
            maxTravel = Mathf.Max(maxTravel, suspension);
        }
        Require(maxTravel - minTravel > 0.03f, "Suspension did not react to the speed bumps.");
        Require(Vector3.Dot(_car.transform.up, Vector3.up) > 0.75f, "The car overturned on the suspension course.");
    }

    private void Reset() => Reset(new Vector3(-40, 0.9f, -30));

    private void Reset(Vector3 position)
    {
        _car.SetInput(0, 0, true);
        _car.Body.linearVelocity = Vector3.zero;
        _car.Body.angularVelocity = Vector3.zero;
        _car.Body.position = position;
        _car.Body.rotation = Quaternion.identity;
        Physics.SyncTransforms();
        _car.SetInput(0, 0);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private void SavePreview()
    {
        var camera = Camera.main;
        var oldPosition = camera.transform.position;
        var oldRotation = camera.transform.rotation;
        var texture = new RenderTexture(1280, 720, 24);
        var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        try
        {
            camera.transform.position = _car.transform.position + new Vector3(5, 3, 6);
            camera.transform.LookAt(_car.transform.position + Vector3.up * 0.3f);
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            pixels.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName,
                "car-preview.png"), pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            camera.transform.SetPositionAndRotation(oldPosition, oldRotation);
            texture.Release();
            Destroy(texture);
            Destroy(pixels);
        }
    }
}
#endif
