using TMPro;
using UnityEngine;

namespace Framework.UI
{
    /// <summary>画面間で共有するフォントと配色の設定。</summary>
    [CreateAssetMenu(menuName = "Card Games/UI Theme", fileName = "UIThemeSettings")]
    public sealed class UIThemeSettings : ScriptableObject
    {
        [Header("フォント（未設定時は既存フォント）")]
        public TMP_FontAsset DefaultFont;
        public TMP_FontAsset TitleFont;
        public TMP_FontAsset CharacterNameFont;
        public TMP_FontAsset NumberFont;
        public TMP_FontAsset ButtonFont;
        [Header("配色")]
        public Color Background = new Color32(28, 50, 40, 255);
        public Color Panel = new Color32(48, 75, 60, 255);
        public Color Primary = new Color32(216, 183, 117, 255);
        public Color Text = new Color32(243, 221, 176, 255);
        public Color ButtonText = new Color32(32, 55, 46, 255);
        public Color Selected = new Color32(242, 206, 118, 255);
        public Color Disabled = new Color32(120, 130, 122, 255);
        [Header("タイトル素材")]
        public Sprite BackgroundSprite;
        public Sprite Logo;
    }
}
