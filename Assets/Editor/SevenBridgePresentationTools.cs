#if UNITY_EDITOR
using System;
using System.Linq;
using Framework.Abilities.UI;
using Framework.Audio;
using Game.SevenBridge;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    /// <summary>既存卓を再生成せず、共通のカットインを接続し専用音声IDを準備する。</summary>
    public static class SevenBridgePresentationTools
    {
        [MenuItem("Tools/Card Games/Seven Bridge/Apply Presentation Upgrade")]
        public static void Upgrade()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var path = FindScene("SevenBridge");
            if (path == null) { Debug.LogError("先に Seven Bridge / Setup All で卓を作成してください。"); return; }
            var previous = SceneManager.GetActiveScene();
            var target = SceneManager.GetSceneByPath(path);
            bool opened = !target.isLoaded;
            try
            {
                if (opened) target = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                if (target.isDirty) throw new InvalidOperationException("先にSevenBridgeシーンを保存してください。");
                var controller = Components<SevenBridgeGameController>(target).Single();
                var data = new SerializedObject(controller);
                var field = data.FindProperty("cutinPlayer");
                var existing = field.objectReferenceValue as AbilityCutinPlayer;
                if (!Valid(existing)) existing = Components<AbilityCutinPlayer>(target).FirstOrDefault(Valid);
                if (existing == null)
                {
                    foreach (var name in new[] { "Poker", "Daifugo", "Seven", "Blackjack" })
                    {
                        string sourcePath = FindScene(name);
                        if (sourcePath == null || sourcePath == path) continue;
                        var source = SceneManager.GetSceneByPath(sourcePath);
                        bool temp = !source.isLoaded;
                        try
                        {
                            if (temp) source = EditorSceneManager.OpenScene(sourcePath, OpenSceneMode.Additive);
                            var player = Components<AbilityCutinPlayer>(source).FirstOrDefault(Valid);
                            if (player == null) continue;
                            existing = Object.Instantiate(player, controller.transform, false);
                            existing.name = "AbilityCutin";
                            if (!Valid(existing)) { Object.DestroyImmediate(existing.gameObject); existing = null; continue; }
                            Undo.RegisterCreatedObjectUndo(existing.gameObject, "Seven Bridge Cutin");
                            break;
                        }
                        finally { if (temp && source.IsValid() && source.isLoaded) EditorSceneManager.CloseScene(source, true); }
                    }
                }
                if (existing == null)
                {
                    Debug.LogWarning("他の卓に有効なAbilityCutinPlayerがありません。上がりは枠・SEのみで再生します。");
                    return;
                }
                Undo.RecordObject(existing, "Enable Cutin");
                Undo.RecordObject(existing.gameObject, "Enable Cutin");
                existing.gameObject.SetActive(true); existing.enabled = true;
                existing.transform.SetAsLastSibling();
                field.objectReferenceValue = existing;
                // 明示的な演出アップグレード操作で能力・上がり演出を有効化する。
                data.FindProperty("showAbilityCutins").boolValue = true;
                data.FindProperty("showFinishCutin").boolValue = true;
                var hint = controller.transform.Find("Hint")?.GetComponent<TMP_Text>();
                if (hint != null && data.FindProperty("hintText").objectReferenceValue == null)
                    data.FindProperty("hintText").objectReferenceValue = hint;
                data.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(target);
                if (!EditorSceneManager.SaveScene(target)) throw new InvalidOperationException("SevenBridge保存失敗。");
                Debug.Log("Seven Bridge Presentation Upgrade: PASS / 共通カットイン接続・既存卓維持");
            }
            catch (Exception ex) { Debug.LogException(ex); }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                if (opened && target.IsValid() && target.isLoaded) EditorSceneManager.CloseScene(target, true);
            }
        }

        /// <summary>既存の音源・設定を上書きせず、セブンブリッジ専用IDの空欄だけを追加する。</summary>
        [MenuItem("Tools/Card Games/Seven Bridge/Register Sound IDs")]
        public static void RegisterSoundIds()
        {
            var catalog = Resources.Load<SoundCatalog>(SoundCatalog.ResourcePath);
            if (catalog == null) { Debug.LogWarning("Resources/Audio/SoundCatalog が見つかりません。既存のCatalogへ手動登録してください。"); return; }
            Undo.RecordObject(catalog, "Seven Bridge Sound IDs");
            if (catalog.Sounds == null) catalog.Sounds = new System.Collections.Generic.List<SoundEntry>();
            var ids = new[] { "se.bridge.deal", "se.bridge.draw", "se.bridge.meld", "se.bridge.attach",
                "se.bridge.discard", "se.bridge.finish", "se.bridge.round.draw" };
            foreach (string id in ids)
                if (catalog.Find(id, AudioBus.Se) == null)
                    catalog.Sounds.Add(new SoundEntry { Id = id, Bus = AudioBus.Se, Loop = false });
            if (catalog.Find("bgm.bridge", AudioBus.Bgm) == null)
                catalog.Sounds.Add(new SoundEntry { Id = "bgm.bridge", Bus = AudioBus.Bgm, Loop = true });
            EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets();
            Selection.activeObject = catalog;
            Debug.Log("Seven Bridge Sound IDs: PASS / Clipsに任意の音源を設定してください。");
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
