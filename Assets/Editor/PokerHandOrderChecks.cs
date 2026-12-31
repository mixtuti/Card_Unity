#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Poker;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>表示順、役の比較値、実カードIDの維持を確認する。</summary>
    public static class PokerHandOrderChecks
    {
        /// <summary>Unity Editorで並び替えの確認を実行する。</summary>
        [MenuItem("Tools/Card Games/Run Poker Hand Order Checks")]
        private static void Run()
        {
            CardData[] hand = Array.ConvertAll(new int[] { 11, 15, 0, 13, 32 }, CardData.FromId);
            PokerHandValue original = PokerHandEvaluator.Evaluate(hand);
            AssertOrder(hand, PokerHandSortMode.Original, 11, 15, 0, 13, 32);
            AssertOrder(hand, PokerHandSortMode.Rank, 15, 32, 11, 0, 13);
            AssertOrder(hand, PokerHandSortMode.Suit, 11, 0, 15, 13, 32);
            AssertOrder(hand, PokerHandSortMode.RoleLeft, 0, 13, 15, 32, 11);
            AssertOrder(hand, PokerHandSortMode.RoleRight, 15, 32, 11, 0, 13);

            // ジョーカーが最適役に使われても実カードIDは変更しない。
            CardData[] wild = Array.ConvertAll(new int[] { 52, 15, 0, 13, 32 }, CardData.FromId);
            AssertOrder(wild, PokerHandSortMode.RoleLeft, 0, 13, 52, 15, 32);

            // 複数のランダム手札で、表示順を変えても評価・ID集合・入力配列が維持される。
            System.Random random = new System.Random(512);
            for (int i = 0; i < 200; i++)
            {
                CardDeck deck = new CardDeck(true, random);
                deck.Shuffle();
                CardData[] cards = deck.DrawCards(5);
                CardData[] snapshot = (CardData[])cards.Clone();
                PokerHandValue value = PokerHandEvaluator.Evaluate(cards);
                HashSet<int> ids = new HashSet<int>(Array.ConvertAll(cards, card => card.Id));
                foreach (PokerHandSortMode mode in Enum.GetValues(typeof(PokerHandSortMode)))
                {
                    CardData[] sorted = PokerHandOrder.Sort(cards, mode);
                    if (!ids.SetEquals(Array.ConvertAll(sorted, card => card.Id)) ||
                        value.CompareTo(PokerHandEvaluator.Evaluate(sorted)) != 0)
                        throw new InvalidOperationException("表示順で実手札または役が変化しました。");
                }
                for (int j = 0; j < cards.Length; j++)
                    if (cards[j].Id != snapshot[j].Id)
                        throw new InvalidOperationException("元の手札が変更されました。");
            }
            if (original.CompareTo(PokerHandEvaluator.Evaluate(hand)) != 0)
                throw new InvalidOperationException("役の比較値が変更されました。");
            Debug.Log("Poker hand order checks passed.");
        }

        /// <summary>表示順が想定したカードIDの順と一致するか検証する。</summary>
        /// <param name="hand">元の手札</param>
        /// <param name="mode">表示順</param>
        /// <param name="ids">期待するカードID順</param>
        private static void AssertOrder(CardData[] hand, PokerHandSortMode mode, params int[] ids)
        {
            CardData[] sorted = PokerHandOrder.Sort(hand, mode);
            for (int i = 0; i < ids.Length; i++)
                if (sorted[i].Id != ids[i]) throw new InvalidOperationException("表示順の不一致: " + mode);
        }
    }
}
#endif
