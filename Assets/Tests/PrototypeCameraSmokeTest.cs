#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using NoJaywalking.Prototype;
using NoJaywalking.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PrototypeCameraSmokeTest : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        if (!PrototypeSession.HasFlag("-prototype-camera-test")) return;
        SceneManager.sceneLoaded += (scene,mode) =>
        {
            if (scene.name == "ParkingLot") new GameObject("Camera and terrain checks").AddComponent<PrototypeCameraSmokeTest>();
        };
    }

    private IEnumerator Start()
    {
        var match = FindFirstObjectByType<PrototypeMatch>();
        while (!match.LocalPawn) yield return null;
        match.enabled = false;
        foreach (var pawn in match.Pawns)
            if (pawn && pawn.car.gameObject.activeSelf) { pawn.car.Body.isKinematic = true; pawn.car.SetInput(0,0,true); }
        var car = match.LocalPawn.car;
        var rig = match.gameCamera.GetComponent<CarFollowCamera>();
        car.Body.interpolation = RigidbodyInterpolation.None;
        if (!CameraChecks(rig,car)) yield break;
        if (!TerrainChecks()) yield break;
        car.Body.isKinematic = false;
        match.LocalPawn.Teleport(new Vector3(0,.9f,12),Quaternion.identity);
        car.SetInput(1,0,false);
        rig.target = car;
        var deadline = Time.realtimeSinceStartup + 12;
        while (car.Body.position.z < 34 && Time.realtimeSinceStartup < deadline)
        {
            if (Mathf.Abs(rig.transform.right.y) > .01f) { Fail("Camera horizon rolled on the slope."); yield break; }
            yield return new WaitForFixedUpdate();
        }
        if (car.Body.position.z < 34 || car.Body.position.y < 3.8f)
        { Fail($"Car could not climb to the upper lot: {car.Body.position}"); yield break; }
        if (car.GroundedWheels < 2) { Fail("Suspension lost contact at the top of the slope."); yield break; }
        Debug.Log($"PROTOTYPE_CAMERA_PASS: flips, turning, boost FOV, wall clearance, terrain heights, slope driving. car={car.Body.position}");
        Application.Quit(0);
    }

    private static bool CameraChecks(CarFollowCamera rig,ArcadeCarController car)
    {
        try
        {
            car.transform.SetPositionAndRotation(new Vector3(0,6,0),Quaternion.identity);
            Physics.SyncTransforms();
            rig.ResetFollow();
            rig.Follow(car.transform,car.Body,0,false,1,1f/60);
            var initial = rig.transform.position;
            foreach (var rotation in new[] {Quaternion.Euler(90,0,0),Quaternion.Euler(180,0,0),Quaternion.Euler(0,0,90),Quaternion.Euler(0,0,180)})
            {
                car.transform.rotation = rotation;
                for (var i = 0; i < 20; i++) rig.Follow(car.transform,car.Body,0,false,1,1f/60);
                Require(Vector3.Distance(initial,rig.transform.position)<.02f,"A flip rotated the camera boom.");
                Require(Mathf.Abs(rig.transform.right.y)<.001f,"Camera horizon tilted during a flip.");
            }
            car.transform.rotation = Quaternion.Euler(0,90,0);
            for (var i = 0; i < 60; i++)
            {
                var previous = rig.transform.rotation;
                rig.Follow(car.transform,car.Body,20,false,1,1f/60);
                Require(Quaternion.Angle(previous,rig.transform.rotation)<11,"Turning caused a camera snap.");
            }
            var fov = rig.GetComponent<Camera>().fieldOfView;
            rig.Follow(car.transform,car.Body,20,true,1,1f/60);
            Require(rig.GetComponent<Camera>().fieldOfView-fov<1,"Boost FOV changed abruptly.");
            car.transform.rotation = Quaternion.identity;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new Vector3(0,7.5f,-4);
            wall.transform.localScale = new Vector3(8,6,.5f);
            Physics.SyncTransforms();
            rig.ResetFollow();
            rig.Follow(car.transform,car.Body,0,false,1,1f/60);
            Require(rig.transform.position.z > -3.5f,"Camera crossed the obstruction.");
            Require(!Physics.CheckSphere(rig.transform.position,.2f),"Camera ended inside a collider.");
            wall.SetActive(false);
            Destroy(wall);
            return true;
        }
        catch (Exception exception) { Fail(exception.Message); return false; }
    }

    private static bool TerrainChecks()
    {
        try
        {
            var terrain = GameObject.Find("Parking surface").GetComponent<MeshCollider>();
            Require(terrain.bounds.size.x>=159 && terrain.bounds.size.z>=127,"Map dimensions were not expanded.");
            foreach (var point in new[] {new Vector2(0,0),new Vector2(0,58),new Vector2(0,-58),new Vector2(-72,0),new Vector2(20,24)})
            {
                Require(terrain.Raycast(new Ray(new Vector3(point.x,25,point.y),Vector3.down),out var hit,40),"Terrain had a gap.");
                Require(Mathf.Abs(hit.point.y-ParkingLotLayout.Height(point.x,point.y))<.05f,"Terrain collider height did not match its surface.");
            }
            return true;
        }
        catch (Exception exception) { Fail(exception.Message); return false; }
    }

    private static void Require(bool condition,string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void Fail(string message) { Debug.LogError("PROTOTYPE_CAMERA_FAIL: " + message); Application.Quit(1); }
}
#endif
