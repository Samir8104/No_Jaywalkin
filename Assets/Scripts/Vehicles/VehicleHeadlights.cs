using UnityEngine;

namespace NoJaywalking.Vehicles
{
    public static class VehicleHeadlights
    {
        public static void Configure(Transform car)
        {
            foreach (var lens in car.GetComponentsInChildren<Transform>(true))
            {
                if (lens.name != "Headlight")
                {
                    continue;
                }
                var position = car.InverseTransformPoint(lens.position);
                var name = position.x < 0 ? "Left headlight beam" : "Right headlight beam";
                var beam = car.Find(name);
                if (!beam)
                {
                    beam = new GameObject(name).transform;
                    beam.SetParent(car,false);
                }
                // Place the beam in front of the lens, clear of the car's body.
                beam.localPosition = position + Vector3.forward*.08f;
                beam.localRotation = Quaternion.Euler(5,0,0);
                beam.localScale = Vector3.one;
                var light = beam.GetComponent<Light>();
                if (!light)
                {
                    light = beam.gameObject.AddComponent<Light>();
                }
                light.type = LightType.Spot;
#if UNITY_EDITOR
                // Bake settings are editor-only; runtime lights are realtime by default.
                light.lightmapBakeType = LightmapBakeType.Realtime;
#endif
                light.color = new Color(1,.92f,.78f);
                light.intensity = 8;
                light.range = 32;
                light.spotAngle = 56;
                light.innerSpotAngle = 35;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = .85f;
                light.shadowBias = .02f;
                light.shadowNormalBias = .1f;
                light.shadowNearPlane = .08f;
                light.renderMode = LightRenderMode.ForcePixel;
            }
        }
    }
}
