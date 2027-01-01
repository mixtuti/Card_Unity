#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Framework.Abilities;
using Game.Cards;
using Game.Daifugo;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>順位確定の公開通知を検査する。UI・保存データには変更を加えない。</summary>
    public static class DaifugoFinishPresentationChecks
    {
        [MenuItem("Tools/Card Games/Daifugo/Run Finish Presentation Checks")]
        public static void Run()
        {
            CheckExtra(CardRank.Seven);
            CheckExtra(CardRank.Ten);
            bool sawFall = false;
            for (int seed = 0; seed < 8; seed++)
            {
                var match = new DaifugoMatch(new DaifugoRules
                {
                    Rounds = 2, Fall = true, SevenGive = true, TenDiscard = true
                }, new System.Random(seed + 4500));
                for (int round = 1; round <= 2; round++)
                {
                    var seen = new HashSet<int>();
                    int step;
                    for (step = 0; step < 2000 && match.Phase != DaifugoPhase.RoundResult; step++)
                    {
                        int seat = match.Turn;
                        if (match.Phase == DaifugoPhase.Choosing)
                            Require(match.ChooseExtra(seat, DaifugoCpu.ChooseExtra(match, seat)), "CPU追加操作");
                        else
                        {
                            Require(match.Phase == DaifugoPhase.Playing, "通常手番");
                            var cards = DaifugoCpu.Choose(match, seat);
                            Require(cards.Length > 0 ? match.Play(seat, cards) : match.Pass(seat), "CPU進行");
                        }
                        while (match.FinishActivations.TryTake(out var notice))
                        {
                            var finished = match.Seats[notice.ActorSeat];
                            Require(notice.Round == round && finished.Rank > 0 &&
                                finished.CardCount == 0 && !finished.Fallen, "実際の上がりだけ通知");
                            Require(notice.AbilityId == "finish:" + finished.Rank &&
                                seen.Add(notice.ActorSeat), "順位の一致と重複なし");
                        }
                    }
                    Require(match.Phase == DaifugoPhase.RoundResult, "局終了");
                    var expected = Enumerable.Range(0, DaifugoMatch.SeatCount).Where(
                        i => match.Seats[i].CardCount == 0 && !match.Seats[i].Fallen).ToArray();
                    Require(seen.SetEquals(expected), "自動順位確定の非通知");
                    if (match.FallenSeat >= 0)
                    {
                        sawFall = true;
                        Require(!seen.Contains(match.FallenSeat), "都落ち非通知");
                    }
                    Require(match.Advance(), "次局または試合終了");
                }
            }
            Require(sawFall, "都落ちケース発生");
            Debug.Log("Daifugo Finish Presentation Checks: PASS");
        }

        private static int H(CardRank rank) => new CardData(CardSuit.Hearts, rank).Id;
        private static int C(CardRank rank) => new CardData(CardSuit.Clubs, rank).Id;

        /// <summary>追加操作で最後の1枚を手放した時だけ上がることを確認。</summary>
        private static void CheckExtra(CardRank rank)
        {
            var match = new DaifugoMatch(new DaifugoRules { SevenGive = true, TenDiscard = true },
                new System.Random(1));
            int[][] hands = { new[] { H(rank), H(CardRank.Three) }, new[] { C(CardRank.Two) },
                new[] { C(CardRank.Three) }, new[] { C(CardRank.Four) }, new[] { C(CardRank.Five) } };
            var used = new HashSet<int>();
            var field = typeof(DaifugoSeat).GetField("Cards", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int i = 0; i < hands.Length; i++)
            {
                var cards = (List<CardData>)field.GetValue(match.Seats[i]);
                cards.Clear();
                foreach (int id in hands[i])
                {
                    Require(used.Add(id), "テスト札重複なし");
                    cards.Add(CardData.FromId(id));
                }
            }
            var spent = (List<CardData>)typeof(DaifugoMatch).GetField("spent", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(match);
            spent.Clear();
            spent.AddRange(Enumerable.Range(0, 53).Where(id => !used.Contains(id)).Select(CardData.FromId));
            typeof(DaifugoMatch).GetProperty("Turn").GetSetMethod(true).Invoke(match, new object[] { 0 });
            Require(match.Play(0, new[] { H(rank) }) && match.Phase == DaifugoPhase.Choosing &&
                !match.FinishActivations.TryTake(out _), "追加操作確定前は通知しない");
            Require(match.ChooseExtra(0, new[] { H(CardRank.Three) }) && match.Seats[0].Rank == 1 &&
                match.FinishActivations.TryTake(out AbilityActivation notice) &&
                notice.ActorSeat == 0 && notice.AbilityId == "finish:1" &&
                !match.FinishActivations.TryTake(out _), "追加操作後に一度だけ上がり通知");
        }

        private static void Require(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException("Daifugo Finish Presentation Checks: FAIL / " + label);
        }
    }
}
#endif
