#if UNITY_EDITOR
using System;
using System.Linq;
using Framework.Abilities.UI;
using Framework.Audio;
using Game.Snack;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    /// <summary>既存卓を再生成せず、共通のカットインを接続し専用音声IDを準備する。</summary>
    public static class SnackAbilityTools
    {
        [MenuItem("Tools/Card Games/Snack/Setup Abilities and Cutins")]
        public static void Upgrade()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var path = FindScene("Snack");
            if (path == null) { Debug.LogError("先に Snack / Setup All で卓を作成してください。"); return; }
            var previous = SceneManager.GetActiveScene();
            var target = SceneManager.GetSceneByPath(path);
            bool opened = !target.isLoaded;
            try
            {
                if (opened) target = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                if (target.isDirty) throw new InvalidOperationException("先にSnackシーンを保存してください。");
                var controller = Components<SnackGameController>(target).Single();
                Undo.RecordObject(controller,"Snack Ability Tuning");
                controller.InitializeAbilityTuning();
                var data = new SerializedObject(controller);
                var field = data.FindProperty("cutinPlayer");
                var existing = field.objectReferenceValue as AbilityCutinPlayer;
                if (!Valid(existing)) existing = Components<AbilityCutinPlayer>(target).FirstOrDefault(Valid);
                if (existing == null)
                {
                    foreach (var name in new[] { "Poker", "SevenBridge", "Daifugo", "Seven", "Blackjack" })
                    {
                        string sourcePath = FindScene(name);
                        if (sourcePath == null || sourcePath == path) continue;
                        var source = SceneManager.GetSceneByPath(sourcePath);
                        bool temp = !source.isLoaded;
                        try
                        {
                            if (temp) source = EditorSceneManager.OpenScene(sourcePath, OpenSceneMode.Additive);
                            foreach(var src in Components<MonoBehaviour>(source).Where(x=>x!=null))
                            {
                                var sd=new SerializedObject(src);
                                foreach(string key in new[]{"goldTwinIcon","silverTwinIcon"})
                                {
                                    var from=sd.FindProperty(key);var to=data.FindProperty(key);
                                    if(from!=null&&from.propertyType==SerializedPropertyType.ObjectReference&&from.objectReferenceValue!=null&&to.objectReferenceValue==null)
                                        to.objectReferenceValue=from.objectReferenceValue;
                                }
                            }
                            var player = Components<AbilityCutinPlayer>(source).FirstOrDefault(Valid);
                            if (player == null) continue;
                            // 卓と同じCanvas配下に配置し、動的UIより前面に描画できるようにする。
                            var canvas = controller.GetComponentInChildren<Canvas>(true);
                            existing = Object.Instantiate(player, canvas != null ? canvas.transform : controller.transform, false);
                            existing.name = "AbilityCutin";
                            if (!Valid(existing)) { Object.DestroyImmediate(existing.gameObject); existing = null; continue; }
                            Undo.RegisterCreatedObjectUndo(existing.gameObject, "Snack Cutin");
                            break;
                        }
                        finally { if (temp && source.IsValid() && source.isLoaded) EditorSceneManager.CloseScene(source, true); }
                    }
                }
                if (existing == null)
                {
                    Debug.LogWarning("他の卓に有効なAbilityCutinPlayerがありません。共通カットインの設定を確認してください。");
                    data.ApplyModifiedProperties();EditorSceneManager.MarkSceneDirty(target);EditorSceneManager.SaveScene(target);return;
                }
                Undo.RecordObject(existing, "Enable Cutin");
                Undo.RecordObject(existing.gameObject, "Enable Cutin");
                existing.gameObject.SetActive(true); existing.enabled = true;
                var targetCanvas = controller.GetComponentInChildren<Canvas>(true);
                if (targetCanvas != null && existing.transform != targetCanvas.transform && !targetCanvas.transform.IsChildOf(existing.transform))
                {
                    Undo.SetTransformParent(existing.transform, targetCanvas.transform, "Snack Cutin Canvas");
                    var rect = existing.transform as RectTransform;
                    if (rect != null)
                    {
                        Undo.RecordObject(rect, "Snack Cutin Layout");
                        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                        rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
                        rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
                    }
                }
                existing.transform.SetAsLastSibling();
                field.objectReferenceValue = existing;
                // 明示的な演出アップグレード操作で能力・上がり演出を有効化する。
                data.FindProperty("showAbilityCutins").boolValue = true;
                data.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(target);
                if (!EditorSceneManager.SaveScene(target)) throw new InvalidOperationException("Snack保存失敗。");
                Debug.Log("Snack Presentation Upgrade: PASS / 共通カットイン接続・既存卓維持");
            }
            catch (Exception ex) { Debug.LogException(ex); }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                if (opened && target.IsValid() && target.isLoaded) EditorSceneManager.CloseScene(target, true);
            }
        }

        private static bool Valid(AbilityCutinPlayer player)
        {
            if (player == null) return false;
            var data = new SerializedObject(player);
            var overlay = data.FindProperty("overlay")?.objectReferenceValue as CanvasGroup;
            var banner = data.FindProperty("banner")?.objectReferenceValue as RectTransform;
            var title = data.FindProperty("titleText")?.objectReferenceValue as TMP_Text;
            return overlay != null && overlay.gameObject != player.gameObject && overlay.transform.IsChildOf(player.transform) &&
                banner != null && banner.IsChildOf(player.transform) && title != null && title.transform.IsChildOf(player.transform);
        }
        private static string FindScene(string name)
        {
            string path = "Assets/Scenes/" + name + ".unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) return path;
            var paths = AssetDatabase.FindAssets("t:Scene " + name).Select(AssetDatabase.GUIDToAssetPath)
                .Where(x => System.IO.Path.GetFileNameWithoutExtension(x) == name).ToArray();
            return paths.Length == 1 ? paths[0] : null;
        }
        private static T[] Components<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<T>(true)).ToArray();
    }
}
#endif
