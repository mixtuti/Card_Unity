#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Poker;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// 外部のテストパッケージ不要で、通常ポーカーのルールを確認するEditorツール。
    /// シーンや保存データは変更しない。
    /// </summary>
    public static class PokerRuleChecks
    {
        /// <summary>役判定と乱数固定の対戦シミュレーションを実行する。</summary>
        [MenuItem("Tools/Card Games/Run Normal Poker Checks")]
        private static void Run()
        {
            try
            {
                CheckHands();
                CheckMatches();
                Debug.Log("Poker checks passed: 11 roles, kickers, Joker, invalid actions and 200 seeded matches.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        /// <summary>通常役、同役比較、不正入力、ジョーカーを確認する。</summary>
        private static void CheckHands()
        {
            // IDは0〜12がスペード、13〜25がハート、26〜38がダイヤ、39〜51がクラブ。
            Expect(PokerHandRank.HighCard, 0, 15, 32, 48, 11);
            Expect(PokerHandRank.OnePair, 0, 13, 32, 48, 11);
            Expect(PokerHandRank.TwoPair, 0, 13, 32, 45, 11);
            Expect(PokerHandRank.ThreeOfAKind, 0, 13, 26, 48, 11);
            Expect(PokerHandRank.Straight, 0, 14, 28, 42, 4);
            Expect(PokerHandRank.Flush, 0, 2, 5, 7, 11);
            Expect(PokerHandRank.FullHouse, 0, 13, 26, 48, 9);
            Expect(PokerHandRank.FourOfAKind, 0, 13, 26, 39, 11);
            Expect(PokerHandRank.StraightFlush, 0, 1, 2, 3, 4);
            Expect(PokerHandRank.RoyalFlush, 9, 10, 11, 12, 0);
            Expect(PokerHandRank.FiveOfAKind, 0, 13, 26, 39, 52);
            Expect(PokerHandRank.RoyalFlush, 9, 10, 11, 12, 52);

            PokerHandValue wheel = Value(0, 14, 28, 42, 4);
            PokerHandValue sixHigh = Value(1, 15, 29, 43, 5);
            Assert(sixHigh.CompareTo(wheel) > 0, "A-2-3-4-5は5ハイ");
            Assert(Value(0, 13, 11, 48, 32).CompareTo(Value(0, 13, 10, 48, 32)) > 0, "ワンペアのキッカー");
            Assert(Value(0, 13, 11, 48, 32).CompareTo(Value(26, 39, 24, 9, 45)) == 0, "マークによる優劣なし");
            Assert(Value(0, 13, 26, 39, 52).WildCard.Rank == CardRank.Ace, "ファイブカードの代用札");
            Assert(Value(9, 10, 11, 12, 52).WildCard.Id == 0, "ロイヤルの代用札");

            bool rejected = false;
            try { Value(0, 0, 1, 2, 3); }
            catch (ArgumentException) { rejected = true; }
            Assert(rejected, "重複カードの拒否");

            int[] discards = PokerCpu.ChooseDiscards(Cards(0, 1, 2, 3, 4));
            Assert(discards.Length == 0, "CPUは完成役を交換しない");
            discards = PokerCpu.ChooseDiscards(Cards(0, 13, 32, 48, 11));
            Assert(discards.Length == 3 && Array.IndexOf(discards, 0) < 0 && Array.IndexOf(discards, 1) < 0,
                "CPUがワンペアを保持する");
            discards = PokerCpu.ChooseDiscards(Cards(0, 2, 5, 7, 52));
            Assert(Array.IndexOf(discards, 4) < 0, "CPUがジョーカーを保持する");
        }

        /// <summary>試合の進行、重複防止、合計点、配当、脱落を複数条件で検証する。</summary>
        private static void CheckMatches()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                bool multiplier = seed % 2 == 0;
                bool raise = seed % 3 != 0;
                int initial = seed % 7 == 0 ? 1 : 20;
                PokerMatch match = new PokerMatch(initial, 8, seed % 4 != 0, raise, multiplier, new System.Random(seed));
                int total = initial * 4;
                int steps = 0;

                while (match.Phase != PokerPhase.Finished)
                {
                    Assert(++steps <= 8 * 4 + 2, "試合が有限の局数で終了する");
                    AssertUniqueCards(match);
                    Assert(TotalPoints(match) + match.Pot == total, "場を含む合計点");
                    int lastBonus = 0;

                    switch (match.Phase)
                    {
                        case PokerPhase.Bet:
                            Assert(!match.Exchange(Array.Empty<int>()) && !match.Bet(0) &&
                                !match.Bet(match.MaxBet + 1), "不正参加料・局面を拒否");
                            Assert(match.Bet(match.MaxBet), "参加料確定");
                            break;
                        case PokerPhase.Exchange:
                            CardData[] hand = match.Seats[0].CopyHand();
                            int deckBefore = match.RemainingCards;
                            Assert(!match.Exchange(new int[] { hand[0].Id, hand[0].Id }), "重複交換拒否");
                            Assert(match.RemainingCards == deckBefore, "不正操作で山札を消費しない");

                            if ((seed + match.Round) % 13 == 0)
                                Assert(match.Fold(), "交換前フォールド");
                            else
                            {
                                int[] discards = PokerCpu.ChooseDiscards(hand);
                                List<int> ids = new List<int>();
                                foreach (int index in discards) ids.Add(hand[index].Id);
                                Assert(match.Exchange(ids), "交換確定");
                                Assert(!match.Exchange(ids), "二重交換拒否");
                            }
                            if (match.Phase == PokerPhase.Result) lastBonus = match.LastBonus;
                            break;
                        case PokerPhase.Raise:
                            Assert(!match.Raise(match.MaxRaise + 1), "不正レイズ拒否");
                            if ((seed + match.Round) % 17 == 0) Assert(match.Fold(), "レイズ段階フォールド");
                            else Assert(match.Raise(seed % 2 == 0 ? match.MaxRaise : 0), "追加料確定");
                            lastBonus = match.LastBonus;
                            break;
                        case PokerPhase.Result:
                            CheckResult(match, multiplier);
                            Assert(match.Advance(), "次へ進む");
                            break;
                    }

                    total += lastBonus;
                    Assert(TotalPoints(match) + match.Pot == total, "配当後の合計点");
                    foreach (PokerSeat seat in match.Seats) Assert(seat.Points >= 0, "点数がマイナスにならない");
                }

                Assert(match.Round <= 8 && match.GetLeaders().Length >= 1, "最終順位確定");
                Assert(!match.Bet(1) && !match.Advance(), "終了後は進行しない");
            }
        }

        /// <summary>公開対象の勝敗と点数変化を再計算して検証する。</summary>
        /// <param name="match">局結果</param>
        /// <param name="multiplier">役倍率を使うか</param>
        private static void CheckResult(PokerMatch match, bool multiplier)
        {
            List<int> winnerIds = new List<int>();
            PokerHandValue best = default(PokerHandValue);
            int paid = 0;

            for (int i = 0; i < 4; i++)
            {
                PokerSeat seat = match.Seats[i];
                paid += seat.Paid;
                if (!seat.Active || seat.Folded) continue;

                PokerHandValue value = PokerHandEvaluator.Evaluate(seat.CopyHand());
                int comparison = winnerIds.Count == 0 ? 1 : value.CompareTo(best);
                if (comparison > 0)
                {
                    winnerIds.Clear();
                    best = value;
                }
                if (comparison >= 0) winnerIds.Add(i);
            }

            Assert(match.Pot == 0 && winnerIds.Count > 0, "場を精算");
            int[] quarters = { 4, 4, 5, 6, 7, 8, 9, 10, 12, 16, 20 };
            int expectedBonus = multiplier && !match.FoldWin ? paid * (quarters[(int)best.Rank] - 4) / 4 : 0;
            Assert(match.LastBonus == expectedBonus, "役倍率");
            Assert(match.LastPrize == paid + expectedBonus, "配当額");

            for (int i = 0; i < 4; i++)
            {
                PokerSeat seat = match.Seats[i];
                int index = winnerIds.IndexOf(i);
                Assert(seat.Won == (index >= 0), "勝敗");
                int award = index >= 0 ? match.LastPrize / winnerIds.Count +
                    (index < match.LastPrize % winnerIds.Count ? 1 : 0) : 0;
                Assert(seat.Points == seat.RoundStartPoints - seat.Paid + award, "均等配当と端数");
            }
        }

        /// <summary>全員の手札の実カードIDが重複していないことを確認する。</summary>
        /// <param name="match">試合状態</param>
        private static void AssertUniqueCards(PokerMatch match)
        {
            HashSet<int> ids = new HashSet<int>();
            foreach (PokerSeat seat in match.Seats)
                foreach (CardData card in seat.CopyHand())
                    Assert(card.IsValid && ids.Add(card.Id), "手札に重複・無効札なし");
        }

        /// <summary>全席の保有点を合算する。</summary>
        /// <param name="match">試合状態</param>
        /// <returns>所持点の総和</returns>
        private static int TotalPoints(PokerMatch match)
        {
            int points = 0;
            foreach (PokerSeat seat in match.Seats) points += seat.Points;
            return points;
        }

        /// <summary>ID配列をカード配列に変換する。</summary>
        /// <param name="ids">カードID</param>
        /// <returns>カード配列</returns>
        private static CardData[] Cards(params int[] ids)
        {
            return Array.ConvertAll(ids, CardData.FromId);
        }

        /// <summary>指定した手札の役を判定する。</summary>
        /// <param name="ids">カードID</param>
        /// <returns>評価結果</returns>
        private static PokerHandValue Value(params int[] ids)
        {
            return PokerHandEvaluator.Evaluate(Cards(ids));
        }

        /// <summary>期待した役が成立するか確認する。</summary>
        /// <param name="rank">期待する役</param>
        /// <param name="ids">カードID</param>
        private static void Expect(PokerHandRank rank, params int[] ids)
        {
            Assert(Value(ids).Rank == rank, "期待役: " + rank);
        }

        /// <summary>条件を満たさなければ例外を発生させる。</summary>
        /// <param name="condition">検証条件</param>
        /// <param name="message">検証内容</param>
        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Poker check failed: " + message);
        }
    }
}
#endif
