using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildDesktopIterator
{
    public static void BuildOracleHaloPreview()
    {
        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/MainScene.unity" },
            locationPathName = "Builds/OracleHalo-20261129/Player/DesktopIterator.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"Oracle halo preview build: {report.summary.result}; {report.summary.totalSize} bytes; {report.summary.totalTime}");
        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception("Oracle halo preview player build failed: " + report.summary.result);
    }
}
