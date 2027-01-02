using Framework.Achievements;
using System;
using System.Collections;
using System.Linq;
using DG.Tweening;
using Framework.Abilities;
using Framework.Abilities.UI;
using Framework.Match;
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
        [Header("大富豪固有能力")]
        [SerializeField] private DaifugoAbilityRule[] abilityRules = DaifugoAbilityRule.Defaults();
        [Header("長期戦の能力回数補正")]
        [SerializeField] private MatchUseScaling matchUseScaling = new MatchUseScaling();
        [Header("大富豪連携能力")]
        [SerializeField] private DaifugoBondRule[] bondRules = DaifugoBondRule.Defaults();

        /// <summary>Inspectorの既存調整を保持しつつ不足した定義を補完。</summary>
        [ContextMenu("Sync Daifugo Bond Rules")]
        private void SyncBondRules()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.Undo.RecordObject(this, "Sync Daifugo Bond Rules");
#endif
            bondRules = DaifugoBondRule.MergeDefaults(bondRules);
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.EditorUtility.SetDirty(this);
                if (gameObject.scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            }
#endif
        }
        [SerializeField] private AbilityCutinPlayer cutinPlayer;
        [SerializeField, Min(0f)] private float abilityFallbackSeconds = .65f;
        [SerializeField] private bool saveAbilityStatistics = true;
        [SerializeField] private string abilityStatisticsFile = AbilityStatisticsStore.DefaultFilePath;
        [SerializeField] private string abilityBalanceVersion = "df-0.4.1";
        private AbilityStatisticsStore statistics;
        private int recordedRound;

        private bool IsInteractivePhase => match != null &&
            (match.Phase == DaifugoPhase.Playing || match.Phase == DaifugoPhase.Choosing || match.Phase == DaifugoPhase.Exchanging || match.Phase == DaifugoPhase.Reaction);

        /// <summary>再戦も同じキャラクターとInspector設定から新規試合を構成。</summary>
        private void CreateMatch()
        {
            SyncAbilityRules();
            SyncBondRules();
            if (abilityBalanceVersion == "df-0.3.0a" || abilityBalanceVersion == "df-0.3.1" || abilityBalanceVersion == "df-0.4.0") abilityBalanceVersion = "df-0.4.1";
            var definitions = identities.Select(c => c == null || abilityRules == null ? null :
                Array.Find(abilityRules, rule => rule != null && rule.CharacterId == c.CharacterId)).ToArray();
            match = new DaifugoMatch(settings, abilityRules: definitions, bondRules: bondRules,
                characterIds: identities.Select(c => c != null ? c.CharacterId : null).ToArray(),
                useScaling: matchUseScaling);
            ResetDaifugoReward();
            InitializePlayback();
            ApplyPerspectiveIdentities();
            BuildStatusInterface();
            recordedRound = 0;
            BuildAbilityInterface();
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
                (IsHumanSeat(match.ExchangeHigh) ? " を選択" : IsHumanSeat(match.ExchangeLow) ? "（強い札を自動供出）" : "") :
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
            CardHandView hand = HandView(from);
            if (hand == null) return;
            Vector3 position = SeatView(to).transform.position;
            for (int i = 0; i < hand.Count; i++)
                if (IsHandRevealed(from) ? ids.Contains(hand.GetCardView(i).Card.Id) : i < ids.Length)
                    hand.SlideExchangeOut(i, position, rankExchangeSeconds, Ease.InCubic);
        }

        private void AnimateIncoming(int to, int from, int[] ids)
        {
            CardHandView hand = HandView(to);
            if (hand == null) return;
            Vector3 position = SeatView(from).transform.position;
            for (int i = 0; i < hand.Count; i++)
                if (IsHandRevealed(to) ? ids.Contains(hand.GetCardView(i).Card.Id) : i < ids.Length)
                    hand.SlideDealCard(i, position, rankExchangeSeconds, Ease.OutCubic);
        }

        /// <summary>既存の共通カットインを使用し、未設定時もメッセージで効果を確認可能。</summary>
        [Header("ローカルルール演出")]
        [SerializeField] private bool showLocalRuleCutins = true;
        [SerializeField] private bool showRunCutin = true;
        [SerializeField, Min(0f)] private float localRuleHoldSeconds = .45f;

        private IEnumerator PresentAbilityNotices()
        {
            // 固有能力・連携（防御等）を優先し、確定したローカルルールを続けて表示する。
            while (match.Activations.TryTake(out AbilityActivation notice))
                yield return PresentNotice(notice, false);
            while (match.RuleActivations.TryTake(out AbilityActivation rule))
                if (showLocalRuleCutins && (showRunCutin || rule.AbilityId != "rule:run"))
                    yield return PresentNotice(rule, true);
        }

        private IEnumerator PresentNotice(AbilityActivation notice, bool localRule)
        {
            int seat = notice.ActorSeat;
            var identity = identities[seat];
            var style = identity != null ? identity.EquippedAppearance : null;
            if (cutinPlayer != null && cutinPlayer.CanPlay)
            {
                int partner = notice.PartnerSeat;
                var partnerIdentity = notice.IsBond ? identities[partner] : null;
                var partnerStyle = partnerIdentity != null ? partnerIdentity.EquippedAppearance : null;
                cutinPlayer.Enqueue(new AbilityCutinRequest(notice, Name(seat), style != null ? style.NormalIcon : null,
                    partnerName: notice.IsBond ? Name(partner) : "", partnerSprite: partnerStyle != null ? partnerStyle.NormalIcon : null,
                    actorId: identity != null ? identity.CharacterId : "", partnerId: partnerIdentity != null ? partnerIdentity.CharacterId : "",
                    actorAppearance: style, partnerAppearance: partnerStyle,
                    actorBlackened: match.IsDarkened(seat), partnerBlackened: notice.IsBond && match.IsDarkened(partner),
                    categoryOverride: localRule ? "ルール発動" : notice.Kind == AbilityNotificationKind.ResourceGain ? "リソース獲得" :
                        notice.Kind == AbilityNotificationKind.Recovery ? "能力回復" : null,
                    holdOverride: localRule ? (float?)localRuleHoldSeconds : null));
                while (cutinPlayer.IsPlaying) yield return null;
            }
            else
            {
                messageText.text = Name(seat) + (notice.IsBond ? " × " + Name(notice.PartnerSeat) : "") + "：" + notice.DisplayName + " / " + notice.Detail;
                Sound(revolutionSound, selectSound);
                float seconds = localRule ? localRuleHoldSeconds : abilityFallbackSeconds;
                if (seconds > 0) yield return new WaitForSecondsRealtime(seconds);
            }
        }

        /// <summary>局完了時に各能力を1局として保存し、複数発動の回数も正確に記録。</summary>
        private void SaveRoundAbilityStatistics()
        {
            if(spectatorMode&&match.Phase==DaifugoPhase.RoundResult)
                AchievementMatchFacts.RecordSpectatedRound(rewardMatchId,AchievementGame.Daifugo,match.Round,
                    match.RevolutionCounts.Any(n=>n>=2)?"twoRevolutions":null);
            if(!spectatorMode && enableCoinRewards && match.Phase==DaifugoPhase.RoundResult)
            {
                var h=match.Seats[0]; var batch=new AchievementRoundBatch(rewardMatchId,AchievementGame.Daifugo,
                    identities[0]!=null?identities[0].CharacterId:"",match.Round,match.MaxRounds,h.Rank==1);
                batch.BeforeScores=match.RoundStartScores;
                batch.Feature("lastPlace",h.Rank==DaifugoMatch.SeatCount);
                batch.Feature("anyRevolution",match.RevolutionCounts.Sum()>0);
                batch.Feature("jokerFinish",match.HumanJokerFinish&&h.Rank>0&&h.CardCount==0&&!h.Fallen);
                batch.Feature("revolutionLast",h.Rank==DaifugoMatch.SeatCount&&match.RevolutionCounts[0]>0);
                batch.Feature("returnedLast",h.Rank==DaifugoMatch.SeatCount&&match.HumanRevolutionReturned);
                batch.Feature("noPlayLoss",h.Rank!=1&&match.HumanPlayCount==0);
                batch.Feature("jokerLeftLast",h.Rank==DaifugoMatch.SeatCount&&h.Cards.Any(c=>c.IsJoker));
                if(match.HumanResourceFull)batch.Add(AchievementEvent.CharacterResourcePeak,"full");
                var currentRule=match.AbilityRule(0);
                if(currentRule!=null)batch.Add(AchievementEvent.CharacterAbilityEffect,currentRule.CharacterId,match.AbilityActivationCount(0));
                foreach(var rule in match.HumanRuleCounts)batch.FeatureCount(rule.Key,rule.Value);
                batch.Feature("twoRevolutions",match.HumanRuleCounts.TryGetValue("revolution",out int rev)&&rev>=2);
                batch.Feature("threeEights",match.HumanRuleCounts.TryGetValue("eight",out int eight)&&eight>=3);
                batch.Feature("fromBottom",h.PreviousRank==DaifugoMatch.SeatCount&&h.Rank==1);
                batch.Feature("defendCrown",h.PreviousRank==1&&h.Rank==1);
                batch.Feature("winReversed",h.Rank==1&&match.RevolutionActive);
                batch.Feature("fallen",h.Fallen);
                batch.Ability("daifugo",match.AbilityActivationCount(0),match.AbilityGained(0),match.AbilityResourceSpent(0),match.AbilityRecovered(0));
                foreach(var bond in match.BondStatus(0))batch.Bond(bond.Id,bond.Activations);
                batch.Commit();
            }
            if (statistics == null || !saveAbilityStatistics || !settings.Abilities || recordedRound == match.Round) return;
            recordedRound = match.Round;
            for (int seat = 0; seat < seats.Length; seat++)
            {
                var rule = match.AbilityRule(seat);
                if (rule != null)
                {
                    int count = match.AbilityActivationCount(seat);
                    int eligible = match.AbilityEligibleCount(seat), blocked = match.AbilityBlockedCount(seat);
                    statistics.Record("daifugo", rule.CharacterId, "df:" + rule.Effect, IsHumanSeat(seat),
                        match.Seats[seat].Rank == 1, eligible > 0, blocked > 0, count > 0,
                        match.Seats[seat].BonusPoints - match.BondPoints(seat), 0, abilityBalanceVersion,
                        resourceGained: match.AbilityGained(seat), resourceSpent: match.AbilityResourceSpent(seat),
                        recovered: match.AbilityRecovered(seat), activationCount: count, eligibleCount: eligible, blockedCount: blocked);
                }
                foreach (var bond in match.BondStatus(seat))
                    statistics.Record("daifugo", identities[seat].CharacterId, "bond:" + bond.Id, IsHumanSeat(seat),
                        match.Seats[seat].Rank == 1, bond.Eligible > 0, bond.Blocked > 0, bond.Activations > 0,
                        bond.Points, 0, abilityBalanceVersion, activationCount: bond.Activations,
                        eligibleCount: bond.Eligible, blockedCount: bond.Blocked);
            }
            statistics.Save();
        }
    }
}
