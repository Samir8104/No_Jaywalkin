using UnityEngine;

namespace NoJaywalking.Vehicles
{
    public readonly struct VehicleImpact
    {
        public ArcadeCarController Car { get; }
        public Collider Target { get; }
        public Vector3 Point { get; }
        public Vector3 Normal { get; }
        public Vector3 RelativeVelocity { get; }
        public Vector3 Impulse { get; }
        public float Speed => RelativeVelocity.magnitude;

        public VehicleImpact(ArcadeCarController car, Collider target, Vector3 point,
            Vector3 normal, Vector3 relativeVelocity, Vector3 impulse)
        {
            Car = car;
            Target = target;
            Point = point;
            Normal = normal;
            RelativeVelocity = relativeVelocity;
            Impulse = impulse;
        }
    }

    public interface IVehicleImpactReceiver
    {
        void OnVehicleImpact(VehicleImpact impact);
    }
}
