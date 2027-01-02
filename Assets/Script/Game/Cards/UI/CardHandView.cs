using System;
using System.Collections.Generic;
using Game.Cards.Design;
using UnityEngine;

namespace Game.Cards.UI
{
    /// <summary>
    /// 手札のUIをCardViewの複製によって表示する。
    /// </summary>
    /// <remarks>
    /// 手札の所有権、交換、役判定などのゲームルールは管理しない。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class CardHandView : MonoBehaviour
    {
        /// <summary>
        /// 手札を表示するカードPrefab。
        /// </summary>
        [Header("表示設定")]
        [SerializeField]
        [Tooltip("CardViewが付いたPrefab")]
        private CardView cardPrefab;

        /// <summary>
        /// カードを生成する親RectTransform。
        /// </summary>
        [SerializeField]
        [Tooltip("Horizontal Layout Group等を持つ手札コンテナ")]
        private RectTransform contentRoot;

        /// <summary>
        /// この手札に適用する表面デザイン。nullの場合はPrefabの設定。
        /// </summary>
        [Header("デザイン設定（任意）")]
        [SerializeField]
        private CardFaceDesign faceDesign;

        /// <summary>
        /// この手札に適用する裏面デザイン。nullの場合はPrefabの設定。
        /// </summary>
        [SerializeField]
        private CardBackDesign backDesign;

        /// <summary>
        /// 現在表示しているカード。表示順に保持する。
        /// </summary>
        private readonly List<CardView> views = new List<CardView>();

        /// <summary>
        /// 表示に必要な参照が設定済みかを取得する。
        /// </summary>
        public CardView CardPrefab => cardPrefab;
        public bool IsConfigured => cardPrefab != null && contentRoot != null;

        /// <summary>
        /// 現在表示中のカード枚数を取得する。
        /// </summary>
        public int Count => views.Count;

        /// <summary>指定表示位置のカードを取得する。伏せ札に実カード情報は保持しない。</summary>
        /// <param name="index">現在の表示順インデックス。</param>
        /// <returns>有効な表示カード、またはnull。</returns>
        public CardView GetCardView(int index)
        {
            return index >= 0 && index < views.Count ? views[index] : null;
        }

        /// <summary>指定のカードを手札から退場させる。レイアウトは維持する。</summary>
        public void SlideExchangeOut(int index, Vector3 destination, float seconds, DG.Tweening.Ease ease)
        {
            CardView view = GetCardView(index);
            if (view != null) view.SlideOutOfHand(destination, seconds, ease);
        }

        /// <summary>配札演出用に指定位置の表示透明度を変更する。</summary>
        public void SetDealVisibility(int index, bool visible)
        {
            if (index < 0 || index >= views.Count || views[index] == null) return;
            var group = views[index].GetComponent<CanvasGroup>();
            if (group == null) group = views[index].gameObject.AddComponent<CanvasGroup>();
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
        }

        /// <summary>
        /// 手札のカードが選択操作を受けた際に通知する。
        /// </summary>
        public event Action<CardView> CardClicked;

        /// <summary>指定カードを表示し、山札位置から手札へ滑り込ませる。</summary>
        public void SlideDealCard(int index, Vector3 origin, float seconds, DG.Tweening.Ease ease)
        {
            if (index < 0 || index >= views.Count || views[index] == null) return;
            views[index].SlideIntoHand(origin, seconds, ease);
            SetDealVisibility(index, true);
        }

        /// <summary>
        /// 既存のカードと今後生成するカードのデザインを更新する。
        /// </summary>
        /// <param name="face">表面デザイン。nullでPrefabの元の設定</param>
        /// <param name="back">裏面デザイン。nullでPrefabの元の設定</param>
        public void SetDesigns(CardFaceDesign face, CardBackDesign back)
        {
            faceDesign = face;
            backDesign = back;

            foreach (CardView view in views)
            {
                if (view != null)
                {
                    view.ApplyDesigns(faceDesign, backDesign);
                }
            }
        }

        /// <summary>
        /// 指定のカードを手札として表示する。
        /// </summary>
        /// <param name="cards">表示するカード一覧</param>
        /// <param name="faceUp">表面を表示するか</param>
        /// <param name="interactable">操作を受け付けるか</param>
        /// <exception cref="ArgumentNullException">カード一覧がnullの場合</exception>
        /// <exception cref="ArgumentException">無効なカードを含む場合</exception>
        /// <exception cref="InvalidOperationException">必要な参照が未設定の場合</exception>
        public void ShowCards(IReadOnlyList<CardData> cards, bool faceUp = true, bool interactable = true)
        {
            CheckConfiguration();

            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            foreach (CardData card in cards)
            {
                if (!card.IsValid)
                {
                    throw new ArgumentException("手札に無効なカードが含まれています。", nameof(cards));
                }
            }

            Clear();

            foreach (CardData card in cards)
            {
                CardView view = CreateView();
                view.Bind(card, faceUp, interactable);
            }
        }

        /// <summary>
        /// 未公開の手札を枚数だけ指定して表示する。
        /// </summary>
        /// <param name="count">伏せ札の枚数（0以上）</param>
        /// <exception cref="ArgumentOutOfRangeException">枚数が負の場合</exception>
        /// <exception cref="InvalidOperationException">必要な参照が未設定の場合</exception>
        public void ShowHiddenCards(int count)
        {
            CheckConfiguration();

            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            Clear();

            for (int i = 0; i < count; i++)
            {
                CardView view = CreateView();
                view.BindHidden();
            }
        }

        /// <summary>
        /// 表示済みの実カードを並べ替える。カードの再生成や選択解除は行わない。
        /// </summary>
        /// <param name="orderedCards">現在の手札と同じIDを含む表示順</param>
        /// <returns>並び替えに成功した場合はtrue</returns>
        public bool ReorderCards(IReadOnlyList<CardData> orderedCards)
        {
            if (orderedCards == null || orderedCards.Count != views.Count) return false;

            Dictionary<int, CardView> byId = new Dictionary<int, CardView>();
            foreach (CardView view in views)
            {
                if (view == null || !view.Card.IsValid || !view.IsFaceUp ||
                    byId.ContainsKey(view.Card.Id)) return false;
                byId.Add(view.Card.Id, view);
            }

            List<CardView> reordered = new List<CardView>(views.Count);
            foreach (CardData card in orderedCards)
            {
                if (!byId.TryGetValue(card.Id, out CardView view)) return false;
                reordered.Add(view);
                byId.Remove(card.Id);
            }

            foreach (CardView view in reordered) view.transform.SetAsLastSibling();
            views.Clear();
            views.AddRange(reordered);
            return true;
        }

        /// <summary>
        /// 表示中のカードをすべて削除する。
        /// </summary>
        public void Clear()
        {
            foreach (CardView view in views)
            {
                if (view == null)
                {
                    continue;
                }

                view.Clicked -= ForwardClick;

                // Destroyの実行を待つ間にもLayoutGroupから除外する。
                view.gameObject.SetActive(false);
                Destroy(view.gameObject);
            }

            views.Clear();
        }

        /// <summary>
        /// カードを生成して通知イベントを購読する。
        /// </summary>
        /// <returns>生成したカード表示</returns>
        private CardView CreateView()
        {
            CardView view = Instantiate(cardPrefab, contentRoot, false);
            view.ApplyDesigns(faceDesign, backDesign);
            view.Clicked += ForwardClick;
            views.Add(view);
            return view;
        }

        /// <summary>
        /// 必須参照の設定を検証する。
        /// </summary>
        /// <exception cref="InvalidOperationException">必要な参照が未設定の場合</exception>
        private void CheckConfiguration()
        {
            if (!IsConfigured)
            {
                throw new InvalidOperationException("CardHandViewのCard PrefabまたはContent Rootが未設定です。");
            }
        }

        /// <summary>
        /// カード操作を外部へ転送する。
        /// </summary>
        /// <param name="view">押されたカード</param>
        private void ForwardClick(CardView view)
        {
            CardClicked?.Invoke(view);
        }
    }
}
