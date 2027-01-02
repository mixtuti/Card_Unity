using System;
using System.Collections.Generic;
using Game.Characters;
using Game.Daifugo;
using Game.Seven;
using Game.Blackjack;
using Game.SevenBridge;
using Game.Progression;
using Framework.Match;
using Framework.SceneManagement;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
namespace Game.Match
{
    /// <summary>ルール、参加者、確認の順に対戦設定を編集する。</summary>
    public sealed class MatchSetupController : MonoBehaviour
    {
        [SerializeField] private CharacterCatalog catalog;
        [SerializeField] private string pokerScenePath = "Assets/Scenes/Poker.unity";
        [Header("大富豪の共通準備設定")]
        [SerializeField] private string daifugoScenePath = "Assets/Scenes/Daifugo.unity";
        [SerializeField] private string gameSelectionScenePath = "Assets/Scenes/GameSelection.unity";
        [SerializeField, Min(1)] private int daifugoDefaultRounds = 8;
        [SerializeField] private bool daifugoDefaultJoker = true;
        [SerializeField] private bool daifugoDefaultRevolution = true;
        [SerializeField] private bool daifugoDefaultEightCut = true;
        [SerializeField] private bool daifugoDefaultSpadeThree = true;
        [SerializeField] private bool daifugoDefaultRun = false;
        [SerializeField] private bool daifugoDefaultSuitLock = true;
        [SerializeField] private bool daifugoDefaultRankLock = false;
        [SerializeField] private bool daifugoDefaultElevenBack = true;
        [SerializeField] private bool daifugoDefaultSevenGive = true;
        [SerializeField] private bool daifugoDefaultTenDiscard = true;
        [SerializeField] private bool daifugoDefaultExchange = true;
        [SerializeField] private bool daifugoDefaultFall = true;
        [SerializeField] private bool daifugoDefaultAbilities = false;
        [SerializeField] private bool daifugoDefaultBonds = true;
        [SerializeField] private bool daifugoDefaultSpectator = false;

        [SerializeField] private int[] daifugoRoundChoices = { 4, 8, 12, 16, 24 };
        [Header("7並べの共通準備設定")]
        [SerializeField] private string sevenScenePath = "Assets/Scenes/Seven.unity";
        [SerializeField, Min(1)] private int sevenDefaultRounds = 8;
        [SerializeField, Min(0)] private int sevenDefaultPassLimit = 3;
        [SerializeField] private bool sevenDefaultJoker, sevenDefaultTunnel, sevenDefaultSpectator;
        [SerializeField] private bool sevenDefaultAbilities = true, sevenDefaultBonds = true;
        [SerializeField] private int[] sevenRoundChoices = { 4, 8, 12, 16, 24 };
        [Header("ブラックジャックの共通準備設定")]
        [SerializeField] private string blackjackScenePath = "Assets/Scenes/Blackjack.unity";
        [SerializeField, Min(1)] private int blackjackDefaultRounds = 8;
        [SerializeField, Min(3)] private int blackjackDefaultPoints = 60;
        [SerializeField, Range(-1, 4)] private int blackjackFirstDealer = 4;
        [SerializeField] private bool blackjackRandomDealer,blackjackDefaultDouble=true,blackjackDefaultSplit=true,
            blackjackDefaultSurrender=true,blackjackDefaultInsurance=true,blackjackDefaultAbilities=true;
        [SerializeField] private bool blackjackDefaultSpectator;
        [SerializeField] private int[] blackjackRoundChoices = { 4, 8, 12, 16, 24 };
        [Header("セブンブリッジの共通準備設定")]
        [SerializeField] private string snackScenePath = "Assets/Scenes/Snack.unity";
        [SerializeField] private string sevenBridgeScenePath = "Assets/Scenes/SevenBridge.unity";
        [SerializeField, Min(1)] private int sevenBridgeDefaultRounds = 8;
        [SerializeField] private bool sevenBridgeDefaultJoker = true, sevenBridgeDefaultSpectator;
        [SerializeField] private bool sevenBridgeDefaultAbilities = true, sevenBridgeDefaultBonds = true;
        [SerializeField] private int[] sevenBridgeRoundChoices = { 4, 8, 12, 16, 24 };
        private int SeatCount => draft.Game == MatchGameKind.Snack ? 4 : draft.Game == MatchGameKind.SevenBridge ? SevenBridgeMatch.SeatCount : draft.Game == MatchGameKind.Blackjack ? BlackjackMatch.SeatCount :
            draft.Game == MatchGameKind.Seven ? SevenMatch.SeatCount :
            draft.Game == MatchGameKind.Daifugo ? DaifugoMatch.SeatCount : 4;
        [SerializeField] private GameObject rulesPanel;
        [SerializeField] private GameObject charactersPanel;
        [SerializeField] private GameObject confirmationPanel;
        [SerializeField] private TMP_Dropdown[] seatDropdowns;
        [SerializeField] private TMP_Text confirmationText;
        [SerializeField] private TMP_Text errorText;
        [SerializeField] private bool useImageSelection = true;
        [SerializeField] private TMP_FontAsset characterSelectionFont;
        private MatchCharacterPicker picker;
        private PlayerProgress progress = new PlayerProgress();
        private bool progressReadable;
        /// <summary>現在の選択肢に対する使用可否。CPU・デバッグ設定を考慮する。</summary>
        private bool CanSelect(int seat, CharacterData character) =>
            progressReadable && GachaService.CanUseCharacter(catalog, progress, character.CharacterId, draft.Spectator || seat != 0);

        /// <summary>最新の解放情報を読み込み、読み込み失敗時は選択を停止する。</summary>
        private bool RefreshProgress()
        {
            try { progress = CoinWallet.ReadProgress(); progressReadable = true; return true; }
            catch (Exception exception) { progressReadable = false; Debug.LogException(exception, this); return false; }
        }
        private bool starting;
        private readonly MatchSetupData draft = new MatchSetupData();
        private readonly List<CharacterData> choices = new List<CharacterData>();
        /// <summary>初期選択肢を構築する。</summary>
        private void Awake()
        {
            MatchSetupData previous = MatchSetupData.Returning;
            bool restoreCharacters = previous != null && MatchSetupData.ReturnToCharacters;
            MatchSetupData.Returning = null;
            MatchSetupData.ReturnToCharacters = false;
            draft.Game = previous != null ? previous.Game :
                MatchSetupData.RequestedSetupPath == gameObject.scene.path ? MatchSetupData.RequestedGame ?? MatchGameKind.Poker : MatchGameKind.Poker;
            MatchSetupData.RequestedGame = null;
            MatchSetupData.RequestedSetupPath = null;
            if (draft.Game == MatchGameKind.Daifugo)
            {
                draft.Abilities = draft.Bonds = false;
                draft.Spectator = daifugoDefaultSpectator;
                // v0.1.1の既定値がSceneに保存済みの場合もポーカーと統一する。
                if (daifugoRoundChoices != null && daifugoRoundChoices.Length == 4 &&
                    daifugoRoundChoices[0] == 1 && daifugoRoundChoices[1] == 3 &&
                    daifugoRoundChoices[2] == 5 && daifugoRoundChoices[3] == 8)
                { daifugoRoundChoices = new[] { 4, 8, 12, 16, 24 }; if (daifugoDefaultRounds == 3) daifugoDefaultRounds = 8; }
                draft.Rounds = Mathf.Clamp(daifugoDefaultRounds, 1, 100);
                draft.Joker = daifugoDefaultJoker;
                draft.DaifugoRevolution = daifugoDefaultRevolution;
                draft.DaifugoEightCut = daifugoDefaultEightCut;
                draft.DaifugoSpadeThree = daifugoDefaultSpadeThree;
                draft.DaifugoRun = daifugoDefaultRun;
                draft.DaifugoSuitLock = daifugoDefaultSuitLock;
                draft.DaifugoRankLock = daifugoDefaultRankLock;
                draft.DaifugoElevenBack = daifugoDefaultElevenBack;
                draft.DaifugoSevenGive = daifugoDefaultSevenGive;
                draft.DaifugoTenDiscard = daifugoDefaultTenDiscard;
                draft.DaifugoExchange = daifugoDefaultExchange;
                draft.DaifugoFall = daifugoDefaultFall;
                draft.DaifugoAbilities = daifugoDefaultAbilities;
                draft.DaifugoBonds = daifugoDefaultBonds;

            }
            if (draft.Game == MatchGameKind.Seven)
            {
                draft.Abilities = draft.Bonds = false;
                draft.Spectator = sevenDefaultSpectator;
                draft.Rounds = Mathf.Clamp(sevenDefaultRounds, 1, 100);
                draft.SevenPassLimit = Mathf.Clamp(sevenDefaultPassLimit, 0, 20);
                draft.Joker = sevenDefaultJoker;
                draft.SevenTunnel = sevenDefaultTunnel;
                draft.SevenAbilities = sevenDefaultAbilities; draft.SevenBonds = sevenDefaultBonds;
            }
            if (draft.Game == MatchGameKind.Blackjack)
            {
                draft.Abilities = draft.Bonds = false;
                draft.Joker = false;
                draft.Spectator = blackjackDefaultSpectator;
                draft.Rounds = Mathf.Clamp(blackjackDefaultRounds, 1, 100);
                draft.BlackjackInitialPoints = Mathf.Clamp(blackjackDefaultPoints, 3, 100000);
                draft.BlackjackFirstDealer = Mathf.Clamp(blackjackFirstDealer, -1, 4);
                draft.BlackjackRandomDealer=blackjackRandomDealer;
                draft.BlackjackDouble=blackjackDefaultDouble;draft.BlackjackSplit=blackjackDefaultSplit;
                draft.BlackjackSurrender=blackjackDefaultSurrender;draft.BlackjackInsurance=blackjackDefaultInsurance;
                draft.BlackjackAbilities=blackjackDefaultAbilities;
            }
            if (draft.Game == MatchGameKind.SevenBridge)
            {
                draft.Abilities = draft.Bonds = false;
                draft.Joker = sevenBridgeDefaultJoker;
                draft.BridgeAbilities=sevenBridgeDefaultAbilities; draft.BridgeBonds=sevenBridgeDefaultBonds;
                draft.Spectator = sevenBridgeDefaultSpectator;
                draft.Rounds = Mathf.Clamp(sevenBridgeDefaultRounds, 1, 100);
            }
            if (draft.Game == MatchGameKind.Snack) { draft.Rounds = Game.Snack.SnackMatch.ReferenceRounds; draft.Joker = false; draft.Abilities = draft.Bonds = true; }
            if (previous != null)
            {
                draft.BlackjackInitialPoints = previous.BlackjackInitialPoints;
                draft.BlackjackFirstDealer = previous.BlackjackFirstDealer;
                draft.BlackjackRandomDealer=previous.BlackjackRandomDealer;
                draft.BlackjackDouble=previous.BlackjackDouble;draft.BlackjackSplit=previous.BlackjackSplit;
                draft.BlackjackSurrender=previous.BlackjackSurrender;draft.BlackjackInsurance=previous.BlackjackInsurance;
                draft.BlackjackAbilities=previous.BlackjackAbilities;
                draft.BridgeAbilities=previous.BridgeAbilities; draft.BridgeBonds=previous.BridgeBonds;
                draft.SevenPassLimit = previous.SevenPassLimit;
                draft.SevenTunnel = previous.SevenTunnel;
                draft.SevenAbilities = previous.SevenAbilities; draft.SevenBonds = previous.SevenBonds;
                draft.Spectator = previous.Spectator;
                draft.Abilities = (draft.Game == MatchGameKind.Poker || draft.Game == MatchGameKind.Snack) && previous.Abilities;
                draft.Bonds = (draft.Game == MatchGameKind.Poker || draft.Game == MatchGameKind.Snack) && previous.Bonds;
                draft.Joker = previous.Joker;
                draft.Raise = previous.Raise;
                draft.Multiplier = previous.Multiplier;
                draft.Rounds = previous.Rounds;
                draft.InitialPoints = previous.InitialPoints;
                draft.DaifugoRevolution = previous.DaifugoRevolution;
                draft.DaifugoEightCut = previous.DaifugoEightCut;
                draft.DaifugoSpadeThree = previous.DaifugoSpadeThree;
                draft.DaifugoRun = previous.DaifugoRun;
                draft.DaifugoSuitLock = previous.DaifugoSuitLock;
                draft.DaifugoRankLock = previous.DaifugoRankLock;
                draft.DaifugoElevenBack = previous.DaifugoElevenBack;
                draft.DaifugoSevenGive = previous.DaifugoSevenGive;
                draft.DaifugoTenDiscard = previous.DaifugoTenDiscard;
                draft.DaifugoExchange = previous.DaifugoExchange;
                draft.DaifugoFall = previous.DaifugoFall;
                draft.DaifugoAbilities = previous.DaifugoAbilities;
                draft.DaifugoBonds = previous.DaifugoBonds;

            }

            RefreshProgress();
            if (catalog != null)
                foreach (var character in catalog.GetOrderedCharacters())
                    if (character != null && (draft.Game != MatchGameKind.Poker || character.PokerAbility != null) &&
                        !choices.Exists(c => c.CharacterId == character.CharacterId)) choices.Add(character);
            PrepareSeats();
            var labels = new List<string> { "ランダム" };
            foreach (var character in choices) labels.Add(character.DisplayName);
            if (seatDropdowns != null)
                foreach (var dropdown in seatDropdowns)
                    if (dropdown != null) { dropdown.ClearOptions(); dropdown.AddOptions(labels); }
            if (useImageSelection && charactersPanel != null && seatDropdowns != null && seatDropdowns.Length == SeatCount &&
                Array.TrueForAll(seatDropdowns, dropdown => dropdown != null))
            {
                picker = charactersPanel.AddComponent<MatchCharacterPicker>();
                picker.Initialize(choices, seatDropdowns, errorText, CanSelect, characterSelectionFont);
            }

            if (draft.Game == MatchGameKind.Daifugo)
            {
                // 既存のキャラクター画面・確認画面には手を加えない。
                GameObject original = rulesPanel;
                rulesPanel = DaifugoSetupRulesView.Create(original, draft, daifugoRoundChoices, ShowCharacters, BackToGameSelection);
                original.SetActive(false);
            }
            else if (draft.Game == MatchGameKind.Seven)
            {
                GameObject original = rulesPanel;
                rulesPanel = DaifugoSetupRulesView.CreateSeven(original, draft, sevenRoundChoices, ShowCharacters, BackToGameSelection);
                original.SetActive(false);
            }
            else if (draft.Game == MatchGameKind.Blackjack)
            {
                GameObject original = rulesPanel;
                rulesPanel = DaifugoSetupRulesView.CreateBlackjack(original, draft, blackjackRoundChoices, ShowCharacters, BackToGameSelection);
                original.SetActive(false);
            }
            else if (draft.Game == MatchGameKind.SevenBridge)
            {
                GameObject original = rulesPanel;
                rulesPanel = DaifugoSetupRulesView.CreateBridge(original, draft, sevenBridgeRoundChoices, ShowCharacters, BackToGameSelection);
                original.SetActive(false);
            }
            else if (draft.Game == MatchGameKind.Snack)
            {
                draft.Joker = false;
                if (Array.IndexOf(Game.Snack.SnackMatch.RoundOptions, draft.Rounds) < 0) draft.Rounds = Game.Snack.SnackMatch.ReferenceRounds;
                var original = rulesPanel;
                rulesPanel = DaifugoSetupRulesView.CreateSnack(original, draft, Game.Snack.SnackMatch.RoundOptions, ShowCharacters, BackToGameSelection);
                original.SetActive(false);
            }
            else
            {
                // ポーカーだけは既存のルールUIを利用するため、戻るボタンを補う。
                DaifugoSetupRulesView.EnsurePokerBack(rulesPanel, BackToGameSelection);
                if (previous != null) RestoreRuleControls();
            }
            if (previous != null && seatDropdowns != null && previous.SelectedIds != null)
                for (int i = 0; i < seatDropdowns.Length && i < previous.SelectedIds.Length; i++)
                    if (seatDropdowns[i] != null)
                        seatDropdowns[i].SetValueWithoutNotify(choices.FindIndex(c => c.CharacterId == previous.SelectedIds[i]) + 1);
            if (restoreCharacters) ShowCharacters(); else ShowRules();
        }

        /// <summary>元の4席を維持し、大富豪のときだけ実行時に5つ目の選択値を作成する。</summary>
        private void PrepareSeats()
        {
            if (seatDropdowns == null || seatDropdowns.Length < 4 || !Array.TrueForAll(seatDropdowns, d => d != null)) return;
            if (SeatCount == 4) return;
            if (seatDropdowns.Length == 4)
            {
                var template = seatDropdowns[3];
                var fifth = Instantiate(template, template.transform.parent, false);
                fifth.name = "Player5Dropdown";
                // 元UIのイベントを複製しない。既存の一覧から値を設定する。
                fifth.onValueChanged = new TMP_Dropdown.DropdownEvent();
                Array.Resize(ref seatDropdowns, SeatCount);
                seatDropdowns[4] = fifth;
                var lastLabel = charactersPanel.transform.Find("SeatLabel3");
                if (lastLabel != null && charactersPanel.transform.Find("SeatLabel4") == null)
                {
                    var label = Instantiate(lastLabel, lastLabel.parent, false);
                    label.name = "SeatLabel4";
                    var text = label.GetComponent<TMP_Text>();
                    if (text != null) text.text = "席 5";
                }
            }
            if (!useImageSelection && seatDropdowns.Length == SeatCount)
            {
                for (int i = 0; i < SeatCount; i++)
                {
                    float y = .80f - i * .145f;
                    var rect = (RectTransform)seatDropdowns[i].transform;
                    rect.anchorMin = new Vector2(rect.anchorMin.x, y - .045f);
                    rect.anchorMax = new Vector2(rect.anchorMax.x, y + .045f);
                    var label = charactersPanel.transform.Find("SeatLabel" + i) as RectTransform;
                    if (label != null)
                    {
                        label.anchorMin = new Vector2(label.anchorMin.x, y - .045f);
                        label.anchorMax = new Vector2(label.anchorMax.x, y + .045f);
                    }
                }
            }
        }

        /// <summary>ゲーム選択へ戻る。既存ローダーを使う。</summary>
        private void BackToGameSelection()
        {
            if (starting || !Application.CanStreamedLevelBeLoaded(gameSelectionScenePath)) return;
            if (SceneLoader.Instance != null) SceneLoader.Instance.LoadScene(gameSelectionScenePath);
            else SceneManager.LoadSceneAsync(gameSelectionScenePath);
        }

        /// <summary>既存の永続イベントを参照し、ルールUIを通知なしで復元する。</summary>
        private void RestoreRuleControls()
        {
            foreach (Toggle toggle in rulesPanel.GetComponentsInChildren<Toggle>(true))
            {
                var choice = toggle.GetComponent<MatchSetupIntChoice>();
                if (choice != null) { toggle.SetIsOnWithoutNotify(choice.Matches(draft)); continue; }
                for (int i = 0; i < toggle.onValueChanged.GetPersistentEventCount(); i++)
                {
                    if (toggle.onValueChanged.GetPersistentTarget(i) != this) continue;
                    switch (toggle.onValueChanged.GetPersistentMethodName(i))
                    {
                        case nameof(SetSpectator): toggle.SetIsOnWithoutNotify(draft.Spectator); break;
                        case nameof(SetAbilities): toggle.SetIsOnWithoutNotify(draft.Abilities); break;
                        case nameof(SetBonds): toggle.SetIsOnWithoutNotify(draft.Bonds); break;
                        case nameof(SetJoker): toggle.SetIsOnWithoutNotify(draft.Joker); break;
                        case nameof(SetRaise): toggle.SetIsOnWithoutNotify(draft.Raise); break;
                        case nameof(SetMultiplier): toggle.SetIsOnWithoutNotify(draft.Multiplier); break;
                    }
                }
            }
        }
        public void SetSpectator(bool value) => draft.Spectator = value;
        public void SetAbilities(bool value) => draft.Abilities = value;
        public void SetBonds(bool value) => draft.Bonds = value;
        public void SetJoker(bool value) => draft.Joker = value;
        public void SetRaise(bool value) => draft.Raise = value;
        public void SetMultiplier(bool value) => draft.Multiplier = value;
        public void SetRounds(int value) => draft.Rounds = Mathf.Clamp(value, 1, 100);
        public void SetInitialPoints(int value) => draft.InitialPoints = Mathf.Clamp(value, 1, 1000);
        private void Show(int page)
        {
            rulesPanel.SetActive(page == 0); charactersPanel.SetActive(page == 1); confirmationPanel.SetActive(page == 2);
            if (errorText != null) errorText.text = "";
            if (draft.Game != MatchGameKind.Poker)
                FocusPage(page == 0 ? rulesPanel : page == 1 ? charactersPanel : confirmationPanel);
        }

        // EventSystemの初期化順に依存せず、新しいルール画面にコントローラーの選択を移す。
        private void Start()
        {
            if (draft.Game == MatchGameKind.Poker) return;
            FocusPage(rulesPanel.activeSelf ? rulesPanel : charactersPanel.activeSelf ? charactersPanel : confirmationPanel);
        }

        private static void FocusPage(GameObject page)
        {
            if (EventSystem.current == null || page == null) return;
            foreach (var button in page.GetComponentsInChildren<Button>())
                if (button.IsInteractable())
                {
                    EventSystem.current.SetSelectedGameObject(button.gameObject);
                    return;
                }
        }

        public void ShowRules() => Show(0);
        public void ShowCharacters()
        {
            draft.Characters = null;
            Show(1);
            if (!RefreshProgress()) Error("解放データを読み込めませんでした。");
            // 前回と観戦モードが異なる場合も、使用不可の明示選択をランダムへ戻す。
            if (seatDropdowns != null)
                for (int seat = 0; seat < seatDropdowns.Length; seat++)
                {
                    var dropdown = seatDropdowns[seat];
                    if (dropdown == null) continue;
                    int previous = dropdown.value;
                    var labels = new List<string> { "ランダム" };
                    foreach (var character in choices)
                        labels.Add(character.DisplayName + (CanSelect(seat, character) ? "" : " [未解放]"));
                    dropdown.ClearOptions(); dropdown.AddOptions(labels);
                    dropdown.SetValueWithoutNotify(previous > 0 && previous <= choices.Count &&
                        CanSelect(seat, choices[previous - 1]) ? previous : 0);
                    dropdown.RefreshShownValue();
                }
            if (picker != null) picker.Refresh(draft.Spectator);
        }
        /// <summary>重複を避けてランダム枠を確定し、確認画面に進む。</summary>
        public void Confirm()
        {
            if (!RefreshProgress()) { Error("解放データを読み込めませんでした。"); return; }
            if (seatDropdowns == null || seatDropdowns.Length != SeatCount || !Array.TrueForAll(seatDropdowns, dropdown => dropdown != null) || choices.Count < SeatCount)
            { Error(SeatCount + "体以上の登録が必要です。"); return; }
            var selected = new CharacterData[SeatCount];
            var remaining = new List<CharacterData>(choices);
            for (int i = 0; i < SeatCount; i++)
            {
                int index = seatDropdowns[i].value - 1;
                if (index < 0) continue;
                if (index >= choices.Count) { Error("キャラクター選択が不正です。"); return; }
                var character = choices[index];
                if (!CanSelect(i, character)) { Error("未解放のキャラクターは選択できません。"); return; }
                if (!remaining.Remove(character)) { Error("同じキャラクターは選択できません。"); return; }
                selected[i] = character;
            }
            for (int i = 0; i < SeatCount; i++)
                if (selected[i] == null)
                {
                    // 人間のランダム枠を先に確定。CPUの手動指定は既に除外済み。
                    var available = remaining.FindAll(character => CanSelect(i, character));
                    if (available.Count == 0) { Error("使用可能なキャラクターが足りません。参加者を選び直してください。"); return; }
                    selected[i] = available[UnityEngine.Random.Range(0, available.Count)];
                    remaining.Remove(selected[i]);
                }
            draft.SelectedIds = new string[SeatCount];
            for (int i = 0; i < SeatCount; i++)
                draft.SelectedIds[i] = seatDropdowns[i].value == 0 ? null : selected[i].CharacterId;
            draft.Characters = selected;
            Show(2);
            confirmationText.text = draft.Game == MatchGameKind.Snack ? "おやつ取り合い / " + (draft.Spectator ? "CPU観戦" : "通常対戦") + " / " + draft.Rounds + "局 / 固有能力 " + OnOff(draft.Abilities) + " / 連携 " + OnOff(draft.Abilities&&draft.Bonds) + "\n" : draft.Game == MatchGameKind.SevenBridge ?
                "セブンブリッジ / " + (draft.Spectator ? "CPU観戦" : "通常対戦") + " / " + draft.Rounds + "局\n" +
                "ジョーカー " + OnOff(draft.Joker) + " / 固有能力 " + OnOff(draft.BridgeAbilities) + " / 連携 " + OnOff(draft.BridgeAbilities&&draft.BridgeBonds) + "\n" :
                draft.Game == MatchGameKind.Blackjack ?
                "ブラックジャック / " + (draft.Spectator ? "CPU観戦" : "通常対戦") + " / " + draft.Rounds + "局\n" +
                "初期点 " + draft.BlackjackInitialPoints + "点 / ディーラー " +
                (draft.BlackjackRandomDealer ? "毎局ランダム" : draft.BlackjackFirstDealer < 0 ? "初回ランダム" : "初回：席 " + (draft.BlackjackFirstDealer + 1)) + "\n" +
                "ダブル " + OnOff(draft.BlackjackDouble) + "　スプリット " + OnOff(draft.BlackjackSplit) +
                "　サレンダー " + OnOff(draft.BlackjackSurrender) + "　保険 " + OnOff(draft.BlackjackInsurance) +
                "　能力 " + OnOff(draft.BlackjackAbilities) + "\n" :
                draft.Game == MatchGameKind.Seven ?
                "7並べ / " + (draft.Spectator ? "CPU観戦" : "通常対戦") + " / " + draft.Rounds + "局\n" +
                "パス " + draft.SevenPassLimit + "回　ジョーカー " + OnOff(draft.Joker) + "　A↔K " + OnOff(draft.SevenTunnel) + "\n固有能力 " + OnOff(draft.SevenAbilities) + "　連携 " + OnOff(draft.SevenAbilities && draft.SevenBonds) + "\n" :
                draft.Game == MatchGameKind.Daifugo ?
                "大富豪 / " + (draft.Spectator ? "CPU観戦" : "通常対戦") + " / " + draft.Rounds + "局\n" +
                "革命 " + OnOff(draft.DaifugoRevolution) + "　8切り " + OnOff(draft.DaifugoEightCut) +
                "　スペ3返し " + OnOff(draft.DaifugoSpadeThree) + "　ジョーカー " + OnOff(draft.Joker) + "\n" +
                "階段出し " + OnOff(draft.DaifugoRun) + "　" + "マーク縛り " + OnOff(draft.DaifugoSuitLock) + "　" + "数字縛り " + OnOff(draft.DaifugoRankLock) + "\n" +
                "11バック " + OnOff(draft.DaifugoElevenBack) + "　" + "7渡し " + OnOff(draft.DaifugoSevenGive) + "　" + "10捨て " + OnOff(draft.DaifugoTenDiscard) + "\n" +
                "階級交換 " + OnOff(draft.DaifugoExchange) + "　都落ち " + OnOff(draft.DaifugoFall) + "　固有能力 " + OnOff(draft.DaifugoAbilities) + "　連携 " + OnOff(draft.DaifugoAbilities && draft.DaifugoBonds) + "\n" :
                (draft.Spectator ? "CPU観戦" : "通常対戦") + " / " + (draft.Abilities ? "神獣バトル" : "ノーマル") + " / " + draft.Rounds + "局\n";
            for (int i = 0; i < SeatCount; i++) confirmationText.text += (i == 0 && !draft.Spectator ? "PLAYER" : "CPU") + " : " + selected[i].DisplayName + "\n";
        }
        private static string OnOff(bool value) => value ? "ON" : "OFF";
        private void Error(string message) { if (errorText != null) errorText.text = message; Debug.LogWarning(message, this); }
        /// <summary>確定した設定を渡して対戦シーンをロードする。</summary>
        public void BeginMatch()
        {
            if (starting) return;
            if (draft.Characters == null || draft.Characters.Length != SeatCount) { Error("先に参加者を確定してください。"); return; }
            if (!RefreshProgress()) { Error("解放データを読み込めませんでした。"); return; }
            for (int i = 0; i < draft.Characters.Length; i++)
                if (!CanSelect(i, draft.Characters[i])) { Error("参加者の解放状態が変わりました。選び直してください。"); return; }
            string scenePath = draft.Game == MatchGameKind.Snack ? snackScenePath : draft.Game == MatchGameKind.SevenBridge ? sevenBridgeScenePath : draft.Game == MatchGameKind.Blackjack ? blackjackScenePath : draft.Game == MatchGameKind.Seven ? sevenScenePath : draft.Game == MatchGameKind.Daifugo ? daifugoScenePath : pokerScenePath;
            if (string.IsNullOrWhiteSpace(scenePath) || !Application.CanStreamedLevelBeLoaded(scenePath))
            { Error("Scene Listに遷移先を登録してください: " + scenePath); return; }
            var loader = SceneLoader.Instance;
            if (loader != null && loader.IsLoading) { Error("シーン遷移中です。"); return; }
            draft.ScenePath = scenePath;
            draft.SetupScenePath = gameObject.scene.path;
            draft.ProgressionCatalog = catalog;
            MatchSetupData.Pending = draft;
            starting = true;
            try
            {
                if (loader != null)
                {
                    loader.LoadingFailed += OnLoadingFailed;
                    if (!loader.LoadScene(scenePath)) OnLoadingFailed(scenePath);
                }
                else if (SceneManager.LoadSceneAsync(scenePath) == null) OnLoadingFailed(scenePath);
            }
            catch (Exception exception)
            {
                OnLoadingFailed(scenePath);
                Debug.LogException(exception, this);
            }
        }
        /// <summary>ロード失敗時に再試行できる状態に戻す。</summary>
        private void OnLoadingFailed(string path)
        {
            if (SceneLoader.Instance != null) SceneLoader.Instance.LoadingFailed -= OnLoadingFailed;
            if (MatchSetupData.Pending == draft) MatchSetupData.Pending = null;
            starting = false;
            Error("シーンを読み込めませんでした: " + path);
        }
        private void OnDestroy()
        {
            if (SceneLoader.Instance != null) SceneLoader.Instance.LoadingFailed -= OnLoadingFailed;
        }
    }
}
