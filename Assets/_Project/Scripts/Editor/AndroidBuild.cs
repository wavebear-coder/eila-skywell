using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ProjectJ.EditorTools
{
    /// <summary>
    /// Development APK build for device checks. Batch: -buildTarget Android -executeMethod ProjectJ.EditorTools.AndroidBuild.Build
    /// Output: Builds/Android/ProjectJ.apk (git-ignored).
    /// </summary>
    public static class AndroidBuild
    {
        public const string OutputPath = "Builds/Android/ProjectJ.apk";

        [MenuItem("ProjectJ/Build Android APK (Development)", priority = 40)]
        public static void BuildFromMenu() => Build();

        public static void Build()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            EditorUserBuildSettings.buildAppBundle = false;
            var options = new BuildPlayerOptions
            {
                scenes = new[] { PrototypeSceneBuilder.ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.Development,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[ProjectJ] Android build {summary.result}: {summary.outputPath} " +
                      $"({summary.totalSize / (1024f * 1024f):0.0} MB, {summary.totalTime.TotalSeconds:0}s, errors {summary.totalErrors})");
            if (Application.isBatchMode) EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
