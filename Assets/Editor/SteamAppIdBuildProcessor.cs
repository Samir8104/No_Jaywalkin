using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Directly launched test builds need the same App ID as editor play mode.
public sealed class SteamAppIdBuildProcessor : IPostprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneWindows &&
            report.summary.platform != BuildTarget.StandaloneWindows64 &&
            report.summary.platform != BuildTarget.StandaloneLinux64 &&
            report.summary.platform != BuildTarget.StandaloneOSX)
        {
            return;
        }

        var source = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "steam_appid.txt");
        // Removing the project file opts out for builds distributed through Steam.
        if (!File.Exists(source))
        {
            return;
        }

        var appId = File.ReadAllText(source).Trim();
        if (!uint.TryParse(appId, out var id) || id == 0)
        {
            throw new BuildFailedException("steam_appid.txt must contain a valid numeric Steam App ID.");
        }

        var outputDirectory = Path.GetDirectoryName(report.summary.outputPath);
        File.WriteAllText(Path.Combine(outputDirectory, "steam_appid.txt"), appId);
        Debug.Log($"Copied Steam App ID {appId} to {outputDirectory} for direct-launch testing. " +
                  "Exclude steam_appid.txt when uploading a Steam depot.");
    }
}
