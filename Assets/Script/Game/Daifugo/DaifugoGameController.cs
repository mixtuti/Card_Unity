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

            settings = settings.Copy();
            Array.Copy(pending.Characters, identities, identities.Length);
            for (int i = 0; i < seats.Length; i++)
                seats[i].SetIdentity(Name(i) + (i == 0 ? "  (YOU)" : ""), identities[i]);
            CreateMatch();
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
            if (!ready || busy || navigating || match == null || !IsInteractivePhase ||
                AudioSettingsPanel.IsOpen || (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading)) return;
            if (match.Turn != DaifugoMatch.HumanSeat && Time.unscaledTime >= nextCpuAt)
            {
                int actor = match.Turn;
                if (match.Phase == DaifugoPhase.Exchanging) StartCoroutine(ResolveRankExchange(actor, match.ChooseExchange(actor)));
                else if (match.Phase == DaifugoPhase.Choosing) StartCoroutine(ResolveExtra(actor, DaifugoCpu.ChooseExtra(match, actor)));
                else StartCoroutine(ResolveAction(actor, DaifugoCpu.Choose(match, actor)));
            }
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
            var hand = match.Seats[0].CopyHand();
            Array.Sort(hand, DaifugoCardEvaluator.CompareCards);
            if (descending) Array.Reverse(hand);
            humanHand.ShowCards(hand, true, !busy && IsInteractivePhase && match.Turn == 0);
            fieldHand.ShowCards(match.Field, true, false);
            foreach (var seat in seats.Skip(1).Select((view, index) => new { view, index }))
                if (seat.view.Preview != null) seat.view.Preview.ShowHiddenCards(Mathf.Min(maxCpuPreview, match.Seats[seat.index + 1].CardCount));
            Canvas.ForceUpdateCanvases();
            Fit(humanHand); Fit(fieldHand);
            for (int i = 1; i < seats.Length; i++) Fit(seats[i].Preview);
        }

        private void UpdateLabels()
        {
            roundText.text = "大富豪     第 " + match.Round + " / " + match.MaxRounds + " 局";
            string state = match.RevolutionActive && match.BackActive ? "革命＋11バック" :
                match.RevolutionActive ? "革命" : match.BackActive ? "11バック" : "通常";
            string suits = "";
            for (int i = 1; i <= 4; i++)
                if ((match.SuitLockMask & (1 << i)) != 0) suits += new CardData((CardSuit)i, CardRank.Three).SuitSymbol;
            rulesText.text = state + (match.Reversed ? "　2 → 3" : "　3 → 2") +
                (suits.Length > 0 ? "　|　" + suits + " 縛り" : "") +
                (match.RankLocked ? "　|　数字縛り" : "") +
                (match.RunEnabled ? "　|　階段 ON" : "");
            fieldText.text = match.FieldOwner >= 0 ? Name(match.FieldOwner) + " の場札  /  " + match.Field.Count + " 枚" : "場札なし";
            for (int i = 0; i < seats.Length; i++) seats[i].Render(match.Seats[i],
                !busy && IsInteractivePhase && match.Turn == i, match.HasPassed(i),
                match.AbilityRule(i) != null ? match.AbilityRemaining(i) : null, match.AbilityRule(i) != null);
        }

        private void UpdateButtons()
        {
            bool active = ready && !busy && !navigating && match != null &&
                IsInteractivePhase && match.Turn == 0;
            bool choosing = match != null && match.Phase == DaifugoPhase.Choosing;
            bool exchanging = match != null && match.Phase == DaifugoPhase.Exchanging;
            playButton.interactable = active && (exchanging ? match.CanExchange(0, selected.ToArray()) :
                choosing ? match.CanChoose(0, selected.ToArray()) : match.CanPlay(0, selected.ToArray()));
            var playLabel = playButton.GetComponentInChildren<TMP_Text>();
            if (playLabel != null) playLabel.text = exchanging && match.Turn == 0 ?
                "交換 " + selected.Count + "/" + match.ExchangeCount : choosing && match.Turn == 0 ?
                (match.ExtraAction == DaifugoExtraAction.Give ? "渡す" : "捨てる") + " " + selected.Count + "/" + match.ExtraCount : "出す";
            passButton.interactable = active && match.CanPass(0);
            sortButton.interactable = active;
            hintButton.interactable = active;
            nextButton.gameObject.SetActive(match != null && !busy && match.Phase == DaifugoPhase.RoundResult);
            if (nextButton.gameObject.activeSelf)
                nextButton.GetComponentInChildren<TMP_Text>().text = match.Round == match.MaxRounds ? "最終結果" : "次の局";
            for (int i = 0; i < humanHand.Count; i++)
            {
                var v = humanHand.GetCardView(i);
                var button = v.GetComponent<Button>();
                if (button != null) button.interactable = active;
                bool isSelected = selected.Contains(v.Card.Id);
                if (v.IsSelected != isSelected) v.SetSelected(isSelected);
            }
        }

        private void OnCardClicked(CardView card)
        {
            if (busy || navigating || match == null || !IsInteractivePhase || match.Turn != 0 || AudioSettingsPanel.IsOpen) return;
            int limit = match.Phase == DaifugoPhase.Exchanging ? match.ExchangeCount :
                match.Phase == DaifugoPhase.Choosing ? match.ExtraCount : int.MaxValue;
            if (selected.Count >= limit && !selected.Contains(card.Card.Id)) return;
            if (!selected.Add(card.Card.Id)) { selected.Remove(card.Card.Id); Sound(deselectSound, selectSound); }
            else Sound(selectSound);
            UpdateButtons();
        }

        /// <summary>表示順のみを入れ替え、選択した物理カードIDを維持する。</summary>
        public void SortHand()
        {
            if (busy || navigating || match == null || match.Turn != 0 || !IsInteractivePhase) return;
            descending = !descending;
            var cards = match.Seats[0].CopyHand();
            Array.Sort(cards, DaifugoCardEvaluator.CompareCards);
            if (descending) Array.Reverse(cards);
            humanHand.ReorderCards(cards);
            Sound(sortSound, selectSound); UpdateButtons();
        }

        public void Hint()
        {
            if (busy || navigating || match == null || match.Turn != 0 || !IsInteractivePhase) return;
            selected.Clear();
            foreach (int id in (match.Phase == DaifugoPhase.Exchanging ? match.ChooseExchange(0) : match.Phase == DaifugoPhase.Choosing ? DaifugoCpu.ChooseExtra(match, 0) : DaifugoCpu.Choose(match, 0))) selected.Add(id);
            UpdateButtons();
            if (selected.Count == 0) messageText.text = "出せる札がありません。パスしてください。";
        }

        public void PlaySelected()
        {
            if (busy || navigating || match == null) return;
            int[] ids = selected.ToArray();
            if (match.CanExchange(0, ids)) StartCoroutine(ResolveRankExchange(0, ids));
            else if (match.CanChoose(0, ids)) StartCoroutine(ResolveExtra(0, ids));
            else if (match.CanPlay(0, ids)) StartCoroutine(ResolveAction(0, ids));
        }
        public void Pass() { if (!busy && !navigating && match != null && match.CanPass(0)) StartCoroutine(ResolveAction(0, Array.Empty<int>())); }

        /// <summary>配札位置から各席へ順に滑り込ませる。CPUは表示用の伏せ札のみ。</summary>
        private IEnumerator Deal()
        {
            busy = true; selected.Clear();
            if (appearance != null) appearance.SetTemporaryPalette(null, paletteSeconds);
            DrawHands(); UpdateLabels(); UpdateButtons();
            messageText.text = "配札中";
            var hands = new CardHandView[seats.Length]; hands[0] = humanHand;
            for (int i = 1; i < seats.Length; i++) hands[i] = seats[i].Preview;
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
                Vector3 origin = seats[actor].transform.position;
                if (actor == 0)
                {
                    for (int i = 0; i < humanHand.Count; i++)
                        if (ids.Contains(humanHand.GetCardView(i).Card.Id))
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
                if (actor != 0)
                {
                    for (int i = 0; i < fieldHand.Count; i++) fieldHand.SlideDealCard(i, origin, playSeconds, Ease.OutCubic);
                    if (playSeconds > 0) yield return new WaitForSecondsRealtime(playSeconds);
                }
            }
            if (match.LastRevolution || match.LastElevenBack)
            {
                messageText.text = match.LastRevolution ? "革命！" : "11バック！";
                Sound(revolutionSound, selectSound);
            }
            else if (match.LastSuitLock || match.LastRankLock) messageText.text = "縛り発動！";
            ApplyStatePalette();
            yield return PresentAbilityNotices();
            if (match.Phase == DaifugoPhase.Choosing)
            {
                messageText.text = match.ExtraAction == DaifugoExtraAction.Give ?
                    Name(actor) + "：7渡し / " + Name(match.ExtraTarget) + " へ " + match.ExtraCount + " 枚" :
                    Name(actor) + "：10捨て / " + match.ExtraCount + " 枚選択";
                FinishAnimation();
                yield break;
            }
            yield return FinishAction();
        }

        /// <summary>追加操作のカードは選択者の手札から除去し、移動先を演出する。</summary>
        private IEnumerator ResolveExtra(int actor, int[] ids)
        {
            if (!match.CanChoose(actor, ids)) yield break;
            bool give = match.ExtraAction == DaifugoExtraAction.Give;
            int target = match.ExtraTarget;
            busy = true; selected.Clear(); UpdateButtons();
            Vector3 destination = give ? seats[target].transform.position : fieldHand.transform.position;
            if (actor == 0)
            {
                for (int i = 0; i < humanHand.Count; i++)
                    if (ids.Contains(humanHand.GetCardView(i).Card.Id))
                        humanHand.SlideExchangeOut(i, destination, playSeconds, Ease.InCubic);
            }
            else if (seats[actor].Preview != null)
            {
                // CPUの渡し札は伏せたまま移動させる。非公開のカードを表示しない。
                var preview = seats[actor].Preview;
                for (int i = 0; i < Mathf.Min(ids.Length, preview.Count); i++)
                    preview.SlideExchangeOut(i, destination, playSeconds, Ease.InCubic);
            }
            Sound(playSound, selectSound);
            if (playSeconds > 0) yield return new WaitForSecondsRealtime(playSeconds);
            if (!match.ChooseExtra(actor, ids)) { FinishAnimation(); yield break; }
            DrawHands();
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
                messageText.text = Name(match.LastFallenSeat) + "：都落ち！ 大貧民確定";
                Sound(revolutionSound, selectSound);
                if (rankFallHoldSeconds > 0) yield return new WaitForSecondsRealtime(rankFallHoldSeconds);
            }
            if (match.LastFieldCleared)
            {
                messageText.text = match.LastEightCut ? "8切り！" : match.LastSpadeReturn ? "スペ3返し！" : "場が流れました";
                if (clearHoldSeconds > 0) yield return new WaitForSecondsRealtime(clearHoldSeconds);
                fieldHand.Clear();
            }
            if (match.LastRoundEnded)
            {
                SaveRoundAbilityStatistics(); messageText.text = "第 " + match.Round + " 局 終了"; Sound(roundEndSound, selectSound); }
            FinishAnimation();
        }

        private void FinishAnimation()
        {
            busy = false;
            nextCpuAt = Time.unscaledTime + cpuThinkSeconds;
            UpdateLabels(); UpdateButtons();
            if (EventSystem.current != null)
            {
                if (match.Phase == DaifugoPhase.RoundResult) EventSystem.current.SetSelectedGameObject(nextButton.gameObject);
                else if (match.Turn == 0 && humanHand.Count > 0) EventSystem.current.SetSelectedGameObject(humanHand.GetCardView(0).gameObject);
            }
        }

        /// <summary>局終了後に次局または最終リザルトへ進む。</summary>
        public void Advance()
        {
            if (busy || navigating || match == null || !match.Advance()) return;
            nextButton.gameObject.SetActive(false);
            if (match.Phase == DaifugoPhase.Playing || match.Phase == DaifugoPhase.Exchanging) StartCoroutine(Deal());
            else ShowResult();
        }

        private void ShowResult()
        {
            UpdateButtons();
            int[] order = Enumerable.Range(0, seats.Length).OrderByDescending(i => match.Seats[i].Points).ToArray();
            var entries = new MatchResultEntry[order.Length];
            int rank = 1;
            for (int i = 0; i < order.Length; i++)
            {
                int seat = order[i];
                if (i > 0 && match.Seats[seat].Points != match.Seats[order[i - 1]].Points) rank = i + 1;
                var style = identities[seat] != null ? identities[seat].Appearance : null;
                entries[i] = new MatchResultEntry(rank, Name(seat), match.Seats[seat].Points,
                    style != null ? (rank == 1 && style.HappyIcon != null ? style.HappyIcon : style.NormalIcon) : null, style, seat == 0);
            }
            if (result == null) result = MatchResultPanel.Create(transform, roundText.font);
            result.Show(entries, match.Round, match.MaxRounds, 0, 0, false, "通常対戦・報酬は今後追加予定",
                Replay, ReturnToTitle, () => ReturnToSetup(true), () => ReturnToSetup(false));
        }

        /// <summary>同じ選択キャラ・CPU・ルールで新しい試合を開始する。</summary>
        private void Replay()
        {
            if (busy || navigating || match == null || match.Phase != DaifugoPhase.Finished) return;
            if (result != null) result.Hide();
            CreateMatch();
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
                DaifugoAbilities = settings != null && settings.Abilities };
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
