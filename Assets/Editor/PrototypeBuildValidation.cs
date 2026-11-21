using NoJaywalking.Prototype;
using TMPro;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

// Fail a build with broken core references instead of shipping an invisible HUD or pawn.
public sealed class PrototypeBuildValidation : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null || scene.name != "ParkingLot")
        {
            return;
        }
        PrototypeMatch match = null;
        PrototypeHud hud = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            match = match ? match : root.GetComponentInChildren<PrototypeMatch>(true);
            hud = hud ? hud : root.GetComponentInChildren<PrototypeHud>(true);
        }
        Require(match && match.pedestrianPrefab && match.carPrefab, "Match pawn/car prefab reference missing.");
        Require(hud && hud.GetComponent<Canvas>() && hud.match == match, "Saved Game UI Canvas or match reference missing.");
        Validate(hud.gameObject);
        Validate(match.pedestrianPrefab);
        Validate(match.carPrefab);
        foreach (var resource in new[] { "ObjectiveBeacon", "VehicleImpactParticles", "Materials/OutlineFill", "Materials/OutlineMask" })
        {
            var material = Resources.Load<Material>(resource);
            Require(material && material.shader, "Missing runtime material: " + resource);
        }
        Debug.Log("PROTOTYPE_BUILD_ASSETS_PASS: saved HUD, fonts, meshes, materials, runtime resources and both pawn prefabs.");
    }

    private static void Validate(GameObject root)
    {
        foreach (var mesh in root.GetComponentsInChildren<MeshFilter>(true))
        {
            Require(mesh.sharedMesh, "Missing mesh: " + root.name + "/" + mesh.name);
        }
        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            foreach (var material in renderer.sharedMaterials)
            {
                Require(material && material.shader, "Missing material/shader: " + root.name + "/" + renderer.name);
            }
        }
        foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
        {
            Require(text.font && text.font.atlasTexture && text.fontSharedMaterial && text.fontSharedMaterial.shader,
                "Missing bundled TMP font/atlas/material: " + root.name + "/" + text.name);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new BuildFailedException(message);
        }
    }
}
