using System;
using System.Collections.Generic;
using Game.Characters;
using Framework.SceneManagement;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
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
        private readonly MatchSetupData draft = new MatchSetupData();
        private readonly List<CharacterData> choices = new List<CharacterData>();
        /// <summary>初期選択肢を構築する。</summary>
        private void Awake()
        {
            if (catalog != null && catalog.Characters != null)
                foreach (var character in catalog.Characters)
                    if (character != null && character.PokerAbility != null && !choices.Exists(c => c.CharacterId == character.CharacterId)) choices.Add(character);
            var labels = new List<string> { "ランダム" };
            foreach (var character in choices) labels.Add(character.DisplayName);
            foreach (var dropdown in seatDropdowns) { dropdown.ClearOptions(); dropdown.AddOptions(labels); }
            ShowRules();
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
        public void ShowCharacters() => Show(1);
        /// <summary>重複を避けてランダム枠を確定し、確認画面に進む。</summary>
        public void Confirm()
        {
            if (seatDropdowns.Length != 4 || choices.Count < 4) { Error("4体以上の登録が必要です。"); return; }
            var selected = new CharacterData[4];
            var remaining = new List<CharacterData>(choices);
            for (int i = 0; i < 4; i++)
            {
                int index = seatDropdowns[i].value - 1;
                if (index < 0) continue;
                var character = choices[index];
                if (!remaining.Remove(character)) { Error("同じキャラクターは選択できません。"); return; }
                selected[i] = character;
            }
            for (int i = 0; i < 4; i++)
                if (selected[i] == null) { int index = UnityEngine.Random.Range(0, remaining.Count); selected[i] = remaining[index]; remaining.RemoveAt(index); }
            draft.Characters = selected;
            Show(2);
            confirmationText.text = (draft.Spectator ? "CPU観戦" : "通常対戦") + " / " + (draft.Abilities ? "神獣バトル" : "ノーマル") + " / " + draft.Rounds + "局\n";
            for (int i = 0; i < 4; i++) confirmationText.text += (i == 0 && !draft.Spectator ? "PLAYER" : "CPU") + " : " + selected[i].DisplayName + "\n";
        }
        private void Error(string message) { if (errorText != null) errorText.text = message; else Debug.LogWarning(message, this); }
        /// <summary>確定した設定を渡して対戦シーンをロードする。</summary>
        public void BeginMatch()
        {
            if (draft.Characters == null || SceneLoader.Instance == null || SceneLoader.Instance.IsLoading) return;
            draft.ScenePath = pokerScenePath;
            MatchSetupData.Pending = draft;
            if (!SceneLoader.Instance.LoadScene(pokerScenePath)) { MatchSetupData.Pending = null; Error("シーンを読み込めませんでした。"); }
        }
    }
}
