using UnityEngine;

namespace Framework.Abilities.UI
{
    /// <summary>ゲーム側から渡す表示専用データ。画像はキャラクター選択等の既存Spriteを使用する。</summary>
    public sealed class AbilityCutinRequest
    {
        /// <summary>確定済みの発動内容。</summary>
        public AbilityActivation Activation { get; }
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

        /// <summary>共通カットインの表示データを生成する。</summary>
        public AbilityCutinRequest(AbilityActivation activation, string actorName, Sprite actorSprite,
            string partnerName = "", Sprite partnerSprite = null, string actorId = "", string partnerId = "")
        {
            Activation = activation;
            ActorName = actorName;
            ActorSprite = actorSprite;
            PartnerName = partnerName;
            PartnerSprite = partnerSprite;
            ActorId = actorId;
            PartnerId = partnerId;
        }
    }
}
