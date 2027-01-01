using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Framework.Audio;
using Game.Cards;
using Game.Cards.UI;
using UnityEngine;

namespace Game.Poker
{
    public sealed partial class PokerGameController
    {
        [Header("カード交換演出")]
        [Tooltip("通常交換と能力で実カードが変わった場合に演出する")]
        [SerializeField] private bool animateExchange = true;
        [Tooltip("古いカードが退場する秒数")]
        [SerializeField, Min(0)] private float exchangeOutSeconds = .12f;
        [Tooltip("新しいカードが滑り込む秒数")]
        [SerializeField, Min(0)] private float exchangeInSeconds = .15f;
        [Tooltip("1枚ごとの開始間隔（秒）")]
        [SerializeField, Min(0)] private float exchangeInterval = .025f;
        [SerializeField] private Ease exchangeOutEase = Ease.InCubic;
        [SerializeField] private Ease exchangeInEase = Ease.OutCubic;
        [Tooltip("任意の捨て札位置。未指定時は山札位置を使用")]
        [SerializeField] private RectTransform exchangeDiscardOrigin;
        [Tooltip("交換開始時のSE。未登録時は配札用SEを使用")]
        [SerializeField] private string exchangeSoundId = "se.card.exchange";

        /// <summary>最後に描画した局と、各席の配札順の手札コピー。</summary>
        private int exchangeSnapshotRound = -1;
        private CardData[][] exchangeSnapshot;
        /// <summary>次のゲーム操作や観戦の自動進行を止める間だけtrue。</summary>
        private bool exchangingCards;

        /// <summary>1席の交換前後の表示情報。伏せ札の実カードはUIに渡さない。</summary>
        private sealed class ExchangeSeatVisual
        {
            public int SeatIndex;
            public bool WasFaceUp;
            public CardData[] After;
            public HashSet<int> BeforeIds;
            public readonly List<int> Outgoing = new List<int>();
            public readonly List<int> Incoming = new List<int>();
            public readonly Dictionary<int, Vector3> RetainedPositions = new Dictionary<int, Vector3>();
        }

        /// <summary>再戦・無効化時に前の手札との差分比較を解除する。</summary>
        private void ClearExchangeSnapshot()
        {
            exchangeSnapshotRound = -1;
            exchangeSnapshot = null;
        }

        /// <summary>描画した手札をコピーし、次の操作との比較に使用する。</summary>
        private void CaptureExchangeSnapshot()
        {
            exchangeSnapshotRound = match.Round;
            exchangeSnapshot = new CardData[seats.Length][];
            for (int i = 0; i < seats.Length; i++)
                exchangeSnapshot[i] = match.Seats[i].Active ? match.Seats[i].CopyHand() : Array.Empty<CardData>();
        }

        /// <summary>同じ局で実カードが変わった席だけを抽出する。選択や並び替えだけでは開始しない。</summary>
        /// <returns>演出を開始して通常の再描画を保留した場合はtrue。</returns>
        private bool TryAnimateExchange()
        {
            if (!animateExchange || exchangingCards || dealingCards || exchangeSnapshot == null ||
                exchangeSnapshotRound != match.Round) return false;

            var changes = new List<ExchangeSeatVisual>();
            Canvas.ForceUpdateCanvases();
            for (int i = 0; i < seats.Length; i++)
            {
                if (!match.Seats[i].Active) continue;
                CardData[] before = exchangeSnapshot[i];
                CardData[] after = match.Seats[i].CopyHand();
                CardHandView hand = seats[i].HandView;
                // 配札・脱落などで既存の手札表示が一致しない場合は通常描画に任せる。
                if (before.Length == 0 || before.Length != hand.Count) continue;
                var beforeIds = new HashSet<int>();
                var afterIds = new HashSet<int>();
                foreach (CardData card in before) beforeIds.Add(card.Id);
                foreach (CardData card in after) afterIds.Add(card.Id);
                if (beforeIds.SetEquals(afterIds)) continue;

                CardView first = hand.GetCardView(0);
                if (first == null) continue;
                var change = new ExchangeSeatVisual
                {
                    SeatIndex = i, WasFaceUp = first.IsFaceUp, After = after, BeforeIds = beforeIds
                };
                bool valid = true;
                for (int j = 0; j < hand.Count; j++)
                {
                    CardView view = hand.GetCardView(j);
                    if (view == null || view.IsFaceUp != change.WasFaceUp ||
                        (view.IsFaceUp && !view.Card.IsValid))
                    {
                        valid = false;
                        break;
                    }

                    // 表は並び替え後の実ID、裏は以前の配札順から位置を判定する。
                    int id = view.IsFaceUp ? view.Card.Id : before[j].Id;
                    if (!afterIds.Contains(id)) change.Outgoing.Add(j);
                    else if (view.IsFaceUp) change.RetainedPositions[id] = view.VisualWorldPosition;
                }
                if (valid) changes.Add(change);
            }
            if (changes.Count == 0) return false;

            exchangingCards = true;
            StartCoroutine(AnimateExchange(changes));
            return true;
        }

        /// <summary>旧札を退場させ、新札を1枚ずつ滑り込ませてから結果を提示する。</summary>
        /// <param name="changes">実際に手札が変化した席。</param>
        private IEnumerator AnimateExchange(List<ExchangeSeatVisual> changes)
        {
            Vector3 origin = GetDealOrigin();
            Vector3 discard = exchangeDiscardOrigin != null ? exchangeDiscardOrigin.position : origin;
            float speed = spectatorMode ? Mathf.Max(1f, playback.Speed) : 1f;
            float outSeconds = Mathf.Max(0f, exchangeOutSeconds) / speed;
            float inSeconds = Mathf.Max(0f, exchangeInSeconds) / speed;
            float interval = Mathf.Max(0f, exchangeInterval) / speed;

            var audio = AudioManager.Instance;
            if (audio != null && audio.HasSound(exchangeSoundId)) PokerSe(exchangeSoundId);
            else PlayDealCardSound();

            // 古いカードは選択時の位置から退場する。未交換のカードは場に残す。
            foreach (ExchangeSeatVisual change in changes)
            {
                CardHandView hand = seats[change.SeatIndex].HandView;
                foreach (int index in change.Outgoing)
                {
                    hand.SlideExchangeOut(index, discard, outSeconds, exchangeOutEase);
                    if (interval > 0f) yield return new WaitForSecondsRealtime(interval);
                }
            }
            if (outSeconds > 0f) yield return new WaitForSecondsRealtime(outSeconds);

            // 選択参照を破棄する前に解除する。勝敗・能力表示はまだ更新しない。
            ResetSelection();
            foreach (ExchangeSeatVisual change in changes)
            {
                CardHandView hand = seats[change.SeatIndex].HandView;
                // 結果が同じ操作で確定していても、交換中は以前の公開状態を維持する。
                CardData[] ordered = change.WasFaceUp
                    ? PokerHandOrder.Sort(change.After, sortMode) : change.After;
                if (change.WasFaceUp) hand.ShowCards(ordered, true, false);
                else hand.ShowHiddenCards(ordered.Length);
                for (int j = 0; j < ordered.Length; j++)
                {
                    if (change.BeforeIds.Contains(ordered[j].Id)) continue;
                    change.Incoming.Add(j);
                    hand.SetDealVisibility(j, false);
                }
            }
            Canvas.ForceUpdateCanvases();

            // ソートで位置が変わった残留札も、元の位置から新しい位置へ補間する。
            foreach (ExchangeSeatVisual change in changes)
            {
                if (!change.WasFaceUp) continue;
                CardHandView hand = seats[change.SeatIndex].HandView;
                for (int j = 0; j < hand.Count; j++)
                {
                    CardView view = hand.GetCardView(j);
                    if (view != null && change.RetainedPositions.TryGetValue(view.Card.Id, out Vector3 previous) &&
                        (view.VisualWorldPosition - previous).sqrMagnitude > .000001f)
                        view.SlideIntoHand(previous, inSeconds, exchangeInEase);
                }
            }

            // 入場音は配札と共用し、新しいカードのみ順に表示する。
            foreach (ExchangeSeatVisual change in changes)
            {
                CardHandView hand = seats[change.SeatIndex].HandView;
                foreach (int index in change.Incoming)
                {
                    hand.SlideDealCard(index, origin, inSeconds, exchangeInEase);
                    PlayDealCardSound();
                    if (interval > 0f) yield return new WaitForSecondsRealtime(interval);
                }
            }
            if (inSeconds > 0f) yield return new WaitForSecondsRealtime(inSeconds);

            // 中間描画に勝敗判定・能力消費・保存は存在しない。
            // 最終描画を一度だけ実行して大役・勝利・能力カットイン・SEへ進む。
            exchangingCards = false;
            RefreshImmediate(exchangeAnimated: true);
        }
    }
}
