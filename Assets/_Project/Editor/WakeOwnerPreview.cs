using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using ToyDash;

[InitializeOnLoad]
internal static class WakeOwnerPreview
{
    private const string Request = "Temp/wake-owner-preview";
    private const string Pending = "ToyDash.WakePreview";
    private static float start = -1;
    private static bool captured;

    static WakeOwnerPreview() => EditorApplication.update += Tick;

    [MenuItem("Tools/Toy Dash/Preview Wake Owner")]
    private static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (!Object.FindFirstObjectByType<SheepHud>()) return;
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        if (File.Exists(Request) && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            File.Delete(Request);
            Run();
            return;
        }
        if (!SessionState.GetBool(Pending, false) || !Application.isPlaying || Time.timeSinceLevelLoad < 1) return;
        var hud = Object.FindFirstObjectByType<SheepHud>();
        if (!hud) return;
        if (start == -1)
        {
            hud.StartRound();
            start = -2;
            return;
        }
        if (start == -2)
        {
            if (Time.timeSinceLevelLoad < 1.5f) return;
            hud.SendMessage("ShowGiftPanel", true);
            foreach (var button in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var label = button.GetComponentInChildren<Text>();
                if (!label || !label.text.Contains("唤醒主人") || !button.IsInteractable()) continue;
                button.onClick.Invoke();
                button.transform.parent.Find("Send gift").GetComponent<Button>().onClick.Invoke();
                break;
            }
            if (SheepHud.GiftPanelOpen)
            {
                File.WriteAllText("Temp/wake-result.txt", "FAIL gift panel");
                SessionState.SetBool(Pending, false);
                EditorApplication.ExitPlaymode();
                return;
            }
            start = Time.time;
            return;
        }
        float elapsed = Time.time - start;
        if (!captured && elapsed > 5 && GameObject.Find("Wake Owner 67"))
        {
            captured = true;
            ToyDashSmoke.Capture("wake-owner");
        }
        if (elapsed < 13 || (elapsed < 17 && GameObject.Find("Wake Owner 67"))) return;
        SessionState.SetBool(Pending, false);
        File.WriteAllText("Temp/wake-result.txt", captured && !GameObject.Find("Wake Owner 67") ? "PASS" : "FAIL");
        start = -1;
        captured = false;
        EditorApplication.ExitPlaymode();
    }
}
