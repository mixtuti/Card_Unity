using UnityEngine;

namespace Framework.Customization
{
    /// <summary>全ゲーム共通のスタンプ演出と配置の設定。未作成時は既定値を使用する。</summary>
    [CreateAssetMenu(menuName="Card Games/Customization/Match Stamp Settings")]
    public sealed class MatchStampSettings : ScriptableObject
    {
        public const string ResourcePath = "Customization/MatchStampSettings";
        [Min(.1f)] public float DisplaySeconds = 1.8f;
        [Min(.1f)] public float CooldownSeconds = 2.5f;
        [Min(0)] public float EnterSeconds = .18f;
        public string SendSoundId = "se.stamp.send";
        public Rect CommonLauncher = new Rect(.60f,.94f,.12f,.05f);
        public Rect PokerLauncher = new Rect(.045f,.025f,.13f,.06f);
        public Rect SnackLauncher = new Rect(.82f,.925f,.15f,.055f);
        public Color PanelColor = new Color32(32,55,46,250);
        public Color ButtonColor = new Color32(63,89,73,255);
        public Color TextColor = new Color32(248,231,191,255);
        public Color AccentColor = new Color32(220,190,124,255);
    }
}
