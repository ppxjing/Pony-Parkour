using Adventure.Player;
using ToyDash;
using UnityEditor;
using UnityEngine;

public sealed class SheepTuningWindow : EditorWindow
{
    [MenuItem("Tools/Toy Dash/镜头与牧羊女")]
    public static void Open()
    {
        var window = GetWindow<SheepTuningWindow>("镜头与牧羊女");
        window.minSize = new Vector2(365, 360);
        window.Show();
    }

    enum Owner { Arena, Camera, Motor }
    static readonly (Owner owner, string key, string label, float min, float max)[] controls =
    {
        (Owner.Arena,"cameraBaseDistance","镜头基础距离",.5f,15),
        (Owner.Arena,"cameraHeightOffset","镜头高度偏移",-2,4),
        (Owner.Arena,"baseFov","视野角度 FOV",30,110),
        (Owner.Camera,"pitch","俯仰角",-85,85),
        (Owner.Camera,"minPitch","最小俯仰角",-85,0),
        (Owner.Camera,"maxPitch","最大俯仰角",0,85),
        (Owner.Camera,"mouseSensitivity","鼠标灵敏度",0,.5f),
        (Owner.Camera,"verticalLookScale","垂直灵敏度倍率",0,1),
        (Owner.Camera,"followSharpness","位置跟随速度",.1f,50),
        (Owner.Camera,"rotationSharpness","旋转跟随速度",.1f,50),
        (Owner.Camera,"distanceSharpness","避障后拉远速度",.1f,50),
        (Owner.Arena,"flockZoom","随羊球拉远倍率",0,4),
        (Owner.Arena,"flockZoomSpeed","自动拉远速度",.1f,20),
        (Owner.Arena,"flockForwardFocus","焦点向羊球前移",0,1),
        (Owner.Arena,"flockVerticalFocus","焦点随羊球抬高",0,1.5f),
        (Owner.Motor,"moveSpeed","基础移动速度",0,20),
        (Owner.Motor,"acceleration","移动加速度",.1f,100),
        (Owner.Motor,"sprintSpeedMultiplier","冲刺倍率",1,5),
        (Owner.Motor,"turnSpeed","转向速度（度/秒）",0,1440),
        (Owner.Motor,"pushTurnLimit","推球转向上限（度/秒）",0,1440),
        (Owner.Arena,"flockGap","羊球与牧羊女间距偏移",-.3f,2),
        (Owner.Arena,"flockSizeMultiplier","羊球大小倍率",.5f,2),
        (Owner.Arena,"catchHoldSeconds","抓羊放大停留（秒）",0,1.5f),
        (Owner.Arena,"catchReturnSeconds","抓羊恢复时间（秒）",.1f,2),
        (Owner.Arena,"catchPeakScale","抓羊放大倍率",1f,1.8f)
    };

    [SerializeField] float[] preview;
    Vector2 scroll;
    SheepArena arena;
    SerializedObject[] targets;

    void OnEnable() => targets = null;
    void OnInspectorUpdate() => Repaint();

    internal bool Bind(SheepArena sceneArena)
    {
        if (!sceneArena) return false;
        var settings = new SerializedObject(sceneArena);
        var motor = settings.FindProperty("player").objectReferenceValue as ThirdPersonMotor;
        var camera = motor ? motor.transform.root.GetComponentInChildren<ThirdPersonOrbitCamera>(true) : null;
        if (!camera) return false;
        arena = sceneArena;
        targets = new[] { settings, new SerializedObject(camera), new SerializedObject(motor) };
        return true;
    }

    SerializedProperty Field(int i) => targets[(int)controls[i].owner].FindProperty(controls[i].key);

    internal void Remember()
    {
        preview = new float[controls.Length];
        for (int i=0; i<controls.Length; i++) preview[i] = Field(i).floatValue;
    }

    internal void ApplyPreview()
    {
        for (int i=0; i<controls.Length; i++) Field(i).floatValue = preview[i];
        foreach (var obj in targets) obj.ApplyModifiedProperties();
    }

    void OnGUI()
    {
        if (targets == null || !arena || !targets[1].targetObject || !targets[2].targetObject)
        {
            if (!Bind(FindFirstObjectByType<SheepArena>()))
            {
                EditorGUILayout.HelpBox("请打开 ToyDash_Playtest 场景。",MessageType.Info);
                return;
            }
        }
        foreach (var obj in targets) obj.Update();
        EditorGUILayout.HelpBox(EditorApplication.isPlaying
            ? "拖动可实时预览。点击记住参数，停止播放后在此窗口应用到场景。"
            : "调整后按 Ctrl+S 保存场景。俯仰角会作为初始视角。", MessageType.Info);
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
                if (GUILayout.Button("记住当前参数"))
                {
                    Remember();
                    ShowNotification(new GUIContent("已记住参数"));
                }
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || preview?.Length != controls.Length))
                if (GUILayout.Button("应用到场景")) ApplyPreview();
        }
        scroll = EditorGUILayout.BeginScrollView(scroll);
        for (int i=0; i<controls.Length; i++)
        {
            var c = controls[i];
            if (c.key=="cameraBaseDistance") EditorGUILayout.LabelField("镜头",EditorStyles.boldLabel);
            if (c.key=="flockZoom")
            {
                EditorGUILayout.LabelField("自动构图",EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("拉远倍率和两项焦点偏移设为 0，镜头就只跟随牧羊女。遇到墙壁仍会自动避让。",MessageType.None);
            }
            if (c.key=="moveSpeed") EditorGUILayout.LabelField("牧羊女与羊球",EditorStyles.boldLabel);
            var field=Field(i);
            EditorGUI.BeginChangeCheck();
            float next=EditorGUILayout.Slider(c.label, field.floatValue, c.min, c.max);
            if (EditorGUI.EndChangeCheck()) field.floatValue=next;
        }
        EditorGUILayout.EndScrollView();
        foreach (var obj in targets) obj.ApplyModifiedProperties();
    }
}
