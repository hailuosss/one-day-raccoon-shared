using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 地铁开场文案编辑窗口：支持 day1 / day2 / day3。
/// 菜单：Tools > 地铁开场文案（day1 / day2 / day3）。
/// 写入 SubwayPlatformManager 的「开场文案」数组，早餐后进入地铁时逐字显示。
/// </summary>
public class SubwayIntroEditor : EditorWindow
{
    private const string SceneDay1 = "Assets/Scenes/SubwayPlatform.unity";
    private const string SceneDay2 = "Assets/Scenes/SubwayPlatform day2.unity";
    private const string SceneDay3 = "Assets/Scenes/SubwayPlatform day3.unity";

    private SerializedObject serializedManager;
    private SerializedProperty linesProperty;
    private string status = string.Empty;
    private string currentScene;
    private Vector2 scroll;

    [MenuItem("Tools/地铁开场文案（day1 / day2 / day3）")]
    private static void Open()
    {
        SubwayIntroEditor window = GetWindow<SubwayIntroEditor>();
        window.titleContent = new GUIContent("地铁开场文案");
        window.minSize = new Vector2(520, 460);
        window.Show();
    }

    private void OnEnable()
    {
        Refresh();
    }

    private void Refresh()
    {
        serializedManager = null;
        linesProperty = null;
        currentScene = null;

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != SceneDay1 && scene.path != SceneDay2 && scene.path != SceneDay3)
        {
            status = "当前打开的不是地铁场景。请打开对应场景，或点上方按钮。";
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
        linesProperty = serializedManager.FindProperty("开场文案");
        if (linesProperty == null)
        {
            status = "SubwayPlatformManager 里没找到「开场文案」字段。";
            return;
        }

        status = "已读取 " + SceneName(scene.path) + " 文案，可直接编辑。";
    }

    private static string SceneName(string path)
    {
        if (path == SceneDay1) return "第一天";
        return path == SceneDay2 ? "第二天" : "第三天";
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("地铁开场文案 · 早餐后进入地铁时显示", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("当前场景：" + (currentScene == null ? "（无）" : SceneName(currentScene)), EditorStyles.miniLabel);
        EditorGUILayout.HelpBox("每句会逐字显示，句与句之间停顿半秒。可增删句子。", MessageType.Info);

        EditorGUILayout.Space(8);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("打开 day1 场景", GUILayout.Height(28))) OpenScene(SceneDay1);
        if (GUILayout.Button("打开 day2 场景", GUILayout.Height(28))) OpenScene(SceneDay2);
        if (GUILayout.Button("打开 day3 场景", GUILayout.Height(28))) OpenScene(SceneDay3);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(12);
        if (linesProperty != null)
        {
            serializedManager.Update();
            for (int i = 0; i < linesProperty.arraySize; i++)
            {
                EditorGUILayout.LabelField("第 " + (i + 1) + " 句", EditorStyles.miniBoldLabel);
                SerializedProperty element = linesProperty.GetArrayElementAtIndex(i);
                element.stringValue = EditorGUILayout.TextArea(element.stringValue, GUILayout.MinHeight(64));
                EditorGUILayout.Space(4);
            }
            serializedManager.ApplyModifiedPropertiesWithoutUndo();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("＋ 添加一句", GUILayout.Height(26)))
            {
                linesProperty.InsertArrayElementAtIndex(linesProperty.arraySize);
                serializedManager.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorGUI.BeginDisabledGroup(linesProperty.arraySize <= 0);
            if (GUILayout.Button("－ 删除最后一句", GUILayout.Height(26)))
            {
                linesProperty.DeleteArrayElementAtIndex(linesProperty.arraySize - 1);
                serializedManager.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
        }
        else
        {
            EditorGUILayout.HelpBox(status, MessageType.Warning);
        }

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField(status, EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.Space(12);

        EditorGUI.BeginDisabledGroup(serializedManager == null || currentScene == null);
        if (GUILayout.Button("应用到场景并保存", GUILayout.Height(30)))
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
        if (serializedManager == null || linesProperty == null || currentScene == null)
        {
            status = "未找到目标组件，无法应用。";
            return;
        }

        serializedManager.ApplyModifiedProperties();
        EditorUtility.SetDirty(serializedManager.targetObject);
        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        status = "已应用到 " + SceneName(scene.path) + " 场景并保存。";
    }
}
