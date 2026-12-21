#if UNITY_EDITOR_WIN
using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public sealed class HunterWindowsSigning : IPostprocessBuildWithReport
{
    public int callbackOrder => int.MaxValue;

    public void OnPostprocessBuild(BuildReport report)
    {
        var build = report.summary;
        if (build.platform != BuildTarget.StandaloneWindows64 ||
            (build.options & BuildOptions.Development) != 0 ||
            !string.Equals(Path.GetFileName(build.outputPath), "HUNTER or PREY.exe",
                StringComparison.OrdinalIgnoreCase)) return;

        Sign(Path.GetDirectoryName(Path.GetFullPath(build.outputPath)));
    }

    [MenuItem("Tools/Toy Dash/签名并验证已有 Windows 正式包")]
    static void Retry()
    {
        var folder = EditorUtility.OpenFolderPanel("选择包含 HUNTER or PREY.exe 的正式包目录",
            Path.GetFullPath("Builds"), "");
        if (!string.IsNullOrEmpty(folder)) Sign(folder);
    }

    static void Sign(string directory)
    {
        var script = Path.GetFullPath(Path.Combine(Application.dataPath, "../Tools/SignHunter.ps1"));
        var start = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            Arguments = $"-NoProfile -File \"{script}\" -Directory \"{directory}\" -Sign -NoZip",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using var process = Process.Start(start);
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(300000))
        {
            process.Kill();
            throw new BuildFailedException("签名超时，请检查 SimplySign Desktop 登录和授权状态，重新验签后再发布。");
        }
        if (process.ExitCode != 0)
            throw new BuildFailedException($"Windows 签名或验证失败，请勿发布。\n{errors.Result}\n{output.Result}");
        UnityEngine.Debug.Log($"Windows 签名和时间戳验证通过\n{output.Result}");
    }
}
#endif
