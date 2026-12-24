using System;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class ToyDashReleaseBuild
{
    internal static string NextVersion(string current)
    {
        var parts = current.Split('.');
        if (parts.Length != 3 || parts.Any(p =>
                !int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out _)))
            throw new FormatException("请在 Player Settings 中将 Version 设置为三段数字，例如 1.0.1。");

        int patch = int.Parse(parts[2], CultureInfo.InvariantCulture);
        if (patch == int.MaxValue) throw new FormatException("末位版本号已达上限，请手动调整版本。");
        return parts[0] + "." + parts[1] + "." + (patch + 1).ToString(CultureInfo.InvariantCulture);
    }

    const string MenuPath = "Tools/Toy Dash/常规打包自动递增版本号 (Windows x64)";
    static string Preference => "ToyDash.AutoIncrement." + Application.dataPath;

    [InitializeOnLoadMethod]
    static void Initialize()
    {
        BuildPlayerWindow.RegisterBuildPlayerHandler(Build);
        EditorApplication.delayCall += RefreshMenu;
    }

    static void RefreshMenu() => Menu.SetChecked(MenuPath, EditorPrefs.GetBool(Preference, false));

    [MenuItem(MenuPath)]
    static void Toggle()
    {
        EditorPrefs.SetBool(Preference, !EditorPrefs.GetBool(Preference, false));
        RefreshMenu();
    }

    static void Build(BuildPlayerOptions options)
    {
        if (!EditorPrefs.GetBool(Preference, false) || options.target != BuildTarget.StandaloneWindows64 ||
            (options.options & (BuildOptions.Development | BuildOptions.BuildScriptsOnly)) != 0)
        {
            BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(options);
            return;
        }

        // A target switch can defer the build until after a domain reload.
        if (EditorUserBuildSettings.activeBuildTarget != options.target)
        {
            EditorUtility.DisplayDialog("自动递增版本号", "请先切换到 Windows x64 构建目标，再打包。", "确定");
            return;
        }

        var previous = PlayerSettings.bundleVersion;
        string next;
        try { next = NextVersion(previous); }
        catch (FormatException error)
        {
            EditorUtility.DisplayDialog("版本号无效", error.Message, "确定");
            return;
        }

        var last = BuildReport.GetLatestReport();
        var lastStart = last == null ? DateTime.MinValue : last.summary.buildStartedAt;
        bool succeeded = false;
        try
        {
            PlayerSettings.bundleVersion = next;
            BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(options);
            var report = BuildReport.GetLatestReport();
            succeeded = report != null && report.summary.buildStartedAt != lastStart &&
                report.summary.result == BuildResult.Succeeded;
        }
        finally
        {
            if (!succeeded) PlayerSettings.bundleVersion = previous;
            AssetDatabase.SaveAssets();
            Debug.Log(succeeded ? $"打包版本 {previous} → {next}" : $"未确认打包成功，保留版本 {previous}");
        }
    }
}
