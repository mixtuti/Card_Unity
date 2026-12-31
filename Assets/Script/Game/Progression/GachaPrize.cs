using Game.Characters;
using Game.Cards.Design;
using Game.Table.Design;
using UnityEngine;

namespace Game.Progression
{
    public enum PrizeKind { Empty, Character, Face, Back, Board }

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
        /// <summary>カテゴリを含む一意の保存ID。</summary>
        public string Key => Kind + ":" + Id;
    }

    /// <summary>1回の抽選結果。重複も空振りも救済対象。</summary>
    public sealed class GachaDrawResult
    {
        public GachaPrize Prize;
        public bool IsNew;
        public long TicketsGranted;
    }
}
