using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.SceneManagement.Editor
{
    /// <summary>
    /// SceneFieldのシーン選択UIを描画する。
    /// </summary>
    [CustomPropertyDrawer(typeof(SceneField))]
    public sealed class SceneFieldPropertyDrawer
        : PropertyDrawer
    {
        /// <summary>
        /// Inspectorにシーン選択欄を描画する。
        /// </summary>
        /// <param name="position">描画領域</param>
        /// <param name="property">対象プロパティ</param>
        /// <param name="label">表示ラベル</param>
        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            SerializedProperty pathProperty =
                property.FindPropertyRelative("scenePath");

            List<string> paths = new List<string>();
            List<string> labels = new List<string>();

            paths.Add(string.Empty);
            labels.Add("未設定");

            // 有効なビルド対象シーンを取得する。
            foreach (EditorBuildSettingsScene scene
                     in EditorBuildSettings.scenes)
            {
                if (!scene.enabled)
                {
                    continue;
                }

                paths.Add(scene.path);
                labels.Add(scene.path);
            }

            int currentIndex =
                paths.IndexOf(pathProperty.stringValue);

            // 登録から外れたシーンも設定値を保持する。
            if (currentIndex < 0)
            {
                paths.Add(pathProperty.stringValue);
                labels.Add(
                    $"登録対象外: {pathProperty.stringValue}");

                currentIndex = paths.Count - 1;
            }

            EditorGUI.BeginProperty(
                position, label, property);

            bool previousMixedValue =
                EditorGUI.showMixedValue;

            EditorGUI.showMixedValue =
                pathProperty.hasMultipleDifferentValues;

            EditorGUI.BeginChangeCheck();

            int selectedIndex = EditorGUI.Popup(
                position,
                label.text,
                currentIndex,
                labels.ToArray());

            if (EditorGUI.EndChangeCheck())
            {
                pathProperty.stringValue =
                    paths[selectedIndex];
            }

            EditorGUI.showMixedValue =
                previousMixedValue;

            EditorGUI.EndProperty();
        }
    }
}