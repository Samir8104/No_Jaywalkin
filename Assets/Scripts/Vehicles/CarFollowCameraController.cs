using UnityEngine;

namespace NoJaywalking.Vehicles
{
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(1000)]
    public sealed class CarFollowCameraController : MonoBehaviour
    {
        public ArcadeCarController target;
        public Vector3 offset = new Vector3(0, 3.2f, -7f);
        public float followSharpness = 6f;
        private Camera _camera;
        private Transform _anchor;
        private Vector3 _focus, _focusVelocity, _previousPosition;
        private float _yaw, _distance;
        private int _generation;
        private bool _snapped;
        private readonly RaycastHit[] _hits = new RaycastHit[64];

        private void Awake() => _camera = GetComponent<Camera>();
        public void ResetFollow() { _snapped = false; _focusVelocity = Vector3.zero; }

        private void LateUpdate()
        {
            if (target)
            {
                Follow(target.transform, target.Body, target.Speed, false, 0, Time.deltaTime);
            }
        }

        public void Follow(Transform anchor, Rigidbody ownBody, float speed, bool boosting, int generation, float dt)
        {
            if (!anchor)
            {
                return;
            }
            dt = Mathf.Clamp(dt, 0, .05f);
            var position = anchor.position;
            var forward = Vector3.ProjectOnPlane(anchor.forward, Vector3.up);
            var reset = !_snapped || _anchor != anchor || _generation != generation ||
                Vector3.Distance(position, _previousPosition) > 15;
            var headingValid = Vector3.Dot(anchor.up, Vector3.up) > .35f && forward.sqrMagnitude > .1f;
            var desiredYaw = headingValid ? Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg : _yaw;
            var focus = position + Vector3.up * .9f;
            if (reset)
            {
                _yaw = desiredYaw;
                _focus = focus;
                _focusVelocity = Vector3.zero;
                _distance = offset.magnitude;
            }
            else
            {
                _yaw = Mathf.LerpAngle(_yaw, desiredYaw, 1 - Mathf.Exp(-followSharpness * dt));
                _focus = Vector3.SmoothDamp(_focus, focus, ref _focusVelocity, .07f, Mathf.Infinity, dt);
            }
            // Keep the horizon level and retain the last stable heading during a flip.
            var boom = Quaternion.Euler(0, _yaw, 0) * new Vector3(offset.x, offset.y - .9f, offset.z);
            var length = boom.magnitude;
            var direction = boom / length;
            var allowed = ClearDistance(_focus, direction, length, anchor, ownBody);
            _distance = allowed < _distance ? allowed : Mathf.Lerp(_distance, allowed, 1 - Mathf.Exp(-4 * dt));
            transform.position = _focus + direction * ClearDistance(_focus, direction, _distance, anchor, ownBody);
            transform.rotation = Quaternion.LookRotation(_focus - transform.position, Vector3.up);
            var fov = boosting ? 76 : Mathf.Lerp(66, 72, Mathf.Clamp01(speed / 30));
            _camera.fieldOfView = reset ? fov : Mathf.Lerp(_camera.fieldOfView, fov, 1 - Mathf.Exp(-4 * dt));
            _anchor = anchor;
            _generation = generation;
            _previousPosition = position;
            _snapped = true;
        }

        private float ClearDistance(Vector3 origin, Vector3 direction, float length, Transform anchor, Rigidbody ownBody)
        {
            var count = Physics.SphereCastNonAlloc(origin, .28f, direction, _hits, length,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var hit = _hits[i];
                if ((ownBody && hit.rigidbody == ownBody) || hit.transform.IsChildOf(anchor))
                {
                    continue;
                }
                if (hit.collider.GetComponentInParent<NoJaywalking.RagdollController>())
                {
                    continue;
                }
                length = Mathf.Min(length, Mathf.Max(.4f, hit.distance - .12f));
            }
            return length;
        }
    }
}
