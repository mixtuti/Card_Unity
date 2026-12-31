using System;
using System.Collections.Generic;
using Game.Progression;
using UnityEngine;

namespace Game.Characters
{
    /// <summary>全ゲームで共有するキャラクター一覧・表示順・初期解放設定。</summary>
    [CreateAssetMenu(menuName = "Card Games/Characters/Catalog")]
    public sealed class CharacterCatalog : ScriptableObject
    {
        /// <summary>手動の表示順。重複IDは最初の登録を使用する。</summary>
        [Tooltip("配列の順番が表示順になります。初期組優先がONの場合は初期組のみ上に移動します。")]
        public CharacterData[] Characters;

        [Header("初期解放")]
        /// <summary>初期状態で使用できるキャラクターID。配列の順番も初期組の表示順になる。</summary>
        public string[] InitialCharacterIds = { "tianlu", "bixie", "sibu", "tuye", "hetao", "fuzai", "tubaoshu", "kingin" };
        /// <summary>初期組を先頭に出すか。OFFならCharactersの順番をそのまま使用する。</summary>
        public bool InitialCharactersFirst = true;

        [Header("開発用")]
        /// <summary>Editor・Development Buildに限り全員を選択可能にする。所有権は変更しない。</summary>
        [Tooltip("通常ビルドでは無効。ガチャ・セーブ上の所有状態には影響しません。")]
        public bool DebugUnlockAll;
        /// <summary>Editorメニューで明示的にテスト用コインを付与する量。</summary>
        [Min(1)] public int DebugCoinGrant = 2000;
        /// <summary>未解放キャラクターをCPUの候補に含める。</summary>
        public bool AllowLockedCpu = true;

        [Header("ガチャ設定")]
        public GachaSettings Gacha = new GachaSettings();

        /// <summary>初期解放対象かを判定する。</summary>
        public bool IsInitiallyUnlocked(string id) =>
            !string.IsNullOrEmpty(id) && Array.IndexOf(InitialCharacterIds ?? Array.Empty<string>(), id) >= 0;

        /// <summary>開発フラグが実際に有効かを判定する。</summary>
        public bool IsDebugUnlockActive
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return DebugUnlockAll;
#else
                return false;
#endif
            }
        }

        /// <summary>登録順を基に初期組を優先した、一意のキャラクター一覧を返す。</summary>
        /// <returns>アセットを変更しない新しい一覧</returns>
        public List<CharacterData> GetOrderedCharacters()
        {
            var result = new List<CharacterData>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var source = Characters ?? Array.Empty<CharacterData>();
            if (InitialCharactersFirst)
                foreach (string id in InitialCharacterIds ?? Array.Empty<string>())
                    foreach (var character in source)
                        if (character != null && !string.IsNullOrWhiteSpace(id) &&
                            character.CharacterId == id && ids.Add(id))
                            result.Add(character);
            foreach (var character in source)
                if (character != null && !string.IsNullOrWhiteSpace(character.CharacterId) && ids.Add(character.CharacterId))
                    result.Add(character);
            return result;
        }
    }
}
