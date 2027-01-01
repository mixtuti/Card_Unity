using System;
using System.Collections;
using System.Linq;
using DG.Tweening;
using Framework.Abilities;
using Framework.Abilities.UI;
using Game.Cards.UI;
using Game.Statistics;
using UnityEngine;

namespace Game.Daifugo
{
    public sealed partial class DaifugoGameController
    {
        [Header("階級交換・都落ち")]
        [SerializeField, Min(0f)] private float rankExchangeSeconds = .28f;
        [SerializeField, Min(0f)] private float rankFallHoldSeconds = .9f;
        [Header("自動発動能力（試験）")]
        [SerializeField] private DaifugoAbilityRule[] abilityRules = DaifugoAbilityRule.Defaults();
        [SerializeField] private AbilityCutinPlayer cutinPlayer;
        [SerializeField, Min(0f)] private float abilityFallbackSeconds = .65f;
        [SerializeField] private bool saveAbilityStatistics = true;
        [SerializeField] private string abilityStatisticsFile = AbilityStatisticsStore.DefaultFilePath;
        [SerializeField] private string abilityBalanceVersion = "df-0.3.0a";
        private AbilityStatisticsStore statistics;
        private int recordedRound;

        private bool IsInteractivePhase => match != null &&
            (match.Phase == DaifugoPhase.Playing || match.Phase == DaifugoPhase.Choosing || match.Phase == DaifugoPhase.Exchanging);

        /// <summary>再戦も同じキャラクターとInspector設定から新規試合を構成。</summary>
        private void CreateMatch()
        {
            var definitions = identities.Select(c => c == null || abilityRules == null ? null :
                Array.Find(abilityRules, rule => rule != null && rule.CharacterId == c.CharacterId)).ToArray();
            match = new DaifugoMatch(settings, abilityRules: definitions);
            recordedRound = 0;
            if (settings.Abilities && saveAbilityStatistics && statistics == null)
                statistics = new AbilityStatisticsStore(abilityStatisticsFile);
            if (cutinPlayer == null)
            {
                var canvas = messageText.GetComponentInParent<Canvas>();
                if (canvas != null) cutinPlayer = canvas.rootCanvas.GetComponentInChildren<AbilityCutinPlayer>(true);
            }
        }

        private void ShowExchangePrompt()
        {
            messageText.text = match.Phase == DaifugoPhase.Exchanging ?
                Name(match.ExchangeHigh) + " ↔ " + Name(match.ExchangeLow) + "：階級交換 " + match.ExchangeCount + "枚" +
                (match.ExchangeHigh == 0 ? " を選択" : match.ExchangeLow == 0 ? "（強い札を自動供出）" : "") :
                Name(match.Turn) + " から開始";
        }

        /// <summary>両方向にカードを移動。CPUの交換内容は伏せ札のままにする。</summary>
        private IEnumerator ResolveRankExchange(int actor, int[] ids)
        {
            if (!match.CanExchange(actor, ids)) yield break;
            int low = match.ExchangeLow;
            int[] tribute = match.TributeIds();
            busy = true; selected.Clear(); UpdateButtons();
            messageText.text = Name(actor) + " ↔ " + Name(low) + "：交換中";
            AnimateOutgoing(actor, low, ids);
            AnimateOutgoing(low, actor, tribute);
            Sound(playSound, selectSound);
            if (rankExchangeSeconds > 0) yield return new WaitForSecondsRealtime(rankExchangeSeconds);
            if (!match.ExchangeCards(actor, ids)) { FinishAnimation(); yield break; }
            DrawHands();
            AnimateIncoming(actor, low, tribute);
            AnimateIncoming(low, actor, ids);
            Sound(dealSound, selectSound);
            if (rankExchangeSeconds > 0) yield return new WaitForSecondsRealtime(rankExchangeSeconds);
            yield return PresentAbilityNotices();
            ShowExchangePrompt();
            FinishAnimation();
        }

        private void AnimateOutgoing(int from, int to, int[] ids)
        {
            CardHandView hand = from == 0 ? humanHand : seats[from].Preview;
            if (hand == null) return;
            Vector3 position = seats[to].transform.position;
            for (int i = 0; i < hand.Count; i++)
                if (from == 0 ? ids.Contains(hand.GetCardView(i).Card.Id) : i < ids.Length)
                    hand.SlideExchangeOut(i, position, rankExchangeSeconds, Ease.InCubic);
        }

        private void AnimateIncoming(int to, int from, int[] ids)
        {
            CardHandView hand = to == 0 ? humanHand : seats[to].Preview;
            if (hand == null) return;
            Vector3 position = seats[from].transform.position;
            for (int i = 0; i < hand.Count; i++)
                if (to == 0 ? ids.Contains(hand.GetCardView(i).Card.Id) : i < ids.Length)
                    hand.SlideDealCard(i, position, rankExchangeSeconds, Ease.OutCubic);
        }

        /// <summary>既存の共通カットインを使用し、未設定時もメッセージで効果を確認可能。</summary>
        private IEnumerator PresentAbilityNotices()
        {
            while (match.Activations.TryTake(out AbilityActivation notice))
            {
                int seat = notice.ActorSeat;
                var identity = identities[seat];
                var style = identity != null ? identity.Appearance : null;
                if (cutinPlayer != null && cutinPlayer.CanPlay)
                {
                    cutinPlayer.Enqueue(new AbilityCutinRequest(notice, Name(seat), style != null ? style.NormalIcon : null,
                        actorId: identity != null ? identity.CharacterId : "", actorAppearance: style));
                    while (cutinPlayer.IsPlaying) yield return null;
                }
                else
                {
                    messageText.text = Name(seat) + "：" + notice.DisplayName + " / " + notice.Detail;
                    Sound(revolutionSound, selectSound);
                    if (abilityFallbackSeconds > 0) yield return new WaitForSecondsRealtime(abilityFallbackSeconds);
                }
            }
        }

        /// <summary>局完了時に各能力を1局として保存し、複数発動の回数も正確に記録。</summary>
        private void SaveRoundAbilityStatistics()
        {
            if (statistics == null || !saveAbilityStatistics || !settings.Abilities || recordedRound == match.Round) return;
            recordedRound = match.Round;
            for (int seat = 0; seat < seats.Length; seat++)
            {
                var rule = match.AbilityRule(seat);
                if (rule == null) continue;
                int count = match.AbilityActivationCount(seat);
                int eligible = match.AbilityEligibleCount(seat), blocked = match.AbilityBlockedCount(seat);
                statistics.Record("daifugo", rule.CharacterId, "df:" + rule.Effect, seat == 0,
                    match.Seats[seat].Rank == 1, eligible > 0, blocked > 0, count > 0,
                    match.Seats[seat].BonusPoints, 0, abilityBalanceVersion,
                    activationCount: count, eligibleCount: eligible, blockedCount: blocked);
            }
            statistics.Save();
        }
    }
}
