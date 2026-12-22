using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 地铁人流拥挤曲线编辑窗口：分别编辑 day2 / day3 各自的人流曲线。
/// 曲线本来就按场景各存一份，改 day2 不会影响 day3。
/// 菜单：Tools > 地铁人流曲线（day2 / day3）。
/// </summary>
public class SubwayFlowEditor : EditorWindow
{
    private const string SceneDay2 = "Assets/Scenes/SubwayPlatform day2.unity";
    private const string SceneDay3 = "Assets/Scenes/SubwayPlatform day3.unity";

    private SerializedObject serializedManager;
    private SerializedProperty curveProperty;
    private SerializedProperty clearThresholdProperty;
    private SerializedProperty manualClearProperty;
    private SerializedProperty manualValueProperty;
    private string status = string.Empty;
    private string currentScene;
    private Vector2 scroll;

    [MenuItem("Tools/地铁人流曲线（day2 / day3）")]
    private static void Open()
    {
        SubwayFlowEditor window = GetWindow<SubwayFlowEditor>();
        window.titleContent = new GUIContent("地铁人流曲线");
        window.minSize = new Vector2(560, 520);
        window.Show();
    }

    private void OnEnable()
    {
        Refresh();
    }

    private void Refresh()
    {
        serializedManager = null;
        curveProperty = null;
        currentScene = null;

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != SceneDay2 && scene.path != SceneDay3)
        {
            status = "当前打开的不是地铁 day2/day3 场景。请打开对应场景，或点上方按钮。";
            return;
        }

        SubwayPlatformManager manager = Object.FindFirstObjectByType<SubwayPlatformManager>();
        if (manager == null)
        {
            status = "场景里没找到 SubwayPlatformManager。";
            return;
        }

        currentScene = scene.path;
        serializedManager = new SerializedObject(manager);
        curveProperty = serializedManager.FindProperty("passengerFlow");
        clearThresholdProperty = serializedManager.FindProperty("clearThreshold");
        manualClearProperty = serializedManager.FindProperty("manualClearLine");
        manualValueProperty = serializedManager.FindProperty("manualClearLineValue");
        if (curveProperty == null)
        {
            status = "没找到人流曲线字段 passengerFlow。";
            return;
        }

        status = "已读取 " + SceneName(scene.path) + " 的曲线，可单独编辑。";
    }

    private static string SceneName(string path)
    {
        return path == SceneDay2 ? "第二天" : "第三天";
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("地铁人流拥挤曲线 · day2 / day3 各自独立", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("当前场景：" + (currentScene == null ? "（无）" : SceneName(currentScene)), EditorStyles.miniLabel);
        EditorGUILayout.HelpBox(
            "曲线横轴=倒计时进度(0~1)，纵轴=人流拥挤度(0~1)。值低于稀疏线时，玩家按空格才能挤动。\n" +
            "两条曲线按场景分开存储：改第二天不会动第三天。", MessageType.Info);

        EditorGUILayout.Space(8);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("打开 day2 场景", GUILayout.Height(28))) OpenScene(SceneDay2);
        if (GUILayout.Button("打开 day3 场景", GUILayout.Height(28))) OpenScene(SceneDay3);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(12);
        if (curveProperty != null)
        {
            serializedManager.Update();

            EditorGUILayout.LabelField("拥挤曲线（拖动控制点调整）", EditorStyles.miniBoldLabel);
            curveProperty.animationCurveValue = EditorGUILayout.CurveField(
                curveProperty.animationCurveValue, new Color(0.85f, 0.35f, 0.3f), new Rect(0, 0, 1, 1),
                GUILayout.Height(200));

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("稀疏线（决定哪些时段可按空格）", EditorStyles.miniBoldLabel);
            EditorGUILayout.PropertyField(manualClearProperty, new GUIContent("手动指定稀疏线"));
            if (manualClearProperty != null && manualClearProperty.boolValue)
                EditorGUILayout.PropertyField(manualValueProperty, new GUIContent("稀疏线数值（0~1）"));
            else
                EditorGUILayout.PropertyField(clearThresholdProperty, new GUIContent("自动稀疏线比例（0~1）"));

            serializedManager.ApplyModifiedPropertiesWithoutUndo();
        }
        else
        {
            EditorGUILayout.HelpBox(status, MessageType.Warning);
        }

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField(status, EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.Space(12);

        EditorGUI.BeginDisabledGroup(serializedManager == null || currentScene == null);
        if (GUILayout.Button("应用并保存到当前场景", GUILayout.Height(30)))
            Apply();
        EditorGUI.EndDisabledGroup();
        if (GUILayout.Button("重新读取", GUILayout.Height(26)))
            Refresh();

        EditorGUILayout.EndScrollView();
    }

    private void OpenScene(string path)
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Refresh();
        }
    }

    private void Apply()
    {
        if (serializedManager == null || curveProperty == null || currentScene == null)
        {
            status = "未找到目标组件，无法应用。";
            return;
        }

        serializedManager.ApplyModifiedProperties();
        EditorUtility.SetDirty(serializedManager.targetObject);
        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        status = "已保存 " + SceneName(scene.path) + " 的人流曲线。";
    }
}
