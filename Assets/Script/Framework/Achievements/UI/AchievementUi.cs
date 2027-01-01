using Framework.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Framework.Achievements.UI
{
    /// <summary>実績画面と通知に共通する最小限のuGUI生成処理。</summary>
    internal static class AchievementUi
    {
        internal static Color Background => Theme != null ? Theme.Background : new Color32(28,50,40,255);
        internal static Color Panel => Theme != null ? Theme.Panel : new Color32(48,75,60,255);
        internal static Color Gold => Theme != null ? Theme.Primary : new Color32(216,183,117,255);
        internal static Color Text => Theme != null ? Theme.Text : new Color32(243,221,176,255);
        internal static UIThemeSettings Theme => AchievementService.Catalog.Theme;
        internal static TMP_FontAsset Font => AchievementService.Catalog.Font != null ? AchievementService.Catalog.Font :
            Theme != null && Theme.DefaultFont != null ? Theme.DefaultFont : TMP_Settings.defaultFontAsset;

        /// <summary>指定アンカーと余白で子RectTransformを生成。</summary>
        internal static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max, Vector2 lo, Vector2 hi)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = min; r.anchorMax = max; r.offsetMin = lo; r.offsetMax = hi;
            return r;
        }

        internal static RectTransform Fill(Transform parent, string name) =>
            Rect(parent, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        /// <summary>文字とアイコンではレイキャストを遮らない。</summary>
        internal static Image Image(RectTransform rect, Color color, bool raycast = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color; image.raycastTarget = raycast;
            return image;
        }

        internal static TMP_Text Label(RectTransform rect, string value, float size, TMP_FontAsset font,
            Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.text = value; label.fontSize = size; label.color = color;
            label.alignment = alignment; label.raycastTarget = false; label.richText = false;
            label.enableAutoSizing = true; label.fontSizeMin = Mathf.Min(size, 15); label.fontSizeMax = size;
            return label;
        }

        /// <summary>任意のスプライトを縦横比を維持して表示する。未設定時は文字バッジを表示。</summary>
        internal static Color RarityColor(AchievementRarity rarity)
        {
            switch (rarity)
            {
                case AchievementRarity.Silver: return new Color32(166,182,199,255);
                case AchievementRarity.Gold: return new Color32(217,182,76,255);
                case AchievementRarity.Platinum: return new Color32(131,201,207,255);
                case AchievementRarity.Legend: return new Color32(177,139,223,255);
                default: return new Color32(185,130,86,255);
            }
        }

        internal static void Badge(RectTransform rect, AchievementDefinition definition, bool unlocked, TMP_FontAsset font, bool hidden = false)
        {
            Image(rect, unlocked ? RarityColor(definition.Rarity) : new Color32(87,103,94,255));
            var inner = Rect(rect, "Icon", Vector2.zero, Vector2.one, new Vector2(5,5), new Vector2(-5,-5));
            if (!hidden && definition.Icon != null)
            {
                var i = Image(inner, Color.white); i.sprite = definition.Icon; i.preserveAspect = true;
            }
            else Label(inner, hidden ? "?" : unlocked ? "達成" : "未", 24, font, Background, TextAlignmentOptions.Center);
        }
    }
}
