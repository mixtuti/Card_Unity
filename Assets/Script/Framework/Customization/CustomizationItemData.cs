using UnityEngine;
using TMPro;
using Framework.Abilities.UI;
namespace Framework.Customization
{
    public enum CustomizationCategory { Costume, Bgm, Title, Stamp }
    public enum CustomizationRarity { Normal, Rare, Epic, Legendary }
    /// <summary>固定IDで管理する追加カスタマイズ素材。IDは公開後に変更しない。</summary>
    [CreateAssetMenu(menuName="Card Games/Customization/Item")]
    public sealed class CustomizationItemData : ScriptableObject
    {
        public string Id, DisplayName, Theme;
        [TextArea] public string Description, AcquisitionHint;
        public CustomizationCategory Category;
        public CustomizationRarity Rarity;
        public bool InitiallyOwned, GachaEligible, TicketEligible;
        /// <summary>レアリティ既定値ではなく個別の抽選重みを使う。</summary>
        public bool OverrideGachaWeight;
        [Min(0)] public int GachaWeight = 100;
        public Sprite Preview;
        [Header("衣装")] public CharacterAppearanceData Appearance;
        /// <summary>黒化専用画像がない場合に、通常衣装へ暗い色を乗算する。旧衣装は従来の黒化画像を維持。</summary>
        public bool TintCostumeWhenBlackened;
        /// <summary>金角・银角の専用衣装アイコン。未設定時は衣装の通常画像。</summary>
        public Sprite GoldTwinIcon, SilverTwinIcon;
        [Header("BGM")] public string SoundId;
        [Header("称号")]
        /// <summary>キャラクター別の称号一覧で使う関連ID。装備可能キャラクターは制限しない。</summary>
        public string RelatedCharacterId;
        public Color TitleColor = Color.white;
        /// <summary>色の代わりに左右のグラデーションを使用する。</summary>
        public bool UseTitleGradient;
        public Gradient TitleGradient;
        public Sprite TitleFrame, TitleDecoration;
        [Tooltip("称号の両側に表示する代替記号。空欄なら装飾なし。")]
        public string TitleSymbol;
        [Tooltip("絵文字用TMP Sprite Asset。未指定時は代替記号を使用。")]
        public TMP_SpriteAsset TitleSymbolAtlas;
        [Min(0)] public int TitleSymbolIndex;
        [Tooltip("未取得時は一覧に表示しない。")]
        public bool HideTitleUntilOwned;
        [Header("スタンプ")] public Sprite StampImage;
        public string StampText;
    }
}
