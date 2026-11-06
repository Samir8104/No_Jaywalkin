using System;
using UnityEngine;

namespace NoJaywalking.Prototype
{
    public static class PrototypePhysics
    {
        public const string VehicleLayer = "Vehicles";
        public const string PedestrianLayer = "Pedestrians";
        public const string RagdollLayer = "Pedestrian Ragdolls";
        private static bool _configured;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => _configured = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Configure()
        {
            if (_configured)
            {
                return;
            }
            var vehicles = Layer(VehicleLayer);
            Physics.IgnoreLayerCollision(vehicles,Layer(PedestrianLayer),true);
            Physics.IgnoreLayerCollision(vehicles,Layer(RagdollLayer),true);
            _configured = true;
        }

        public static void SetVehicle(GameObject root) => SetLayer(root,VehicleLayer);
        public static void SetPedestrian(GameObject root) => SetLayer(root,PedestrianLayer);
        public static void SetRagdoll(GameObject part) => SetLayer(part,RagdollLayer);

        private static void SetLayer(GameObject root,string name)
        {
            Configure();
            var layer = Layer(name);
            foreach (var child in root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = layer;
        }

        private static int Layer(string name)
        {
            var layer = LayerMask.NameToLayer(name);
            if (layer < 0)
            {
                throw new InvalidOperationException("Missing prototype physics layer: " + name);
            }
            return layer;
        }
    }
}
