using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace Framework.Customization
{
    /// <summary>ローカルプレイヤー専用の称号表示。CPU席には配置しない。</summary>
    public sealed class CustomizationTitleView : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private Image frame, decoration;
        private void OnEnable() => Refresh();
        public void Refresh()
        {
            var item = CustomizationService.Resolve(CustomizationCategory.Title);
            ApplyText(titleText,item);
            SetImage(frame, item != null ? item.TitleFrame : null);
            SetImage(decoration, item != null ? item.TitleDecoration : null);
        }
        /// <summary>称号の色とグラデーションを表示する。未装備時は空欄に戻す。</summary>
        public static void ApplyText(TMP_Text text, CustomizationItemData item)
        {
            if(text==null)return;
            text.richText = false;
            text.text = item != null ? item.DisplayName : "";
            if (item != null && item.Category == CustomizationCategory.Title)
            {
                var atlas = item.TitleSymbolAtlas;
                int index = item.TitleSymbolIndex;
                // 個別指定を優先し、未指定の場合だけ共通装飾を参照する。
                if (atlas == null && !string.IsNullOrEmpty(item.TitleSymbol))
                {
                    atlas = Resources.Load<TMP_SpriteAsset>("Customization/TitleSymbolAtlas");
                    index = atlas != null ? atlas.GetSpriteIndexFromName(GetSymbolName(item.TitleSymbol)) : -1;
                }
                if (atlas != null && index >= 0 && index < atlas.spriteCharacterTable.Count)
                {
                    text.spriteAsset = atlas;
                    text.richText = true;
                    string symbol = "<sprite index=" + index + " tint=0>";
                    text.text = symbol + " " + item.DisplayName + " " + symbol;
                }
                else if (!string.IsNullOrEmpty(item.TitleSymbol))
                {
                    // フォントに存在する記号だけを使用し、欠損文字を避ける。
                    string symbol = item.TitleSymbol;
                    bool supported = text.font != null;
                    foreach (char c in symbol)
                        if (char.IsSurrogate(c) || text.font == null || !text.font.HasCharacter(c, true, true)) supported = false;
                    if (!supported) symbol = "*";
                    text.text = symbol + " " + item.DisplayName + " " + symbol;
                }
            }
            bool gradient=item!=null&&item.UseTitleGradient&&item.TitleGradient!=null;
            text.enableVertexGradient=gradient;
            text.color=gradient?Color.white:item!=null?item.TitleColor:Color.white;
            if(gradient)
            {
                Color left=item.TitleGradient.Evaluate(0),right=item.TitleGradient.Evaluate(1);
                text.colorGradient=new VertexGradient(left,right,left,right);
            }
            CustomizationTitleMotion.Present(text, item);
        }
        /// <summary>既存の装飾記号を共通アトラスの名前へ変換する。</summary>
        public static string GetSymbolName(string symbol)
        {
            switch (symbol)
            {
                case "👑": return "crown";
                case "♛": case "♚": case "♔": case "♕": return "royal";
                case "✦": case "✧": return "sparkle";
                case "❄": return "snow";
                case "♥": case "♡": return "heart";
                case "☾": case "☽": return "moon";
                case "†": case "‡": return "cross";
                case "★": case "☆": return "star";
                case "◆": case "◇": case "♦": case "♢": return "diamond";
                case "♠": case "♤": return "spade";
                case "♣": case "♧": return "club";
                case "🐾": return "paw";
                default: return "";
            }
        }
        private static void SetImage(Image image, Sprite sprite) { if (image == null) return; image.sprite = sprite; image.enabled = sprite != null; }
    }
}
