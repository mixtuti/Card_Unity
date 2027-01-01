using System;
using System.Collections.Generic;
using Framework.Audio;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Framework.Audio.Editor
{
    /// <summary>音源カタログと設定ボタンの初期構築を支援する。既存アセットの登録済み音源は上書きしない。</summary>
    public static class AudioFrameworkEditorTools
    {
        /// <summary>自動起動に使用するカタログの保存先。</summary>
        private const string CatalogPath = "Assets/Resources/Audio/SoundCatalog.asset";
        /// <summary>メニュー階層。</summary>
        private const string MenuRoot = "Tools/Card Games/Audio/";

        /// <summary>登録用音源カタログを作成する。更新時は不足しているIDだけを追加する。</summary>
        [MenuItem(MenuRoot + "Create or Update Sound Catalog")]
        public static void CreateCatalog()
        {
            EnsureFolder("Assets", "Resources");
            EnsureFolder("Assets/Resources", "Audio");
            var catalog = AssetDatabase.LoadAssetAtPath<SoundCatalog>(CatalogPath);
            if (catalog == null)
            {
                if (AssetDatabase.LoadMainAssetAtPath(CatalogPath) != null)
                { Debug.LogError("SoundCatalog.assetのパスに別のアセットがあります。"); return; }
                catalog = ScriptableObject.CreateInstance<SoundCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            Undo.RecordObject(catalog, "Update Sound Catalog");
            if (catalog.Sounds == null) catalog.Sounds = new List<SoundEntry>();
            if (catalog.Scenes == null) catalog.Scenes = new List<SceneMusic>();

            foreach (string id in new[] { "bgm.title", "bgm.setup", "bgm.poker", "bgm.result", "bgm.gacha" })
                AddSound(catalog, id, AudioBus.Bgm, 1, 0);
            AddSound(catalog, "se.ui.confirm", AudioBus.Se, .55f, .07f);
            AddSound(catalog, "se.ui.focus", AudioBus.Se, .45f, .10f);
            foreach (string id in new[] {
                "se.card.deal", "se.card.exchange", "se.card.select", "se.card.deselect", "se.card.sort",
                "se.poker.bet", "se.poker.raise", "se.poker.fold", "se.poker.reveal", "se.poker.showdown", "se.poker.win", "se.poker.lose",
                "se.cutin.ability", "se.cutin.bond", "se.ability.switch", "se.hand.special",
                "se.status.blackened", "se.status.reverse.numbers", "se.status.reverse.roles", "se.status.reverse.both",
                "se.result.show", "se.reward.coins", "se.reward.complete",
                "se.gacha.draw", "se.gacha.new", "se.gacha.ticket", "se.gacha.miss" })
                AddSound(catalog, id, AudioBus.Se, .85f, .08f);
            // 役の列挙値をIDに使用する。任意登録で、未登録は共通se.hand.specialへ戻る。
            foreach (string rank in new[] { "HighCard", "OnePair", "TwoPair", "ThreeOfAKind",
                "Straight", "Flush", "FullHouse", "FourOfAKind", "StraightFlush", "RoyalFlush", "FiveOfAKind" })
                AddSound(catalog, "se.hand." + rank, AudioBus.Se, 1, .08f);
            AddSound(catalog, "voice.sample", AudioBus.Voice, 1, .08f);
            AddScene(catalog, "Title", "bgm.title");
            AddScene(catalog, "MatchSetup", "bgm.setup");
            AddScene(catalog, "Poker", "bgm.poker");
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Selection.activeObject = catalog;
            EditorGUIUtility.PingObject(catalog);
            Debug.Log("Sound Catalogを作成/更新しました。Clips欄へ音源を登録してください。", catalog);
        }

        /// <summary>既存IDを編集せず、新規IDだけを追加する。</summary>
        private static void AddSound(SoundCatalog catalog, string id, AudioBus bus, float volume, float cooldown)
        {
            if (catalog.Sounds.Exists(s => s != null && s.Id == id)) return;
            catalog.Sounds.Add(new SoundEntry { Id = id, Bus = bus, Volume = volume,
                Cooldown = cooldown, Loop = bus == AudioBus.Bgm });
        }

        /// <summary>指定済みのシーン設定を維持しながら標準シーンを補う。</summary>
        private static void AddScene(SoundCatalog catalog, string scene, string id)
        {
            if (catalog.Scenes.Exists(s => s != null && (s.SceneName == scene ||
                (s.Scene != null && s.Scene.IsAssigned && System.IO.Path.GetFileNameWithoutExtension(s.Scene.ScenePath) == scene)))) return;
            catalog.Scenes.Add(new SceneMusic { SceneName = scene, SoundId = id });
        }

        /// <summary>指定フォルダがなければ生成する。</summary>
        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        /// <summary>選択中の既存uGUIボタンに設定画面を接続する。元のOnClickは変更しない。</summary>
        [MenuItem(MenuRoot + "Attach Settings to Selected Button")]
        public static void AttachSettings()
        {
            var obj = Selection.activeGameObject;
            if (obj == null || EditorUtility.IsPersistent(obj) || obj.GetComponent<Button>() == null)
            { Debug.LogWarning("Hierarchy上のSettingsボタンを選んでください。"); return; }
            if (obj.GetComponent<AudioSettingsLauncher>() == null)
                Undo.AddComponent<AudioSettingsLauncher>(obj);
            EditorSceneManager.MarkSceneDirty(obj.scene);
            Debug.Log("音量設定を接続しました。既存のシーン遷移用OnClickがある場合はInspectorから解除してください。", obj);
        }

        /// <summary>選択中のCanvasへ独立した設定ボタンを生成する。既存レイアウトを変更しない。</summary>
        [MenuItem(MenuRoot + "Create Settings Button on Canvas")]
        public static void CreateSettingsButton()
        {
            var obj = Selection.activeGameObject;
            var canvas = obj != null ? obj.GetComponentInParent<Canvas>(true) : null;
            if (canvas == null || EditorUtility.IsPersistent(canvas))
            { Debug.LogWarning("対象シーンのCanvasをHierarchyで選んでください。"); return; }
            canvas = canvas.rootCanvas;
            Transform existing = canvas.transform.Find("AudioSettingsButton");
            if (existing != null) { Selection.activeGameObject = existing.gameObject; return; }
            var root = new GameObject("AudioSettingsButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(AudioSettingsLauncher));
            Undo.RegisterCreatedObjectUndo(root, "Create Audio Settings Button");
            Undo.SetTransformParent(root.transform, canvas.transform, "Parent Audio Settings Button");
            var rect = (RectTransform)root.transform;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.one;
            rect.sizeDelta = new Vector2(220, 64);
            rect.anchoredPosition = new Vector2(-24, -24);
            var image = root.GetComponent<Image>();
            image.color = new Color32(216, 183, 117, 255);
            root.GetComponent<Button>().targetGraphic = image;
            var child = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            child.transform.SetParent(rect, false);
            var labelRect = (RectTransform)child.transform;
            labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            var label = child.GetComponent<TextMeshProUGUI>();
            var catalog = AssetDatabase.LoadAssetAtPath<SoundCatalog>(CatalogPath);
            var fallback = canvas.GetComponentInChildren<TMP_Text>(true);
            if (catalog != null && catalog.SettingsFont != null) label.font = catalog.SettingsFont;
            else if (fallback != null && fallback != label) label.font = fallback.font;
            label.text = "サウンド設定";
            label.fontSize = 26;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color32(34, 53, 44, 255);
            label.raycastTarget = false;
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            Selection.activeGameObject = root;
        }

        /// <summary>音源IDの重複・音量・参照の設定を検査する。空音源は開発中のため正常扱い。</summary>
        [MenuItem(MenuRoot + "Validate Sound Catalog")]
        public static void ValidateCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SoundCatalog>(CatalogPath);
            if (catalog == null) { Debug.LogWarning("Sound Catalogを先に作成してください。"); return; }
            var ids = new HashSet<string>();
            int errors = 0, unassigned = 0;
            foreach (var entry in catalog.Sounds ?? new List<SoundEntry>())
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Id) || !ids.Add(entry.Id))
                { errors++; Debug.LogWarning("空または重複した音源IDがあります。", catalog); continue; }
                if (entry.Clips == null || !Array.Exists(entry.Clips, clip => clip != null)) unassigned++;
            }
            foreach (var scene in catalog.Scenes ?? new List<SceneMusic>())
                if (scene != null && !string.IsNullOrEmpty(scene.SoundId) && catalog.Find(scene.SoundId, AudioBus.Bgm) == null)
                { errors++; Debug.LogWarning("シーンBGMのIDが未定義です: " + scene.SoundId, catalog); }
            Debug.Log($"[Audio] 音源ID {ids.Count} / 音源未登録 {unassigned} / 設定エラー {errors}", catalog);
        }

        /// <summary>本番ファイルと独立した一時ファイルでEasy Saveの保存と復元を検証する。</summary>
        [MenuItem(MenuRoot + "Run Easy Save Roundtrip")]
        public static void RunSaveRoundtrip()
        {
            string path = "audio-settings-test-" + Guid.NewGuid().ToString("N") + ".es3";
            try
            {
                var expected = new AudioVolumeSettings { Master = .37f, Bgm = .52f, Se = .78f, Voice = .81f, Muted = true };
                ES3.Save(AudioManager.SettingsKey, JsonUtility.ToJson(expected), path);
                var actual = JsonUtility.FromJson<AudioVolumeSettings>(ES3.Load<string>(AudioManager.SettingsKey, path));
                bool pass = actual != null && actual.Muted && Mathf.Approximately(actual.Master, expected.Master)
                    && Mathf.Approximately(actual.Bgm, expected.Bgm) && Mathf.Approximately(actual.Se, expected.Se)
                    && Mathf.Approximately(actual.Voice, expected.Voice);
                Debug.Log(pass ? "[Audio] PASS: Easy Save Roundtrip" : "[Audio] FAIL: Easy Save Roundtrip");
            }
            catch (Exception ex) { Debug.LogException(ex); }
            finally
            {
                // 一意の検証ファイルのみを削除する。本番のaudio-settings.es3には触れない。
                try { ES3.DeleteFile(path); }
                catch (Exception ex) { Debug.LogWarning("検証ファイルの削除に失敗しました: " + ex.Message); }
            }
        }

        /// <summary>音量の補正・ミュート・コピーが期待通りか確認する。セーブファイルには触れない。</summary>
        [MenuItem(MenuRoot + "Run Volume Checks")]
        public static void RunVolumeChecks()
        {
            var value = new AudioVolumeSettings { Master = .5f, Bgm = .4f, Se = 2, Voice = -1 };
            value.Normalize();
            bool passed = Mathf.Approximately(value.Gain(AudioBus.Bgm), .2f) &&
                Mathf.Approximately(value.Gain(AudioBus.Se), .5f) && value.Gain(AudioBus.Voice) == 0;
            var copy = value.Copy();
            copy.Muted = true;
            passed &= copy.Gain(AudioBus.Bgm) == 0 && !value.Muted;
            var roundtrip = JsonUtility.FromJson<AudioVolumeSettings>(JsonUtility.ToJson(copy));
            passed &= roundtrip != null && roundtrip.Muted && Mathf.Approximately(roundtrip.Master, .5f);
            Debug.Log(passed ? "[Audio] PASS: Volume / Mute / Copy / JSON" : "[Audio] FAIL: Volume / Mute / Copy / JSON");
        }
    }
}
