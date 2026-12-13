using ToyDash;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class GameplayLightingWindow : EditorWindow
{
    const string Pending = "ToyDash.PendingLighting";
    GameplayLighting target;
    EditorWindow game;

    [System.Serializable]
    class Settings
    {
        public string scene;
        public float exposure, intensity, strength, lift;
    }

    [InitializeOnLoadMethod]
    static void Register()
    {
        GameplayLighting.TogglePanel += Toggle;
        EditorApplication.playModeStateChanged += OnPlayMode;
        UnityEditor.SceneManagement.EditorSceneManager.sceneOpened += (scene, _) =>
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) ApplyPending(scene);
        };
    }

    [MenuItem("Toy Dash/局内光影")]
    static void OpenFromMenu()
    {
        var light = FindFirstObjectByType<GameplayLighting>();
        if (Application.isPlaying && light) Toggle(light);
        else Debug.Log("请先进入 ToyDash_Playtest 游戏局内，再打开调光面板。");
    }

    static void Toggle(GameplayLighting light)
    {
        if (HasOpenInstances<GameplayLightingWindow>())
        {
            GetWindow<GameplayLightingWindow>().Close();
            return;
        }
        var panel = CreateInstance<GameplayLightingWindow>();
        panel.target = light;
        panel.game = focusedWindow;
        panel.titleContent = new GUIContent("局内光影");
        panel.minSize = new Vector2(330, 222);
        var area = panel.game ? panel.game.position : new Rect(0, 0, 900, 600);
        panel.position = new Rect(area.xMax - 384, area.y + 90, 360, 232);
        panel.ShowUtility();
    }

    static void OnPlayMode(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode && HasOpenInstances<GameplayLightingWindow>())
            GetWindow<GameplayLightingWindow>().Close();
        if (state == PlayModeStateChange.EnteredEditMode)
            for (int i = 0; i < SceneManager.sceneCount; i++) ApplyPending(SceneManager.GetSceneAt(i));
    }

    static void ApplyPending(Scene scene)
    {
        string json = SessionState.GetString(Pending, "");
        if (json.Length == 0) return;
        var values = JsonUtility.FromJson<Settings>(json);
        if (!scene.isLoaded || scene.path != values.scene) return;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (!root.TryGetComponent<GameplayLighting>(out var light)) continue;
            Undo.RecordObject(light, "应用局内光影");
            light.exposure = values.exposure;
            light.sunIntensity = values.intensity;
            light.shadowStrength = values.strength;
            light.shadowLift = values.lift;
            EditorUtility.SetDirty(light);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            SessionState.EraseString(Pending);
            break;
        }
    }

    void OnGUI()
    {
        if (!target || !Application.isPlaying) return;
        if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.F4)
        {
            Event.current.Use();
            ReturnToGame();
            return;
        }
        GUILayout.Space(8);
        GUILayout.Label("局内光影    /    实时预览", EditorStyles.boldLabel);
        target.exposure = EditorGUILayout.Slider("画面曝光", target.exposure, .4f, 1.5f);
        target.sunIntensity = EditorGUILayout.Slider("阳光强度", target.sunIntensity, 0, 3);
        target.shadowStrength = EditorGUILayout.Slider("阴影强度", target.shadowStrength, 0, 1);
        target.shadowLift = EditorGUILayout.Slider("暗部补光", target.shadowLift, 0, 2);
        GUILayout.Space(6);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("退出播放后应用"))
                SessionState.SetString(Pending, JsonUtility.ToJson(new Settings {
                    scene = target.gameObject.scene.path, exposure = target.exposure,
                    intensity = target.sunIntensity, strength = target.shadowStrength, lift = target.shadowLift
                }));
            if (GUILayout.Button("关闭  F4")) ReturnToGame();
        }
        if (SessionState.GetString(Pending, "").Length > 0)
        {
            EditorGUILayout.HelpBox("已记录上次点击时的参数。停止播放后按 Ctrl+S 保存场景。", MessageType.Info);
            if (GUILayout.Button("取消记录")) SessionState.EraseString(Pending);
        }
        else GUILayout.Label("仅预览时，停止播放会恢复原值。", EditorStyles.miniLabel);
    }

    void ReturnToGame()
    {
        if (game) game.Focus();
        Close();
    }
}
