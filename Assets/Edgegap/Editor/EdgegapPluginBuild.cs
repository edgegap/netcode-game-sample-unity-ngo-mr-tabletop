// Command-line builds.
// BuildServer: the Edgegap plugin's "Build server" button (Tools > Edgegap Server Hosting), for CI. Same output:
//   a Linux Dedicated Server build in Builds/EdgegapServer/ServerBuild, which the plugin's Dockerfile copies.
//   <Unity> -batchmode -projectPath <project> -buildTarget Linux64 -standaloneBuildSubtarget Server
//           -executeMethod EdgegapPluginBuild.BuildServer -logFile build-server.log
// BuildWindowsClient: a flat Windows client for tests without a headset (XR loaders off for that build only).
//   <Unity> -batchmode -projectPath <project> -buildTarget Win64 -standaloneBuildSubtarget Player
//           -executeMethod EdgegapPluginBuild.BuildWindowsClient -logFile build-client.log
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;

public static class EdgegapPluginBuild
{
    public static void BuildServer()
    {
        // EdgegapBuildUtils is internal to the plugin assembly.
        Type utils = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("Edgegap.EdgegapBuildUtils"))
            .FirstOrDefault(t => t != null);
        if (utils == null)
        {
            Debug.LogError("EdgegapPluginBuild | Edgegap plugin (com.edgegap.unity-servers-plugin) not installed.");
            EditorApplication.Exit(1);
            return;
        }

        BuildReport report;
        try
        {
            report = (BuildReport)utils.GetMethod("BuildServer").Invoke(null, new object[] { "EdgegapServer" });
        }
        finally
        {
            EdgegapServerBuildXR.Restore(); // batchmode exits before the editor update that would restore XR
        }
        Debug.Log($"EdgegapPluginBuild | {report.summary.result}: {report.summary.outputPath}");
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    // Run: Builds\WindowsClient\MRTabletop.exe -edgegapConnect 127.0.0.1:7777
    public static void BuildWindowsClient()
    {
        EditorUserBuildSettings.standaloneBuildSubtarget = StandaloneBuildSubtarget.Player;
        var manager = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone)?.Manager;
        var removed = manager != null ? manager.activeLoaders.Select(l => l.GetType().FullName).ToList() : new List<string>();
        foreach (var loader in removed)
            XRPackageMetadataStore.RemoveLoader(manager, loader, BuildTargetGroup.Standalone);

        BuildReport report;
        try
        {
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                target = BuildTarget.StandaloneWindows64,
                subtarget = (int)StandaloneBuildSubtarget.Player,
                locationPathName = "Builds/WindowsClient/MRTabletop.exe",
                options = BuildOptions.Development,
            });
        }
        finally
        {
            foreach (var loader in removed)
                XRPackageMetadataStore.AssignLoader(manager, loader, BuildTargetGroup.Standalone);
            AssetDatabase.SaveAssets();
        }
        Debug.Log($"EdgegapPluginBuild | Client {report.summary.result}: {report.summary.outputPath}");
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
#endif
