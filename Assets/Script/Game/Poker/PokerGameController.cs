using System.Linq;
using Framework.Achievements;
using Framework.Audio;
using System;
using System.Collections.Generic;
using Game.Cards;
using Framework.Abilities;
using Framework.Abilities.UI;
using Framework.Match;
using Game.Poker.Abilities;
using Game.Statistics;
using Game.Cards.UI;
using Game.Table.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Poker
{
    /// <summary>
    /// 純粋な試合ロジックとUnityの卓UIを接続する。
    /// アイコンやカードのデザイン、保存処理は専用コンポーネントへ任せる。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class PokerGameController : MonoBehaviour
    {
        /// <summary>自分、CPU1、CPU2、CPU3の表示順の席。</summary>
        [Header("席と盤面")]
        [SerializeField]
        private PlayerSeatView[] seats;

        /// <summary>局番号と場のおやつ点の表示。</summary>
        [SerializeField]
        private TMP_Text titleText;

        /// <summary>現在の操作説明と結果の表示。</summary>
        [SerializeField]
        private TMP_Text statusText;

        /// <summary>1点、2点、3点の選択ボタン。</summary>
        [Header("操作ボタン")]
        [SerializeField]
        private Button[] amountButtons;

        /// <summary>交換、公開、次局、再戦を進行するボタン。</summary>
        [SerializeField]
        private Button primaryButton;

        /// <summary>進行ボタンのラベル。</summary>
        [SerializeField]
        private TMP_Text primaryLabel;

        /// <summary>交換札選択を解除するボタン。</summary>
        [SerializeField]
        private Button clearButton;

        /// <summary>現在の局を降りるボタン。</summary>
        [SerializeField]
        private Button foldButton;

        /// <summary>表示順を切り替えるボタン。未指定なら標準の操作欄へ自動生成する。</summary>
        [Header("手札の表示順")]
        [SerializeField]
        private Button sortButton;

        /// <summary>現在の手札の表示順。試合の配札順とは独立する。</summary>
        [SerializeField]
        private PokerHandSortMode sortMode = PokerHandSortMode.Rank;

        /// <summary>大役の演出を表示するか。</summary>
        [Header("勝利・役演出")]
        [SerializeField]
        private bool strongHandEffects = true;

        [SerializeField] private bool strongHandCutins = true;
        [SerializeField] private PokerHandCutinStyle[] strongHandStyles = Array.Empty<PokerHandCutinStyle>();

        /// <summary>大役演出を始める最低の役。</summary>
        [SerializeField]
        private PokerHandRank strongHandThreshold = PokerHandRank.Straight;

        /// <summary>勝利枠を表示するか。</summary>
        [SerializeField]
        private bool winnerEffects = true;

        /// <summary>同じ局の公開演出を重複して再生しないための記録。</summary>
        private int presentedResultRound = -1;

        /// <summary>能力ルールを有効にするか。</summary>
        [Header("キャラクター能力")]
        [SerializeField] private bool enableAbilities;

        /// <summary>仮のキャラクター設定。将来は選択画面から席順に渡す。</summary>
        [SerializeField] private PokerAbilityDefinition[] seatAbilities = new PokerAbilityDefinition[PokerMatch.SeatCount];

        /// <summary>固有能力有効時に連携能力も使用するか。</summary>
        [Header("連携・カットイン")]
        [SerializeField] private bool enableBonds = true;
        /// <summary>調整用の連携設定。未指定なら既定の32組を使用。</summary>
        [SerializeField] private PokerBondCatalog bondCatalog;
        /// <summary>共通カットインプレイヤー。未指定なら演出のみスキップ。</summary>
        [SerializeField] private AbilityCutinPlayer cutinPlayer;
        /// <summary>カットインの表示有無。</summary>
        [SerializeField] private bool showAbilityCutins = true;
        [Tooltip("リソース獲得・使用回数回復のカットインを表示する")]
        [SerializeField] private bool showResourceProgressCutins = true;
        [Tooltip("蓄積・回復カットインの静止時間（秒）")]
        [SerializeField, Min(0f)] private float resourceProgressHoldSeconds = 0.45f;
        /// <summary>決着時に役・勝利演出を見せてからカットインを開始する待機秒数。</summary>
        [SerializeField, Min(0)] private float resultCutinDelay = 0.7f;
        /// <summary>カットインの再生中は進行操作を受け付けない。</summary>
        private bool IsCutinPlaying => dealingCards || exchangingCards || (cutinPlayer != null && cutinPlayer.IsPlaying);
        /// <summary>試合開始時に固定したキャラクターID。専用カットイン画像の検索に使う。</summary>
        private readonly string[] matchCharacterIds = new string[PokerMatch.SeatCount];

        /// <summary>任意発動ボタン。未設定の場合は標準操作欄に生成する。</summary>
        [SerializeField] private Button abilityButton;
        /// <summary>対象・候補を切り替えるボタン。</summary>
        [SerializeField] private Button abilityOptionButton;
        /// <summary>先読み・相手確認など、自分専用情報を表示する任意のテキスト。</summary>
        [SerializeField] private TMP_Text abilityPrivateText;
        /// <summary>能力発動や残り回数を一覧表示する任意のテキスト。</summary>
        [SerializeField] private TMP_Text abilityLogText;

        /// <summary>能力統計を永続化するか。調整用試遊ではOFFにできる。</summary>
        [SerializeField] private bool saveAbilityStatistics = true;

        /// <summary>Easy Saveの統計専用ファイル。</summary>
        [SerializeField] private string abilityStatisticsFile = AbilityStatisticsStore.DefaultFilePath;

        /// <summary>能力を再調整した場合は変更する統計用のバージョン。</summary>
        [SerializeField] private string balanceVersion = "v2";
        [Header("長期戦の能力回数補正")]
        [SerializeField] private MatchUseScaling matchUseScaling = new MatchUseScaling();

        /// <summary>試合開始時のバランスバージョン。試合中に変更しない。</summary>
        private string matchBalanceVersion;

        /// <summary>能力の発動記録をConsoleにも表示するか。</summary>
        [SerializeField] private bool logAbilityActivations = true;

        /// <summary>能力統計の保存処理。</summary>
        private AbilityStatisticsStore abilityStatistics;

        /// <summary>この試合で記録を処理した最後の局。</summary>
        private int recordedAbilityRound = -1;

        /// <summary>開始時の所持点。</summary>
        [Header("ノーマルルール")]
        [SerializeField]
        [Range(1, 1000)]
        private int initialPoints = 20;

        /// <summary>最大局数。</summary>
        [SerializeField]
        [Range(1, 100)]
        private int maxRounds = 8;

        /// <summary>ジョーカーを使用するか。</summary>
        [SerializeField]
        private bool includeJoker = true;

        /// <summary>交換後レイズを有効にするか。</summary>
        [SerializeField]
        private bool allowRaise = true;

        /// <summary>役倍率を有効にするか。</summary>
        [SerializeField]
        private bool useMultiplier = true;

        /// <summary>日本語ラベルを使うか。OFFの場合は英語表示。</summary>
        [SerializeField]
        private bool japaneseText = true;

        /// <summary>現在の試合状態。</summary>
        private PokerMatch match;

        /// <summary>交換予定カードの実IDと表示の対応。</summary>
        private readonly Dictionary<int, CardView> selected = new Dictionary<int, CardView>();

        /// <summary>UI参照が正しく設定されたか。</summary>
        private bool configured;

        /// <summary>フォールド確認待ちか。</summary>
        private bool confirmingFold;

        /// <summary>試合とUIの準備を検証する。</summary>
        private void Awake()
        {
            configured = ValidateReferences();
            // オンライン訪問中はソロの試合・統計・報酬・CPUを一切開始しない。
            var online = Game.Online.OnlineMatchFlow.Current;
            if (online != null && online.IsPokerVisit(gameObject.scene.path))
            {
                bool onlineReady=false;
                try
                {
                    if (configured)
                    {
                        GetComponent<Game.Table.Design.TableAppearanceController>()?.RestoreLocalDesigns(online.Characters);
                        Framework.Audio.AudioManager.Instance?.PlayEquippedMatchBgm();
                        online.ConfigurePokerBalance(bondCatalog,matchUseScaling,rewardPolicy,enableCoinRewards);
                        var table = gameObject.AddComponent<Game.Online.OnlinePokerTable>();
                        table.Initialize(online,seats,titleText,statusText,primaryButton,primaryLabel,
                            amountButtons,clearButton,foldButton,sortButton,abilityButton,abilityOptionButton,
                            animateDeal,dealInterval,dealMoveSeconds,dealEase,dealOrigin,playGameSounds,
                            cutinPlayer,abilityPrivateText,showAbilityCutins,showResourceProgressCutins,resourceProgressHoldSeconds,
                            (numbers,roles)=>ApplyReversalPalette(!showReversalColors ? ReversalVisualState.Normal : numbers ?
                                (roles ? ReversalVisualState.Both : ReversalVisualState.Numbers) :
                                (roles ? ReversalVisualState.Roles : ReversalVisualState.Normal)),goldTwinIcon,silverTwinIcon);
                        onlineReady=true;
                    }
                }
                catch (Exception e) { Debug.LogException(e,this); }
                finally
                {
                    online.ReportPokerTable(onlineReady);
                    configured=false;
                    enabled=false;
                }
                return;
            }
            if (configured) ApplyPendingSetup();
            if (!configured)
            {
                Debug.LogError("PokerGameControllerのUI参照が未設定または重複しています。", this);
                enabled = false;
            }
        }

        /// <summary>UIイベントを購読する。</summary>
        private void OnEnable()
        {
            if (!configured) return;
            if (!spectatorMode) seats[0].HandView.CardClicked += ToggleSelection;
            amountButtons[0].onClick.AddListener(ChooseOne);
            amountButtons[1].onClick.AddListener(ChooseTwo);
            amountButtons[2].onClick.AddListener(ChooseThree);
            primaryButton.onClick.AddListener(Advance);
            clearButton.onClick.AddListener(ClearSelection);
            foldButton.onClick.AddListener(RequestFold);
            EnsureSortButton();
            if (sortButton != null) sortButton.onClick.AddListener(CycleSortMode);
            if (enableAbilities)
            {
                if (abilityButton == null) abilityButton = CreateAbilityButton("AbilityButton");
                if (abilityOptionButton == null) abilityOptionButton = CreateAbilityButton("AbilityOptionButton");
            }
            if (abilityButton != null) abilityButton.onClick.AddListener(UseAbility);
            if (abilityOptionButton != null) abilityOptionButton.onClick.AddListener(CycleAbilityOption);

            BindAbilityStatus();
            if (match != null) Refresh();
        }

        /// <summary>シーンの初期化完了後に試合を開始する。</summary>
        private System.Collections.IEnumerator Start()
        {
            // ローディングのフェード終了まで試合開始を保留する。
            while (Framework.SceneManagement.SceneLoader.Instance != null && Framework.SceneManagement.SceneLoader.Instance.IsLoading)
                yield return null;
            if (configured)
            {
                playback.Paused = spectatorMode && spectatorStartPaused;
                StartMatch();
                if (!spectatorMode)
                    Framework.Customization.MatchStampPanel.Create(this,titleText,(RectTransform)seats[PokerMatch.HumanSeat].transform,
                        ()=>configured&&!spectatorMode&&match!=null&&match.Phase!=PokerPhase.Finished&&!resultShown&&!resultNavigating,
                        ()=>!IsCutinPlaying&&!confirmingFold&&(currentStatusPanel==null||!currentStatusPanel.gameObject.activeSelf),
                        Framework.Customization.MatchStampPanel.Layout.Poker);
                if (spectatorMode) DelaySpectator();
            }
        }

        /// <summary>UIイベントを解除する。</summary>
        private void OnDisable()
        {
            if (Framework.SceneManagement.SceneLoader.Instance != null)
                Framework.SceneManagement.SceneLoader.Instance.LoadingFailed -= OnResultLoadingFailed;
            StopAllCoroutines();
            dealingCards = false;
            exchangingCards = false;
            ClearExchangeSnapshot();
            if (!configured) return;
            UnbindAbilityStatus();
            ResetStatusVisuals();
            if (cutinPlayer != null) cutinPlayer.CancelAll();
            if (saveAbilityStatistics) abilityStatistics?.Save();
            if (!spectatorMode && seats[0] != null && seats[0].HandView != null)
                seats[0].HandView.CardClicked -= ToggleSelection;
            if (amountButtons[0] != null) amountButtons[0].onClick.RemoveListener(ChooseOne);
            if (amountButtons[1] != null) amountButtons[1].onClick.RemoveListener(ChooseTwo);
            if (amountButtons[2] != null) amountButtons[2].onClick.RemoveListener(ChooseThree);
            if (primaryButton != null) primaryButton.onClick.RemoveListener(Advance);
            if (clearButton != null) clearButton.onClick.RemoveListener(ClearSelection);
            if (foldButton != null) foldButton.onClick.RemoveListener(RequestFold);
            if (sortButton != null)
            {
                sortButton.onClick.RemoveListener(CycleSortMode);
                sortButton.gameObject.SetActive(false);
            }
            if (abilityButton != null) { abilityButton.onClick.RemoveListener(UseAbility); abilityButton.gameObject.SetActive(false); }
            if (abilityOptionButton != null) { abilityOptionButton.onClick.RemoveListener(CycleAbilityOption); abilityOptionButton.gameObject.SetActive(false); }
            foreach (PlayerSeatView seat in seats)
                if (seat != null) seat.ClearEffects();
            ResetSelection();
            confirmingFold = false;
        }

        /// <summary>UIの必須参照と席順を検証する。</summary>
        /// <returns>設定が有効か</returns>
        private bool ValidateReferences()
        {
            if (seats == null || seats.Length != 4 || amountButtons == null || amountButtons.Length != 3 ||
                titleText == null || statusText == null || primaryButton == null || primaryLabel == null ||
                clearButton == null || foldButton == null) return false;

            HashSet<CardHandView> unique = new HashSet<CardHandView>();
            foreach (PlayerSeatView seat in seats)
                if (seat == null || !seat.IsConfigured || !unique.Add(seat.HandView)) return false;

            HashSet<Button> buttons = new HashSet<Button> { primaryButton, clearButton, foldButton };
            if (buttons.Count != 3) return false;
            foreach (Button button in amountButtons)
                if (button == null || !buttons.Add(button)) return false;

            if (sortButton != null && buttons.Contains(sortButton)) return false;
            return true;
        }

        /// <summary>初期点数に戻し、新しい試合を始める。</summary>
        private void StartMatch()
        {
            ResetMatchReward();
            InitializePokerPerspective();
            ResetPokerAudio();
            Framework.Audio.AudioManager.Instance?.PlayEquippedMatchBgm();
            animatedDealRound = -1;
            twinSwitchRound = -1;
            ClearExchangeSnapshot();
            ResetSelection();
            confirmingFold = false;
            presentedResultRound = -1;
            recordedAbilityRound = -1;
            matchBalanceVersion = balanceVersion + (matchUseScaling != null && matchUseScaling.Enabled ? "-roundscale" : "");
            PokerAbilitySetData[] sets = null;
            Array.Clear(matchCharacterIds, 0, matchCharacterIds.Length);
            if(activeSetup?.Characters!=null)
                for(int i=0;i<Math.Min(matchCharacterIds.Length,activeSetup.Characters.Length);i++)
                    if(activeSetup.Characters[i]!=null)matchCharacterIds[i]=activeSetup.Characters[i].CharacterId;
            for (int i = 0; i < matchCharacterIds.Length; i++)
                if (seatAbilities != null && i < seatAbilities.Length && seatAbilities[i] != null)
                    matchCharacterIds[i] = seatAbilities[i].CreateSnapshot().CharacterId;
            if (enableAbilities)
            {
                sets = new PokerAbilitySetData[PokerMatch.SeatCount];
                for (int i = 0; i < sets.Length; i++)
                    if (seatAbilities != null && i < seatAbilities.Length && seatAbilities[i] != null)
                    {
                        sets[i] = seatAbilities[i].CreateSnapshot();
                        matchCharacterIds[i] = sets[i].CharacterId;
                    }

                if (saveAbilityStatistics && abilityStatistics == null)
                {
                    string file = spectatorMode ? spectatorStatisticsFile : abilityStatisticsFile;
                    if (spectatorMode && string.Equals(file, abilityStatisticsFile, StringComparison.OrdinalIgnoreCase))
                        Debug.LogError("観戦統計と通常統計の保存先が同じため、観戦統計を保存しません。", this);
                    else abilityStatistics = new AbilityStatisticsStore(file);
                }
            }
            PokerBondRule[] bonds = enableAbilities && enableBonds
                ? (bondCatalog != null ? bondCatalog.CreateSnapshot() : PokerBondPresets.Create()) : null;
            match = new PokerMatch(initialPoints, maxRounds, includeJoker, allowRaise, useMultiplier,
                abilitySets: sets, bondRules: bonds, allCpu: spectatorMode, useScaling: matchUseScaling);
            playback.ResetClock(Time.unscaledTime);
            Refresh();
        }

        /// <summary>参加料またはレイズの1点を選択する。</summary>
        private void ChooseOne()
        {
            if (spectatorMode)
            {
                if (sortButton == null) CyclePokerPerspective(); else TogglePokerHands();
                return;
            }
            ChooseAmount(1);
        }

        /// <summary>参加料またはレイズの2点を選択する。</summary>
        private void ChooseTwo()
        {
            if (spectatorMode) { TogglePokerHands(); return; }
            ChooseAmount(2);
        }

        /// <summary>参加料またはレイズの3点を選択する。</summary>
        private void ChooseThree() => ChooseAmount(3);

        /// <summary>参加料またはレイズを確定する。</summary>
        /// <param name="amount">支払う点数</param>
        private void ChooseAmount(int amount)
        {
            if (AudioSettingsPanel.IsOpen) return;
            if (spectatorMode || IsCutinPlaying || match == null || confirmingFold) return;
            bool raising = match.Phase == PokerPhase.Raise;
            bool changed = match.Phase == PokerPhase.Bet ? match.Bet(amount) : match.Raise(amount);
            if (changed)
            {
                if (raising && amount > 0) PokerSe("se.poker.raise");
                Refresh();
            }
        }

        /// <summary>現在の局面に応じてメイン操作を実行する。</summary>
        private void Advance()
        {
            if (AudioSettingsPanel.IsOpen) return;
            if (spectatorMode) { ToggleSpectatorPause(); return; }
            if (IsCutinPlaying || match == null) return;

            if (confirmingFold)
            {
                confirmingFold = false;
                ResetSelection();
                if (match.Fold()) { PokerSe("se.poker.fold"); Refresh(); }
                return;
            }

            bool changed = false;

            switch (match.Phase)
            {
                case PokerPhase.Exchange:
                    changed = match.Exchange(new List<int>(selected.Keys));
                    break;
                case PokerPhase.AfterExchange:
                    changed = match.FinishExchange();
                    break;
                case PokerPhase.Raise:
                    changed = match.Raise(0);
                    break;
                case PokerPhase.Result:
                    changed = match.Advance();
                    break;
                case PokerPhase.Finished:
                    StartMatch();
                    return;
            }

            if (changed) Refresh();
        }

        /// <summary>手札の選択を切り替える。CardViewのクリック・決定から呼ばれる。</summary>
        /// <param name="view">操作したカード</param>
        private void ToggleSelection(CardView view)
        {
            if (AudioSettingsPanel.IsOpen) return;
            if (spectatorMode || IsCutinPlaying || match == null || (match.Phase != PokerPhase.Exchange && match.Phase != PokerPhase.AfterExchange) || match.MustChooseAbility || confirmingFold ||
                view == null || !view.Card.IsValid || !view.IsFaceUp) return;

            int id = view.Card.Id;
            if (selected.Remove(id))
            {
                view.SetSelected(false);
                PokerSe("se.card.deselect");
            }
            else if (selected.Count < match.HumanSelectionLimit)
            {
                selected.Add(id, view);
                view.SetSelected(true);
                PokerSe("se.card.select");
            }

            RefreshControls(false);
        }

        /// <summary>すべての選択を解除するか、フォールド確認を取り消す。</summary>
        private void ClearSelection()
        {
            if (AudioSettingsPanel.IsOpen) return;
            if (spectatorMode) { StepSpectator(); return; }
            if (IsCutinPlaying || match == null) return;

            if (confirmingFold)
            {
                confirmingFold = false;
            }
            else
            {
                if (selected.Count > 0) PokerSe("se.card.deselect");
                ResetSelection();
            }

            RefreshControls(true);
        }

        /// <summary>表示の選択状態を消す。再配札や局面変更時にも使用する。</summary>
        private void ResetSelection()
        {
            foreach (CardView view in selected.Values)
                if (view != null) view.SetSelected(false, false);
            selected.Clear();
        }

        /// <summary>誤操作防止のため、フォールドの確認表示を開く。</summary>
        private void RequestFold()
        {
            if (AudioSettingsPanel.IsOpen) return;
            if (spectatorMode) { CycleSpectatorSpeed(); return; }
            if (IsCutinPlaying || match == null || !match.CanFold) return;
            confirmingFold = true;
            RefreshControls(true);
        }

        /// <summary>全員の表示を現在の局面に同期する。</summary>
        private void Refresh()
        {
            // 同じ局で手札の内容が変化した場合だけ、確定済みの結果を演出してから同期する。
            if (TryAnimateExchange()) return;
            RefreshImmediate();
        }

        /// <summary>ゲームの確定状態を描画し、結果・能力・音声を提示する。</summary>
        /// <param name="exchangeAnimated">交換SEを既に再生したか。</param>
        private void RefreshImmediate(bool exchangeAnimated = false)
        {
            ResetSelection();
            confirmingFold = false;
            bool revealed = match.Phase == PokerPhase.Result || match.Phase == PokerPhase.Finished;
            HashSet<int> leaders = match.Phase == PokerPhase.Finished ? new HashSet<int>(match.GetLeaders()) : null;
            bool playResultEffects = match.Phase == PokerPhase.Result && presentedResultRound != match.Round;
            if (playResultEffects)
            {
                presentedResultRound = match.Round;
                // 公開決着時に成立した実プレイヤーの役だけを記録。降り・観戦・フォールド決着は対象外。
                var human = match.Seats[PokerMatch.HumanSeat];
                if (!spectatorMode && enableCoinRewards && !match.FoldWin && human.Active && !human.Folded)
                    AchievementService.Record(rewardMatchId + ":hand:" + match.Round, AchievementGame.Poker,
                        AchievementEvent.PokerHand, matchCharacterIds[PokerMatch.HumanSeat], human.FinalRank.ToString());
            }
            RecordAbilityRound();
            RefreshAbilityLog();
            RefreshReversalAppearance();
            RefreshPokerAudio(exchangeAnimated);

            for (int i = 0; i < seats.Length; i++)
            {
                PokerSeat seat = match.Seats[i];
                CardHandView hand = seats[i].HandView;
                string detail;
                PokerHandValue value = default(PokerHandValue);
                bool showFace = seat.Active && !seat.Folded && (revealed || (spectatorMode ? IsPokerSpectatorHandVisible(i) : i == 0));

                if (showFace)
                {
                    CardData[] cards = seat.CopyHand();
                    hand.ShowCards(PokerHandOrder.Sort(cards, sortMode), true, !spectatorMode && i == 0 && (match.Phase == PokerPhase.Exchange || match.Phase == PokerPhase.AfterExchange) && !match.MustChooseAbility);
                    value = match.EvaluateSeatHand(i);
                    detail = DescribeHand(value);
                    if (!match.CanSeatWin(i)) detail += "（上がり条件未達）";
                }
                else if (seat.Active)
                {
                    hand.ShowHiddenCards(seat.CardCount);
                    detail = seat.Folded ? T("フォールド", "FOLD") : T("伏せ札", "Hidden");
                }
                else
                {
                    hand.Clear();
                    detail = T("脱落", "OUT");
                }

                if (seat.Active && (revealed || match.Phase == PokerPhase.Raise))
                    detail += T("　交換 ", "  Draw ") + seat.ExchangeCount + T("枚", "");

                if (revealed && seat.Won)
                    detail = T("勝利！  ", "WIN!  ") + (match.FoldWin ? T("フォールド決着", "Fold win") : detail);

                if (leaders != null && leaders.Contains(i)) detail = T("総合優勝！  ", "CHAMPION!  ") + detail;

                int delta = seat.Points - seat.RoundStartPoints;
                string score = seat.Points + T("点", " pts");
                if (revealed) score += " (" + (delta >= 0 ? "+" : "") + delta + ")";
                if (revealed && abilityLogText == null)
                {
                    foreach (PokerAbilityRoundRecord record in match.Abilities.Records)
                        if (record.SeatIndex == i && record.Activated)
                            detail += " / " + record.DisplayName + " " + FormatAbilityDelta(record);
                    foreach (PokerBondRoundRecord record in match.Bonds.Records)
                        if (record.Activated && (record.FirstSeat == i || record.SecondSeat == i))
                            detail += " / " + record.DisplayName;
                }
                PresentSeatStatusAppearance(i);
                seats[i].Present(score, detail);
                seats[i].PresentLocalTitle(!spectatorMode && i == PokerMatch.HumanSeat);
                bool champion = leaders != null && leaders.Contains(i);
                bool won = match.Phase == PokerPhase.Result && seat.Won;
                seats[i].PresentWinner(winnerEffects && won, winnerEffects && champion);

                if (match.Phase != PokerPhase.Result || playResultEffects)
                    seats[i].HideStrongHand();

                if (playResultEffects && strongHandEffects && showFace && !match.FoldWin &&
                    value.Rank >= strongHandThreshold)
                {
                    if (strongHandCutins && cutinPlayer != null && cutinPlayer.CanPlay)
                        PublishStrongHandCutin(i, value);
                    else
                    {
                        seats[i].ShowStrongHand(DescribeHand(value));
                        PlayStrongHandSound(value);
                    }
                }
            }

            CaptureExchangeSnapshot();
            RefreshControls(true);
            if (animateDeal && match.Phase == PokerPhase.Bet && animatedDealRound != match.Round)
            {
                animatedDealRound = match.Round;
                StartCoroutine(AnimateDeal());
                return;
            }
            if (match.Phase == PokerPhase.Bet) PublishTwinSwitch();
            PublishAbilityCutins(playResultEffects);
            PresentMatchReward();
        }

        /// <summary>固有・連携の通知を消費し、現在の席の名前とアイコンから表示データを組み立てる。</summary>
        private void PublishStrongHandCutin(int seatIndex, PokerHandValue value)
        {
            PokerHandCutinStyle style = null;
            foreach (PokerHandCutinStyle item in strongHandStyles)
                if (item != null && item.Rank == value.Rank) { style = item; break; }
            Color color = style != null ? style.Highlight : PokerHandCutinStyle.DefaultColor(value.Rank);
            var notice = new AbilityActivation(match.Round, "hand:" + value.Rank, DescribeHand(value), seatIndex);
            var request = new AbilityCutinRequest(notice, seats[seatIndex].PlayerName, seats[seatIndex].PlayerIcon,
                actorId: matchCharacterIds[seatIndex], categoryOverride: T("大役成立", "SPECIAL HAND"),
                highlightOverride: color, soundOverride: style != null ? style.Sound : null,
                holdOverride: style != null ? style.HoldSeconds : (value.Rank >= PokerHandRank.RoyalFlush ? 1.5f : 1f),
                actorBlackened: IsSeatBlackened(seatIndex), actorAppearance: GetSeatAppearance(seatIndex));
            cutinPlayer.Enqueue(request);
        }

        /// <summary>確定済みの能力通知を順に表示する。</summary>
        private void PublishAbilityCutins(bool result)
        {
            bool first = true;
            while (match.Activations.TryTake(out AbilityActivation activation))
            {
                if (activation.IsProgress && !showResourceProgressCutins) continue;
                if (!showAbilityCutins || cutinPlayer == null || !cutinPlayer.CanPlay)
                {
                    PokerSe(activation.IsBond ? "se.cutin.bond" : "se.cutin.ability");
                    continue;
                }
                if (activation.ActorSeat < 0 || activation.ActorSeat >= seats.Length) continue;
                PlayerSeatView actor = seats[activation.ActorSeat];
                PlayerSeatView partner = activation.PartnerSeat >= 0 && activation.PartnerSeat < seats.Length
                    ? seats[activation.PartnerSeat] : null;
                var request = new AbilityCutinRequest(activation, actor.PlayerName, actor.PlayerIcon,
                    partner != null ? partner.PlayerName : "", partner != null ? partner.PlayerIcon : null,
                    matchCharacterIds[activation.ActorSeat], partner != null ? matchCharacterIds[activation.PartnerSeat] : "",
                    categoryOverride: activation.Kind == AbilityNotificationKind.ResourceGain ? T("リソース獲得", "RESOURCE GAIN") :
                        activation.Kind == AbilityNotificationKind.Recovery ? T("回数回復", "RECOVERY") : null,
                    holdOverride: activation.IsProgress ? (float?)resourceProgressHoldSeconds : null,
                    actorBlackened: IsSeatBlackened(activation.ActorSeat),
                    partnerBlackened: partner != null && IsSeatBlackened(activation.PartnerSeat),
                    actorAppearance: GetSeatAppearance(activation.ActorSeat),
                    partnerAppearance: partner != null ? GetSeatAppearance(activation.PartnerSeat) : null);
                cutinPlayer.Enqueue(request, first && result ? resultCutinDelay : 0f);
                first = false;
            }
        }

        /// <summary>決着済みの局を一度だけ統計に反映する。UIの再描画では重複記録しない。</summary>
        private void RecordAbilityRound()
        {
            if (match.Phase != PokerPhase.Result || recordedAbilityRound == match.Round) return;
            if(spectatorMode)
            {
                AchievementMatchFacts.RecordSpectatedRound(rewardMatchId,AchievementGame.Poker,match.Round,
                    !match.FoldWin&&match.Seats.Any(s=>s.Active&&!s.Folded&&s.FinalRank==PokerHandRank.RoyalFlush)?"royal":null,
                    !match.FoldWin&&match.Seats.Any(s=>s.Active&&!s.Folded&&s.FinalRank==PokerHandRank.FiveOfAKind)?"five":null);
            }
            if(!spectatorMode&&enableCoinRewards)
            {
                var h=match.Seats[PokerMatch.HumanSeat]; bool won=h.Won;
                var batch=new AchievementRoundBatch(rewardMatchId,AchievementGame.Poker,matchCharacterIds[PokerMatch.HumanSeat],match.Round,match.MaxRounds,won);
                batch.BeforeScores=match.Seats.Select(s=>s.RoundStartPoints).ToArray();
                batch.Lost=!won&&match.Seats.Any(s=>s.Won);
                bool shown=h.Active&&!h.Folded&&!match.FoldWin&&match.Abilities.CanWin(PokerMatch.HumanSeat,h.CopyHand());
                bool defeated=shown&&!won&&batch.Lost;
                batch.Feature("maxDrawWin",won&&h.ExchangeLimitAtAction>0&&h.ExchangeCount==h.ExchangeLimitAtAction);
                batch.Feature("oneDrawMiracle",h.ExchangeCount==1&&(h.AfterExchangeRank==PokerHandRank.Straight||h.AfterExchangeRank==PokerHandRank.Flush));
                batch.Feature("highToFull",h.ExchangeCount>0&&h.BeforeExchangeRank==PokerHandRank.HighCard&&h.AfterExchangeRank>=PokerHandRank.FullHouse);
                batch.Feature("closeHandWin",won&&shown&&match.Seats.Any(s=>s!=h&&s.Active&&!s.Folded&&!s.Won&&s.FinalRank==h.FinalRank));
                batch.Feature("raisedWin",won&&h.RaiseAmount>0);
                batch.Feature("maxRaiseLoss",batch.Lost&&h.RaiseAmount>0&&h.RaiseAmount==h.RaiseLimitAtAction);
                batch.Feature("highCard",shown&&h.FinalRank==PokerHandRank.HighCard);
                batch.Feature("fullLoss",defeated&&h.FinalRank==PokerHandRank.FullHouse);
                batch.Feature("fourLoss",defeated&&h.FinalRank==PokerHandRank.FourOfAKind);
                batch.Feature("royalLoss",defeated&&h.FinalRank==PokerHandRank.RoyalFlush);
                batch.Feature("weakerDrawLoss",batch.Lost&&h.ExchangeCount>0&&h.AfterExchangeRank<h.BeforeExchangeRank);
                batch.Feature("broke",h.RoundStartPoints>0&&h.Points==0);
                batch.Feature("lastPlace",match.Seats.All(s=>s==h||s.Points>h.Points));
                batch.Feature("lowBalance",h.RoundStartPoints>0&&h.RoundStartPoints<=Math.Max(1,initialPoints*AchievementService.Catalog.ComebackLowPointsPercent/100));
                batch.Feature("noDrawStrictWin",won&&shown&&h.TotalDrawn==0);
                batch.Feature("highWin",won&&!match.FoldWin&&h.FinalRank==PokerHandRank.HighCard);
                batch.Feature("foldWin",won&&match.FoldWin);
                batch.Feature("noDrawWin",won&&!match.FoldWin&&h.ExchangeCount==0);
                batch.Feature("noDrawFullHouse",h.Active&&!h.Folded&&!match.FoldWin&&h.ExchangeCount==0&&h.FinalRank>=PokerHandRank.FullHouse);
                batch.Feature("fiveDraw",h.TotalDrawn>=5);
                batch.Feature("abilityImprovedWin",won&&h.ExtraDrawImproved);
                batch.Feature("onePointWin",won&&h.RoundStartPoints==1);
                batch.Feature("reverseNumberWin",won&&match.ReverseNumbers);
                batch.Feature("reverseRoleWin",won&&match.ReverseRoles);
                batch.Feature("doubleReverseWin",won&&match.ReverseNumbers&&match.ReverseRoles);
                batch.Feature("tieWin",won&&System.Linq.Enumerable.Count(match.Seats,p=>p.Won)>1);
                batch.Feature("royalNoJoker",h.Active&&!h.Folded&&!match.FoldWin&&h.FinalRank==PokerHandRank.RoyalFlush&&!System.Linq.Enumerable.Any(h.CopyHand(),c=>c.IsJoker));
                batch.Feature("winFlush",won&&!match.FoldWin&&h.FinalRank==PokerHandRank.Flush);
                batch.Feature("winWithJoker",won&&!match.FoldWin&&System.Linq.Enumerable.Any(h.CopyHand(),c=>c.IsJoker));
                foreach(var record in match.Abilities.Records)
                    if(record.SeatIndex==PokerMatch.HumanSeat)
                    {
                        batch.Ability(record.AbilityId,record.Activated?1:0,record.ResourceGained,record.ResourceSpent,record.Recovered);
                        if(record.Activated)
                        {
                            batch.Add(AchievementEvent.CharacterAbilityEffect,record.AbilityId);
                            batch.Add(AchievementEvent.CharacterAbilityPoints,record.AbilityId,Math.Max(0,record.SelfDelta));
                            batch.Add(AchievementEvent.CharacterOpponentLoss,record.AbilityId,Math.Max(0,-record.OtherDelta));
                        }
                        if(record.ResourceAtCapacity)batch.Add(AchievementEvent.CharacterResourcePeak,"full");
                    }
                foreach(var bond in match.Bonds.Records)
                    if(bond.Activated&&(bond.FirstSeat==PokerMatch.HumanSeat||bond.SecondSeat==PokerMatch.HumanSeat))batch.Bond(bond.BondId,1);
                batch.Commit();
            }
            recordedAbilityRound = match.Round;
            foreach (PokerAbilityRoundRecord record in match.Abilities.Records)
            {
                if (saveAbilityStatistics && abilityStatistics != null)
                    abilityStatistics.Record("poker", record.CharacterId, record.AbilityId,
                        !spectatorMode && record.SeatIndex == PokerMatch.HumanSeat, record.OwnerWon, record.Eligible,
                        record.Blocked, record.Activated, record.SelfDelta, record.OtherDelta, matchBalanceVersion, record.ResourceGained, record.ResourceSpent, record.Recovered);
                if (logAbilityActivations && record.Activated)
                    Debug.Log($"[Poker Ability] Round {record.Round} / Seat {record.SeatIndex + 1} / {record.DisplayName} {FormatAbilityDelta(record)}", this);
            }
            foreach (PokerBondRoundRecord record in match.Bonds.Records)
            {
                // ペアを1件として保存し、固有能力とIDを区別する。
                if (saveAbilityStatistics && abilityStatistics != null)
                    abilityStatistics.Record("poker", "bond:" + record.BondId, "bond:" + record.BondId,
                        !spectatorMode && (record.FirstSeat == PokerMatch.HumanSeat || record.SecondSeat == PokerMatch.HumanSeat),
                        record.EitherWon, record.Eligible, record.Blocked, record.Activated,
                        record.FirstDelta, record.SecondDelta, matchBalanceVersion);
                if (logAbilityActivations && record.Activated)
                    Debug.Log($"[Poker Bond] Round {record.Round} / {record.DisplayName} / {record.Detail}", this);
            }
            if (saveAbilityStatistics) abilityStatistics?.Save();
        }

        /// <summary>能力一覧または発動結果を任意の専用欄に表示する。</summary>
        private void RefreshAbilityLog()
        {
            if (abilityLogText == null) return;
            List<string> lines = new List<string>();
            bool settled = match.Phase == PokerPhase.Result || match.Phase == PokerPhase.Finished;
            for (int i = 0; i < PokerMatch.SeatCount; i++)
            {
                string description = match.Abilities.Describe(i, match.Round, settled);
                if (!string.IsNullOrEmpty(description))
                    lines.Add(seats[i].PlayerName + " : " + description);
            }
            if (settled)
                foreach (PokerAbilityRoundRecord record in match.Abilities.Records)
                    if (record.Activated || record.ResourceGained > 0 || record.Recovered > 0)
                        lines.Add(seats[record.SeatIndex].PlayerName + "：" + record.DisplayName + " " +
                            (record.Activated ? FormatAbilityDelta(record) : "") +
                            (record.ResourceGained > 0 ? " 蓄積+" + record.ResourceGained : "") +
                            (record.Recovered > 0 ? " 回数回復+" + record.Recovered : ""));
            var names = new string[seats.Length];
            for (int i = 0; i < names.Length; i++) names[i] = seats[i].PlayerName;
            lines.AddRange(match.Bonds.Describe(match.Seats, match.Round, settled, names));
            if (settled)
                foreach (PokerBondRoundRecord record in match.Bonds.Records)
                    if (record.Activated)
                        lines.Add(seats[record.FirstSeat].PlayerName + " × " + seats[record.SecondSeat].PlayerName + "：" +
                            record.DisplayName + " " + record.Detail);
            abilityLogText.text = string.Join("\n", lines);
        }

        /// <summary>発動による実際の増減を表示する。</summary>
        /// <param name="record">能力発動記録</param>
        /// <returns>自身と他者の点数増減</returns>
        private static string FormatAbilityDelta(PokerAbilityRoundRecord record)
        {
            string label = record.SelfDelta != 0 ? "自身 " + record.SelfDelta.ToString("+0;-0;0") : "";
            if (record.OtherDelta != 0)
                label += (label.Length > 0 ? " / " : "") + "他 " + record.OtherDelta.ToString("+0;-0;0");
            return string.IsNullOrEmpty(label) ? "発動" : label;
        }

        /// <summary>Inspectorで保存済み統計をConsoleに出力する。</summary>
        [ContextMenu("Print Ability Statistics")]
        private void PrintAbilityStatistics()
        {
            // メモリ上の値ではなく、保存されたファイルを再読込して検証する。
            string file = spectatorMode
                ? spectatorStatisticsFile
                : abilityStatisticsFile;

            var store = new AbilityStatisticsStore(file);
            Debug.Log($"[Ability Stats] 保存ファイル: {file} / 読込正常: {store.IsWritable} / 保存キーあり: {store.HasSavedData} / 保存済み行数: {store.Data.Entries.Count} / 保存先: {Application.persistentDataPath}", this);
            foreach (AbilityStatisticEntry entry in store.Data.Entries)
            {
                if (entry == null || entry.GameId != "poker") continue;
                Debug.Log($"[Ability Stats] {entry.BalanceVersion} / {entry.CharacterId}/{entry.AbilityId} ({(entry.IsHuman ? "Human" : "CPU")}) " +
                    $"参加={entry.ParticipatingRounds}, 勝利={entry.RoundWins}, 条件成立={entry.EligibleCount}, " +
                    $"発動={entry.ActivatedCount}, 制限={entry.BlockedCount}, 発動局勝利={entry.ActivatedWinCount}, " +
                    $"自身増減={entry.SelfPointsDelta}, 他者増減={entry.OtherPointsDelta}, 蓄積={entry.ResourceGained}, 消費={entry.ResourceSpent}, 回復={entry.Recovered}", this);
            }
        }

        /// <summary>現在の局面に応じてボタンと案内を切り替える。</summary>
        /// <param name="moveFocus">EventSystemのフォーカスを移すか</param>
        private void RefreshControls(bool moveFocus)
        {
            if (spectatorMode) { RefreshSpectatorControls(); RefreshAbilityStatus(); return; }
            int limit = match.Phase == PokerPhase.Bet ? match.MaxBet : match.MaxRaise;
            bool amountsVisible = !confirmingFold && (match.Phase == PokerPhase.Bet || match.Phase == PokerPhase.Raise);

            for (int i = 0; i < amountButtons.Length; i++)
            {
                Button button = amountButtons[i];
                button.gameObject.SetActive(amountsVisible);
                button.interactable = i < limit;
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = (match.Phase == PokerPhase.Raise ? "+" : "") + (i + 1) + T("点", " pt");
            }

            primaryButton.gameObject.SetActive(match.Phase != PokerPhase.Bet || confirmingFold);
            clearButton.gameObject.SetActive((match.Phase == PokerPhase.Exchange || match.Phase == PokerPhase.AfterExchange) && !match.MustChooseAbility || confirmingFold);
            primaryButton.interactable = !match.MustChooseAbility;
            clearButton.interactable = true;
            foldButton.gameObject.SetActive(match.CanFold && !confirmingFold);
            TMP_Text clearLabel = clearButton.GetComponentInChildren<TMP_Text>(true);
            if (clearLabel != null) clearLabel.text = confirmingFold ? T("取り消し", "Cancel") : T("選択解除", "Clear");
            TMP_Text foldLabel = foldButton.GetComponentInChildren<TMP_Text>(true);
            if (foldLabel != null) foldLabel.text = T("降りる", "Fold");

            titleText.text = T("ポーカー", "POKER") + $"  {match.Round}/{match.MaxRounds}  |  " + T("場 ", "Pot ") + match.Pot;

            if (confirmingFold)
            {
                primaryLabel.text = T("降りる（確定）", "Confirm fold");
                statusText.text = T("参加料は戻りません。降りますか？", "Your paid points will not return. Fold?");
            }
            else
            {
                switch (match.Phase)
                {
                    case PokerPhase.Bet:
                        statusText.text = T("手札を確認して参加料を選択", "Check your hand and choose entry points");
                        break;
                    case PokerPhase.Exchange:
                        primaryLabel.text = selected.Count == 0 ? T("交換せず進む", "Stand pat") : T("交換する", "Exchange");
                        statusText.text = T("交換するカードを選択 ", "Select cards to exchange ") +
                            $"{selected.Count}/{match.HumanDrawLimit}  |  " + T("山札 ", "Deck ") + match.RemainingCards;
                        break;
                    case PokerPhase.AfterExchange:
                        primaryLabel.text = "能力を使わず進む";
                        statusText.text = "能力用の札を選択して発動、または次へ";
                        break;
                    case PokerPhase.Raise:
                        primaryLabel.text = T("追加せず公開", "Check / Reveal");
                        statusText.text = T("追加のおやつを賭ける？", "Raise or reveal?");
                        break;
                    case PokerPhase.Result:
                        primaryLabel.text = T("次へ", "Next");
                        statusText.text = (string.IsNullOrEmpty(WinnerNames(false)) ? "勝者なし" : WinnerNames(false) + T(" 勝利！", " win!")) + T(" 配当 ", " Prize ") + match.LastPrize +
                            (match.LastBonus > 0 ? T("（役ボーナス +", " (bonus +") + match.LastBonus + ")" : "");
                        break;
                    case PokerPhase.Finished:
                        primaryLabel.text = T("もう一度遊ぶ", "Play again");
                        statusText.text = T("総合優勝：", "Champion: ") + WinnerNames(true);
                        break;
                }
            }

            bool showPrivate = !confirmingFold && match.Phase != PokerPhase.Result && match.Phase != PokerPhase.Finished;
            if (abilityPrivateText != null) abilityPrivateText.text = showPrivate ? match.AbilityPrivateInfo : "";
            else if (showPrivate && !string.IsNullOrEmpty(match.AbilityPrivateInfo))
                statusText.text += "\n" + match.AbilityPrivateInfo;
            if (!string.IsNullOrEmpty(match.PublicAbilityInfo)) statusText.text += "\n" + match.PublicAbilityInfo;
            AppendReversalTitle();
            RefreshAbilityButtons();
            RefreshAbilityStatus();
            if (sortButton != null)
            {
                sortButton.gameObject.SetActive(!confirmingFold);
                TMP_Text label = sortButton.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = T("並び替え：", "Sort: ") + SortLabel();
            }

            if (moveFocus && EventSystem.current != null)
            {
                Button target = confirmingFold ? clearButton :
                    (match.Phase == PokerPhase.Bet ? amountButtons[0] : primaryButton);
                if (target.gameObject.activeInHierarchy && target.interactable)
                    EventSystem.current.SetSelectedGameObject(target.gameObject);
            }
        }

        /// <summary>任意能力を発動する。無効な選択では消費しない。</summary>
        public void UseAbility()
        {
            if (AudioSettingsPanel.IsOpen) return;
            if (spectatorMode) return;
            if (spectatorMode || IsCutinPlaying || match == null || confirmingFold) return;
            if (match.UseHumanAbility(new List<int>(selected.Keys))) Refresh();
            else statusText.text = "能力の対象または交換札を選択してください。";
        }

        /// <summary>能力の候補を切り替える。</summary>
        public void CycleAbilityOption()
        {
            if (AudioSettingsPanel.IsOpen) return;
            if (spectatorMode) return;
            if (spectatorMode || IsCutinPlaying || match == null || confirmingFold) return;
            match.CycleAbilityOption();
            RefreshControls(false);
        }

        /// <summary>現在の能力ボタン表示を更新する。</summary>
        private void RefreshAbilityButtons()
        {
            bool available = !confirmingFold && match.CanUseHumanAbility;
            if (abilityButton != null)
            {
                abilityButton.gameObject.SetActive(available);
                TMP_Text label = abilityButton.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = match.MustChooseAbility ? "選択を確定" : "能力：" + match.HumanAbilityName;
            }
            if (abilityOptionButton != null)
            {
                string option = match.HumanAbilityOption;
                abilityOptionButton.gameObject.SetActive(!confirmingFold && !string.IsNullOrEmpty(option));
                TMP_Text label = abilityOptionButton.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = option;
            }
        }

        /// <summary>標準の横並び操作欄に任意能力用のボタンを新規作成する。</summary>
        private Button CreateAbilityButton(string objectName)
        {
            Transform parent = primaryButton.transform.parent;
            if (parent == null || parent.GetComponent<HorizontalLayoutGroup>() == null) return null;
            GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement layout = go.GetComponent<LayoutElement>();
            layout.minWidth = 120f;
            layout.preferredWidth = 200f;
            Image image = go.GetComponent<Image>();
            image.color = new Color32(225, 202, 148, 255);
            Button button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.colors = primaryButton.colors;
            GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            RectTransform rect = labelObject.GetComponent<RectTransform>();
            rect.SetParent(go.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
            label.font = primaryLabel.font;
            label.color = new Color32(40,45,38,255);
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12f;
            label.fontSizeMax = 24f;
            label.raycastTarget = false;
            UIButtonSound.Attach(button);
            return button;
        }

        /// <summary>現在の表示順から次の表示順に切り替える。</summary>
        public void CycleSortMode()
        {
            if (spectatorMode) { CyclePokerPerspective(); return; }
            if (AudioSettingsPanel.IsOpen) return;
            if (IsCutinPlaying || match == null || confirmingFold || !isActiveAndEnabled) return;
            switch (sortMode)
            {
                case PokerHandSortMode.Rank: sortMode = PokerHandSortMode.Suit; break;
                case PokerHandSortMode.Suit: sortMode = PokerHandSortMode.RoleLeft; break;
                case PokerHandSortMode.RoleLeft: sortMode = PokerHandSortMode.RoleRight; break;
                case PokerHandSortMode.RoleRight: sortMode = PokerHandSortMode.Original; break;
                default: sortMode = PokerHandSortMode.Rank; break;
            }

            // 実物のCardViewは破棄しない。選択中のカードID・参照・Tweenは維持される。
            bool revealed = match.Phase == PokerPhase.Result || match.Phase == PokerPhase.Finished;
            for (int i = 0; i < seats.Length; i++)
            {
                PokerSeat seat = match.Seats[i];
                if (seat.Active && !seat.Folded && (revealed || (spectatorMode ? IsPokerSpectatorHandVisible(i) : i == 0)))
                    seats[i].HandView.ReorderCards(PokerHandOrder.Sort(seat.CopyHand(), sortMode));
            }

            PokerSe("se.card.sort");
            RefreshControls(false);
        }

        /// <summary>現在の並び替えモードのラベルを取得する。</summary>
        /// <returns>表示名</returns>
        private string SortLabel()
        {
            switch (sortMode)
            {
                case PokerHandSortMode.Suit: return T("マーク", "Suit");
                case PokerHandSortMode.RoleLeft: return T("役・左", "Role L");
                case PokerHandSortMode.RoleRight: return T("役・右", "Role R");
                case PokerHandSortMode.Original: return T("配札順", "Deal");
                default: return T("数字", "Rank");
            }
        }

        /// <summary>標準の横並び操作欄に並び替えボタンを追加する。</summary>
        private void EnsureSortButton()
        {
            if (sortButton != null) return;
            Transform parent = primaryButton.transform.parent;

            // カスタムレイアウトは上書きせず、InspectorのSort Buttonから設定できる。
            if (parent == null || parent.GetComponent<HorizontalLayoutGroup>() == null) return;

            GameObject go = new GameObject("SortButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement layout = go.GetComponent<LayoutElement>();
            layout.minWidth = 120f;
            layout.preferredWidth = 235f;
            Image image = go.GetComponent<Image>();
            image.color = new Color32(228, 204, 151, 255);
            sortButton = go.GetComponent<Button>();
            sortButton.targetGraphic = image;
            sortButton.colors = primaryButton.colors;
            UIButtonSound.Attach(sortButton);

            GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            RectTransform rect = labelObject.GetComponent<RectTransform>();
            rect.SetParent(go.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
            if (primaryLabel.font != null) label.font = primaryLabel.font;
            label.color = new Color32(40, 45, 38, 255);
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12f;
            label.fontSizeMax = 24f;
            label.raycastTarget = false;
        }

        /// <summary>局勝者または総合首位の表示名を連結する。</summary>
        /// <param name="overall">総合順位を使うか</param>
        /// <returns>同点者を含む名前一覧</returns>
        private string WinnerNames(bool overall)
        {
            List<string> names = new List<string>();
            if (overall)
            {
                foreach (int i in match.GetLeaders()) names.Add(seats[i].PlayerName);
            }
            else
            {
                for (int i = 0; i < seats.Length; i++)
                    if (match.Seats[i].Won) names.Add(seats[i].PlayerName);
            }
            return string.Join(T("・", " / "), names);
        }

        /// <summary>役名とジョーカーの代用札を表示用に整形する。</summary>
        /// <param name="value">判定済みの役</param>
        /// <returns>役名と代用札の文字列</returns>
        private string DescribeHand(PokerHandValue value)
        {
            string name = T(value.DisplayName, value.Rank.ToString());
            if (value.WildCard.IsValid)
                name += " / JK=" + value.WildCard.RankLabel;
            return name;
        }

        /// <summary>Inspectorの言語設定に応じた文字列を取得する。</summary>
        /// <param name="japanese">日本語</param>
        /// <param name="english">英語</param>
        /// <returns>選択された言語の文字列</returns>
        private string T(string japanese, string english) => japaneseText ? japanese : english;
    }
}
