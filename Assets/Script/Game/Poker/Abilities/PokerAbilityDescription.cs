using System;
using System.Linq;
using System.Text;
using Game.Cards;

namespace Game.Poker.Abilities
{
    /// <summary>ポーカーの設定値から公開用の日本語説明を生成する。手札・非公開状態は参照しない。</summary>
    public static class PokerAbilityDescription
    {
        private static string Rank(PokerHandRank rank) => new PokerHandValue(rank, default).DisplayName;
        private static string Card(CardRank rank) => rank == CardRank.Ace ? "A" : rank == CardRank.Jack ? "J" : rank == CardRank.Queen ? "Q" : rank == CardRank.King ? "K" : ((int)rank).ToString();
        private static string Suit(CardSuit suit) => suit == CardSuit.Spades ? "♠" : suit == CardSuit.Hearts ? "♥" : suit == CardSuit.Diamonds ? "♦" : suit == CardSuit.Clubs ? "♣" : "指定マーク";
        private static string Delta(int points) => points.ToString("+0;-0;0");

        /// <summary>固有能力の条件・効果・リソース設定を説明する。</summary>
        public static string Describe(PokerAbilityRule r)
        {
            if (r == null) return "";
            var text = new StringBuilder();
            if (r.Action != PokerAbilityAction.None)
            {
                text.AppendLine("任意発動："+PokerAbilitySession.DescribeAction(r));
                switch(r.Action)
                {
                    case PokerAbilityAction.PeekDeck: case PokerAbilityAction.ReorderDeck:
                        text.AppendLine("交換前：山札上"+r.ActionAmount+"枚");break;
                    case PokerAbilityAction.ChooseDraw:
                        text.AppendLine("交換時：最後の1枚を山札候補"+r.ActionAmount+"枚から選択");
                        if(r.Minimum>0)text.AppendLine("手札に赤黒それぞれ"+r.Minimum+"枚以上が必要");break;
                    case PokerAbilityAction.AttractJoker:
                        text.AppendLine("ジョーカーOFFなら最後の1枚を山札候補"+r.ActionAmount+"枚から選択");break;
                    case PokerAbilityAction.PeekOpponentCards:
                        text.AppendLine("参加料選択時：相手の手札最大"+r.ActionAmount+"枚を確認");break;
                    case PokerAbilityAction.PeekRole:
                        text.AppendLine("参加料選択時に相手の役を確認");break;
                    case PokerAbilityAction.ExtraDraw:
                        if(r.Minimum>0)text.AppendLine("通常交換で"+r.Minimum+"枚以上を交換した後");
                        if(r.ProtectRedPair)text.AppendLine("赤いペアを維持する必要あり");break;
                    case PokerAbilityAction.DeclareRisk:
                        text.AppendLine("交換前：参加料"+r.SecondaryMinimum+"点以上で宣言可能");break;
                }
                if (r.ActionCounterCost > 0) text.AppendLine("蓄積を"+r.ActionCounterCost+"消費");
                if (r.ActionLossStreak > 0) text.AppendLine(r.ActionLossStreak+"連敗以上で使用可能");
                if (r.TargetCooldown < 0) text.AppendLine("同じ相手への再使用不可");
                else if (r.TargetCooldown > 0) text.AppendLine("同じ相手への再使用は"+r.TargetCooldown+"局休止");
            }
            if (r.Action == PokerAbilityAction.None || r.SettleAfterAction)
            {
                string condition;
                switch (r.Condition)
                {
                    case PokerAbilityCondition.Win: condition="勝利時";break;
                    case PokerAbilityCondition.Loss: condition="敗北時";break;
                    case PokerAbilityCondition.Participation: condition="参加した局";break;
                    case PokerAbilityCondition.EveryNthRound: condition=r.ConditionValue+"局ごと";break;
                    case PokerAbilityCondition.LossStreak: condition=r.ConditionValue+"連敗以上";break;
                    case PokerAbilityCondition.PointsAtMost: condition="持ち点 "+r.ConditionValue+"点以下";break;
                    case PokerAbilityCondition.Metric:
                        condition=Range(r,r.Metric,r.Minimum,r.Maximum);
                        if (r.SecondaryMetric!=PokerAbilityMetric.None) condition+=" かつ "+Range(r,r.SecondaryMetric,r.SecondaryMinimum,r.SecondaryMaximum);
                        break;
                    default: condition="設定された条件を満たした時";break;
                }
                if (r.Outcome!=PokerAbilityOutcome.Any) condition+=" / "+(r.Outcome==PokerAbilityOutcome.Win?"勝利":"敗北");
                if (r.Effects!=null&&r.Effects.Length>0)
                {
                    text.AppendLine("条件："+condition);
                    foreach(var e in r.Effects) if(e!=null) text.AppendLine(Effect(r,e));
                }
            }
            if (r.RequireSpecialHand) text.AppendLine("ツーペア、または"+Card(r.MetricRank)+"がペア・セット・連番を構成する特殊役でのみ勝利可能");
            if (r.SameRankPriority) text.AppendLine("同じ役での比較を優先");
            if (r.LimitNormalDraw&&r.NormalDrawLimit>=0) text.AppendLine("通常交換は最大"+r.NormalDrawLimit+"枚");
            if (r.CounterLimit>0)
                text.AppendLine("敗北時に蓄積 +"+r.CounterGain+"（最大"+r.CounterLimit+"）"+(r.CounterMinRole>0?" / 最低役："+Rank((PokerHandRank)r.CounterMinRole):""));
            if (r.SpendCounterOnSettlement) text.AppendLine("精算時に蓄積を消費");
            if(r.CooldownRounds>0)text.AppendLine("発動後 "+r.CooldownRounds+"局休止");
            if(r.RechargeRounds>0)text.AppendLine("使い切った後 "+r.RechargeRounds+"局休息で1回復");
            return text.ToString().TrimEnd();
        }

        private static string Range(PokerAbilityRule r, PokerAbilityMetric metric, int min, int max)
        {
            if(metric==PokerAbilityMetric.FinalRank||metric==PokerAbilityMetric.InitialRank)
                return Metric(r,metric)+" "+Rank((PokerHandRank)min)+(max<0?"以上":min==max?"":"〜"+Rank((PokerHandRank)max));
            return Metric(r,metric)+" "+(max<0?min+"以上":min==max?min.ToString():min+"〜"+max);
        }

        private static string Metric(PokerAbilityRule r, PokerAbilityMetric metric)
        {
            switch(metric)
            {
                case PokerAbilityMetric.FinalRank:return "交換後の役";
                case PokerAbilityMetric.InitialRank:return "配札時の役";
                case PokerAbilityMetric.ImprovedRank:return "役の上昇幅";
                case PokerAbilityMetric.SuitCount:return "実物"+Suit(r.MetricSuit)+"の枚数";
                case PokerAbilityMetric.RankCount:return "実物"+Card(r.MetricRank)+"の枚数";
                case PokerAbilityMetric.DistinctSuits:return "実物マークの種類数";
                case PokerAbilityMetric.ConsecutiveRanks:return "連続する数字の枚数";
                case PokerAbilityMetric.MinColorCount:return "赤黒の少ない方の枚数";
                case PokerAbilityMetric.RedPair:return "赤いペアの有無（1＝あり）";
                case PokerAbilityMetric.ExchangeCount:return "交換枚数";
                case PokerAbilityMetric.OpeningGap:return "局開始時の点差";
                case PokerAbilityMetric.OpeningLast:return "局開始時の最下位判定（1＝該当）";
                case PokerAbilityMetric.Paid:return "参加料";
                case PokerAbilityMetric.RoundParity:return "局の偶奇（0＝偶数、1＝奇数）";
                case PokerAbilityMetric.WinStreak:return "連勝数";
                case PokerAbilityMetric.LossStreak:return "連敗数";
                case PokerAbilityMetric.Counters:return "蓄積数";
                case PokerAbilityMetric.WinnerRankDifference:return "勝者との役の差";
                case PokerAbilityMetric.SpecialHand:return "特殊役（1＝成立）";
                case PokerAbilityMetric.ActionUsed:return "任意能力（1＝使用済み）";
                default:return "条件値";
            }
        }

        private static string Effect(PokerAbilityRule r, PokerAbilityEffect e)
        {
            string target=e.Target==PokerAbilityTarget.Self?"自分":e.Target==PokerAbilityTarget.HighestOther?"他の持ち点最多の相手":"他の持ち点最少の相手";
            string effect;
            switch(e.Type)
            {
                case PokerAbilityEffectType.RefundPaid:effect="支払った点の"+e.RefundPercent+"%を返還";break;
                case PokerAbilityEffectType.RefundCapped:effect="支払った点を最大"+e.MaximumPoints+"点まで返還";break;
                case PokerAbilityEffectType.SoleLastBonus:effect=Delta(e.Points)+"点（単独最下位なら"+Delta(e.SoleLastPoints)+"点）";break;
                case PokerAbilityEffectType.MetricPoints:effect=string.Join("、",(e.Thresholds??Array.Empty<PokerAbilityThreshold>()).Where(t=>t!=null).Select(t=>Metric(r,r.Metric)+" "+t.Minimum+"以上："+Delta(t.Points)+"点"));break;
                case PokerAbilityEffectType.PaidBonus:effect="参加料＋"+e.Points+"点（上限"+e.MaximumPoints+"点）";break;
                case PokerAbilityEffectType.TransferWinner:effect="勝者から最大"+Math.Max(0,e.Points)+"点（役などの条件値を差し引く）を移す";target="自分";break;
                default:effect=Delta(e.Points)+"点";break;
            }
            return target+"："+effect+(e.WinBonus!=0?" / 勝利時さらに"+Delta(e.WinBonus)+"点":"");
        }

        /// <summary>連携の発動条件を実際の設定値から説明する。</summary>
        public static string Describe(PokerBondRule r)
        {
            if(r==null)return "";
            string rank=Rank(r.RankMinimum), suit=Suit(r.Suit)+r.CardMinimum+"枚以上", draw="双方が"+r.DrawMinimum+"枚以上交換";
            string condition;
            switch(r.Condition)
            {
                case PokerBondCondition.StartModifier:return "試合開始時に使用回数+"+r.ExtraUses+"、休止期間-"+r.CooldownReduction+"局（対象能力のみ）";
                case PokerBondCondition.EitherWins:condition="どちらかが勝利";break;
                case PokerBondCondition.BothDrawEitherImproves:condition=draw+"し、片方以上の役が向上";break;
                case PokerBondCondition.BothLoseStreakOrLow:condition="双方敗北、片方以上が"+r.LossStreakMinimum+"連敗または持ち点"+r.PointsMaximum+"以下";break;
                case PokerBondCondition.FirstEligibleSecondRank:condition="第1参加者の特殊役成立、第2参加者が"+rank+"以上";break;
                case PokerBondCondition.LosingSameRoleAsWinner:condition="敗者の役が勝者と同じ";break;
                case PokerBondCondition.BothRed:condition="双方が赤札"+r.CardMinimum+"枚以上";break;
                case PokerBondCondition.BothLose:condition="双方敗北";break;
                case PokerBondCondition.FirstRankSecondEligible:condition="第1参加者が"+rank+"以上、第2参加者の特殊役成立";break;
                case PokerBondCondition.EitherWinsWithRank:condition=rank+"以上でどちらか勝利";break;
                case PokerBondCondition.BothLoseLow:condition="双方敗北、片方以上の持ち点"+r.PointsMaximum+"以下";break;
                case PokerBondCondition.BothDrawEitherWins:condition=draw+"し、どちらか勝利";break;
                case PokerBondCondition.BothMixedEitherRank:condition="双方が赤黒各"+r.CardMinimum+"枚以上、片方が"+rank+"以上";break;
                case PokerBondCondition.BothSameColor:condition="双方がそれぞれ同色札"+r.CardMinimum+"枚以上";break;
                case PokerBondCondition.BothRankEitherImproves:condition="双方"+rank+"以上、片方以上の役が向上";break;
                case PokerBondCondition.BothLoseSameRole:condition="双方敗北、敗者の役が勝者と同じ";break;
                case PokerBondCondition.EitherSuitsOtherRank:condition="片方が実物"+r.CardMinimum+"種類以上のマーク、もう片方が"+rank+"以上";break;
                case PokerBondCondition.BothDrawEitherRank:condition=draw+"し、片方が"+rank+"以上";break;
                case PokerBondCondition.BothLoseExactRank:condition="双方が"+rank+"で敗北";break;
                case PokerBondCondition.WinnerOtherLosesRank:condition="片方勝利、もう片方が"+rank+"以上で敗北";break;
                case PokerBondCondition.BothSuitEitherLoses:condition="双方が"+suit+"、少なくとも片方が敗北";break;
                case PokerBondCondition.BothSuitEitherMore:condition="双方が"+suit+"、片方は"+r.SecondCardMinimum+"枚以上";break;
                case PokerBondCondition.BothLoseEitherRank:condition="双方敗北、片方が"+rank+"以上";break;
                case PokerBondCondition.ExactlyOneWins:condition="片方だけ勝利";break;
                case PokerBondCondition.ExactlyOneWinsWithRank:condition="片方だけ"+rank+"以上で勝利";break;
                case PokerBondCondition.BothRankEitherLoses:condition="双方"+rank+"以上、少なくとも片方が敗北";break;
                case PokerBondCondition.BothSuit:condition="双方が"+suit;break;
                default:condition="指定条件成立";break;
            }
            return condition+" → 双方+"+r.Points+"点"+(r.RequireUnfolded?"（双方フォールドしていない場合）":"");
        }
    }
}
