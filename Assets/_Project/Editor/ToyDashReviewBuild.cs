using System;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class ToyDashReviewBuild
{
    public static void Build()
    {
        const string output = "E:/Codex/MigratedData/DocumentsCodex/ToyDash-Review-v2/ToyDash.exe";
        var report = BuildPipeline.BuildPlayer(
            new[] { "Assets/_Project/Scenes/ToyDash_Playtest.unity" },
            output, BuildTarget.StandaloneWindows64, BuildOptions.Development);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Review build failed: {report.summary.result}");
    }
}

