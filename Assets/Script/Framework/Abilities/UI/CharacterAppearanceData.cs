using UnityEngine;

namespace Framework.Abilities.UI
{
    /// <summary>ゲームをまたいで利用するキャラクターの外観設定。</summary>
    [CreateAssetMenu(menuName = "Card Games/Characters/Appearance")]
    public sealed class CharacterAppearanceData : ScriptableObject
    {
        /// <summary>能力設定と一致するキャラクターID。</summary>
        public string CharacterId;
        /// <summary>帯と背景のテーマ色。</summary>
        public Color PrimaryColor = new Color(0.39f, 0.72f, 0.78f);
        /// <summary>フレームと能力名の強調色。</summary>
        public Color AccentColor = new Color(0.96f, 0.8f, 0.49f);
        /// <summary>通常・勝利・敗北用の画像（将来の画面でも利用可能）。</summary>
        public Sprite NormalIcon;
        public Sprite HappyIcon;
        public Sprite SadIcon;
        /// <summary>カットイン専用画像とSE。</summary>
        public Sprite CutinPortrait;
        public AudioClip CutinSound;
        /// <summary>円形画像の拡大率と中心位置（円の直径に対する割合）。</summary>
        [Min(1f)] public float IconScale = 1f;
        public Vector2 IconOffset;
    }
}
