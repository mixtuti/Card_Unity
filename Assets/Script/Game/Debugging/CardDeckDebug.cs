using System;
using System.Collections.Generic;
using System.Text;
using Game.Cards;
using TMPro;
using UnityEngine;

namespace Game.Debugging
{
    /// <summary>
    /// トランプの共通処理をUnity上から確認するための開発用コンポーネント。
    /// </summary>
    /// <remarks>
    /// 本番のポーカー進行やカード表示を担うものではない。
    /// 確認が終了したらシーンから削除できる。
    /// </remarks>
    public sealed class CardDeckDebug : MonoBehaviour
    {
        /// <summary>
        /// テストで配札する人数。
        /// </summary>
        [Header("配札設定")]
        [SerializeField]
        [Range(1, 10)]
        [Tooltip("配札する人数")]
        private int playerCount = 4;

        /// <summary>
        /// 1人に配札する枚数。
        /// </summary>
        [SerializeField]
        [Min(1)]
        [Tooltip("1人当たりの手札枚数")]
        private int cardsPerPlayer = 5;

        /// <summary>
        /// ジョーカーを山札に含めるか。
        /// </summary>
        [SerializeField]
        [Tooltip("ジョーカー1枚を含めて53枚にする")]
        private bool includeJoker = true;

        /// <summary>
        /// 固定シードを使用して配札結果を再現するか。
        /// </summary>
        [Header("動作確認設定")]
        [SerializeField]
        [Tooltip("ONにすると同じシードで同じ配札結果を確認できる")]
        private bool useFixedSeed;

        /// <summary>
        /// 固定シードを使用する場合の乱数シード。
        /// </summary>
        [SerializeField]
        [Tooltip("固定シードの値")]
        private int seed = 12345;

        /// <summary>
        /// シーン開始時に配札テストを実施するか。
        /// </summary>
        [SerializeField]
        [Tooltip("シーン開始時に配札テストを実行")]
        private bool runOnStart = true;

        /// <summary>
        /// 配札結果をGameビューに表示するテキスト（任意）。
        /// </summary>
        [Header("表示設定")]
        [SerializeField]
        [Tooltip("設定すると配札結果を画面にも表示する")]
        private TMP_Text outputText;

        /// <summary>
        /// シーン開始時に必要に応じて配札を試す。
        /// </summary>
        private void Start()
        {
            if (runOnStart)
            {
                RunDealTest();
            }
        }

        /// <summary>
        /// 指定条件で山札を作り、配札と残り枚数を確認する。
        /// </summary>
        [ContextMenu("配札テスト")]
        public void RunDealTest()
        {
            try
            {
                // 固定シードを使うとデバッグ時の条件を再現できる。
                System.Random random = useFixedSeed
                    ? new System.Random(seed) : new System.Random();

                CardDeck deck = new CardDeck(includeJoker, random);
                int initialCount = deck.RemainingCount;

                deck.Shuffle();
                CardData[][] hands = deck.Deal(playerCount, cardsPerPlayer);

                StringBuilder result = new StringBuilder();
                result.AppendLine("CARD DECK TEST");
                result.AppendLine("Initial deck: " + initialCount);
                result.AppendLine();

                HashSet<int> dealtIds = new HashSet<int>();
                bool valid = true;

                for (int playerIndex = 0; playerIndex < hands.Length; playerIndex++)
                {
                    result.Append("Player ").Append(playerIndex + 1).Append(": ");

                    foreach (CardData card in hands[playerIndex])
                    {
                        valid &= card.IsValid && dealtIds.Add(card.Id);
                        result.Append(card).Append("  ");
                    }

                    result.AppendLine();
                }

                int remaining = deck.RemainingCount;
                valid &= remaining == initialCount - playerCount * cardsPerPlayer;

                // 残り札も含めて、山札全体に重複がなかったことを検証する。
                while (deck.TryDraw(out CardData remainingCard))
                {
                    valid &= remainingCard.IsValid && dealtIds.Add(remainingCard.Id);
                }

                valid &= dealtIds.Count == initialCount;
                Debug.Assert(valid, "CardDeck: 札の枚数または重複が不正です。", this);

                result.AppendLine();
                result.AppendLine("Remaining: " + remaining);
                result.AppendLine(valid ? "Validation: PASS" : "Validation: FAIL");

                ShowResult(result.ToString());
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                ShowResult("CARD DECK TEST: FAIL\n" + exception.Message);
            }
        }

        /// <summary>
        /// 52枚・53枚の生成、IDの復元、空の山札、固定シード、
        /// 配札順および不正要求時の山札保護を検証する。
        /// </summary>
        [ContextMenu("共通カード基盤テスト")]
        public void RunCoreTests()
        {
            try
            {
                CardDeck normalDeck = new CardDeck();
                CardDeck jokerDeck = new CardDeck(true);

                Debug.Assert(normalDeck.RemainingCount == 52, "通常山札は52枚", this);
                Debug.Assert(jokerDeck.RemainingCount == 53, "ジョーカー入り山札は53枚", this);

                bool valid = normalDeck.RemainingCount == 52 && jokerDeck.RemainingCount == 53;

                for (int id = 0; id <= CardData.JokerId; id++)
                {
                    CardData card = CardData.FromId(id);
                    valid &= card.IsValid && card.Id == id;
                }

                HashSet<int> allIds = new HashSet<int>();
                while (jokerDeck.TryDraw(out CardData remainingCard))
                {
                    valid &= remainingCard.IsValid && allIds.Add(remainingCard.Id);
                }

                valid &= allIds.Count == 53 && jokerDeck.IsEmpty;
                valid &= !jokerDeck.TryDraw(out CardData emptyCard) && !emptyCard.IsValid;
                jokerDeck.Reset();
                valid &= jokerDeck.RemainingCount == 53;

                CardDeck firstDeck = new CardDeck(true, new System.Random(12345));
                CardDeck secondDeck = new CardDeck(true, new System.Random(12345));

                firstDeck.Shuffle();
                secondDeck.Shuffle();

                CardData[][] hands = firstDeck.Deal(4, 5);
                CardData[] orderedCards = secondDeck.DrawCards(20);

                for (int cardIndex = 0; cardIndex < 5; cardIndex++)
                {
                    for (int playerIndex = 0; playerIndex < 4; playerIndex++)
                    {
                        valid &= hands[playerIndex][cardIndex]
                            .Equals(orderedCards[cardIndex * 4 + playerIndex]);
                    }
                }

                int previousCount = firstDeck.RemainingCount;
                bool drawRejection = false;

                try
                {
                    firstDeck.DrawCards(previousCount + 1);
                }
                catch (InvalidOperationException)
                {
                    drawRejection = true;
                }

                valid &= drawRejection && firstDeck.RemainingCount == previousCount;
                bool rejection = false;

                try
                {
                    firstDeck.Deal(100, 100);
                }
                catch (InvalidOperationException)
                {
                    rejection = true;
                }

                valid &= previousCount == 33 && rejection
                    && firstDeck.RemainingCount == previousCount;

                Debug.Assert(valid, "CardDeck: 共通基盤のテストに失敗しました。", this);
                ShowResult(valid ? "CARD CORE TEST: PASS" : "CARD CORE TEST: FAIL");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                ShowResult("CARD CORE TEST: FAIL\n" + exception.Message);
            }
        }

        /// <summary>
        /// 確認結果をConsoleと任意の表示先へ出力する。
        /// </summary>
        /// <param name="result">検証結果の文字列</param>
        private void ShowResult(string result)
        {
            Debug.Log(result, this);

            if (outputText != null)
            {
                outputText.text = result;
            }
        }
    }
}
