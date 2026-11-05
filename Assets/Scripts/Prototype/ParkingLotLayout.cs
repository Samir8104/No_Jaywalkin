using UnityEngine;

namespace NoJaywalking.Prototype
{
    public static class ParkingLotLayout
    {
        public const float Width = 160, Depth = 128;

        public static float Height(float x, float z)
        {
            var north = Mathf.SmoothStep(0,1,Mathf.InverseLerp(16,32,z)) * 4;
            var south = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-18,-34,z)) * -3;
            var west = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-28,-44,x)) * 2.5f;
            var middle = 1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(16,32,Mathf.Abs(z)));
            return north + south + west * middle;
        }

        public static Vector3 Ground(float x,float z,float clearance = 0) => new Vector3(x,Height(x,z)+clearance,z);
    }
}
