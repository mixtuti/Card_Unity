using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using Framework.Abilities;
using Framework.Abilities.UI;
using Framework.Audio;
using Game.Cards;
using Game.Cards.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.SevenBridge
{
    public sealed partial class SevenBridgeGameController
    {
        [Header("セブンブリッジ演出")]
        [SerializeField] private bool animateCards = true, showMeldHints = true, showFinishCutin = true;
        [SerializeField, Min(0f)] private float dealInterval = .045f, dealTravelSeconds = .16f;
        [SerializeField, Min(0f)] private float cardTravelSeconds = .22f, meldInterval = .035f;
        [SerializeField, Min(0f)] private float finishHoldSeconds = .85f, winnerGlowSeconds = .55f;
        [SerializeField, Min(0f)] private float statusPulseSeconds = .23f;
        [SerializeField, Min(1f)] private float statusPulseScale = 1.12f;
        [SerializeField] private Color winnerColor = new Color32(255, 213, 112, 255);
        [SerializeField] private Color meldHintColor = new Color32(98, 208, 146, 255);
        [SerializeField] private AbilityCutinPlayer cutinPlayer;
        [SerializeField] private TMP_Text hintText;
        [Header("セブンブリッジ専用SE (未登録時は既存SE)")]
        [SerializeField] private string bridgeDealSoundId = "se.bridge.deal", bridgeDrawSoundId = "se.bridge.draw",
            bridgeMeldSoundId = "se.bridge.meld", bridgeAttachSoundId = "se.bridge.attach",
            bridgeDiscardSoundId = "se.bridge.discard", bridgeFinishSoundId = "se.bridge.finish",
            bridgeDrawRoundSoundId = "se.bridge.round.draw";
        private Button settingsButton;
        private Color hintNormalColor;
        private bool cutinWarning;
        private readonly List<FlyingCard> flying = new List<FlyingCard>();
        private readonly Dictionary<CanvasGroup, (float alpha, bool raycast)> hiddenDestinations = new Dictionary<CanvasGroup, (float, bool)>();

        /// <summary>演出用クローンだけを管理し、ゲームデータや実カードの親は変更しない。</summary>
        private sealed class FlyingCard
        {
            public CardView Ghost;
            public Tween Motion;
            public CanvasGroup Destination;
            public float Alpha;
            public bool Raycast;
        }

        private void InitializePresentation()
        {
            ResolveBridgeCutin();
            if (hintText == null)
            {
                var hint = transform.Find("Hint");
                if (hint != null) hintText = hint.GetComponent<TMP_Text>();
            }
            if (hintText != null) hintNormalColor = hintText.color;
            var launcher = GetComponentInChildren<AudioSettingsLauncher>(true);
            settingsButton = launcher != null ? launcher.GetComponent<Button>() : null;
        }
        /// <summary>同じシーンの再生可能な共通カットインを取得し、表示順を最前面にする。</summary>
        /// <returns>共通カットインを再生できる場合はtrue。</returns>
        private bool ResolveBridgeCutin()
        {
            if (cutinPlayer == null || !cutinPlayer.CanPlay)
            {
                cutinPlayer = gameObject.scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<AbilityCutinPlayer>(true))
                    .FirstOrDefault(player => player != null && player.CanPlay);
            }
            if (cutinPlayer == null || !cutinPlayer.CanPlay) return false;
            cutinPlayer.transform.SetAsLastSibling();
            return true;
        }

        private SevenBridgeSeatView SeatView(int actor) => seats[Spectator ? perspective.SlotOf(actor) : actor];
        private float Duration(float seconds) => Mathf.Max(0, seconds) / Mathf.Max(1, Spectator ? playback.Speed : 1);
        private CardView VisibleHandCard(int id)
        {
            for (int i = 0; i < hand.Count; i++)
            {
                var card = hand.GetCardView(i);
                if (card != null && card.Card.Id == id) return card;
            }
            return null;
        }
        private CardView AnyCard() => hand.Count > 0 ? hand.GetCardView(0) : discard.Count > 0 ? discard.GetCardView(0) : null;

        /// <summary>配札を1枚ずつ表示する。視点外のCPUは実カードを描画せず、裏面だけを移動する。</summary>
        private IEnumerator PresentDeal()
        {
            busy = true;
            try
            {
                selected.Clear(); Refresh();
                float travel = Duration(dealTravelSeconds), interval = Duration(dealInterval);
                if (!animateCards) Sound(bridgeDealSoundId, "se.card.select", "se.card.deal");
                if (animateCards)
                {
                    int focus = SeatAt(0);
                    for (int i = 0; i < hand.Count; i++) hand.SetDealVisibility(i, false);
                    foreach (var seat in seats) seat.SetDealCount(0);
                    for (int i = 0; i < SevenBridgeMatch.InitialHandSize; i++)
                        for (int offset = 0; offset < seats.Length; offset++)
                        {
                            int actor = (match.Turn + offset) % seats.Length;
                            if (actor == focus && i < hand.Count)
                                hand.SlideDealCard(i, stockText.rectTransform.position, travel, Ease.OutCubic);
                            else
                                Fly(AnyCard(), null, stockText.rectTransform.position, SeatView(actor).CardOrigin, travel, true);
                            SeatView(actor).SetDealCount(i + 1);
                            Sound(bridgeDealSoundId, "se.card.select", "se.card.deal");
                            if (interval > 0) yield return new WaitForSecondsRealtime(interval);
                        }
                    if (travel > 0) yield return new WaitForSecondsRealtime(travel);
                    ClearFlying();
                }
                yield return PresentAbilityNotices();
                FinishPresentation();
            }
            finally
            {
                ClearFlying();
                busy = false;
            }
        }

        /// <summary>1操作の前後から移動した札を特定し、モデル確定後に公開可能な差分を演出する。</summary>
        private IEnumerator PresentAction(Func<bool> action, string fallbackSound)
        {
            busy = true;
            try
            {
                int actor = match.Turn;
                int focus = SeatAt(0);
                bool wasDraw = match.Phase == BridgePhase.Draw;
                int oldMeldCount = match.Seats[actor].Melds.Count;
                var oldHand = new HashSet<int>(match.Seats[actor].Hand.Select(c => c.Id));
                var oldPublic = new HashSet<int>(match.Seats.SelectMany(s => s.Melds).SelectMany(m => m.Cards).Select(c => c.Id));
                var positions = new Dictionary<int, Vector3>();
                if (actor == focus)
                    for (int i = 0; i < hand.Count; i++)
                    {
                        var card = hand.GetCardView(i);
                        if (card != null && card.IsFaceUp && card.Card.IsValid) positions[card.Card.Id] = card.VisualWorldPosition;
                    }
                RefreshControls();
                if (!action()) { busy = false; RefreshSelection(); yield break; }
                selected.Clear();
                lastMessage = Name(actor) + "：" + match.Message;
                var newPublic = match.Seats.SelectMany((s, owner) => s.Melds.SelectMany(m => m.Cards
                    .Where(c => !oldPublic.Contains(c.Id)).Select(c => (owner, id: c.Id)))).ToArray();
                var dropped = !wasDraw && newPublic.Length == 0 && match.Discard.Count > 0 &&
                    oldHand.Contains(match.Discard.Last().Id) && match.Seats[actor].Hand.All(c => c.Id != match.Discard.Last().Id);
                Refresh();
                float travel = animateCards ? Duration(cardTravelSeconds) : 0;
                Vector3 Origin(int id) => positions.TryGetValue(id, out var pos) ? pos : SeatView(actor).CardOrigin;
                if (wasDraw)
                {
                    bool drawn = match.Seats[actor].Hand.Any(c => !oldHand.Contains(c.Id));
                    if (drawn)
                    {
                        Sound(bridgeDrawSoundId, fallbackSound, "se.card.select");
                        if (animateCards)
                        {
                            if (actor == focus)
                            {
                                for (int i = 0; i < hand.Count; i++)
                                    if (!oldHand.Contains(hand.GetCardView(i).Card.Id))
                                        hand.SlideDealCard(i, stockText.rectTransform.position, travel, Ease.OutCubic);
                            }
                            else Fly(AnyCard(), null, stockText.rectTransform.position, SeatView(actor).CardOrigin, travel, true);
                        }
                    }
                }
                else if (newPublic.Length > 0)
                {
                    Sound(match.Seats[actor].Melds.Count > oldMeldCount ? bridgeMeldSoundId : bridgeAttachSoundId,
                        fallbackSound, "se.card.select");
                    if (animateCards)
                    {
                        // クリップ領域へ入る前も、卓Canvas上の一時カードで移動を見せる。
                        var destinations = new List<(int id, CardView card)>();
                        foreach (var item in newPublic)
                        {
                            var view = SeatView(item.owner);
                            var target = view.FindPublicCard(item.id);
                            if (target == null) continue;
                            view.RevealCard(target);
                            destinations.Add((item.id, target));
                        }
                        // 最終のスクロール位置を確定してから、全ての到着座標を取得。
                        foreach (var item in destinations)
                        {
                            var group = GetOrAddCanvasGroup(item.card.gameObject);
                            if (!hiddenDestinations.ContainsKey(group))
                                hiddenDestinations.Add(group, (group.alpha, group.blocksRaycasts));
                            group.alpha = 0; group.blocksRaycasts = false;
                        }
                        foreach (var item in destinations)
                        {
                            // Flyが元表示を記録するため、一旦見える状態へ戻す（同一フレーム）。
                            if (item.card == null) continue;
                            var group = GetOrAddCanvasGroup(item.card.gameObject);
                            if (hiddenDestinations.TryGetValue(group, out var original))
                            {
                                group.alpha = original.alpha;
                                group.blocksRaycasts = original.raycast;
                                hiddenDestinations.Remove(group);
                            }
                            Fly(item.card, item.card, Origin(item.id), item.card.VisualWorldPosition, travel, false);
                            float gap = Duration(meldInterval);
                            if (gap > 0) yield return new WaitForSecondsRealtime(gap);
                        }
                    }
                }
                else if (dropped)
                {
                    Sound(bridgeDiscardSoundId, fallbackSound, "se.card.select");
                    var target = discard.GetCardView(0);
                    if (animateCards && target != null)
                        Fly(target, target, Origin(target.Card.Id), target.VisualWorldPosition, travel, false);
                }
                if (!wasDraw && newPublic.Length==0 && animateCards)
                {
                    var gained=match.Seats[actor].Hand.Where(c=>!oldHand.Contains(c.Id)).ToArray();
                    if(gained.Length>0)
                    {
                        Sound(bridgeDrawSoundId, fallbackSound, "se.card.select");
                        if(actor==focus)
                        {
                            for(int i=0;i<hand.Count;i++)if(gained.Any(c=>c.Id==hand.GetCardView(i).Card.Id))
                                hand.SlideDealCard(i,stockText.rectTransform.position,travel,Ease.OutCubic);
                        }
                        else foreach(var c in gained)Fly(AnyCard(),null,stockText.rectTransform.position,SeatView(actor).CardOrigin,travel,true);
                    }
                }
                if (travel > 0) yield return new WaitForSecondsRealtime(travel);
                ClearFlying();
                SeatView(actor).PulseStatus(Duration(statusPulseSeconds), statusPulseScale);
                yield return PresentAbilityNotices();
                // 上がりは演出・追加処理の後で1回のみ通知し、CPU進行や次局を停止する。
                if (match.Phase == BridgePhase.RoundResult)
                {
                    if (match.Winner >= 0) yield return PresentWinner(match.Winner);
                    else Sound(bridgeDrawRoundSoundId, "se.poker.showdown");
                }
                FinishPresentation();
            }
            finally
            {
                ClearFlying();
                busy = false;
            }
        }

        /// <summary>既存の共通帯を使用する。未設置の場合、勝者枠とSEだけで継続可能。</summary>
        private IEnumerator PresentWinner(int actor)
        {
            SeatView(actor).StartWinnerGlow(winnerColor, winnerGlowSeconds);
            var character = setup.Characters[actor]; var style = character.EquippedAppearance;
            var ids = new[] { bridgeFinishSoundId, "se.poker.win", winSoundId, "se.seven.finish" };
            var audio = AudioManager.Instance;
            var catalog = audio != null ? audio.Catalog : null;
            AudioClip clip = ids.Select(id => catalog != null ? catalog.Find(id, AudioBus.Se) : null)
                .Where(entry => entry != null && entry.Clips != null).SelectMany(entry => entry.Clips).FirstOrDefault(c => c != null);
            if (showFinishCutin && ResolveBridgeCutin())
            {
                cutinPlayer.Enqueue(new AbilityCutinRequest(new AbilityActivation(match.Round, "bridge:finish", "上がり！", actor,
                    "手札を出し切りました"), Name(actor), style != null ? style.NormalIcon : null,
                    actorId: character.CharacterId, categoryOverride: "セブンブリッジ", highlightOverride: winnerColor,
                    soundOverride: clip, holdOverride: Duration(finishHoldSeconds), actorAppearance: style));
                while (cutinPlayer != null && cutinPlayer.IsPlaying) yield return null;
            }
            else
            {
                if (showFinishCutin && !cutinWarning)
                {
                    cutinWarning = true;
                    Debug.LogWarning("Seven Bridge: 共通カットインが未設定です。Apply Presentation Upgradeを実行してください。", this);
                }
                Sound(ids);
                if (finishHoldSeconds > 0) yield return new WaitForSecondsRealtime(Duration(finishHoldSeconds));
            }
        }

        private void FinishPresentation()
        {
            busy = false; Refresh();
            Delay(); Focus();
        }

        /// <summary>見えているCardViewを演出専用に複製。裏面指定時はIDを保持しない。</summary>
        private void Fly(CardView sample, CardView real, Vector3 from, Vector3 to, float seconds, bool faceDown)
        {
            if (sample == null || seconds <= 0) return;

            var sourceRect = (RectTransform)sample.transform;
            var ghost = Instantiate(sample, transform, false);
            ghost.name = "BridgeFlyingCard";

            var rect = (RectTransform)ghost.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = sourceRect.pivot;
            rect.sizeDelta = sourceRect.rect.size;
            rect.localRotation = Quaternion.identity;

            var scale = sourceRect.lossyScale;
            var canvasScale = transform.lossyScale;

            rect.localScale = new Vector3(
                scale.x / Mathf.Max(.0001f, canvasScale.x),
                scale.y / Mathf.Max(.0001f, canvasScale.y),
                1) * (faceDown ? .62f : 1f);

            if (appearance != null)
            {
                ghost.ApplyDesigns(
                    appearance.FaceDesign,
                    appearance.BackDesign);
            }

            if (faceDown)
                ghost.BindHidden();
            else
                ghost.Bind(sample.Card, true, false);

            var hint = ghost.transform.Find("BridgeMeldHint");

            if (hint != null)
                hint.gameObject.SetActive(false);

            // 演出用カードのCanvasGroupを取得する。
            // Unity独自のnull判定を使用して存在を確認する。
            var ray = GetOrAddCanvasGroup(ghost.gameObject);

            ray.alpha = 1f;
            ray.blocksRaycasts = false;
            ray.interactable = false;

            // VisualRootのオフセットを考慮して実表示位置を合わせる。
            Vector3 visualOffset = ghost.VisualWorldPosition - rect.position;

            rect.position = from - visualOffset;
            rect.SetAsLastSibling();

            var flight = new FlyingCard { Ghost = ghost };

            if (real != null)
            {
                // 移動先カードについてもUnity独自のnull判定を使用する。
                var group = GetOrAddCanvasGroup(real.gameObject);

                // 演出終了後に元の表示状態へ復元するため保存する。
                flight.Destination = group;
                flight.Alpha = group.alpha;
                flight.Raycast = group.blocksRaycasts;

                group.alpha = 0f;
                group.blocksRaycasts = false;
            }

            flying.Add(flight);

            flight.Motion = rect
                .DOMove(to - visualOffset, seconds)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true)
                .OnComplete(() => FinishFlight(flight));
        }
        /// <summary>CanvasGroupを取得し、未追加の場合は生成する。</summary>
        /// <param name="target">対象のGameObject。</param>
        /// <returns>取得または生成したCanvasGroup。</returns>
        private static CanvasGroup GetOrAddCanvasGroup(GameObject target)
        {
            if (!target.TryGetComponent<CanvasGroup>(out var group) || group == null)
                group = target.AddComponent<CanvasGroup>();
            return group;
        }

        private void FinishFlight(FlyingCard flight)
        {
            if (!flying.Remove(flight)) return;
            if (flight.Destination != null)
            {
                flight.Destination.alpha = flight.Alpha;
                flight.Destination.blocksRaycasts = flight.Raycast;
            }
            if (flight.Ghost != null) { flight.Ghost.gameObject.SetActive(false); Destroy(flight.Ghost.gameObject); }
        }
        private void ClearFlying()
        {
            foreach (var flight in flying.ToArray())
            {
                if (flight.Motion != null && flight.Motion.IsActive()) flight.Motion.Kill(false);
                FinishFlight(flight);
            }
            foreach (var item in hiddenDestinations)
            {
                if (item.Key == null) continue;
                item.Key.alpha = item.Value.alpha;
                item.Key.blocksRaycasts = item.Value.raycast;
            }
            hiddenDestinations.Clear();
        }
        private void DisposePresentation()
        {
            ClearFlying();
            if (cutinPlayer != null && cutinPlayer.IsPlaying) cutinPlayer.CancelAll();
        }

        /// <summary>手札の公開候補を示す。選択中の札を全て含む組だけを候補にする。</summary>
        private void RefreshHints()
        {
            var candidates = new HashSet<int>();
            bool active = Human && match.Phase == BridgePhase.Play;
            if (active && showMeldHints)
            {
                var cards = match.Seats[0].Hand;
                if (cards.Count <= 12)
                    for (int mask = 1; mask < (1 << cards.Count); mask++)
                    {
                        var group = cards.Where((c, i) => (mask & (1 << i)) != 0).ToArray();
                        if (!selected.All(id => group.Any(c => c.Id == id)) || !match.CanMeld(0,group.Select(c=>c.Id))) continue;
                        foreach (var card in group) candidates.Add(card.Id);
                    }
            }
            for (int i = 0; i < hand.Count; i++)
            {
                var card = hand.GetCardView(i);
                if (card == null) continue;
                var mark = card.transform.Find("BridgeMeldHint");
                bool valid = candidates.Contains(card.Card.Id);
                if (valid && mark == null)
                {
                    var obj = new GameObject("BridgeMeldHint", typeof(RectTransform), typeof(Image));
                    var rect = (RectTransform)obj.transform; rect.SetParent(card.transform, false);
                    rect.anchorMin = new Vector2(.12f, 0); rect.anchorMax = new Vector2(.88f, 0);
                    rect.offsetMin = new Vector2(0, -5); rect.offsetMax = new Vector2(0, -1);
                    var image = obj.GetComponent<Image>(); image.color = meldHintColor; image.raycastTarget = false;
                    mark = rect;
                }
                if (mark != null) mark.gameObject.SetActive(valid);
            }
            if (hintText == null) return;
            bool legal = active && match.CanMeld(0, selected);
            hintText.color = legal ? meldHintColor : hintNormalColor;
            hintText.text = legal ? "公開できます！「組を公開」で確定" :
                active && showMeldHints && candidates.Count > 0 ? "緑線：公開候補 / 札を選択して組を完成" :
                "公開後：札1枚を選び、点灯した組へ付け札";
        }
    }
}
