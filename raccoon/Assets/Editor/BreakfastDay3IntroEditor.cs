using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 早餐开场文案编辑窗口：同时支持第二天、第三天。
/// 菜单：Tools > 早餐开场文案（day2 / day3）。
/// 第一句写入 introDialogue 指向的 Text；第二句写入 BreakfastManager.introTutorialSentence。
/// </summary>
public class BreakfastDay3IntroEditor : EditorWindow
{
    private const string SceneDay2 = "Assets/Scenes/Breakfast day2.unity";
    private const string SceneDay3 = "Assets/Scenes/Breakfast day3.unity";

    private string introText = string.Empty;
    private string tutorialText = string.Empty;
    private string status = string.Empty;
    private string currentScene;
    private Text introTarget;
    private BreakfastManager manager;
    private Vector2 scroll;

    [MenuItem("Tools/早餐开场文案（day2 / day3）")]
    private static void Open()
    {
        BreakfastDay3IntroEditor window = GetWindow<BreakfastDay3IntroEditor>();
        window.titleContent = new GUIContent("早餐开场文案");
        window.minSize = new Vector2(480, 440);
        window.Show();
    }

    private void OnEnable()
    {
        Refresh();
    }

    /// <summary>从当前打开的 day2 / day3 场景读取两句文案。</summary>
    private void Refresh()
    {
        introTarget = null;
        manager = null;
        currentScene = null;

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != SceneDay2 && scene.path != SceneDay3)
        {
            status = "当前打开的不是 day2 / day3 早餐场景。请打开对应场景，或点上方按钮。";
            return;
        }

        currentScene = scene.path;
        manager = Object.FindFirstObjectByType<BreakfastManager>();
        if (manager == null)
        {
            status = "场景里没找到 BreakfastManager。";
            return;
        }

        SerializedObject so = new SerializedObject(manager);
        SerializedProperty introProp = so.FindProperty("introDialogue");
        introTarget = introProp == null ? null : introProp.objectReferenceValue as Text;
        SerializedProperty tutProp = so.FindProperty("introTutorialSentence");
        tutorialText = tutProp == null ? string.Empty : tutProp.stringValue;
        if (introTarget == null)
        {
            status = "BreakfastManager 的 introDialogue 没有指向 Text 组件。";
            return;
        }

        introText = introTarget.text;
        status = "已读取 " + SceneName(scene.path) + " 文案，可直接编辑。";
    }

    private static string SceneName(string path)
    {
        return path == SceneDay2 ? "第二天" : "第三天";
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.LabelField("早餐开场文案 · 第二天 / 第三天", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("当前场景：" + (currentScene == null ? "（无）" : SceneName(currentScene)), EditorStyles.miniLabel);
        EditorGUILayout.HelpBox(
            "第一句：开场逐字打字台词，写入场景 Text 组件。\n第二句：按空格吃吐司的教学提示，写入 BreakfastManager 的 introTutorialSentence。",
            MessageType.Info);

        EditorGUILayout.Space(8);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("打开 day2 场景", GUILayout.Height(28)))
            OpenScene(SceneDay2);
        if (GUILayout.Button("打开 day3 场景", GUILayout.Height(28)))
            OpenScene(SceneDay3);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(12);
        EditorGUILayout.LabelField("开场文案（第一句）：", EditorStyles.label);
        introText = EditorGUILayout.TextArea(introText, GUILayout.MinHeight(80));

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("游戏提示（第二句）：", EditorStyles.label);
        tutorialText = EditorGUILayout.TextArea(tutorialText, GUILayout.MinHeight(80));

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField(status, EditorStyles.wordWrappedMiniLabel);

        EditorGUILayout.Space(16);
        EditorGUI.BeginDisabledGroup(introTarget == null || manager == null);
        if (GUILayout.Button("应用到场景并保存", GUILayout.Height(30)))
            Apply();
        EditorGUI.EndDisabledGroup();

        EditorGUILayout.Space(6);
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
        if (introTarget == null || manager == null)
        {
            status = "未找到目标组件，无法应用。";
            return;
        }

        Undo.RecordObject(introTarget, "修改早餐开场文案");
        introTarget.text = introText;
        EditorUtility.SetDirty(introTarget);

        Undo.RecordObject(manager, "修改早餐游戏提示");
        SerializedObject so = new SerializedObject(manager);
        SerializedProperty tutProp = so.FindProperty("introTutorialSentence");
        if (tutProp != null)
        {
            tutProp.stringValue = tutorialText;
            so.ApplyModifiedProperties();
        }

        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        status = "已应用到 " + SceneName(scene.path) + " 场景并保存。";
    }
}
