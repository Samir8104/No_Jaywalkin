using System.Collections.Generic;
using NoJaywalking.Vehicles;
using UnityEngine;

namespace NoJaywalking.Prototype
{
    // The host chooses poses. Clients receive them in the normal pawn snapshots.
    public sealed class PrototypeSpawnPlanner
    {
        public const float CarPedestrianSeparation = 28;
        private readonly Collider[] _overlaps = new Collider[128];
        private readonly List<(Vector3 position, PlayerRole role)> _reserved = new();
        private Collider _surface;

        public void Clear() => _reserved.Clear();
        public void Reserve(Vector3 position, PlayerRole role) => _reserved.Add((position, role));

        public Pose Pick(PlayerRole role)
        {
            if (!_surface)
            {
                _surface = GameObject.Find("Parking surface")?.GetComponent<Collider>();
            }
            var best = Vector3.zero;
            var bestRotation = Quaternion.identity;
            var bestScore = float.NegativeInfinity;
            var found = false;
            // Bounded search, with a shuffled offset across a grid as a fallback.
            var offset = Random.Range(0, 240);
            for (var attempt = 0; attempt < 496; attempt++)
            {
                var cell = (attempt - 256 + offset + 240) % 240;
                var x = attempt < 256 ? Random.Range(-72f, 72f) : -70 + cell % 20 * 7.3f;
                var z = attempt < 256 ? Random.Range(-55f, 55f) : -52 + cell / 20 * 9.4f;
                var yaw = Random.Range(0f, 360f);
                var rotation = Quaternion.Euler(0, yaw, 0);
                if (!_surface || !_surface.Raycast(new Ray(new Vector3(x, 24, z), Vector3.down), out var hit, 40))
                {
                    continue;
                }
                if (role == PlayerRole.Driver && hit.normal.y < .975f)
                {
                    continue;
                }
                var position = hit.point + Vector3.up * (role == PlayerRole.Driver ? .9f : .15f);
                if (!IsClear(position, rotation, role))
                {
                    continue;
                }
                var score = float.PositiveInfinity;
                var tooClose = false;
                foreach (var other in _reserved)
                {
                    var delta = position - other.position;
                    delta.y = 0;
                    var distance = delta.magnitude;
                    var minimum = role != other.role ? CarPedestrianSeparation : role == PlayerRole.Driver ? 8 : 3;
                    if (distance < (role == other.role ? minimum : 8))
                    {
                        tooClose = true;
                    }
                    score = Mathf.Min(score, distance / minimum);
                }
                if (tooClose)
                {
                    continue;
                }
                if (score > bestScore)
                {
                    best = position;
                    bestRotation = rotation;
                    bestScore = score;
                    found = true;
                }
                if (score >= 1)
                {
                    return Finish(position, rotation, role);
                }
            }
            // In a crowded or edited map, keep the greatest available separation.
            if (found)
            {
                return Finish(best, bestRotation, role);
            }
            throw new System.InvalidOperationException("No unobstructed spawn point exists on the parking surface.");
        }

        public bool IsClear(Vector3 position, Quaternion rotation, PlayerRole role)
        {
            var driver = role == PlayerRole.Driver;
            var count = Physics.OverlapBoxNonAlloc(position + Vector3.up * (driver ? .4f : .95f),
                driver ? new Vector3(1.2f, .8f, 2.4f) : new Vector3(.55f, .9f, .55f),
                _overlaps, rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == _overlaps.Length)
            {
                return false;
            }
            for (var i = 0; i < count; i++)
            {
                var collider = _overlaps[i];
                if (collider == _surface || collider.GetComponentInParent<PrototypePawn>() ||
                    collider.GetComponentInParent<ArcadeCarController>() || collider.GetComponentInParent<BlockRagdoll>())
                {
                    continue;
                }
                return false;
            }
            return true;
        }

        private Pose Finish(Vector3 position, Quaternion rotation, PlayerRole role)
        {
            if (role == PlayerRole.Driver)
            {
                var original = rotation;
                var picked = false;
                // Avoid starting on a direct line towards a nearby pedestrian.
                for (var attempt = 0; attempt < 36; attempt++)
                {
                    var safe = true;
                    foreach (var other in _reserved)
                    {
                        if (other.role != PlayerRole.Pedestrian)
                        {
                            continue;
                        }
                        var direction = other.position - position;
                        direction.y = 0;
                        if (direction.magnitude < 50 && Vector3.Dot(rotation * Vector3.forward, direction.normalized) > .75f)
                        {
                            safe = false;
                            break;
                        }
                    }
                    if (safe && IsClear(position, rotation, role))
                    {
                        picked = true;
                        break;
                    }
                    rotation = Quaternion.Euler(0, rotation.eulerAngles.y + 10, 0);
                }
                // Changing heading must never rotate the car into a prop.
                if (!picked)
                {
                    rotation = original;
                }
            }
            Reserve(position, role);
            return new Pose(position, rotation);
        }
    }
}
