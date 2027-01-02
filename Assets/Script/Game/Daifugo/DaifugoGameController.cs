using Framework.Achievements;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using Framework.Audio;
using Framework.Match.UI;
using Framework.SceneManagement;
using Game.Cards;
using Game.Cards.UI;
using Game.Characters;
using Game.Match;
using Game.Table.Design;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Daifugo
{
    /// <summary>大富豪の進行とuGUIを接続する。提出可否・順位計算はDaifugoMatchに委譲する。</summary>
    public sealed partial class DaifugoGameController : MonoBehaviour
    {
        [Header("共通素材")]
        [SerializeField] private TableAppearanceController appearance;
        [SerializeField] private CardGameSceneLink returnLink, titleLink;
        [Header("対戦設定")]
        [SerializeField] private DaifugoRules defaultRules = new DaifugoRules();
        [SerializeField, Min(1)] private int maxCpuPreview = 4;
        [Header("卓画面")]
        [SerializeField] private DaifugoSeatView[] seats;
        [SerializeField] private CardHandView humanHand, fieldHand;
        [SerializeField] private TMP_Text roundText, rulesText, fieldText, messageText;
        [SerializeField] private Button playButton, passButton, sortButton, hintButton, nextButton;
        [SerializeField] private RectTransform dealOrigin;
        /// <summary>旧版の簡易準備画面。既存シーンを破壊せず非表示にするための参照。</summary>
        [SerializeField, HideInInspector] private GameObject setupPanel;
        [Header("共通対戦準備")]
        [SerializeField] private string setupScenePath = "Assets/Scenes/MatchSetup.unity";
        [Header("演出")]
        [SerializeField, Min(0)] private float dealSeconds = .16f;
        [SerializeField, Min(0)] private float dealInterval = .025f;
        [SerializeField, Min(0)] private float playSeconds = .18f;
        [SerializeField, Min(0)] private float clearHoldSeconds = .45f;
        [SerializeField, Min(0)] private float cpuThinkSeconds = .55f;
        [SerializeField, Min(0)] private float paletteSeconds = .3f;
        [SerializeField] private TableColorPalette revolutionPalette = new TableColorPalette(
            new Color32(65, 38, 64, 255), new Color32(105, 62, 92, 255));
        [SerializeField] private TableColorPalette backPalette = new TableColorPalette(new Color32(35,52,78,255), new Color32(55,77,109,255));
        [SerializeField] private TableColorPalette combinedPalette = new TableColorPalette(new Color32(79,57,38,255), new Color32(122,90,54,255));
        [Header("サウンド ID")]
        [SerializeField] private string dealSound = "se.card.deal";
        [SerializeField] private string selectSound = "se.card.select";
        [SerializeField] private string deselectSound = "se.card.deselect";
        [SerializeField] private string playSound = "se.card.play";
        [SerializeField] private string passSound = "se.card.pass";
        [SerializeField] private string sortSound = "se.card.sort";
        [SerializeField] private string roundEndSound = "se.poker.showdown";
        [SerializeField] private string revolutionSound = "se.ability.cutin";

        private DaifugoRules settings;
        private DaifugoMatch match;
        private readonly CharacterData[] identities = new CharacterData[DaifugoMatch.SeatCount];
        private readonly HashSet<int> selected = new HashSet<int>();
        private MatchResultPanel result;
        private bool descending, busy, ready, navigating;
        private MatchSetupData activeSetup;
        private SceneLoader navigationLoader;
        private float nextCpuAt;

        /// <summary>表示参照が揃っていることを確認する。</summary>
        public bool IsConfigured => seats != null && seats.Length == DaifugoMatch.SeatCount &&
            seats.All(s => s != null && s.IsConfigured) && humanHand != null && humanHand.IsConfigured &&
            fieldHand != null && fieldHand.IsConfigured &&
            playButton != null && passButton != null && sortButton != null && hintButton != null && nextButton != null &&
            roundText != null && rulesText != null && fieldText != null && messageText != null;

        private IEnumerator Start()
        {
            // オンライン時はソロ用の試合・報酬・入力初期化を行わない。
            if(Game.Online.OnlineTurnTable.TryEnter(this,Framework.Network.Integrations.Mirror.LobbyGameKind.Daifugo,roundText,null,humanHand!=null?humanHand.CardPrefab:null,
                (r,onlineSeats)=> {
                    SyncAbilityRules();SyncBondRules();
                    var ids=Game.Online.OnlineTurnSession.Characters(onlineSeats);
                    var rule=(defaultRules??new DaifugoRules()).Copy();
                    rule.Rounds=r.Rounds;rule.Joker=r.Joker;rule.Revolution=r.Revolution;rule.EightCut=r.EightCut;rule.SpadeThree=r.SpadeThree;
                    rule.Run=r.Run;rule.SuitLock=r.SuitLock;rule.RankLock=r.RankLock;rule.ElevenBack=r.ElevenBack;rule.SevenGive=r.SevenGive;
                    rule.TenDiscard=r.TenDiscard;rule.Exchange=r.Exchange;rule.Fall=r.Fall;rule.Abilities=r.Abilities;rule.Bonds=r.Bonds;
                    var definitions=ids.Select(id=>Array.Find(abilityRules??Array.Empty<DaifugoAbilityRule>(),a=>a!=null&&a.CharacterId==id)).ToArray();
                    return Game.Online.OnlineTurnSession.Create(Framework.Network.Integrations.Mirror.LobbyGameKind.Daifugo,onlineSeats,
                        new DaifugoMatch(rule,abilityRules:definitions,bondRules:bondRules,characterIds:ids,useScaling:matchUseScaling));
                },rewardPolicy,enableCoinRewards,"bgm.daifugo",new Game.Online.OnlineTurnSceneView(roundText,rulesText,messageText,seats, humanHand,fieldHand,fieldText,dealOrigin,new[]{playButton,passButton,sortButton,hintButton,nextButton},cutinPlayer,dealSeconds,dealInterval,playSeconds){ RevolutionPalette=revolutionPalette,BackPalette=backPalette,CombinedPalette=combinedPalette,SetupPanel=setupPanel }))yield break;

            if (setupPanel != null) setupPanel.SetActive(false);
            if (!IsConfigured) { Debug.LogError("大富豪UIの参照が不足しています。", this); yield break; }
            humanHand.CardClicked += OnCardClicked;
            settings = (defaultRules ?? new DaifugoRules()).Copy();
            UpdateButtons();
            // 共通ローディングが完全に終わってから対戦演出を始める。
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading) yield return null;
            ready = true;
            MatchSetupData pending = MatchSetupData.Pending;
            if (pending == null || pending.Game != MatchGameKind.Daifugo || pending.ScenePath != gameObject.scene.path)
            {
                messageText.text = "対戦準備画面から大富豪を開始してください。";
                yield break;
            }
            MatchSetupData.Pending = null;
            if (pending.Characters == null || pending.Characters.Length != DaifugoMatch.SeatCount ||
                pending.Characters.Any(c => c == null) ||
                pending.Characters.Select(c => c.CharacterId).Distinct().Count() != DaifugoMatch.SeatCount)
            {
                messageText.text = "参加者設定が不正です。対戦準備に戻ってください。";
                yield break;
            }
            activeSetup = pending;
            settings.Rounds = pending.Rounds;
            settings.Joker = pending.Joker;
            settings.Revolution = pending.DaifugoRevolution;
            settings.EightCut = pending.DaifugoEightCut;
            settings.SpadeThree = pending.DaifugoSpadeThree;
            settings.Run = pending.DaifugoRun;
            settings.SuitLock = pending.DaifugoSuitLock;
            settings.RankLock = pending.DaifugoRankLock;
            settings.ElevenBack = pending.DaifugoElevenBack;
            settings.SevenGive = pending.DaifugoSevenGive;
            settings.TenDiscard = pending.DaifugoTenDiscard;
            settings.Exchange = pending.DaifugoExchange;
            settings.Fall = pending.DaifugoFall;
            settings.Abilities = pending.DaifugoAbilities;
            settings.Bonds = pending.DaifugoAbilities && pending.DaifugoBonds;
            spectatorMode = pending.Spectator;

            settings = settings.Copy();
            Array.Copy(pending.Characters, identities, identities.Length);
            CreateMatch();
            if(!spectatorMode)
                Framework.Customization.MatchStampPanel.Create(this,roundText,(RectTransform)seats[0].transform,
                    ()=>ready&&!spectatorMode&&match!=null&&match.Phase!=DaifugoPhase.Finished&&!navigating,
                    ()=>!busy&&!AbilityMenuOpen&&!StatusPanelOpen);
            AudioManager.Instance?.PlayEquippedMatchBgm();
            descending = false;
            StartCoroutine(Deal());
        }

        private void OnDestroy()
        {
            if (humanHand != null) humanHand.CardClicked -= OnCardClicked;
            if (saveAbilityStatistics) statistics?.Save();
            if (navigationLoader != null) navigationLoader.LoadingFailed -= OnNavigationFailed;
        }

        private void Update()
        {
            if (!CanStep) return;
            if (spectatorMode)
            {
                if (playback.Ready(Time.unscaledTime)) StepCpu();
            }
            else if (IsInteractivePhase && !IsHumanSeat(match.Turn) && Time.unscaledTime >= nextCpuAt) StepCpu();
        }

        private string Name(int seat) => identities[seat] != null ? identities[seat].DisplayName : seat == 0 ? "PLAYER" : "CPU " + seat;

        /// <summary>カードをコンテナに収める。人数や手札枚数によって幅を調整する。</summary>
        private static void Fit(CardHandView hand)
        {
            if (hand == null || hand.Count == 0) return;
            RectTransform rect = hand.transform as RectTransform;
            if (rect == null) return;
            float spacing = 5f;
            var layout = rect.GetComponent<HorizontalLayoutGroup>();
            if (layout != null) spacing = layout.spacing;
            float width = Mathf.Min(rect.rect.height * 112f / 156f,
                (rect.rect.width - spacing * (hand.Count - 1) - 8f) / hand.Count);
            width = Mathf.Max(12f, width);
            for (int i = 0; i < hand.Count; i++)
            {
                var view = hand.GetCardView(i);
                var element = view.GetComponent<LayoutElement>();
                if (element == null) element = view.gameObject.AddComponent<LayoutElement>();
                element.minWidth = element.preferredWidth = width;
                element.minHeight = element.preferredHeight = width * 156f / 112f;
                element.flexibleWidth = element.flexibleHeight = 0;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        }

        /// <summary>場札と自身の手札だけを公開し、CPUの札は伏せて表示する。</summary>
        private void DrawHands()
        {
            var hand = match.Seats[FocusSeat].CopyHand();
            Array.Sort(hand, DaifugoCardEvaluator.CompareCards);
            if (descending) Array.Reverse(hand);
            humanHand.ShowCards(hand, true, !spectatorMode && !busy && IsInteractivePhase && match.Turn == 0);
            fieldHand.ShowCards(match.Field, true, false);
            for (int i = 1; i < seats.Length; i++)
            {
                int seat = SeatAt(i);
                var preview = seats[i].Preview;
                if (preview == null) continue;
                if (IsHandRevealed(seat))
                {
                    var cards = match.Seats[seat].CopyHand();
                    Array.Sort(cards, DaifugoCardEvaluator.CompareCards);
                    preview.ShowCards(cards, true, false);
                }
                else preview.ShowHiddenCards(Mathf.Min(maxCpuPreview, match.Seats[seat].CardCount));
            }
            Canvas.ForceUpdateCanvases();
            Fit(humanHand); Fit(fieldHand);
            for (int i = 1; i < seats.Length; i++) Fit(seats[i].Preview);
        }

        private void UpdateLabels()
        {
            roundText.text = (spectatorMode ? "大富豪 / CPU観戦" : "大富豪") + "     第 " + match.Round + " / " + match.MaxRounds + " 局";
            string state = match.RevolutionActive && match.BackActive ? "革命＋11バック" :
                match.RevolutionActive ? "革命" : match.BackActive ? "11バック" : "通常";
            string suits = "";
            for (int i = 1; i <= 4; i++)
                if ((match.SuitLockMask & (1 << i)) != 0) suits += new CardData((CardSuit)i, CardRank.Three).SuitSymbol;
            rulesText.text = state + (match.Reversed ? "　2 → 3" : "　3 → 2") +
                (suits.Length > 0 ? "　|　" + suits + " 縛り" : "") +
                (match.RankLocked ? "　|　数字縛り" : "") +
                (match.RunEnabled ? "　|　階段 ON" : "") +
                (match.Direction < 0 ? "　|　逆回り" : "") +
                (match.SandBarrierActive ? "　|　砂嵐防止" : "") +
                (match.SingleLeadOnly ? "　|　単体開始" : "") +
                (match.MixedTarget >= 0 ? "　|　" + Name(match.MixedTarget) + " 赤黒指定" : "") +
                (match.DemandTarget >= 0 ? "　|　" + Name(match.DemandTarget) + " " + DaifugoMatch.RankLabel(match.DemandRank) + "指定" : "") +
                (match.IsFlipped(match.Turn) ? "　|　" + Name(match.Turn) + " の強弱反転" : "");
            fieldText.text = match.FieldOwner >= 0 ? Name(match.FieldOwner) + " の場札  /  " + match.Field.Count + " 枚" + (match.FieldIsJoker ? " / JOKER扱い" : "") : "場札なし";
            for (int i = 0; i < seats.Length; i++) SeatView(i).Render(match.Seats[i],
                !busy && IsInteractivePhase && match.Turn == i, match.HasPassed(i),
                match.AbilityRule(i) != null ? match.AbilityRemaining(i) : null, match.AbilityRule(i) != null,
                match.AbilityStatus(i), match.IsDarkened(i));
            RefreshStatus();
        }

        private void UpdateButtons()
        {
            if (UpdateSpectatorButtons()) return;
            bool active = ready && !busy && !navigating && !AbilityMenuOpen && match != null &&
                IsInteractivePhase && match.Turn == 0;
            bool choosing = match != null && match.Phase == DaifugoPhase.Choosing;
            bool exchanging = match != null && match.Phase == DaifugoPhase.Exchanging;
            bool reacting = match != null && match.Phase == DaifugoPhase.Reaction;
            playButton.interactable = active && (exchanging ? match.CanExchange(0, selected.ToArray()) :
                choosing ? match.CanChoose(0, selected.ToArray()) : reacting ? match.CanReact(0, selected.ToArray()) : match.CanPlay(0, selected.ToArray()));
            var playLabel = playButton.GetComponentInChildren<TMP_Text>();
            if (playLabel != null) playLabel.text = exchanging && match.Turn == 0 ?
                "交換 " + selected.Count + "/" + match.ExchangeCount : choosing && match.Turn == 0 ?
                (match.ExtraAction == DaifugoExtraAction.Give ? "渡す" : "捨てる") + " " + selected.Count + "/" + match.ExtraCount : reacting && match.Turn == 0 ? "4止め" : "出す";
            passButton.interactable = active && (reacting || match.CanPass(0));
            var passLabel = passButton.GetComponentInChildren<TMP_Text>();
            if (passLabel != null) passLabel.text = reacting && match.Turn == 0 ? "見送る" : "パス";
            RefreshAbilityButton(active);
            sortButton.interactable = active;
            hintButton.interactable = active;
            nextButton.gameObject.SetActive(match != null && !busy && match.Phase == DaifugoPhase.RoundResult);
            if (nextButton.gameObject.activeSelf)
                nextButton.GetComponentInChildren<TMP_Text>().text = match.Round == match.MaxRounds ? "最終結果" : "次の局";
            for (int i = 0; i < humanHand.Count; i++)
            {
                var v = humanHand.GetCardView(i);
                var button = v.GetComponent<Button>();
                if (button != null) button.interactable = active && (!choosing || match.CanChooseCard(0, v.Card.Id)) &&
                    (!reacting || v.Card.Rank == CardRank.Four);
                bool isSelected = selected.Contains(v.Card.Id);
                if (v.IsSelected != isSelected) v.SetSelected(isSelected);
            }
        }

        private void OnCardClicked(CardView card)
        {
            if (spectatorMode || busy || navigating || AbilityMenuOpen || match == null || !IsInteractivePhase || match.Turn != 0 || AudioSettingsPanel.IsOpen) return;
            int limit = match.Phase == DaifugoPhase.Exchanging ? match.ExchangeCount :
                match.Phase == DaifugoPhase.Choosing ? match.ExtraCount : match.Phase == DaifugoPhase.Reaction ?
                Math.Max(1, match.AbilityRule(0).Threshold) : int.MaxValue;
            if (match.Phase == DaifugoPhase.Choosing && !match.CanChooseCard(0, card.Card.Id) ||
                match.Phase == DaifugoPhase.Reaction && card.Card.Rank != CardRank.Four) return;
            if (selected.Count >= limit && !selected.Contains(card.Card.Id)) return;
            if (!selected.Add(card.Card.Id)) { selected.Remove(card.Card.Id); Sound(deselectSound, selectSound); }
            else Sound(selectSound);
            UpdateButtons();
        }

        /// <summary>表示順のみを入れ替え、選択した物理カードIDを維持する。</summary>
        public void SortHand()
        {
            if (spectatorMode) { CycleSpeed(); return; }
            if (busy || navigating || AbilityMenuOpen || match == null || match.Turn != 0 || !IsInteractivePhase) return;
            descending = !descending;
            var cards = match.Seats[0].CopyHand();
            Array.Sort(cards, DaifugoCardEvaluator.CompareCards);
            if (descending) Array.Reverse(cards);
            humanHand.ReorderCards(cards);
            Sound(sortSound, selectSound); UpdateButtons();
        }

        public void Hint()
        {
            if (spectatorMode) { CyclePerspective(); return; }
            if (busy || navigating || AbilityMenuOpen || match == null || match.Turn != 0 || !IsInteractivePhase) return;
            selected.Clear();
            foreach (int id in (match.Phase == DaifugoPhase.Exchanging ? match.ChooseExchange(0) : match.Phase == DaifugoPhase.Choosing ? DaifugoCpu.ChooseExtra(match, 0) : match.Phase == DaifugoPhase.Reaction ? match.ReactionHint(0) : DaifugoCpu.Choose(match, 0))) selected.Add(id);
            UpdateButtons();
            if (selected.Count == 0 && match.Phase == DaifugoPhase.Playing &&
                DaifugoCpu.TryChooseAbility(match, 0, out var skillIds, out var option))
            {
                foreach (int id in skillIds) selected.Add(id);
                UpdateButtons(); messageText.text = "能力が使えます。能力ボタンから確認してください。"; return;
            }
            if (selected.Count == 0) messageText.text = "出せる札がありません。パスしてください。";
        }

        public void PlaySelected()
        {
            if (spectatorMode) { TogglePlayback(); return; }
            if (busy || navigating || AbilityMenuOpen || match == null) return;
            HideStatus();
            int[] ids = selected.ToArray();
            if (match.CanExchange(0, ids)) StartCoroutine(ResolveRankExchange(0, ids));
            else if (match.CanChoose(0, ids)) StartCoroutine(ResolveExtra(0, ids));
            else if (match.CanReact(0, ids)) StartCoroutine(ResolveReaction(0, ids));
            else if (match.CanPlay(0, ids)) StartCoroutine(ResolveAction(0, ids));
        }
        public void Pass()
        {
            if (spectatorMode) { StepPlayback(); return; }
            if (busy || navigating || AbilityMenuOpen || match == null) return;
            HideStatus();
            if (match.Phase == DaifugoPhase.Reaction && match.Turn == 0) StartCoroutine(ResolveReaction(0, Array.Empty<int>()));
            else if (match.CanPass(0)) StartCoroutine(ResolveAction(0, Array.Empty<int>()));
        }

        /// <summary>配札位置から各席へ順に滑り込ませる。CPUは表示用の伏せ札のみ。</summary>
        private IEnumerator Deal()
        {
            busy = true; selected.Clear();
            if (appearance != null) appearance.SetTemporaryPalette(null, paletteSeconds);
            DrawHands(); UpdateLabels(); UpdateButtons();
            messageText.text = "配札中";
            var hands = new CardHandView[seats.Length];
            for (int i = 0; i < seats.Length; i++) hands[i] = HandView(i);
            foreach (var h in hands) if (h != null) for (int c = 0; c < h.Count; c++) h.SetDealVisibility(c, false);
            Vector3 origin = dealOrigin != null ? dealOrigin.position : fieldHand.transform.position;
            int largest = hands.Max(h => h != null ? h.Count : 0);
            for (int c = 0; c < largest; c++)
                for (int step = 0; step < hands.Length; step++)
                {
                    int i = (step + match.Round - 1) % hands.Length;
                    var h = hands[i];
                    if (h == null || c >= h.Count) continue;
                    h.SlideDealCard(c, origin, dealSeconds, Ease.OutCubic);
                    Sound(dealSound, selectSound);
                    if (dealInterval > 0) yield return new WaitForSecondsRealtime(dealInterval);
                }
            if (dealSeconds > 0) yield return new WaitForSecondsRealtime(dealSeconds);
            yield return PresentAbilityNotices();
            ShowExchangePrompt();
            FinishAnimation();
        }

        /// <summary>合法手をモデルで一度だけ確定し、公開札をアニメーションする。</summary>
        private IEnumerator ResolveAction(int actor, int[] ids)
        {
            bool pass = ids.Length == 0;
            CardData[] shown = pass ? match.Field.ToArray() : Array.ConvertAll(ids, CardData.FromId);
            bool accepted = pass ? match.Pass(actor) : match.Play(actor, ids);
            if (!accepted) yield break;
            busy = true; selected.Clear(); UpdateButtons();
            messageText.text = Name(actor) + (pass ? " がパス" : " が " + shown.Length + " 枚出しました");
            Sound(pass ? passSound : playSound, selectSound);
            if (!pass)
            {
                Vector3 origin = SeatView(actor).transform.position;
                if (IsFocusSeat(actor))
                {
                    for (int i = 0; i < humanHand.Count; i++)
                        if (IsHandRevealed(actor) ? ids.Contains(humanHand.GetCardView(i).Card.Id) : i < ids.Length)
                            humanHand.SlideExchangeOut(i, fieldHand.transform.position, playSeconds, Ease.InCubic);
                    if (playSeconds > 0) yield return new WaitForSecondsRealtime(playSeconds);
                }
                DrawHands();
                // 8切り等でモデルの場が既に空の場合も、提出札だけは短時間表示する。
                if (match.LastFieldCleared)
                {
                    fieldHand.ShowCards(shown, true, false);
                    Canvas.ForceUpdateCanvases(); Fit(fieldHand);
                }
                if (!IsFocusSeat(actor))
                {
                    for (int i = 0; i < fieldHand.Count; i++) fieldHand.SlideDealCard(i, origin, playSeconds, Ease.OutCubic);
                    if (playSeconds > 0) yield return new WaitForSecondsRealtime(playSeconds);
                }
            }
            if (match.LastRevolution || match.LastElevenBack)
            {
                messageText.text = match.LastRevolution ? "革命！" : "11バック！";
                if (!showLocalRuleCutins) Sound(revolutionSound, selectSound);
            }
            else if (match.LastSuitLock || match.LastRankLock) messageText.text = "縛り発動！";
            ApplyStatePalette();
            yield return FinishAction();
        }

        /// <summary>追加操作のカードは選択者の手札から除去し、移動先を演出する。</summary>
        private IEnumerator ResolveExtra(int actor, int[] ids)
        {
            if (!match.CanChoose(actor, ids)) yield break;
            bool give = match.ExtraAction == DaifugoExtraAction.Give;
            int target = match.ExtraTarget;
            busy = true; selected.Clear(); UpdateButtons();
            Vector3 destination = give ? SeatView(target).transform.position : fieldHand.transform.position;
            var hand = HandView(actor);
            if (hand != null)
                for (int i = 0; i < hand.Count; i++)
                    if (IsHandRevealed(actor) ? ids.Contains(hand.GetCardView(i).Card.Id) : i < ids.Length)
                        hand.SlideExchangeOut(i, destination, playSeconds, Ease.InCubic);
            Sound(playSound, selectSound);
            if (playSeconds > 0) yield return new WaitForSecondsRealtime(playSeconds);
            if (!match.ChooseExtra(actor, ids)) { FinishAnimation(); yield break; }
            DrawHands();
            // 7渡しの受け手にもカードが滑り込む。非公開の札は裏面のまま。
            if (give)
            {
                AnimateIncoming(target, actor, ids);
                Sound(dealSound, selectSound);
                if (rankExchangeSeconds > 0) yield return new WaitForSecondsRealtime(rankExchangeSeconds);
            }
            messageText.text = Name(actor) + (give ? " が " + Name(target) + " に " + ids.Length + " 枚渡しました" :
                " が " + ids.Length + " 枚捨てました");
            ApplyStatePalette();
            yield return FinishAction();
        }

        private void ApplyStatePalette()
        {
            if (appearance == null) return;
            TableColorPalette palette = match.RevolutionActive ?
                (match.BackActive ? combinedPalette : revolutionPalette) : (match.BackActive ? backPalette : null);
            if (appearance.TemporaryPalette != palette) appearance.SetTemporaryPalette(palette, paletteSeconds);
        }

        private IEnumerator FinishAction()
        {
            yield return PresentAbilityNotices();
            if (match.LastFallenSeat >= 0)
            {
                // 都落ちを起こした最初の上がりが実プレイヤーのときだけ記録。
                if (!spectatorMode && enableCoinRewards && match.LastFallenSeat != 0 &&
                    match.FinishOrder.Count > 0 && match.FinishOrder[0] == 0)
                    AchievementService.Record(rewardMatchId + ":fall:" + match.Round, AchievementGame.Daifugo,
                        AchievementEvent.OpponentEliminated, identities[0] != null ? identities[0].CharacterId : "", "fall");
                messageText.text = Name(match.LastFallenSeat) + "：都落ち！ 大貧民確定";
                if (!showLocalRuleCutins)
                {
                    Sound(revolutionSound, selectSound);
                    if (rankFallHoldSeconds > 0) yield return new WaitForSecondsRealtime(rankFallHoldSeconds);
                }
            }
            if (match.LastFieldCleared)
            {
                messageText.text = match.LastEightCut ? "8切り！" : match.LastSpadeReturn ? "スペ3返し！" : "場が流れました";
                if (clearHoldSeconds > 0) yield return new WaitForSecondsRealtime(clearHoldSeconds);
                fieldHand.Clear();
            }
            yield return PresentFinishNotices();
            if (match.LastRoundEnded)
            {
                SaveRoundAbilityStatistics(); messageText.text = "第 " + match.Round + " 局 終了"; Sound(roundEndSound, selectSound); }
            ShowAbilityPhasePrompt();
            FinishAnimation();
            // 私的情報は本人だけに表示し、CPU観戦中は全て破棄。
            for (int seat = 0; seat < seats.Length; seat++)
            {
                string report = match.TakePrivateReport(seat);
                if (IsHumanSeat(seat) && !string.IsNullOrEmpty(report))
                {
                    for (int target = 0; target < seats.Length; target++)
                        report = report.Replace("席 " + (target + 1) + "：", Name(target) + "：");
                    ShowPrivateReport(report);
                }
            }
        }

        private void FinishAnimation()
        {
            busy = false;
            ScheduleCpu();
            UpdateLabels(); UpdateButtons();
            if (EventSystem.current != null)
            {
                if (match.Phase == DaifugoPhase.RoundResult) EventSystem.current.SetSelectedGameObject(nextButton.gameObject);
                else if (spectatorMode) EventSystem.current.SetSelectedGameObject(playButton.gameObject);
                else if (match.Turn == 0 && humanHand.Count > 0) EventSystem.current.SetSelectedGameObject(humanHand.GetCardView(0).gameObject);
            }
        }

        /// <summary>局終了後に次局または最終リザルトへ進む。</summary>
        public void Advance()
        {
            if (busy || navigating || match == null || !match.Advance()) return;
            HideStatus();
            nextButton.gameObject.SetActive(false);
            if (match.Phase == DaifugoPhase.Playing || match.Phase == DaifugoPhase.Exchanging) StartCoroutine(Deal());
            else ShowResult();
        }

        private void ShowResult()
        {
            UpdateButtons();
            int[] order = Enumerable.Range(0, seats.Length).OrderByDescending(i => match.Seats[i].Points).ToArray();
            var entries = new MatchResultEntry[order.Length];
            int rank = 1, humanRank = 1;
            for (int i = 0; i < order.Length; i++)
            {
                int seat = order[i];
                if (i > 0 && match.Seats[seat].Points != match.Seats[order[i - 1]].Points) rank = i + 1;
                if (IsHumanSeat(seat)) humanRank = rank;
                var style = identities[seat] != null ? identities[seat].EquippedAppearance : null;
                entries[i] = new MatchResultEntry(rank, Name(seat), match.Seats[seat].Points,
                    style != null ? (rank == 1 && style.HappyIcon != null ? style.HappyIcon : style.NormalIcon) : null, style, IsHumanSeat(seat));
            }
            SettleDaifugoReward(humanRank);
            if (result == null) result = MatchResultPanel.Create(transform, roundText.font);
            result.Show(entries, match.Round, match.MaxRounds, resultCoins, resultBalance, resultSaved, rewardMessage,
                Replay, ReturnToTitle, () => ReturnToSetup(true), () => ReturnToSetup(false));
        }

        /// <summary>同じ選択キャラ・CPU・ルールで新しい試合を開始する。</summary>
        private void Replay()
        {
            if (busy || navigating || match == null || match.Phase != DaifugoPhase.Finished) return;
            if (result != null) result.Hide();
            CreateMatch();
            AudioManager.Instance?.PlayEquippedMatchBgm();
            descending = false;
            StartCoroutine(Deal());
        }
        private void ReturnToTitle() { if (titleLink != null) titleLink.Open(); else ReturnToSelection(); }
        /// <summary>既存卓上の戻るボタンから共通ルール画面へ戻る。</summary>
        public void ReturnToSelection() => ReturnToSetup(false);

        /// <summary>選択されたキャラとルールを維持して、共通準備の指定ページへ戻る。</summary>
        private void ReturnToSetup(bool characters)
        {
            if (busy || navigating) return;
            var setup = activeSetup ?? new MatchSetupData { Game = MatchGameKind.Daifugo, Rounds = settings != null ? settings.Rounds : 8,
                Joker = settings == null || settings.Joker, DaifugoRevolution = settings == null || settings.Revolution,
                DaifugoEightCut = settings == null || settings.EightCut, DaifugoSpadeThree = settings == null || settings.SpadeThree,
                DaifugoRun = settings != null && settings.Run, DaifugoSuitLock = settings != null && settings.SuitLock,
                DaifugoRankLock = settings != null && settings.RankLock, DaifugoElevenBack = settings != null && settings.ElevenBack,
                DaifugoSevenGive = settings != null && settings.SevenGive, DaifugoTenDiscard = settings != null && settings.TenDiscard,
                DaifugoExchange = settings != null && settings.Exchange, DaifugoFall = settings != null && settings.Fall,
                DaifugoAbilities = settings != null && settings.Abilities, DaifugoBonds = settings != null && settings.Bonds, Spectator = spectatorMode };
            string path = string.IsNullOrEmpty(setup.SetupScenePath) ? setupScenePath : setup.SetupScenePath;
            if (!Application.CanStreamedLevelBeLoaded(path))
            { Debug.LogWarning("MatchSetupシーンを確認してください: " + path, this); return; }
            navigationLoader = SceneLoader.Instance;
            if (navigationLoader != null && navigationLoader.IsLoading) return;
            MatchSetupData.Returning = setup;
            MatchSetupData.ReturnToCharacters = characters && activeSetup != null;
            navigating = true;
            try
            {
                if (navigationLoader != null)
                {
                    navigationLoader.LoadingFailed += OnNavigationFailed;
                    if (!navigationLoader.LoadScene(path)) OnNavigationFailed(path);
                }
                else if (SceneManager.LoadSceneAsync(path) == null) OnNavigationFailed(path);
            }
            catch (Exception e) { OnNavigationFailed(path); Debug.LogException(e, this); }
        }

        private void OnNavigationFailed(string path)
        {
            if (navigationLoader != null) navigationLoader.LoadingFailed -= OnNavigationFailed;
            MatchSetupData.Returning = null;
            MatchSetupData.ReturnToCharacters = false;
            navigating = false;
        }

        /// <summary>未登録IDは既存の代替SEを利用する。未登録のままなら無音。</summary>
        private static void Sound(string id, string fallback = null)
        {
            var audio = AudioManager.Instance;
            if (audio == null) return;
            if (!string.IsNullOrEmpty(id) && audio.HasSound(id)) audio.PlaySe(id);
            else if (!string.IsNullOrEmpty(fallback) && audio.HasSound(fallback)) audio.PlaySe(fallback);
        }
    }
}
