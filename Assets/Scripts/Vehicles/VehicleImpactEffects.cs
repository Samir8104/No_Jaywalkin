using UnityEngine;
using UnityEngine.Rendering;

namespace NoJaywalking.Vehicles
{
    public static class VehicleImpactEffects
    {
        private static Material _material;

        public static void Spawn(Vector3 position, Vector3 normal, float speed)
        {
            if (!_material)
            {
                _material = Resources.Load<Material>("VehicleImpactParticles");
            }
            if (!_material)
            {
                return;
            }
            var root = new GameObject("Vehicle impact burst");
            root.transform.position = position + normal * .06f;
            var strength = Mathf.Clamp01(speed / 22);
            var sparks = Create(root.transform, "Sparks", true);
            var debris = Create(root.transform, "Debris", false);
            var direction = (normal + Vector3.up * .65f).normalized;
            var random = new System.Random();
            float Sample(float min, float max) => min + (float)random.NextDouble() * (max - min);
            for (var i = 0; i < 12 + Mathf.RoundToInt(strength * 22); i++)
            {
                var scatter = new Vector3(Sample(-1, 1), Sample(-.3f, 1), Sample(-1, 1));
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = root.transform.position,
                    velocity = (direction + scatter).normalized * Sample(3, 6 + strength * 7),
                    startLifetime = Sample(.22f, .55f), startSize = Sample(.035f, .075f),
                    startColor = Color.Lerp(new Color(1, .35f, .08f), new Color(1, .92f, .45f), Sample(0, 1))
                }, 1);
            }
            for (var i = 0; i < 4 + Mathf.RoundToInt(strength * 6); i++)
            {
                debris.Emit(new ParticleSystem.EmitParams
                {
                    position = root.transform.position,
                    velocity = direction * Sample(1, 4) + new Vector3(Sample(-2, 2), Sample(1, 4), Sample(-2, 2)),
                    startLifetime = Sample(.45f, .9f), startSize = Sample(.08f, .18f),
                    rotation = Sample(0, 360), startColor = new Color(.25f, .3f, .34f)
                }, 1);
            }
            Object.Destroy(root, 1.5f);
        }

        private static ParticleSystem Create(Transform parent, string name, bool sparks)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            var particles = child.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 1;
            main.maxParticles = 64;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = sparks ? .65f : 1;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .3f), new GradientAlphaKey(0, 1) });
            fade.color = gradient;
            var rotation = particles.rotationOverLifetime;
            rotation.enabled = !sparks;
            rotation.z = new ParticleSystem.MinMaxCurve(-6, 6);
            var renderer = child.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _material;
            renderer.renderMode = sparks ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            renderer.velocityScale = sparks ? .035f : 0;
            renderer.lengthScale = sparks ? 2 : 1;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            particles.Play();
            return particles;
        }
    }
}
