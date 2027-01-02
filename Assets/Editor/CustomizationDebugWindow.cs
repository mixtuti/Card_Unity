using System.Collections.Generic;
using Framework.Customization;
using Framework.Match;
using Framework.Audio;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Game.Characters;
using Game.Progression;
public sealed class CustomizationDebugWindow : EditorWindow
{
    private Vector2 scroll;
    private string scope = "match", message = "";
    private CharacterCatalog characters;
    [MenuItem("Tools/Card Games/Customization")]
    private static void Open() => GetWindow<CustomizationDebugWindow>("Customization");
    private void OnGUI()
    {
        var catalog = CustomizationService.Catalog;
        EditorGUILayout.ObjectField("Catalog", catalog, typeof(CustomizationCatalog), false);
        if (catalog == null) { EditorGUILayout.HelpBox("Resources/Customization/CustomizationCatalog が必要です。", MessageType.Warning); return; }
        scope = EditorGUILayout.TextField("BGM用途ID", scope);
        characters = (CharacterCatalog)EditorGUILayout.ObjectField("既存デザイン用カタログ", characters, typeof(CharacterCatalog), false);
        EditorGUILayout.HelpBox("保存を変更する操作はPlay Modeのみ。衣装・カードは次の対戦開始時に確認してください。", MessageType.Info);
        EditorGUILayout.LabelField(message);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        var ids = new HashSet<string>();
        foreach (var item in catalog.Items ?? new CustomizationItemData[0])
        {
            if (item == null) { EditorGUILayout.LabelField("空の登録"); continue; }
            bool valid = !string.IsNullOrWhiteSpace(item.Id) && ids.Add(item.Id) && catalog.Find(item.Id) == item;
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.ObjectField(item, typeof(CustomizationItemData), false);
            if (!valid) EditorGUILayout.HelpBox("空または重複ID", MessageType.Error);
            if (item.Category == CustomizationCategory.Costume && (item.Appearance == null || string.IsNullOrWhiteSpace(item.Appearance.CharacterId))) EditorGUILayout.HelpBox("衣装外観またはキャラIDが未設定", MessageType.Warning);
            if (item.Category == CustomizationCategory.Bgm && string.IsNullOrWhiteSpace(item.SoundId)) EditorGUILayout.HelpBox("SoundId未設定", MessageType.Warning);
            if (item.Category == CustomizationCategory.Stamp && item.StampImage == null && string.IsNullOrWhiteSpace(item.StampText)) EditorGUILayout.HelpBox("スタンプ画像未設定", MessageType.Warning);
            using (new EditorGUI.DisabledScope(!Application.isPlaying || !valid))
            {
                if (GUILayout.Button("解放")) Run(() => CustomizationService.TryGrant(item.Id));
                if (item.Category == CustomizationCategory.Stamp)
                {
                    if (GUILayout.Button("スタンプ装備 / 解除")) Run(() => { var list = CoinWallet.ReadProgress().Customization.Stamps; if (!list.Remove(item.Id)) list.Add(item.Id); return CustomizationService.TrySetStamps(list); });
                }
                else
                {
                    string slot = item.Category == CustomizationCategory.Costume ? (item.Appearance != null ? item.Appearance.CharacterId : "") : item.Category == CustomizationCategory.Bgm ? scope : "";
                    if (GUILayout.Button("装備")) Run(() => CustomizationService.TryEquip(item.Category, slot, item.Id));
                    if (GUILayout.Button("既定に戻す")) Run(() => CustomizationService.TryEquip(item.Category, slot, ""));
                }
            }
            EditorGUILayout.EndVertical();
        }
        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            if (GUILayout.Button("現在シーンのBGMを再適用") && AudioManager.Instance != null) AudioManager.Instance.PlaySceneMusic(SceneManager.GetActiveScene());
            if (GUILayout.Button("称号表示を更新")) foreach (var view in FindObjectsOfType<CustomizationTitleView>()) view.Refresh();
            if (characters != null)
            {
                foreach (var prize in GachaService.GetPrizes(characters))
                    if (prize.Kind == PrizeKind.Face || prize.Kind == PrizeKind.Back || prize.Kind == PrizeKind.Board)
                        if (GUILayout.Button("既存デザイン装備: " + prize.Id)) Run(() => GachaService.TryEquip(characters, prize.Kind, prize.Id));
                foreach (var kind in new[] { PrizeKind.Face, PrizeKind.Back, PrizeKind.Board })
                    if (GUILayout.Button(kind + " を既定に戻す")) Run(() => GachaService.TryEquip(characters, kind, ""));
            }
        }
        EditorGUILayout.EndScrollView();
    }
    private void Run(System.Func<bool> action) { try { message = action() ? "保存成功" : "変更なし / 条件不成立"; } catch (System.Exception e) { message = e.Message; } }
}
