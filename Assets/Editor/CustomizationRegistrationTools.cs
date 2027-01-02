using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Abilities.UI;
using Framework.Audio;
using Framework.Customization;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>素材登録の共通Editor処理。既存アセットや装備データを上書きしない。</summary>
    public static class CustomizationRegistrationTools
    {
        private const string Menu = "Tools/Card Games/Customization Setup/";
        private const string CatalogPath = "Assets/Resources/Customization/CustomizationCatalog.asset";
        private const string ItemFolder = "Assets/Data/Customization/Items";

        [MenuItem(Menu + "1. Create or Select Catalog")]
        private static void SelectCatalog()
        {
            var catalog = GetOrCreateCatalog();
            Selection.activeObject = catalog;
            EditorGUIUtility.PingObject(catalog);
        }

        /// <summary>選択した衣装の外観設定から登録項目を作成する。</summary>
        [MenuItem(Menu + "2. Register Selected Costume Appearances")]
        private static void RegisterCostumes()
        {
            var appearances = Selection.objects.OfType<CharacterAppearanceData>().ToArray();
            if (appearances.Length == 0) { Debug.LogWarning("衣装用のCharacterAppearanceDataをProjectで選択してください。"); return; }
            var entries = new List<CustomizationItemData>();
            foreach (var appearance in appearances)
            {
                if (string.IsNullOrWhiteSpace(appearance.CharacterId) || appearance.NormalIcon == null)
                { Debug.LogWarning("CharacterIdまたはNormalIconが未設定です: " + appearance.name, appearance); continue; }
                string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(appearance));
                if (string.IsNullOrEmpty(guid)) continue;
                string id = "costume." + guid;
                entries.Add(CreateItem(id, item => {
                    item.Category = CustomizationCategory.Costume;
                    item.DisplayName = appearance.name;
                    item.Appearance = appearance;
                    item.Preview = appearance.NormalIcon;
                }));
            }
            Register(GetOrCreateCatalog(), entries);
        }

        /// <summary>SoundCatalogの有効なBGMを装備候補に追加する。既存の音源IDをそのまま参照する。</summary>
        [MenuItem(Menu + "3. Register BGM from Sound Catalog")]
        private static void RegisterBgm()
        {
            var sounds = Selection.activeObject as SoundCatalog;
            if (sounds == null) sounds = Resources.Load<SoundCatalog>(SoundCatalog.ResourcePath);
            if (sounds == null || sounds.Sounds == null) { Debug.LogWarning("SoundCatalogを選択してください。"); return; }
            var entries = new List<CustomizationItemData>();
            foreach (var sound in sounds.Sounds.Where(s => s != null && s.Bus == AudioBus.Bgm && !string.IsNullOrWhiteSpace(s.Id) && s.Clips != null && s.Clips.Any(c => c != null)))
            {
                if (sounds.Sounds.Count(s => s != null && s.Bus == AudioBus.Bgm && s.Id == sound.Id) != 1)
                { Debug.LogWarning("重複BGM ID: " + sound.Id); continue; }
                string id = "music." + sound.Id;
                entries.Add(CreateItem(id, item => {
                    item.Category = CustomizationCategory.Bgm;
                    item.DisplayName = sound.Id;
                    item.SoundId = sound.Id;
                }));
            }
            Register(GetOrCreateCatalog(), entries);
        }

        /// <summary>動作確認用の称号・文字スタンプ。画像素材は後から設定可能。</summary>
        [MenuItem(Menu + "4. Create Starter Titles and Stamps")]
        private static void CreateStarter()
        {
            var items = new[] {
                CreateItem("title.starter", i => { i.Category = CustomizationCategory.Title; i.DisplayName = "鹿人店の新人"; i.InitiallyOwned = true; i.TitleColor = new Color32(220,190,124,255); }),
                CreateItem("title.snack_friend", i => { i.Category = CustomizationCategory.Title; i.DisplayName = "おやつ仲間"; i.InitiallyOwned = true; }),
                CreateItem("stamp.hello", i => { i.Category = CustomizationCategory.Stamp; i.DisplayName = "よろしく！"; i.StampText = i.DisplayName; i.InitiallyOwned = true; }),
                CreateItem("stamp.thanks", i => { i.Category = CustomizationCategory.Stamp; i.DisplayName = "ありがとう！"; i.StampText = i.DisplayName; i.InitiallyOwned = true; })
            };
            Register(GetOrCreateCatalog(), items);
        }

        [MenuItem(Menu + "5. Register Selected Item Assets")]
        private static void RegisterSelected()
        {
            Register(GetOrCreateCatalog(), Selection.objects.OfType<CustomizationItemData>());
        }

        [MenuItem(Menu + "6. Validate Catalog")]
        private static void ValidateCatalog()
        {
            var catalog = Resources.Load<CustomizationCatalog>(CustomizationCatalog.ResourcePath);
            if (catalog == null) { Debug.LogError("CustomizationCatalogが未作成です。"); return; }
            var sounds = Resources.Load<SoundCatalog>(SoundCatalog.ResourcePath);
            int errors = 0;
            foreach (var item in catalog.Items ?? Array.Empty<CustomizationItemData>())
            {
                string issue = null;
                if (item == null) issue = "空の項目";
                else if (string.IsNullOrWhiteSpace(item.Id) || catalog.Find(item.Id) != item) issue = "空または重複ID";
                else if (string.IsNullOrWhiteSpace(item.DisplayName)) issue = "DisplayName未設定";
                else if (item.Category == CustomizationCategory.Costume && (item.Appearance == null || string.IsNullOrWhiteSpace(item.Appearance.CharacterId) || item.Appearance.NormalIcon == null)) issue = "衣装のCharacterId / NormalIcon未設定";
                else if (item.Category == CustomizationCategory.Bgm)
                {
                    var sound = sounds == null ? null : sounds.Find(item.SoundId, AudioBus.Bgm);
                    if (sound == null || sound.Clips == null || !sound.Clips.Any(c => c != null)) issue = "有効なBGM音源が未登録";
                }
                else if (item.Category == CustomizationCategory.Stamp && item.StampImage == null && string.IsNullOrWhiteSpace(item.StampText)) issue = "スタンプ画像・文字が未設定";
                if (issue != null) { errors++; Debug.LogError("Customization: " + (item == null ? "" : item.name + " / ") + issue, item); }
            }
            if (errors == 0) Debug.Log("Customization Catalog Check: PASS");
            else Debug.LogError("Customization Catalog Check: FAIL / " + errors);
        }

        /// <summary>実際のセーブを使用せず、装備データと登録条件を検査する。</summary>
        [MenuItem(Menu + "7. Test Logic (No Save)")]
        private static void TestLogic()
        {
            var costume = ScriptableObject.CreateInstance<CustomizationItemData>();
            var appearance = ScriptableObject.CreateInstance<CharacterAppearanceData>();
            var catalog = ScriptableObject.CreateInstance<CustomizationCatalog>();
            try
            {
                costume.Id="test.costume"; costume.Category=CustomizationCategory.Costume;
                costume.Appearance=appearance; appearance.CharacterId="test";
                var state=new CustomizationState();
                if(CustomizationService.IsOwned(state,costume))throw new InvalidOperationException("未解放判定");
                state.Owned.Add(costume.Id);
                if(!CustomizationService.IsOwned(state,costume)||!CustomizationService.Valid(costume,CustomizationCategory.Costume,"test")||
                    CustomizationService.Valid(costume,CustomizationCategory.Costume,"other"))throw new InvalidOperationException("衣装対象判定");
                state.EquippedKeys.Add("Costume:"+costume.Id);
                state.Slots.Add(new CustomizationSlot{Category=CustomizationCategory.Costume,Scope="test",ItemId=costume.Id});
                var restored=JsonUtility.FromJson<CustomizationState>(JsonUtility.ToJson(state));
                restored.Normalize();
                if(restored.Slots.Count!=1||restored.Slots[0].ItemId!=costume.Id||restored.EquippedKeys.Count!=1)throw new InvalidOperationException("JSON復元");
                catalog.Items=new[]{costume,costume};
                if(catalog.Find(costume.Id)!=null)throw new InvalidOperationException("重複ID");
                Debug.Log("Customization Logic Check: PASS (No Save)");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(costume);
                UnityEngine.Object.DestroyImmediate(appearance);
                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }

        private static CustomizationCatalog GetOrCreateCatalog()
        {
            var existing = Resources.Load<CustomizationCatalog>(CustomizationCatalog.ResourcePath);
            if (existing != null) return existing;
            EnsureFolder("Assets/Resources/Customization");
            var catalog = ScriptableObject.CreateInstance<CustomizationCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        /// <summary>同じ固定IDがあれば再利用し、手動調整を維持する。</summary>
        private static CustomizationItemData CreateItem(string id, Action<CustomizationItemData> initialize)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:CustomizationItemData"))
            {
                var existing = AssetDatabase.LoadAssetAtPath<CustomizationItemData>(AssetDatabase.GUIDToAssetPath(guid));
                if (existing != null && existing.Id == id) return existing;
            }
            EnsureFolder(ItemFolder);
            var item = ScriptableObject.CreateInstance<CustomizationItemData>();
            item.Id = id;
            initialize(item);
            string safe = string.Concat(id.Select(c => char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-' ? c : '_'));
            AssetDatabase.CreateAsset(item, AssetDatabase.GenerateUniqueAssetPath(ItemFolder + "/" + safe + ".asset"));
            return item;
        }

        /// <summary>明示的に選択した素材だけを追加する。空ID・重複IDを追加しない。</summary>
        private static void Register(CustomizationCatalog catalog, IEnumerable<CustomizationItemData> entries)
        {
            var items = new List<CustomizationItemData>(catalog.Items ?? Array.Empty<CustomizationItemData>());
            int added = 0;
            foreach (var item in entries)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Id)) { Debug.LogWarning("空IDの項目は登録できません。", item); continue; }
                if (items.Contains(item)) continue;
                if (items.Any(x => x != null && x.Id == item.Id)) { Debug.LogError("重複ID: " + item.Id, item); continue; }
                items.Add(item); added++;
            }
            if (added > 0)
            {
                Undo.RecordObject(catalog, "Register Customization Items");
                catalog.Items = items.ToArray();
                EditorUtility.SetDirty(catalog);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Customization: " + added + "件追加 / 計" + items.Count + "件", catalog);
            Selection.activeObject = catalog;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int pos = path.LastIndexOf('/');
            string parent = path.Substring(0, pos);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(pos + 1));
        }
    }
}
