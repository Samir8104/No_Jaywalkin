#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NoJaywalking.Prototype;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PrototypeLaunchAndCollisionSmokeTest : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        var run = PrototypeSession.HasFlag("-prototype-launch-collision-test");
#if UNITY_EDITOR
        run |= UnityEditor.SessionState.GetBool("NoJaywalking.LaunchCollisionTest",false);
        UnityEditor.SessionState.EraseBool("NoJaywalking.LaunchCollisionTest");
#endif
        if (!run) return;
        // Exercise a direct arena launch without an existing lobby or practice flag.
        PrototypeSession.Practice = PrototypeSession.LocalHost = PrototypeSession.LocalClient = false;
        PrototypeSession.Error = null;
        SceneManager.sceneLoaded += Loaded;
    }

    private static void Loaded(Scene scene,LoadSceneMode mode)
    {
        if (scene.name != "ParkingLot") return;
        SceneManager.sceneLoaded -= Loaded;
        new GameObject("Launch and drive-through checks").AddComponent<PrototypeLaunchAndCollisionSmokeTest>();
    }

    private IEnumerator Start()
    {
        var match = FindFirstObjectByType<PrototypeMatch>();
        var deadline = Time.realtimeSinceStartup+10;
        while (!match.LocalPawn && Time.realtimeSinceStartup<deadline) yield return null;
        try
        {
            Check(match);
            Debug.Log("PROTOTYPE_LAUNCH_COLLISION_PASS: direct arena launch starts four-player practice without popup; ignored player contacts still award one +2 knockout; real car preserves speed through a character controller and ragdoll; walls and other cars remain solid.");
            Finish(0);
        }
        catch (Exception exception)
        {
            Debug.LogError("PROTOTYPE_LAUNCH_COLLISION_FAIL: " + exception);
            Finish(1);
        }
    }

    private static void Check(PrototypeMatch match)
    {
        Require(SceneManager.GetActiveScene().name=="ParkingLot" && PrototypeSession.Practice && match.Authority &&
            match.Pawns.Count(p=>p && p.State.active)==4 && string.IsNullOrEmpty(PrototypeSession.Error),"Direct launch did not start a clean bot match.");
        match.enabled = false;
        var vehicles = LayerMask.NameToLayer(PrototypePhysics.VehicleLayer);
        var pedestrians = LayerMask.NameToLayer(PrototypePhysics.PedestrianLayer);
        var ragdolls = LayerMask.NameToLayer(PrototypePhysics.RagdollLayer);
        Require(Physics.GetIgnoreLayerCollision(vehicles,pedestrians) && Physics.GetIgnoreLayerCollision(vehicles,ragdolls),"Player collision response is still enabled.");
        Require(!Physics.GetIgnoreLayerCollision(vehicles,0) && !Physics.GetIgnoreLayerCollision(vehicles,vehicles),"World or car collisions were disabled.");
        foreach (var pawn in match.Pawns.Where(p=>p))
        {
            Require(pawn.character.gameObject.layer==pedestrians && pawn.car.GetComponentsInChildren<Collider>(true).All(c=>c.gameObject.layer==vehicles),"A pawn/car has the wrong collision layer.");
            pawn.State.bot = false;
        }
        var frame = match.Frame;
        frame.phase = MatchPhase.Playing;
        typeof(PrototypeMatch).GetProperty("Frame").SetValue(match,frame);
        var driver = match.Pawns.First(p=>p && p.State.role==PlayerRole.Driver);
        var victim = match.Pawns.First(p=>p && p.State.role==PlayerRole.Pedestrian);
        victim.Teleport(new Vector3(0,.05f,0),Quaternion.identity);
        driver.car.Body.interpolation = RigidbodyInterpolation.None;
        driver.Teleport(new Vector3(0,.9f,-1.5f),Quaternion.identity);
        driver.car.transform.SetPositionAndRotation(new Vector3(0,.9f,-1.5f),Quaternion.identity);
        driver.car.Body.linearVelocity = Vector3.forward*15;
        Physics.SyncTransforms();
        var contacts = typeof(PrototypeMatch).GetMethod("CheckCarContacts",BindingFlags.Instance | BindingFlags.NonPublic);
        contacts.Invoke(match,new object[] {driver});
        contacts.Invoke(match,new object[] {driver});
        Require(!victim.State.alive && match.Knockouts==1 && match.Frame.redScore==MatchRules.KnockoutPoints,
            "Drive-through detection failed or awarded the same knockout twice.");
        var ragdoll = FindObjectsByType<BlockRagdoll>(FindObjectsSortMode.None).Single();
        Require(ragdoll.GetComponentsInChildren<Collider>().All(c=>c.gameObject.layer==ragdolls),"Ragdoll limbs can still stop cars.");
        var fixture = SceneManager.CreateScene("Drive-through physics fixture",new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        var physics = fixture.GetPhysicsScene();
        SceneManager.MoveGameObjectToScene(driver.car.gameObject,fixture);
        SceneManager.MoveGameObjectToScene(ragdoll.gameObject,fixture);
        ragdoll.gameObject.SetActive(false);
        var body = driver.car.Body;
        body.useGravity = false;
        body.linearDamping = body.angularDamping = 0;
        body.constraints = RigidbodyConstraints.FreezeRotation;
        float Run()
        {
            body.position = new Vector3(0,1,-6);
            body.rotation = Quaternion.identity;
            body.linearVelocity = Vector3.forward*20;
            body.angularVelocity = Vector3.zero;
            body.WakeUp();
            for (var step=0; step<24; step++) physics.Simulate(1f/60);
            return body.linearVelocity.z;
        }
        var baseline = Run();
        var pedestrian = new GameObject("Solid character-controller fixture");
        SceneManager.MoveGameObjectToScene(pedestrian,fixture);
        pedestrian.layer = pedestrians;
        var character = pedestrian.AddComponent<CharacterController>();
        character.height = 2; character.radius = .34f; character.center = Vector3.up;
        var throughPlayer = Run();
        Require(Mathf.Abs(throughPlayer-baseline)<.01f && body.position.z>1.5f,"A living player slowed/stopped the car.");
        pedestrian.SetActive(false);
        ragdoll.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        foreach (var limb in ragdoll.GetComponentsInChildren<Rigidbody>(true)) limb.isKinematic = true;
        ragdoll.gameObject.SetActive(true);
        var throughRagdoll = Run();
        Require(Mathf.Abs(throughRagdoll-baseline)<.01f && body.position.z>1.5f,"A ragdoll slowed/stopped the car.");
        ragdoll.gameObject.SetActive(false);
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        SceneManager.MoveGameObjectToScene(wall,fixture);
        wall.transform.position = Vector3.up;
        wall.transform.localScale = new Vector3(10,4,.5f);
        Require(Run()<baseline*.5f && body.position.z<0,"A solid wall no longer stops the car.");
        wall.layer = vehicles;
        Require(Run()<baseline*.5f && body.position.z<0,"Other vehicles no longer stop the car.");
        Debug.Log($"DRIVE_THROUGH_SPEED baseline={baseline:F3} player={throughPlayer:F3} ragdoll={throughRagdoll:F3}");
        SceneManager.UnloadSceneAsync(fixture);
    }

    private static void Require(bool condition,string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Finish(int exitCode)
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit(exitCode);
#endif
    }
}
#endif
