using System;
using System.Collections.Generic;
using Game.Characters;
using Game.Progression;
using Framework.Match;
using Framework.SceneManagement;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
namespace Game.Match
{
    /// <summary>ルール、参加者、確認の順に対戦設定を編集する。</summary>
    public sealed class MatchSetupController : MonoBehaviour
    {
        [SerializeField] private CharacterCatalog catalog;
        [SerializeField] private string pokerScenePath = "Assets/Scenes/Poker.unity";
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
            RefreshProgress();
            if (catalog != null)
                foreach (var character in catalog.GetOrderedCharacters())
                    if (character != null && character.PokerAbility != null && !choices.Exists(c => c.CharacterId == character.CharacterId)) choices.Add(character);
            var labels = new List<string> { "ランダム" };
            foreach (var character in choices) labels.Add(character.DisplayName);
            if (seatDropdowns != null)
                foreach (var dropdown in seatDropdowns)
                    if (dropdown != null) { dropdown.ClearOptions(); dropdown.AddOptions(labels); }
            if (useImageSelection && charactersPanel != null && seatDropdowns != null && seatDropdowns.Length == 4 &&
                Array.TrueForAll(seatDropdowns, dropdown => dropdown != null))
            {
                picker = charactersPanel.AddComponent<MatchCharacterPicker>();
                picker.Initialize(choices, seatDropdowns, errorText, CanSelect, characterSelectionFont);
            }
            MatchSetupData previous = MatchSetupData.Returning;
            MatchSetupData.Returning = null;
            if (previous == null) { ShowRules(); return; }
            draft.Spectator = previous.Spectator;
            draft.Abilities = previous.Abilities;
            draft.Bonds = previous.Bonds;
            draft.Joker = previous.Joker;
            draft.Raise = previous.Raise;
            draft.Multiplier = previous.Multiplier;
            draft.Rounds = previous.Rounds;
            draft.InitialPoints = previous.InitialPoints;
            RestoreRuleControls();
            if (seatDropdowns != null && previous.SelectedIds != null)
                for (int i = 0; i < seatDropdowns.Length && i < previous.SelectedIds.Length; i++)
                    if (seatDropdowns[i] != null)
                        seatDropdowns[i].SetValueWithoutNotify(choices.FindIndex(c => c.CharacterId == previous.SelectedIds[i]) + 1);
            if (MatchSetupData.ReturnToCharacters) ShowCharacters(); else ShowRules();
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
        }
        public void ShowRules() => Show(0);
        public void ShowCharacters()
        {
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
            if (seatDropdowns == null || seatDropdowns.Length != 4 || !Array.TrueForAll(seatDropdowns, dropdown => dropdown != null) || choices.Count < 4)
            { Error("4体以上の登録が必要です。"); return; }
            var selected = new CharacterData[4];
            var remaining = new List<CharacterData>(choices);
            for (int i = 0; i < 4; i++)
            {
                int index = seatDropdowns[i].value - 1;
                if (index < 0) continue;
                if (index >= choices.Count) { Error("キャラクター選択が不正です。"); return; }
                var character = choices[index];
                if (!CanSelect(i, character)) { Error("未解放のキャラクターは選択できません。"); return; }
                if (!remaining.Remove(character)) { Error("同じキャラクターは選択できません。"); return; }
                selected[i] = character;
            }
            for (int i = 0; i < 4; i++)
                if (selected[i] == null)
                {
                    // 人間のランダム枠を先に確定。CPUの手動指定は既に除外済み。
                    var available = remaining.FindAll(character => CanSelect(i, character));
                    if (available.Count == 0) { Error("使用可能なキャラクターが足りません。参加者を選び直してください。"); return; }
                    selected[i] = available[UnityEngine.Random.Range(0, available.Count)];
                    remaining.Remove(selected[i]);
                }
            draft.SelectedIds = new string[4];
            for (int i = 0; i < 4; i++)
                draft.SelectedIds[i] = seatDropdowns[i].value == 0 ? null : selected[i].CharacterId;
            draft.Characters = selected;
            Show(2);
            confirmationText.text = (draft.Spectator ? "CPU観戦" : "通常対戦") + " / " + (draft.Abilities ? "神獣バトル" : "ノーマル") + " / " + draft.Rounds + "局\n";
            for (int i = 0; i < 4; i++) confirmationText.text += (i == 0 && !draft.Spectator ? "PLAYER" : "CPU") + " : " + selected[i].DisplayName + "\n";
        }
        private void Error(string message) { if (errorText != null) errorText.text = message; Debug.LogWarning(message, this); }
        /// <summary>確定した設定を渡して対戦シーンをロードする。</summary>
        public void BeginMatch()
        {
            if (starting) return;
            if (draft.Characters == null) { Error("先に参加者を確定してください。"); return; }
            if (!RefreshProgress()) { Error("解放データを読み込めませんでした。"); return; }
            for (int i = 0; i < draft.Characters.Length; i++)
                if (!CanSelect(i, draft.Characters[i])) { Error("参加者の解放状態が変わりました。選び直してください。"); return; }
            if (string.IsNullOrWhiteSpace(pokerScenePath) || !Application.CanStreamedLevelBeLoaded(pokerScenePath))
            { Error("Scene Listに遷移先を登録してください: " + pokerScenePath); return; }
            var loader = SceneLoader.Instance;
            if (loader != null && loader.IsLoading) { Error("シーン遷移中です。"); return; }
            draft.ScenePath = pokerScenePath;
            draft.SetupScenePath = gameObject.scene.path;
            MatchSetupData.Pending = draft;
            starting = true;
            try
            {
                if (loader != null)
                {
                    loader.LoadingFailed += OnLoadingFailed;
                    if (!loader.LoadScene(pokerScenePath)) OnLoadingFailed(pokerScenePath);
                }
                else if (SceneManager.LoadSceneAsync(pokerScenePath) == null) OnLoadingFailed(pokerScenePath);
            }
            catch (Exception exception)
            {
                OnLoadingFailed(pokerScenePath);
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
