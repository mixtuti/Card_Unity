using Game.Characters;
using Framework.Customization;
using Game.Cards.Design;
using Game.Table.Design;
using UnityEngine;

namespace Game.Progression
{
    public enum PrizeKind { Empty, Character, Face, Back, Board, Costume, Bgm, Title, Stamp }

    /// <summary>実アセットの固定IDを使った抽選・装備用の報酬候補。</summary>
    public sealed class GachaPrize
    {
        public PrizeKind Kind;
        public string Id;
        public string Name;
        public Sprite Preview;
        public Color Color;
        public CharacterData Character;
        public CardFaceDesign Face;
        public CardBackDesign Back;
        public BoardDesign Board;
        /// <summary>追加収集品の実アセット。旧デザイン・キャラクターはnull。</summary>
        public CustomizationItemData Customization;
        /// <summary>外観グループ内部での相対重み。</summary>
        public int Weight = 100;
        /// <summary>カテゴリを含む一意の保存ID。</summary>
        public string Key => Kind + ":" + Id;
    }

    /// <summary>実際の排出候補と一回あたりの確率（0〜1）。</summary>
    public sealed class GachaPoolEntry
    {
        public GachaPrize Prize { get; }
        public double Chance { get; }
        public GachaPoolEntry(GachaPrize prize, double chance) { Prize = prize; Chance = chance; }
    }

    /// <summary>1回の抽選結果。重複も空振りも救済対象。</summary>
    public sealed class GachaDrawResult
    {
        public GachaPrize Prize;
        public bool IsNew;
        public long TicketsGranted;
    }
}
