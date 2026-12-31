using System;
using System.Collections.Generic;
using Game.Cards;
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
    public sealed class PokerGameController : MonoBehaviour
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

        /// <summary>大役演出を始める最低の役。</summary>
        [SerializeField]
        private PokerHandRank strongHandThreshold = PokerHandRank.Straight;

        /// <summary>勝利枠を表示するか。</summary>
        [SerializeField]
        private bool winnerEffects = true;

        /// <summary>同じ局の公開演出を重複して再生しないための記録。</summary>
        private int presentedResultRound = -1;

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
            seats[0].HandView.CardClicked += ToggleSelection;
            amountButtons[0].onClick.AddListener(ChooseOne);
            amountButtons[1].onClick.AddListener(ChooseTwo);
            amountButtons[2].onClick.AddListener(ChooseThree);
            primaryButton.onClick.AddListener(Advance);
            clearButton.onClick.AddListener(ClearSelection);
            foldButton.onClick.AddListener(RequestFold);
            EnsureSortButton();
            if (sortButton != null) sortButton.onClick.AddListener(CycleSortMode);

            if (match != null) Refresh();
        }

        /// <summary>シーンの初期化完了後に試合を開始する。</summary>
        private void Start()
        {
            if (configured) StartMatch();
        }

        /// <summary>UIイベントを解除する。</summary>
        private void OnDisable()
        {
            if (!configured) return;
            if (seats[0] != null && seats[0].HandView != null)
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
            ResetSelection();
            confirmingFold = false;
            presentedResultRound = -1;
            match = new PokerMatch(initialPoints, maxRounds, includeJoker, allowRaise, useMultiplier);
            Refresh();
        }

        /// <summary>参加料またはレイズの1点を選択する。</summary>
        private void ChooseOne() => ChooseAmount(1);

        /// <summary>参加料またはレイズの2点を選択する。</summary>
        private void ChooseTwo() => ChooseAmount(2);

        /// <summary>参加料またはレイズの3点を選択する。</summary>
        private void ChooseThree() => ChooseAmount(3);

        /// <summary>参加料またはレイズを確定する。</summary>
        /// <param name="amount">支払う点数</param>
        private void ChooseAmount(int amount)
        {
            if (match == null || confirmingFold) return;
            bool changed = match.Phase == PokerPhase.Bet ? match.Bet(amount) : match.Raise(amount);
            if (changed) Refresh();
        }

        /// <summary>現在の局面に応じてメイン操作を実行する。</summary>
        private void Advance()
        {
            if (match == null) return;

            if (confirmingFold)
            {
                confirmingFold = false;
                ResetSelection();
                if (match.Fold()) Refresh();
                return;
            }

            bool changed = false;

            switch (match.Phase)
            {
                case PokerPhase.Exchange:
                    changed = match.Exchange(new List<int>(selected.Keys));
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
            if (match == null || match.Phase != PokerPhase.Exchange || confirmingFold ||
                view == null || !view.Card.IsValid || !view.IsFaceUp) return;

            int id = view.Card.Id;
            if (selected.Remove(id))
            {
                view.SetSelected(false);
            }
            else if (selected.Count < PokerMatch.ExchangeLimit)
            {
                selected.Add(id, view);
                view.SetSelected(true);
            }

            RefreshControls(false);
        }

        /// <summary>すべての選択を解除するか、フォールド確認を取り消す。</summary>
        private void ClearSelection()
        {
            if (match == null) return;

            if (confirmingFold)
            {
                confirmingFold = false;
            }
            else
            {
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
            if (match == null || !match.CanFold) return;
            confirmingFold = true;
            RefreshControls(true);
        }

        /// <summary>全員の表示を現在の局面に同期する。</summary>
        private void Refresh()
        {
            ResetSelection();
            confirmingFold = false;
            bool revealed = match.Phase == PokerPhase.Result || match.Phase == PokerPhase.Finished;
            HashSet<int> leaders = match.Phase == PokerPhase.Finished ? new HashSet<int>(match.GetLeaders()) : null;
            bool playResultEffects = match.Phase == PokerPhase.Result && presentedResultRound != match.Round;
            if (playResultEffects) presentedResultRound = match.Round;

            for (int i = 0; i < seats.Length; i++)
            {
                PokerSeat seat = match.Seats[i];
                CardHandView hand = seats[i].HandView;
                string detail;
                PokerHandValue value = default(PokerHandValue);
                bool showFace = seat.Active && !seat.Folded && (i == 0 || revealed);

                if (showFace)
                {
                    CardData[] cards = seat.CopyHand();
                    hand.ShowCards(PokerHandOrder.Sort(cards, sortMode), true, i == 0 && match.Phase == PokerPhase.Exchange);
                    value = PokerHandEvaluator.Evaluate(cards);
                    detail = DescribeHand(value);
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
                seats[i].Present(score, detail);
                bool champion = leaders != null && leaders.Contains(i);
                bool won = match.Phase == PokerPhase.Result && seat.Won;
                seats[i].PresentWinner(winnerEffects && won, winnerEffects && champion);

                if (match.Phase != PokerPhase.Result || playResultEffects)
                    seats[i].HideStrongHand();

                if (playResultEffects && strongHandEffects && showFace && !match.FoldWin &&
                    value.Rank >= strongHandThreshold)
                    seats[i].ShowStrongHand(DescribeHand(value));
            }

            RefreshControls(true);
        }

        /// <summary>現在の局面に応じてボタンと案内を切り替える。</summary>
        /// <param name="moveFocus">EventSystemのフォーカスを移すか</param>
        private void RefreshControls(bool moveFocus)
        {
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
            clearButton.gameObject.SetActive(match.Phase == PokerPhase.Exchange || confirmingFold);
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
                            $"{selected.Count}/3  |  " + T("山札 ", "Deck ") + match.RemainingCards;
                        break;
                    case PokerPhase.Raise:
                        primaryLabel.text = T("追加せず公開", "Check / Reveal");
                        statusText.text = T("追加のおやつを賭ける？", "Raise or reveal?");
                        break;
                    case PokerPhase.Result:
                        primaryLabel.text = T("次へ", "Next");
                        statusText.text = WinnerNames(false) + T(" 勝利！  配当 ", " win!  Prize ") + match.LastPrize +
                            (match.LastBonus > 0 ? T("（役ボーナス +", " (bonus +") + match.LastBonus + ")" : "");
                        break;
                    case PokerPhase.Finished:
                        primaryLabel.text = T("もう一度遊ぶ", "Play again");
                        statusText.text = T("総合優勝：", "Champion: ") + WinnerNames(true);
                        break;
                }
            }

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

        /// <summary>現在の表示順から次の表示順に切り替える。</summary>
        public void CycleSortMode()
        {
            if (match == null || confirmingFold || !isActiveAndEnabled) return;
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
                if (seat.Active && !seat.Folded && (i == 0 || revealed))
                    seats[i].HandView.ReorderCards(PokerHandOrder.Sort(seat.CopyHand(), sortMode));
            }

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
