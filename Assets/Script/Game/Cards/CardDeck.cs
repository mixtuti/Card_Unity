using System;
using System.Collections.Generic;

namespace Game.Cards
{
    /// <summary>
    /// トランプの山札生成、シャッフル、ドロー、配札を管理する。
    /// </summary>
    /// <remarks>
    /// 山札の末尾が次に引くカードとなる。
    /// ゲームの役判定、カード交換、得点処理には依存しない。
    /// Unityの乱数を使用せず、テスト用に乱数源を指定できる。
    /// 通信対戦では信頼できるホスト・サーバー側だけが山札を管理する。
    /// </remarks>
    public sealed class CardDeck
    {
        /// <summary>
        /// 山札に含めるジョーカーの有無。
        /// </summary>
        private readonly bool includeJoker;

        /// <summary>
        /// シャッフルに利用する乱数生成器。
        /// </summary>
        private readonly Random random;

        /// <summary>
        /// 現在の山札のカード一覧。
        /// </summary>
        private readonly List<CardData> cards = new List<CardData>(CardData.StandardCardCount + 1);

        /// <summary>
        /// 山札に残っているカードの枚数を取得する。
        /// </summary>
        public int RemainingCount => cards.Count;

        /// <summary>
        /// ジョーカーを含む山札として構成されているかを取得する。
        /// </summary>
        public bool IncludesJoker => includeJoker;

        /// <summary>
        /// カードがすべて引かれているかを取得する。
        /// </summary>
        public bool IsEmpty => cards.Count == 0;

        /// <summary>
        /// 山札を生成する。生成直後は未シャッフルの状態。
        /// </summary>
        /// <param name="includeJoker">ジョーカー1枚を含めるか</param>
        /// <param name="random">シャッフル用の乱数生成器。未指定なら新規生成</param>
        public CardDeck(bool includeJoker = false, Random random = null)
        {
            this.includeJoker = includeJoker;
            this.random = random ?? new Random();
            Reset();
        }

        /// <summary>
        /// 山札を初期の52枚または53枚に戻す。
        /// </summary>
        /// <remarks>
        /// 山札の順序も初期状態に戻る。配札前にShuffleを呼び出す。
        /// 既存の手札が残った状態でのResetは呼び出し側で防止する。
        /// </remarks>
        public void Reset()
        {
            cards.Clear();

            for (int id = 0; id < CardData.StandardCardCount; id++)
            {
                cards.Add(CardData.FromId(id));
            }

            if (includeJoker)
            {
                cards.Add(CardData.FromId(CardData.JokerId));
            }
        }

        /// <summary>
        /// Fisher–Yates法で現在の山札をシャッフルする。
        /// </summary>
        public void Shuffle()
        {
            for (int i = cards.Count - 1; i > 0; i--)
            {
                int swapIndex = random.Next(i + 1);
                CardData temporary = cards[i];
                cards[i] = cards[swapIndex];
                cards[swapIndex] = temporary;
            }
        }

        /// <summary>
        /// 山札の先頭からカードを1枚引く。
        /// </summary>
        /// <param name="card">引いたカード。山札が空の場合は無効カード</param>
        /// <returns>カードを引けた場合はtrue</returns>
        public bool TryDraw(out CardData card)
        {
            if (IsEmpty)
            {
                card = default(CardData);
                return false;
            }

            int topIndex = cards.Count - 1;
            card = cards[topIndex];
            cards.RemoveAt(topIndex);
            return true;
        }

        /// <summary>
        /// 山札の先頭からカードを1枚引く。
        /// </summary>
        /// <returns>引いたカード</returns>
        /// <exception cref="InvalidOperationException">山札が空の場合</exception>
        public CardData Draw()
        {
            if (!TryDraw(out CardData card))
            {
                throw new InvalidOperationException("山札が空です。");
            }

            return card;
        }

        /// <summary>
        /// 指定した枚数のカードを山札から引く。
        /// </summary>
        /// <param name="count">引く枚数（0以上）</param>
        /// <returns>引いた順序で並ぶカード配列</returns>
        /// <exception cref="ArgumentOutOfRangeException">枚数が負の場合</exception>
        /// <exception cref="InvalidOperationException">山札の枚数が不足している場合</exception>
        public CardData[] DrawCards(int count)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            // 必要枚数を先に確認し、失敗による山札の部分消費を防ぐ。
            if (count > RemainingCount)
            {
                throw new InvalidOperationException("山札の残り枚数が不足しています。");
            }

            CardData[] result = new CardData[count];

            for (int i = 0; i < count; i++)
            {
                result[i] = Draw();
            }

            return result;
        }

        /// <summary>
        /// プレイヤーに1枚ずつ順番にカードを配る。
        /// </summary>
        /// <param name="playerCount">プレイヤー人数（1以上）</param>
        /// <param name="cardsPerPlayer">1人当たりの枚数（1以上）</param>
        /// <returns>プレイヤー番号順の手札配列。各手札は配札順</returns>
        /// <exception cref="ArgumentOutOfRangeException">人数または手札枚数が0以下の場合</exception>
        /// <exception cref="InvalidOperationException">山札の枚数が不足している場合</exception>
        public CardData[][] Deal(int playerCount, int cardsPerPlayer)
        {
            if (playerCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(playerCount));
            }

            if (cardsPerPlayer <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(cardsPerPlayer));
            }

            // 配札前に総枚数を検証する。積はオーバーフローしないようlongで扱う。
            if ((long)playerCount * cardsPerPlayer > RemainingCount)
            {
                throw new InvalidOperationException("配札に必要なカードが不足しています。");
            }

            CardData[][] hands = new CardData[playerCount][];

            for (int playerIndex = 0; playerIndex < playerCount; playerIndex++)
            {
                hands[playerIndex] = new CardData[cardsPerPlayer];
            }

            for (int cardIndex = 0; cardIndex < cardsPerPlayer; cardIndex++)
            {
                for (int playerIndex = 0; playerIndex < playerCount; playerIndex++)
                {
                    hands[playerIndex][cardIndex] = Draw();
                }
            }

            return hands;
        }
    }
}
