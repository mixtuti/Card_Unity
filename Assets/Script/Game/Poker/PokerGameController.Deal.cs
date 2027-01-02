using System.Collections;
using DG.Tweening;
using Framework.Abilities;
using Framework.Abilities.UI;
using Framework.Audio;
using UnityEngine;

namespace Game.Poker
{
    public sealed partial class PokerGameController
    {
        [Header("配札演出")]
        [SerializeField] private bool animateDeal = true;
        [SerializeField, Min(0)] private float dealInterval = .045f;
        [SerializeField, Min(0)] private float dealMoveSeconds = .15f;
        [SerializeField] private Ease dealEase = Ease.OutCubic;
        [SerializeField] private RectTransform dealOrigin;
        [SerializeField] private string dealSoundId = "se.card.deal";
        [SerializeField] private string dealFallbackSoundId = "se.card.select";
        /// <summary>第2局以降の交代カットインを表示する。</summary>
        [SerializeField] private bool showTwinSwitch = true;
        /// <summary>第1局の金角開始カットインを表示する。</summary>
        [SerializeField] private bool showTwinStart = true;
        /// <summary>開始・交代カットインの静止時間（秒）。</summary>
        [SerializeField, Min(0)] private float twinCutinHoldSeconds = .55f;
        private int animatedDealRound = -1;
        private int twinSwitchRound = -1;
        private bool dealingCards;

        /// <summary>初回の金角、以降の金銀交代を表示する。能力統計や対戦ルールには影響しない。</summary>
        private void PublishTwinSwitch()
        {
            bool first = match.Round == 1;
            if (!(first ? showTwinStart : showTwinSwitch) || !enableAbilities || twinSwitchRound == match.Round) return;
            twinSwitchRound = match.Round;
            for (int i = 0; i < seats.Length; i++)
            {
                if (matchCharacterIds[i] != "kingin" || !match.Seats[i].Active) continue;
                bool gold = match.Round % 2 == 1;
                string before = gold ? "银角" : "金角";
                string after = gold ? "金角" : "银角";
                Sprite oldIcon = Framework.Customization.CustomizationAppearance.TwinIcon("kingin", !gold, gold ? silverTwinIcon : goldTwinIcon) ?? seats[i].PlayerIcon;
                Sprite newIcon = Framework.Customization.CustomizationAppearance.TwinIcon("kingin", gold, gold ? goldTwinIcon : silverTwinIcon) ?? seats[i].PlayerIcon;
                if (!showAbilityCutins || cutinPlayer == null || !cutinPlayer.CanPlay)
                {
                    PokerSe("se.ability.switch");
                    continue;
                }
                if (first)
                {
                    Color goldColor = new Color(.83f, .65f, .25f);
                    var start = new AbilityActivation(match.Round, "presentation:twinStart", "金角の番", i,
                        "金角が活動を開始！");
                    cutinPlayer.Enqueue(new AbilityCutinRequest(start, "金角", newIcon,
                        categoryOverride: "開始", highlightOverride: goldColor,
                        holdOverride: twinCutinHoldSeconds, actorColorOverride: goldColor));
                    continue;
                }
                // 第2局以降は以前の2人表示・グラデーションをそのまま使用する。
                var notice = new AbilityActivation(match.Round, "presentation:twinSwitch", "金銀交代", i,
                    after + "が活動を開始！", i);
                cutinPlayer.Enqueue(new AbilityCutinRequest(notice, before, oldIcon, after, newIcon,
                    categoryOverride: "交代", holdOverride: twinCutinHoldSeconds,
                    actorColorOverride: gold ? new Color(.65f,.76f,.86f) : new Color(.83f,.65f,.25f),
                    partnerColorOverride: gold ? new Color(.83f,.65f,.25f) : new Color(.65f,.76f,.86f)));
            }
        }

        /// <summary>配札・交換で共用する山札のワールド位置を取得する。</summary>
        private Vector3 GetDealOrigin()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null && seats.Length > 0) canvas = seats[0].GetComponentInParent<Canvas>();
            RectTransform canvasRect = canvas != null ? canvas.rootCanvas.transform as RectTransform : null;
            return dealOrigin != null ? dealOrigin.position : canvasRect != null ?
                canvasRect.TransformPoint(canvasRect.rect.center) : transform.position;
        }

        /// <summary>1枚の配札・交換入場音を再生する。未登録なら選択SEを使用する。</summary>
        private void PlayDealCardSound()
        {
            var audio = AudioManager.Instance;
            PokerSe(audio != null && audio.HasSound(dealSoundId) ? dealSoundId : dealFallbackSoundId);
        }

        /// <summary>席を巡回しながらカードを重ねて移動する。</summary>
        private IEnumerator AnimateDeal()
        {
            dealingCards = true;
            int count = 0;
            foreach (var seat in seats)
            {
                count = Mathf.Max(count, seat.HandView.Count);
                for (int i = 0; i < seat.HandView.Count; i++) seat.HandView.SetDealVisibility(i, false);
            }
            PublishTwinSwitch();
            while (cutinPlayer != null && cutinPlayer.IsPlaying) yield return null;
            Canvas.ForceUpdateCanvases();
            Vector3 origin = GetDealOrigin();
            float speed = spectatorMode ? Mathf.Max(1f, playback.Speed) : 1f;
            float duration = dealMoveSeconds / speed;
            float interval = dealInterval / speed;
            for (int card = 0; card < count; card++)
            {
                foreach (var seat in seats)
                {
                    if (card >= seat.HandView.Count) continue;
                    seat.HandView.SlideDealCard(card, origin, duration, dealEase);
                    PlayDealCardSound();
                    if (interval > 0) yield return new WaitForSecondsRealtime(interval);
                }
            }
            if (duration > 0) yield return new WaitForSecondsRealtime(duration);
            dealingCards = false;
            PublishAbilityCutins(false);
            PresentMatchReward();
        }
    }
}
