using UnityEditor;
using UnityEditor.SceneManagement;

internal static class HunterHudMenu
{
    [MenuItem("Toy Dash/Edit Gameplay HUD")]
    private static void EditHud()
    {
        PrefabStageUtility.OpenPrefab("Assets/_Project/Resources/HunterHUD/HunterGameplayHUD.prefab");
    }

    [MenuItem("Toy Dash/Edit Gameplay HUD", true)]
    private static bool CanEdit() => !EditorApplication.isPlayingOrWillChangePlaymode;
}
