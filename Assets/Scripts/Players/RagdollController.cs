using UnityEngine;

namespace NoJaywalking
{
    public sealed class RagdollController : MonoBehaviour
    {
        public Transform Head { get; private set; }
        private Renderer[] _headRenderers;

        public void HideHead(bool hide)
        {
            foreach (var renderer in _headRenderers) renderer.enabled = !hide;
        }

        public static RagdollController Spawn(Vector3 position, Quaternion rotation, Material material,
            Vector3 velocity, Vector3 impactPoint, Vector3 inheritedVelocity, Transform pose = null)
        {
            var root = new GameObject("Tumbled pedestrian");
            GameplayPhysics.SetRagdoll(root);
            root.transform.SetPositionAndRotation(position, rotation);
            var ragdoll = root.AddComponent<RagdollController>();
            var bodies = new Rigidbody[13];
            var colliders = new Collider[13];
            var launch = Vector3.ClampMagnitude(velocity, 32);
            var inherited = Vector3.ClampMagnitude(inheritedVelocity, 10);
            var change = launch - inherited;
            var tumble = Vector3.ClampMagnitude(Vector3.Cross(
                impactPoint - (position + rotation * Vector3.up * 1.05f), change) * 1.8f, 10);

            Rigidbody Part(int index, string name, Vector3 center, Vector3 size, float mass, Quaternion localRotation)
            {
                var part = new GameObject(name);
                part.layer = root.layer;
                part.transform.SetParent(root.transform, false);
                part.transform.localPosition = center;
                part.transform.localRotation = localRotation;
                var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.name = name + " mesh";
                visual.layer = root.layer;
                visual.transform.SetParent(part.transform, false);
                visual.transform.localScale = size;
                visual.GetComponent<Renderer>().sharedMaterial = material;
                var visualCollider = visual.GetComponent<Collider>();
                visualCollider.enabled = false;
                Object.Destroy(visualCollider);
                Collider collider;
                if (index >= 3 && index != 9 && index != 12)
                {
                    var capsule = part.AddComponent<CapsuleCollider>();
                    capsule.direction = 1;
                    capsule.radius = Mathf.Min(size.x, size.z) * .5f;
                    capsule.height = size.y;
                    collider = capsule;
                }
                else
                {
                    var box = part.AddComponent<BoxCollider>();
                    box.size = size;
                    collider = box;
                }
                colliders[index] = collider;
                var body = part.AddComponent<Rigidbody>();
                body.mass = mass;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                body.linearDamping = .08f;
                body.angularDamping = .12f;
                body.maxAngularVelocity = 18;
                body.solverIterations = 12;
                body.solverVelocityIterations = 6;
                body.linearVelocity = inherited + change * .65f;
                body.angularVelocity = tumble;
                bodies[index] = body;
                return body;
            }

            void Joint(int child, int parent, Vector3 pivot, float low, float high, float swing, float twist)
            {
                var joint = bodies[child].gameObject.AddComponent<ConfigurableJoint>();
                joint.connectedBody = bodies[parent];
                joint.autoConfigureConnectedAnchor = false;
                var worldPivot = root.transform.TransformPoint(pivot);
                joint.anchor = bodies[child].transform.InverseTransformPoint(worldPivot);
                joint.connectedAnchor = bodies[parent].transform.InverseTransformPoint(worldPivot);
                joint.axis = Vector3.right;
                joint.secondaryAxis = Vector3.up;
                joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
                joint.angularXMotion = ConfigurableJointMotion.Limited;
                joint.angularYMotion = twist > 0 ? ConfigurableJointMotion.Limited : ConfigurableJointMotion.Locked;
                joint.angularZMotion = swing > 0 ? ConfigurableJointMotion.Limited : ConfigurableJointMotion.Locked;
                joint.lowAngularXLimit = new SoftJointLimit { limit = low };
                joint.highAngularXLimit = new SoftJointLimit { limit = high };
                joint.angularYLimit = new SoftJointLimit { limit = twist };
                joint.angularZLimit = new SoftJointLimit { limit = swing };
                joint.projectionMode = JointProjectionMode.PositionAndRotation;
                joint.projectionDistance = .04f;
                joint.projectionAngle = 10;
                joint.enablePreprocessing = false;
                joint.rotationDriveMode = RotationDriveMode.Slerp;
                joint.slerpDrive = new JointDrive { positionDamper = 1.5f, maximumForce = 30 };
                Physics.IgnoreCollision(colliders[child], colliders[parent]);
            }

            Part(0, "Hips", new Vector3(0,.95f,0), new Vector3(.48f,.28f,.32f), 12, Quaternion.identity);
            Part(1, "Torso", new Vector3(0,1.30f,0), new Vector3(.54f,.52f,.32f), 27, Quaternion.identity);
            ragdoll.Head = Part(2, "Head", new Vector3(0,1.83f,0), Vector3.one*.4f, 5, Quaternion.identity).transform;
            Joint(1,0,new Vector3(0,1.08f,0),-25,35,25,30);
            Joint(2,1,new Vector3(0,1.60f,0),-35,45,35,50);
            for (var side = 0; side < 2; side++)
            {
                var sign = side == 0 ? -1 : 1;
                var arm = pose ? pose.Find(side == 0 ? "Left arm" : "Right arm") : null;
                var armRotation = arm ? arm.localRotation : Quaternion.identity;
                var armCenter = arm ? arm.localPosition : new Vector3(sign*.42f,1.25f,0);
                var upperArm = 3 + side*2;
                Part(upperArm, side == 0 ? "Left upper arm" : "Right upper arm",
                    armCenter + armRotation * Vector3.up * .125f, new Vector3(.18f,.30f,.20f), 3, armRotation);
                Part(upperArm+1, side == 0 ? "Left forearm" : "Right forearm",
                    armCenter - armRotation * Vector3.up * .15f, new Vector3(.18f,.25f,.20f), 2, armRotation);
                Joint(upperArm,1,armCenter + armRotation * Vector3.up * .275f,-90,110,80,70);
                Joint(upperArm+1,upperArm,armCenter - armRotation * Vector3.up * .025f,-135,5,0,0);

                var leg = pose ? pose.Find(side == 0 ? "Left leg" : "Right leg") : null;
                var legRotation = leg ? leg.localRotation : Quaternion.identity;
                var legCenter = leg ? leg.localPosition : new Vector3(sign*.16f,.47f,0);
                var thigh = 7 + side*3;
                Part(thigh,side == 0 ? "Left thigh" : "Right thigh",
                    legCenter + legRotation * Vector3.up * .165f,new Vector3(.22f,.34f,.25f),7,legRotation);
                Part(thigh+1,side == 0 ? "Left shin" : "Right shin",
                    legCenter - legRotation * Vector3.up * .17f,new Vector3(.20f,.33f,.23f),4,legRotation);
                Part(thigh+2,side == 0 ? "Left foot" : "Right foot",
                    legCenter + legRotation * new Vector3(0,-.32f,.05f),new Vector3(.22f,.12f,.34f),1,legRotation);
                Joint(thigh,0,legCenter + legRotation * Vector3.up * .335f,-65,95,45,30);
                Joint(thigh+1,thigh,legCenter - legRotation * Vector3.up * .005f,-5,125,0,0);
                Joint(thigh+2,thigh+1,legCenter - legRotation * Vector3.up * .30f,-25,35,15,15);
            }
            // Every limb receives a different contact impulse; the joints transfer it through the body.
            for (var i = 0; i < 13; i++)
            {
                var body = bodies[i];
                var contact = colliders[i].ClosestPoint(impactPoint);
                var distance = Vector3.Distance(body.worldCenterOfMass, impactPoint);
                var transfer = .35f / (1 + distance * 2);
                body.AddForceAtPosition(change * body.mass * transfer, contact, ForceMode.Impulse);
            }
            // Face details follow the head and disappear only for the victim's first-person view.
            if (pose)
            {
                foreach (Transform detail in pose)
            {
                if (detail.name != "Face")
                {
                    continue;
                }
                var face = Object.Instantiate(detail.gameObject, ragdoll.Head);
                foreach (var collider in face.GetComponentsInChildren<Collider>()) Object.Destroy(collider);
                face.transform.position = detail.position;
                face.transform.rotation = detail.rotation;
                face.transform.localScale = detail.lossyScale;
                face.SetActive(true);
                foreach (var renderer in face.GetComponentsInChildren<Renderer>()) renderer.enabled = true;
            }
            }
            ragdoll._headRenderers = ragdoll.Head.GetComponentsInChildren<Renderer>();
            Object.Destroy(root,14);
            return ragdoll;
        }

        public static RagdollController Spawn(Vector3 position, Quaternion rotation, Material material, Vector3 velocity)
            => Spawn(position,rotation,material,velocity,position+Vector3.up*.95f,Vector3.zero);
    }
}
