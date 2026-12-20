using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ToyDashGiftTestBuild
{
    [MenuItem("Tools/Toy Dash/导出礼物测试包 (Windows x64)")]
    public static void Export()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var folder = EditorUtility.OpenFolderPanel("选择礼物测试包的导出目录", "", "");
        if (string.IsNullOrEmpty(folder)) return;
        var output = Path.Combine(folder, "GiftTest-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        Build(output);
        EditorUtility.RevealInFinder(output);
    }

    public static void Build(string directory)
    {
        var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled)
            .Select(scene => scene.path).ToArray();
        if (!scenes.Contains("Assets/_Project/Scenes/ToyDash_Playtest.unity"))
            throw new InvalidOperationException("Enable ToyDash_Playtest in Build Profiles before exporting.");

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(directory, "ToyDash-GiftTest.exe"),
            target = BuildTarget.StandaloneWindows64,
            extraScriptingDefines = new[] { "TOYDASH_GIFT_TEST" }
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Gift test build failed: {report.summary.result}");
        Debug.Log($"Gift test build saved to {report.summary.outputPath}");
    }
}
