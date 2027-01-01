using UnityEngine;

namespace Framework.Abilities.UI
{
    /// <summary>ゲーム側から渡す表示専用データ。画像はキャラクター選択等の既存Spriteを使用する。</summary>
    public sealed class AbilityCutinRequest
    {
        /// <summary>確定済みの発動内容。</summary>
        public AbilityActivation Activation { get; }
        /// <summary>大役など、能力以外の演出に使用するカテゴリ名。</summary>
        public string CategoryOverride { get; }
        /// <summary>演出専用の強調色。</summary>
        public Color? HighlightOverride { get; }
        public Color? ActorColorOverride { get; }
        public Color? PartnerColorOverride { get; }
        /// <summary>演出専用の効果音。</summary>
        public AudioClip SoundOverride { get; }
        /// <summary>静止時間の上書き（秒）。</summary>
        public float? HoldOverride { get; }
        /// <summary>発動者の名前とアイコン。</summary>
        public string ActorName { get; }
        public Sprite ActorSprite { get; }
        /// <summary>連携相手の名前とアイコン。</summary>
        public string PartnerName { get; }
        public Sprite PartnerSprite { get; }

        /// <summary>専用カットイン画像を引くための発動者ID。</summary>
        public string ActorId { get; }
        /// <summary>連携相手のキャラクターID。</summary>
        public string PartnerId { get; }

        /// <summary>発動通知をキューへ登録したときの黒化状態。</summary>
        public bool ActorBlackened { get; }
        public bool PartnerBlackened { get; }
        /// <summary>選択画面で選ばれた外観設定（任意）。</summary>
        public CharacterAppearanceData ActorAppearance { get; }
        public CharacterAppearanceData PartnerAppearance { get; }

        /// <summary>共通カットインの表示データを生成する。</summary>
        public AbilityCutinRequest(AbilityActivation activation, string actorName, Sprite actorSprite,
            string partnerName = "", Sprite partnerSprite = null, string actorId = "", string partnerId = "",
            string categoryOverride = null, Color? highlightOverride = null, AudioClip soundOverride = null, float? holdOverride = null,
            bool actorBlackened = false, bool partnerBlackened = false,
            CharacterAppearanceData actorAppearance = null, CharacterAppearanceData partnerAppearance = null,
            Color? actorColorOverride = null, Color? partnerColorOverride = null)
        {
            Activation = activation;
            ActorName = actorName;
            ActorSprite = actorSprite;
            PartnerName = partnerName;
            PartnerSprite = partnerSprite;
            ActorId = actorId;
            PartnerId = partnerId;
            CategoryOverride = categoryOverride;
            HighlightOverride = highlightOverride;
            ActorColorOverride = actorColorOverride;
            PartnerColorOverride = partnerColorOverride;
            SoundOverride = soundOverride;
            HoldOverride = holdOverride;
            ActorBlackened = actorBlackened;
            PartnerBlackened = partnerBlackened;
            ActorAppearance = actorAppearance;
            PartnerAppearance = partnerAppearance;
        }
    }
}
