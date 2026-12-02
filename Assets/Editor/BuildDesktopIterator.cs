using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildDesktopIterator
{
    public static void BuildAIBehaviorPreview()
    {
        string buildPath = Environment.GetEnvironmentVariable("DESKTOP_ITERATOR_AI_BUILD_PATH");
        if (string.IsNullOrWhiteSpace(buildPath))
            throw new Exception("Set DESKTOP_ITERATOR_AI_BUILD_PATH to a temporary Windows player path before building.");

        string directory = System.IO.Path.GetDirectoryName(buildPath);
        if (!string.IsNullOrEmpty(directory))
            System.IO.Directory.CreateDirectory(directory);

        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/MainScene.unity" },
            locationPathName = buildPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"AI behavior preview build: {report.summary.result}; {report.summary.totalSize} bytes; {report.summary.totalTime}");
        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception("AI behavior preview player build failed: " + report.summary.result);
    }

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
