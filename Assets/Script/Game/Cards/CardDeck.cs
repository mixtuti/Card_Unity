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
        /// 指定IDのカードが現在の山札に存在するかを確認する。
        /// </summary>
        /// <param name="id">検索するカードID</param>
        /// <returns>存在する場合はtrue</returns>
        public bool Contains(int id)
        {
            return cards.Exists(card => card.Id == id);
        }

        /// <summary>他領域から取り除いた札を山札の先頭に戻す。重複・ジョーカー設定を検証する。</summary>
        public void ReturnToTop(CardData card)
        {
            if (!card.IsValid || card.IsJoker && !IncludesJoker || cards.Contains(card))
                throw new ArgumentException("山札に戻せないカードです。", nameof(card));
            cards.Add(card);
        }

        /// <summary>
        /// 山札を消費せず、次に引く順序でカードを取得する。
        /// </summary>
        /// <param name="count">取得する最大枚数</param>
        /// <param name="offset">先頭から読み飛ばす枚数</param>
        /// <returns>取得できたカードの独立した配列</returns>
        /// <exception cref="ArgumentOutOfRangeException">枚数または位置が負の場合</exception>
        public CardData[] Peek(int count, int offset = 0)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
            int length = Math.Min(count, Math.Max(0, cards.Count - offset));
            CardData[] result = new CardData[length];
            for (int i = 0; i < length; i++)
            {
                result[i] = cards[cards.Count - 1 - offset - i];
            }
            return result;
        }

        /// <summary>
        /// 山札の先頭部分を指定されたドロー順に並べ替える。
        /// </summary>
        /// <param name="order">現在の先頭部分と同じカードからなる新しい順序</param>
        /// <exception cref="ArgumentNullException">順序がnullの場合</exception>
        /// <exception cref="ArgumentException">枚数またはカードの構成が一致しない場合</exception>
        public void ReorderTop(IReadOnlyList<CardData> order)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));
            if (order.Count > cards.Count) throw new ArgumentException("山札の枚数が不足しています。", nameof(order));
            HashSet<int> expected = new HashSet<int>();
            foreach (CardData card in Peek(order.Count)) expected.Add(card.Id);
            CardData[] validated = new CardData[order.Count];
            for (int i = 0; i < order.Count; i++)
            {
                CardData card = order[i];
                if (!card.IsValid || !expected.Remove(card.Id))
                    throw new ArgumentException("山札先頭のカード構成が一致しません。", nameof(order));
                validated[i] = card;
            }
            // 検証完了後にだけ変更し、失敗時の部分更新を防ぐ。
            for (int i = 0; i < validated.Length; i++)
                cards[cards.Count - 1 - i] = validated[i];
        }

        /// <summary>
        /// 指定IDのカードを山札の任意の位置から取り出す。
        /// </summary>
        /// <param name="id">取り出すカードID</param>
        /// <param name="card">取得したカード。存在しない場合は未設定値</param>
        /// <returns>取得できた場合はtrue</returns>
        public bool TryTake(int id, out CardData card)
        {
            int index = cards.FindIndex(candidate => candidate.Id == id);
            if (index < 0)
            {
                card = default(CardData);
                return false;
            }
            card = cards[index];
            cards.RemoveAt(index);
            return true;
        }

        /// <summary>
        /// 使用済みカードを山札に戻し、既存の乱数源でシャッフルする。
        /// </summary>
        /// <param name="returnedCards">山札に戻すカード一覧</param>
        /// <remarks>手札や捨て札からの除去は呼び出し側で管理する。</remarks>
        /// <exception cref="ArgumentNullException">カード一覧がnullの場合</exception>
        /// <exception cref="ArgumentException">無効札、重複札、使用不可のジョーカーが含まれる場合</exception>
        public void ReturnAndShuffle(IEnumerable<CardData> returnedCards)
        {
            if (returnedCards == null) throw new ArgumentNullException(nameof(returnedCards));
            HashSet<int> ids = new HashSet<int>();
            foreach (CardData card in cards) ids.Add(card.Id);
            List<CardData> validated = new List<CardData>();
            foreach (CardData card in returnedCards)
            {
                if (!card.IsValid || (card.IsJoker && !includeJoker) || !ids.Add(card.Id))
                    throw new ArgumentException("無効または重複したカードは山札に戻せません。", nameof(returnedCards));
                validated.Add(card);
            }
            cards.AddRange(validated);
            Shuffle();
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
