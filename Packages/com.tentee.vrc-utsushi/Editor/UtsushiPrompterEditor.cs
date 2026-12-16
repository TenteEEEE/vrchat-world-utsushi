#if UNITY_EDITOR
using System;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using Utsushi;

namespace UtsushiEditor
{
    [CustomEditor(typeof(UtsushiPrompter))]
    public class UtsushiPrompterEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            if (UdonSharpGUI.DrawDefaultUdonSharpBehaviourHeader(target)) return;
            serializedObject.Update();
            var source = serializedObject.FindProperty("source");
            EditorGUILayout.PropertyField(source, new GUIContent("データ元（Utsushi の Source）"));
            var names = serializedObject.FindProperty("rangeNames");
            string[] ranges = UtsushiSourceEditor.GetRanges(source.objectReferenceValue as UtsushiSource);
            EditorGUILayout.LabelField("台本（公開範囲名）", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("1つだけ指定すると、その台本に固定されます（選択ボタンは出ません）。空なら公開中のすべての範囲から選べます。", MessageType.Info);
            for (int i = 0; i < names.arraySize; i++)
            {
                var item = names.GetArrayElementAtIndex(i);
                EditorGUILayout.BeginHorizontal();
                if (ranges.Length == 0) item.stringValue = EditorGUILayout.TextField(item.stringValue);
                else
                {
                    int found = Array.IndexOf(ranges, item.stringValue);
                    bool missing = found < 0 && !string.IsNullOrEmpty(item.stringValue);
                    string[] choices = new string[ranges.Length + 1 + (missing ? 1 : 0)];
                    choices[0] = "（選択してください）";
                    Array.Copy(ranges, 0, choices, 1, ranges.Length);
                    if (missing) choices[choices.Length - 1] = item.stringValue + "（シートにありません）";
                    int selected = missing ? choices.Length - 1 : found + 1;
                    selected = EditorGUILayout.Popup(selected, choices);
                    if (selected == 0) item.stringValue = "";
                    else if (!missing || selected != choices.Length - 1) item.stringValue = ranges[selected - 1];
                }
                if (GUILayout.Button("↑", GUILayout.Width(30)) && i > 0) names.MoveArrayElement(i, i - 1);
                if (GUILayout.Button("↓", GUILayout.Width(30)) && i + 1 < names.arraySize) names.MoveArrayElement(i, i + 1);
                bool remove = GUILayout.Button("削除", GUILayout.Width(48));
                EditorGUILayout.EndHorizontal();
                if (remove) { names.DeleteArrayElementAtIndex(i); break; }
                if (ranges.Length > 0 && !string.IsNullOrEmpty(item.stringValue) && Array.IndexOf(ranges, item.stringValue) < 0)
                    EditorGUILayout.HelpBox("「" + item.stringValue + "」はシートに見つかりません。シートの設定タブ A 列「名前」と同じ文字にしてください。", MessageType.Warning);
            }
            EditorGUILayout.LabelField("シーンのボードから追加", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            foreach (var board in UnityEngine.Object.FindObjectsByType<UtsushiDisplay>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                if (!board.gameObject.scene.IsValid() || string.IsNullOrEmpty(board.rangeName)) continue;
                bool exists = false;
                for (int i = 0; i < names.arraySize; i++) if (names.GetArrayElementAtIndex(i).stringValue == board.rangeName) exists = true;
                if (!exists && GUILayout.Button(new GUIContent(board.rangeName, board.gameObject.name)))
                {
                    int index = names.arraySize; names.InsertArrayElementAtIndex(index); names.GetArrayElementAtIndex(index).stringValue = board.rangeName;
                }
            }
            EditorGUILayout.EndHorizontal();
            if (GUILayout.Button("台本を追加"))
            {
                int index = names.arraySize;
                names.InsertArrayElementAtIndex(index);
                names.GetArrayElementAtIndex(index).stringValue = "";
            }
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("startInHud"), new GUIContent("初めての人の表示を HUD にする", "オフなら手持ち。ワールド内の「表示」ボタンでいつでも切り替えられます。"));
            serializedObject.ApplyModifiedProperties();
        }
    }
}
#endif
