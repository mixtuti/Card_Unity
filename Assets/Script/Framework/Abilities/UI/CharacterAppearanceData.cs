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
        /// <summary>黒化用アイコン。未登録なら通常画像を暗く表示する。</summary>
        [Header("黒化時の外観（任意）")]
        public Sprite BlackenedIcon;
        /// <summary>黒化時の専用カットイン画像。未登録なら黒化アイコンまたは通常画像を使用する。</summary>
        public Sprite BlackenedCutinPortrait;
        /// <summary>黒化時の演出テーマ色とフレーム色。</summary>
        public Color BlackenedPrimaryColor = new Color32(45, 38, 61, 255);
        public Color BlackenedAccentColor = new Color32(191, 166, 223, 255);
        /// <summary>専用画像がない場合の通常画像への乗算色。</summary>
        public Color BlackenedFallbackTint = new Color32(120, 112, 144, 255);

        /// <summary>黒化時の既定乗算色。外観アセット未登録の場合に利用する。</summary>
        public static Color DefaultBlackenedTint => new Color32(120, 112, 144, 255);
        /// <summary>黒化時の既定テーマ色。</summary>
        public static Color DefaultBlackenedPrimary => new Color32(45, 38, 61, 255);
        /// <summary>黒化時の既定フレーム色。</summary>
        public static Color DefaultBlackenedAccent => new Color32(191, 166, 223, 255);

        /// <summary>円形画像の拡大率と中心位置（円の直径に対する割合）。</summary>
        [Header("円形アイコン設定")]
        [Min(1f)] public float IconScale = 1f;
        public Vector2 IconOffset;
    }
}
