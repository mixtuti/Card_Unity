using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Abilities.UI;
using Framework.Customization;
using Framework.Match;
using Framework.Network.Integrations.Mirror;
using Game.Characters;

namespace Game.Online
{
    /// <summary>オンラインで公開可能なキャラ・衣装・称号を既存のアセットに対応付ける。</summary>
    public sealed class OnlineAppearanceCatalog
    {
        private readonly CharacterCatalog characters;
        private readonly CustomizationCatalog custom;
        private readonly Dictionary<string, CharacterData> byId;
        public OnlineAppearanceCatalog(CharacterCatalog characters, CustomizationCatalog custom)
        {
            this.characters = characters;
            this.custom = custom;
            byId = (characters != null ? characters.GetOrderedCharacters() : new List<CharacterData>())
                .ToDictionary(c => c.CharacterId, StringComparer.Ordinal);
        }

        public CharacterData FindCharacter(string id)
            => !string.IsNullOrEmpty(id) && byId.TryGetValue(id,out var character) ? character : null;

        public CustomizationItemData FindTitle(string id)
        {
            var item = custom != null ? custom.Find(id) : null;
            return item != null && item.Category == CustomizationCategory.Title ? item : null;
        }

        public CustomizationItemData FindCostume(string id, string character)
        {
            var item = custom != null ? custom.Find(id) : null;
            return CustomizationService.Valid(item,CustomizationCategory.Costume,character) ? item : null;
        }

        /// <summary>ホスト側で未登録ID・不正な組み合わせを空欄へ戻す。ゲストの所有権は判定できない。</summary>
        public LobbyAppearance Validate(LobbyAppearance appearance)
        {
            var character = FindCharacter(appearance.CharacterId);
            appearance.CharacterId = character != null ? character.CharacterId : "";
            appearance.CostumeId = character != null ? FindCostume(appearance.CostumeId,appearance.CharacterId)?.Id ?? "" : "";
            appearance.TitleId = FindTitle(appearance.TitleId)?.Id ?? "";
            return appearance;
        }

        /// <summary>自分の選択候補だけは既存ES3の解放状態を使う。</summary>
        public List<CharacterData> Selectable(PlayerProgress progress)
        {
            if (characters == null) return new List<CharacterData>();
            return characters.GetOrderedCharacters().Where(c => characters.IsInitiallyUnlocked(c.CharacterId) ||
                characters.IsDebugUnlockActive || (progress != null && progress.CharacterIds.Contains(c.CharacterId))).ToList();
        }

        /// <summary>自分の現在の装備IDを送信用に取得。装備や所有のセーブは変更しない。</summary>
        public LobbyAppearance Local(CharacterData character, PlayerProgress progress)
        {
            string characterId = character != null ? character.CharacterId : "";
            var state = progress?.Customization;
            string Equipped(CustomizationCategory category,string scope)
            {
                if (state == null) return "";
                var slot = state.Slots.Find(s => s.Category == category && s.Scope == scope);
                var item = category == CustomizationCategory.Costume ? FindCostume(slot?.ItemId,scope) : FindTitle(slot?.ItemId);
                return item != null && CustomizationService.IsOwned(state,item) ? item.Id : "";
            }
            return Validate(new LobbyAppearance { CharacterId = characterId,
                CostumeId = Equipped(CustomizationCategory.Costume,characterId),
                TitleId = Equipped(CustomizationCategory.Title,"") });
        }

        /// <summary>他人の衣装は自分の装備データを参照せず、受信したIDで解決する。</summary>
        public CharacterAppearanceData ResolveAppearance(LobbyAppearance appearance)
        {
            var character = FindCharacter(appearance.CharacterId);
            if (character == null) return null;
            return CustomizationAppearance.Preview(FindCostume(appearance.CostumeId,character.CharacterId),character.Appearance);
        }
    }
}
