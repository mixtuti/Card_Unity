using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Cards.UI;
using TMPro;
using UnityEngine;

namespace Game.Debugging
{
    /// <summary>
    /// 4人分の手札表示、伏せ札、選択アニメーションを確認する。
    /// </summary>
    /// <remarks>
    /// ゲーム進行・CPU・カード交換を実装する前の開発用コンポーネント。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class CardTableDemo : MonoBehaviour
    {
        /// <summary>
        /// 各プレイヤーの手札表示。先頭が操作プレイヤー。
        /// </summary>
        [Header("手札参照")]
        [SerializeField]
        private CardHandView[] hands;

        /// <summary>
        /// 残り山札とカード選択数を表示する。
        /// </summary>
        [SerializeField]
        private TMP_Text statusText;

        /// <summary>
        /// ジョーカーを山札に含めるか。
        /// </summary>
        [Header("配札設定")]
        [SerializeField]
        private bool includeJoker = true;

        /// <summary>
        /// 1人に配るカード枚数。
        /// </summary>
        [SerializeField]
        [Min(1)]
        private int cardsPerPlayer = 5;

        /// <summary>
        /// 表示確認のためCPUの手札を公開するか。
        /// </summary>
        [SerializeField]
        [Tooltip("デバッグ用途。ONにするとCPUのカードも表示する")]
        private bool revealCpuHands;

        /// <summary>
        /// 操作プレイヤーが同時に選択できる上限枚数。
        /// </summary>
        [Header("選択設定")]
        [SerializeField]
        [Min(1)]
        private int maxSelection = 3;

        /// <summary>
        /// 操作プレイヤーが選択中のカード。
        /// </summary>
        private readonly HashSet<CardView> selectedCards = new HashSet<CardView>();

        /// <summary>
        /// 現在の山札に残っている枚数。
        /// </summary>
        private int remainingCount;

        /// <summary>
        /// 操作プレイヤーの手札イベントを購読する。
        /// </summary>
        private void OnEnable()
        {
            if (hands != null && hands.Length > 0 && hands[0] != null)
            {
                hands[0].CardClicked += ToggleSelection;
            }

            UpdateStatus();
        }

        /// <summary>
        /// シーン開始時に手札を配る。
        /// </summary>
        private void Start()
        {
            DealNewHands();
        }

        /// <summary>
        /// 手札イベントを解除する。
        /// </summary>
        private void OnDisable()
        {
            if (hands != null && hands.Length > 0 && hands[0] != null)
            {
                hands[0].CardClicked -= ToggleSelection;
            }

            foreach (CardView view in selectedCards)
            {
                if (view != null)
                {
                    view.SetSelected(false, false);
                }
            }

            selectedCards.Clear();
        }

        /// <summary>
        /// 山札を作り直し、全員に新しい手札を表示する。
        /// </summary>
        public void DealNewHands()
        {
            try
            {
                if (hands == null || hands.Length == 0)
                {
                    throw new InvalidOperationException("手札コンポーネントを設定してください。");
                }

                HashSet<CardHandView> uniqueHands = new HashSet<CardHandView>();

                foreach (CardHandView hand in hands)
                {
                    if (hand == null || !hand.IsConfigured || !uniqueHands.Add(hand))
                    {
                        throw new InvalidOperationException("手札参照の未設定または重複があります。");
                    }
                }

                CardDeck deck = new CardDeck(includeJoker);
                deck.Shuffle();

                CardData[][] dealt = deck.Deal(hands.Length, cardsPerPlayer);
                selectedCards.Clear();
                remainingCount = deck.RemainingCount;

                for (int i = 0; i < hands.Length; i++)
                {
                    if (i == 0 || revealCpuHands)
                    {
                        // 操作できるのは自分の手札のみ。
                        hands[i].ShowCards(dealt[i], true, i == 0);
                    }
                    else
                    {
                        // 裏面表示側へCPUのカードデータを渡さない。
                        hands[i].ShowHiddenCards(dealt[i].Length);
                    }
                }

                UpdateStatus();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);

                if (statusText != null)
                {
                    statusText.text = "Deal failed. Check Console.";
                }
            }
        }

        /// <summary>
        /// 選択カードをすべて解除する。
        /// </summary>
        public void ClearSelection()
        {
            foreach (CardView card in selectedCards)
            {
                if (card != null)
                {
                    card.SetSelected(false);
                }
            }

            selectedCards.Clear();
            UpdateStatus();
        }

        /// <summary>
        /// カードの選択・解除を切り替える。
        /// </summary>
        /// <param name="view">操作されたカード</param>
        private void ToggleSelection(CardView view)
        {
            if (selectedCards.Contains(view))
            {
                selectedCards.Remove(view);
                view.SetSelected(false);
            }
            else if (selectedCards.Count < maxSelection)
            {
                selectedCards.Add(view);
                view.SetSelected(true);
            }

            UpdateStatus();
        }

        /// <summary>
        /// 山札残数と現在の選択数を更新する。
        /// </summary>
        private void UpdateStatus()
        {
            if (statusText != null)
            {
                statusText.text = $"Deck: {remainingCount}    Selected: {selectedCards.Count}/{maxSelection}";
            }
        }
    }
}
