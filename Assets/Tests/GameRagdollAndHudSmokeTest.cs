#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NoJaywalking;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class GameRagdollAndHudSmokeTest : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        if (!GameSessionManager.HasFlag("-prototype-ragdoll-hud-test")) return;
        GameSessionManager.Practice = true;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "ParkingLot") new GameObject("Ragdoll, jump, timer and death-view checks")
                .AddComponent<GameRagdollAndHudSmokeTest>();
        };
    }

    private IEnumerator Start()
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
                Debug.LogError("PROTOTYPE_RAGDOLL_HUD_FAIL: " + exception);
                Application.Quit(1);
                yield break;
            }
            yield return current;
        }
        Debug.Log("PROTOTYPE_RAGDOLL_HUD_PASS: minutes-and-seconds timer, lower jump, articulated impact-driven ragdoll, stable joints, unchanged car momentum, replicated knockout and two-second head camera.");
        Application.Quit(0);
    }

    private IEnumerator Checks()
    {
        var match = FindFirstObjectByType<GameManager>();
        var deadline = Time.realtimeSinceStartup + 15;
        while ((!match.LocalPawn || match.Frame.phase != MatchPhase.Playing) && Time.realtimeSinceStartup < deadline) yield return null;
        Require(match.LocalPawn && match.Authority,"Practice did not start.");
        match.enabled = false;
        foreach (var pawn in match.Pawns.Where(p => p))
        {
            pawn.State.bot = false;
            pawn.character.enabled = false;
            pawn.car.SetInput(0,0,true);
            pawn.car.Body.isKinematic = true;
        }

        Require(GameHudController.FormatTime(90) == "01:30" &&
            GameHudController.FormatTime(59.999f) == "01:00" &&
            GameHudController.FormatTime(59) == "00:59" &&
            GameHudController.FormatTime(.001f) == "00:01" &&
            GameHudController.FormatTime(-1) == "00:00","Timer countdown rounding or clamping is wrong.");
        var frame = match.Frame;
        frame.phase = MatchPhase.Playing;
        frame.secondsLeft = 60;
        typeof(GameManager).GetProperty("Frame").SetValue(match,frame);
        Field(match,"_authority").SetValue(match,false);
        Field(match,"_receivedMatchTime").SetValue(match,Time.time-.025f);
        Require(match.DisplaySecondsLeft < 59.98f && match.DisplaySecondsLeft > 59.96f,"Client timer did not interpolate between snapshots.");
        Field(match,"_authority").SetValue(match,true);

        var local = match.LocalPawn;
        local.State.team = 1;
        local.BeginRound(frame.round,frame.half,PlayerRole.Pedestrian,new Vector3(0,.04f,-20),Quaternion.identity);
        Physics.SyncTransforms();
        for (var step = 0; step < 20; step++) local.Simulate(1f/60,true);
        Require(local.character.isGrounded,"Jump fixture did not reach the ground.");
        var baseHeight = local.transform.position.y;
        local.Input = new DriveCommand { jumpSequence = local.LastJump+1 };
        var peak = 0f;
        for (var step = 0; step < 100; step++)
        {
            if (step == 5) local.Input.jumpSequence++;
            local.Simulate(1f/60,true);
            peak = Mathf.Max(peak,local.transform.position.y-baseHeight);
        }
        Require(peak > .5f && peak < .8f && local.character.isGrounded,"Jump height/landing changed incorrectly, or an airborne jump was allowed: " + peak);
        Debug.Log("LOWER_JUMP_HEIGHT " + peak.ToString("F3"));
        Method(match,"LateUpdate").Invoke(match,null);
        var hud = FindFirstObjectByType<GameHudController>();
        typeof(GameManager).GetProperty("Paused").SetValue(match,false);
        GameUiPreview.Save(match.gameCamera,hud.DrawUi,"prototype-timer-hud-preview.png");

        var driver = match.Pawns.First(p => p && p != local && p.State.role == PlayerRole.Driver);
        driver.State.team = 0;
        local.Teleport(new Vector3(0,.05f,0),Quaternion.identity);
        driver.car.Body.isKinematic = false;
        driver.car.Body.interpolation = RigidbodyInterpolation.None;
        driver.Teleport(new Vector3(0,.9f,-1.5f),Quaternion.identity);
        driver.car.transform.SetPositionAndRotation(new Vector3(0,.9f,-1.5f),Quaternion.identity);
        driver.car.Body.linearVelocity = Vector3.forward*15;
        Physics.SyncTransforms();
        Method(match,"LateUpdate").Invoke(match,null);
        var score = match.Frame.redScore;
        var knockouts = match.Knockouts;
        Method(match,"CheckCarContacts").Invoke(match,new object[] { driver });
        Method(match,"CheckCarContacts").Invoke(match,new object[] { driver });
        Require(!local.State.alive && match.Knockouts == knockouts+1 && match.Frame.redScore == score+2,"Collision missed the victim or counted the hit twice.");
        Require(driver.car.Body.linearVelocity.z > 14.99f,"The knockout applied braking to the car.");
        var ragdoll = local.Ragdoll;
        Method(match,"LateUpdate").Invoke(match,null);
        Require(match.ShowingDeathView && Vector3.Distance(match.gameCamera.transform.position,
            ragdoll.Head.TransformPoint(new Vector3(0,.025f,.21f))) < .01f,"Death immediately switched away from first person.");
        Require(ragdoll.Head.GetComponentsInChildren<Renderer>().All(r => !r.enabled),"The local head obscures the death camera.");
        yield return null;

        var replicaObject = Instantiate(match.pedestrianPrefab);
        var replica = replicaObject.GetComponent<PawnController>();
        replica.Initialize(match,false,match.carPrefab);
        var pawnFrame = local.State;
        pawnFrame.tick = 1;
        pawnFrame.alive = true;
        replica.Receive(pawnFrame);
        pawnFrame.tick = 2;
        pawnFrame.alive = false;
        replica.Receive(pawnFrame);
        var replicatedRagdoll = replica.Ragdoll;
        Require(replicatedRagdoll && replica.State.knockoutPoint == local.State.knockoutPoint &&
            Vector3.Distance(replica.transform.position,pawnFrame.position) < .01f,"Remote knockout lost its contact point or spawned from an old interpolated position.");
        replica.Receive(pawnFrame);
        Require(replica.Ragdoll == replicatedRagdoll,"Duplicate death snapshot spawned another ragdoll.");
        Destroy(replicatedRagdoll.gameObject);
        Destroy(replicaObject);

        var fixture = SceneManager.CreateScene("Articulated collision fixture",new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        var physics = fixture.GetPhysicsScene();
        SceneManager.MoveGameObjectToScene(ragdoll.gameObject,fixture);
        SceneManager.MoveGameObjectToScene(driver.car.gameObject,fixture);
        driver.car.enabled = false;
        driver.car.Body.isKinematic = true;
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        SceneManager.MoveGameObjectToScene(floor,fixture);
        floor.transform.position = new Vector3(0,-.25f,0);
        floor.transform.localScale = new Vector3(100,.5f,100);
        var limbs = ragdoll.GetComponentsInChildren<Rigidbody>();
        var joints = ragdoll.GetComponentsInChildren<ConfigurableJoint>();
        Require(limbs.Length == 13 && joints.Length == 12,"The rig is missing knees, elbows, feet, or joints.");
        var headRotation = ragdoll.Head.rotation;
        var startCenter = limbs.Select(b => b.position).Aggregate(Vector3.zero,(a,b) => a+b)/limbs.Length;
        var maximumSeparation = 0f;
        for (var step = 0; step < 90; step++)
        {
            physics.Simulate(1f/60);
            foreach (var joint in joints)
                maximumSeparation = Mathf.Max(maximumSeparation,Vector3.Distance(
                    joint.transform.TransformPoint(joint.anchor),joint.connectedBody.transform.TransformPoint(joint.connectedAnchor)));
            foreach (var limb in limbs)
                Require(float.IsFinite(limb.position.x) && float.IsFinite(limb.linearVelocity.y) &&
                    limb.linearVelocity.magnitude < 45,"Ragdoll simulation exploded or produced invalid motion.");
        }
        var endCenter = limbs.Select(b => b.position).Aggregate(Vector3.zero,(a,b) => a+b)/limbs.Length;
        Require(endCenter.z-startCenter.z > 3 && maximumSeparation < .25f &&
            Quaternion.Angle(headRotation,ragdoll.Head.rotation) > 10,"The impact failed to carry/tumble the body, or joints separated.");
        Method(match,"LateUpdate").Invoke(match,null);
        Require(match.ShowingDeathView && Vector3.Distance(match.gameCamera.transform.position,
            ragdoll.Head.TransformPoint(new Vector3(0,.025f,.21f))) < .01f,"The death camera did not follow the tumbling head.");
        Debug.Log($"RAGDOLL_PHYSICS bodies={limbs.Length} travel={endCenter.z-startCenter.z:F3} jointSeparation={maximumSeparation:F3}");
        yield return new WaitForSecondsRealtime(2.1f);
        Method(match,"LateUpdate").Invoke(match,null);
        Require(!match.ShowingDeathView && ragdoll.Head.GetComponentsInChildren<Renderer>().All(r => r.enabled) &&
            Vector3.Distance(match.gameCamera.transform.position,ragdoll.Head.position) > 1,"The camera did not leave first person after the death hold.");

        floor.SetActive(false);
        foreach (var limb in limbs) limb.isKinematic = true;
        ragdoll.transform.position -= endCenter;
        var body = driver.car.Body;
        body.isKinematic = false;
        body.useGravity = false;
        body.linearDamping = body.angularDamping = 0;
        body.constraints = RigidbodyConstraints.FreezeRotation;
        foreach (var wheel in driver.car.wheels) wheel.collider.motorTorque = wheel.collider.brakeTorque = 0;
        float Run()
        {
            body.position = new Vector3(0,1,-6);
            body.rotation = Quaternion.identity;
            body.linearVelocity = Vector3.forward*20;
            body.angularVelocity = Vector3.zero;
            body.WakeUp();
            Physics.SyncTransforms();
            for (var step = 0; step < 24; step++) physics.Simulate(1f/60);
            return body.linearVelocity.z;
        }
        ragdoll.gameObject.SetActive(false);
        var baseline = Run();
        ragdoll.gameObject.SetActive(true);
        var throughRagdoll = Run();
        Require(Mathf.Abs(throughRagdoll-baseline) < .01f && body.position.z > 1.5f,"The articulated ragdoll stopped or slowed the car.");
        Debug.Log($"ARTICULATED_DRIVE_THROUGH baseline={baseline:F3} ragdoll={throughRagdoll:F3}");
        SceneManager.UnloadSceneAsync(fixture);
    }

    private static FieldInfo Field(object target,string name) => target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic);
    private static MethodInfo Method(object target,string name) => target.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic);
    private static void Require(bool condition,string message) { if (!condition) throw new Exception(message); }
}
#endif
