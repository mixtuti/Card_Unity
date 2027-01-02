using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Abilities.UI;
using Framework.Customization;
using Framework.Match;
using Framework.Network.Integrations.Mirror;
using Game.Characters;
using Game.Online;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>一時データだけで公開外観の検証を確認する。ネット接続・既存セーブは使用しない。</summary>
    public static class OnlineAppearanceChecks
    {
        [MenuItem("Tools/Card Games/Online/3. Test Appearance Sync (No Save)")]
        public static void Run()
        {
            var created = new List<ScriptableObject>();
            T Make<T>() where T : ScriptableObject
            {
                var item = ScriptableObject.CreateInstance<T>();
                created.Add(item);
                return item;
            }
            try
            {
                var a = Make<CharacterData>(); a.CharacterId = "test.a";
                var b = Make<CharacterData>(); b.CharacterId = "test.b";
                var chars = Make<CharacterCatalog>();
                chars.Characters = new[] { b,a };
                chars.InitialCharacterIds = new[] { a.CharacterId };
                var visual = Make<CharacterAppearanceData>(); visual.CharacterId = a.CharacterId;
                var costume = Make<CustomizationItemData>();
                costume.Id = "test.costume"; costume.Category = CustomizationCategory.Costume; costume.Appearance = visual;
                var title = Make<CustomizationItemData>(); title.Id = "test.title"; title.Category = CustomizationCategory.Title;
                var items = Make<CustomizationCatalog>(); items.Items = new[] { costume,title };
                var catalog = new OnlineAppearanceCatalog(chars,items);
                var progress = new PlayerProgress();
                Require(catalog.Selectable(progress).SequenceEqual(new[] { a }), "初期解放");
                progress.CharacterIds.Add(b.CharacterId);
                Require(catalog.Selectable(progress).SequenceEqual(new[] { a,b }), "獲得済みと初期組の順序");
                var remote = new LobbyAppearance { CharacterId = a.CharacterId, CostumeId = costume.Id, TitleId = title.Id };
                Require(catalog.Validate(remote).Same(remote), "受信した他人の衣装・称号");
                Require(catalog.FindCostume(costume.Id,a.CharacterId) == costume, "受信衣装の解決");
                var bad = catalog.Validate(new LobbyAppearance { CharacterId=b.CharacterId, CostumeId=costume.Id, TitleId=costume.Id });
                Require(bad.CostumeId == "" && bad.TitleId == "", "別キャラ衣装・カテゴリ不一致を拒否");
                Require(catalog.Validate(new LobbyAppearance { CharacterId="missing", CostumeId=costume.Id }).CharacterId == "", "未登録キャラを拒否");
                progress.Customization.Slots.Add(new CustomizationSlot { Category=CustomizationCategory.Costume, Scope=a.CharacterId, ItemId=costume.Id });
                progress.Customization.Slots.Add(new CustomizationSlot { Category=CustomizationCategory.Title, Scope="", ItemId=title.Id });
                Require(catalog.Local(a,progress).CostumeId == "" && catalog.Local(a,progress).TitleId == "", "未所有の自分の装備は非公開");
                progress.Customization.Owned.AddRange(new[] { costume.Id,title.Id });
                Require(catalog.Local(a,progress).Same(remote), "所有済みの装備を取得");
                Require(catalog.Local(b,progress).CostumeId == "" && catalog.Local(b,progress).TitleId == title.Id, "キャラ別衣装と共通称号");
                Require(new LobbyAppearance().Same(new LobbyAppearance { CharacterId="",CostumeId="",TitleId="" }), "空ID互換");
                Debug.Log("Online Appearance Check: PASS");
            }
            finally
            {
                foreach (var asset in created) UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        private static void Require(bool condition,string label)
        {
            if (!condition) throw new InvalidOperationException("Online Appearance Check: FAIL / " + label);
        }
    }
}
