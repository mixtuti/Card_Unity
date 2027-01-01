using System.Linq;
using Framework.Achievements;
using Framework.Audio;
using System;
using System.Text;
using Game.Match;
using UnityEngine.SceneManagement;
using Framework.Match.UI;
using Framework.Abilities.UI;
using Framework.SceneManagement;
using Framework.Match;
using TMPro;
using UnityEngine;

namespace Game.Poker
{
    public sealed partial class PokerGameController
    {
        [Header("試合報酬")]
        [SerializeField] private bool enableCoinRewards = true;
        [SerializeField] private MatchRewardPolicy rewardPolicy;
        [SerializeField] private TMP_Text matchResultText;
        private string rewardMatchId;
        private string finalResult;
        private bool rewardSettled;
        [Header("リザルト演出")]
        [SerializeField] private bool showResultPanel = true;
        [SerializeField] private MatchResultPanel resultPanel;
        [SerializeField] private string resultTitleScenePath = "";
        [SerializeField] private string resultSetupScenePath = "Assets/Scenes/MatchSetup.unity";
        private bool resultNavigating;
        private int resultCoins;
        private long resultBalance;
        private bool resultSaved;
        private bool resultShown;

        /// <summary>新規試合の報酬状態を初期化する。</summary>
        private void ResetMatchReward()
        {
            resultNavigating = false;
            rewardMatchId = Guid.NewGuid().ToString("N");
            rewardSettled = false;
            resultShown = false;
            resultSaved = false;
            resultCoins = 0;
            resultBalance = 0;
            if (resultPanel != null) resultPanel.Hide();
            finalResult = "";
            if (matchResultText != null) matchResultText.gameObject.SetActive(false);
        }

        /// <summary>総合順位を表示し、通常対戦のみ報酬を保存する。</summary>
        private void PresentMatchReward()
        {
            if (match == null || match.Phase != PokerPhase.Finished) return;
            if (!rewardSettled)
            {
                var order = new int[PokerMatch.SeatCount];
                for (int i = 0; i < order.Length; i++) order[i] = i;
                Array.Sort(order, (a, b) => match.Seats[b].Points.CompareTo(match.Seats[a].Points));
                var text = new StringBuilder("総合結果 / " + match.Round + "局\n");
                int rank = 1;
                int humanRank = 1;
                for (int i = 0; i < order.Length; i++)
                {
                    if (i > 0 && match.Seats[order[i]].Points != match.Seats[order[i - 1]].Points) rank = i + 1;
                    if (order[i] == PokerMatch.HumanSeat) humanRank = rank;
                    text.AppendLine(rank + "位  " + seats[order[i]].PlayerName + "  " + match.Seats[order[i]].Points + "点");
                }
                var facts=AchievementMatchFacts.Create(match.Round,match.MaxRounds,match.Seats.Select(s=>s.Points).ToArray(),
                    matchCharacterIds,!enableAbilities&&!enableBonds,includeJoker&&allowRaise&&useMultiplier,initialPoints,match.GetLeaders())
                    .Feature("soleSurvivor",humanRank==1&&match.Seats.Skip(1).All(s=>s.Points==0)&&match.Seats[0].Points>0);
                if(spectatorMode)AchievementMatchFacts.RecordSpectated(rewardMatchId,AchievementGame.Poker,match.Round,facts.Scores,facts.Characters,facts.Winners);
                if (spectatorMode || !enableCoinRewards) text.Append(spectatorMode?"観戦実績のみ / 通常報酬なし":"コイン報酬なし");
                else
                {
                    MatchRewardPolicy policy = rewardPolicy;
                    bool temporary = policy == null;
                    if (temporary) policy = ScriptableObject.CreateInstance<MatchRewardPolicy>();
                    try
                    {
                        int coins = policy.Calculate(humanRank, order.Length, match.Round);
                        long balance = CoinWallet.Claim(rewardMatchId, coins, matchCharacterIds[PokerMatch.HumanSeat],
                            humanRank, match.Round, match.Seats[PokerMatch.HumanSeat].Points, AchievementGame.Poker, facts);
                        resultCoins = coins;
                        resultBalance = balance;
                        resultSaved = true;
                        text.Append("報酬 +" + coins + " コイン / 所持 " + balance);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogError("報酬保存失敗: " + exception, this);
                        text.Append("報酬保存失敗");
                    }
                    finally { if (temporary) Destroy(policy); }
                }
                finalResult = text.ToString();
                rewardSettled = true;
            }
            if (matchResultText != null)
            {
                matchResultText.gameObject.SetActive(true);
                matchResultText.text = finalResult;
            }
            else statusText.text = finalResult;
            if (!showResultPanel || resultShown || IsCutinPlaying || (spectatorMode && spectatorAutoReplay)) return;
            Canvas canvas = primaryButton.GetComponentInParent<Canvas>();
            if (resultPanel == null && canvas != null)
                resultPanel = MatchResultPanel.Create(canvas.rootCanvas.transform, primaryLabel.font);
            if (resultPanel == null) return;
            resultShown = true;
            // リザルト曲がなければ対戦曲を維持する。
            AudioManager.Instance?.PlayBgm("bgm.result");
            primaryButton.gameObject.SetActive(false);
            clearButton.gameObject.SetActive(false);
            foldButton.gameObject.SetActive(false);
            if (sortButton != null) sortButton.gameObject.SetActive(false);
            foreach (var button in amountButtons) button.gameObject.SetActive(false);
            if (abilityButton != null) abilityButton.gameObject.SetActive(false);
            if (abilityOptionButton != null) abilityOptionButton.gameObject.SetActive(false);
            var orderForView = new int[PokerMatch.SeatCount];
            for (int i = 0; i < orderForView.Length; i++) orderForView[i] = i;
            Array.Sort(orderForView, (a, b) => { int cmp = match.Seats[b].Points.CompareTo(match.Seats[a].Points); return cmp != 0 ? cmp : a.CompareTo(b); });
            var rows = new MatchResultEntry[orderForView.Length];
            int place = 1;
            for (int i = 0; i < rows.Length; i++)
            {
                int seat = orderForView[i];
                if (i > 0 && match.Seats[seat].Points != match.Seats[orderForView[i - 1]].Points) place = i + 1;
                CharacterAppearanceData style = cutinPlayer != null ? cutinPlayer.GetCharacterAppearance(matchCharacterIds[seat]) : null;
                rows[i] = new MatchResultEntry(place, seats[seat].PlayerName, match.Seats[seat].Points, seats[seat].PlayerIcon, style, !spectatorMode && seat == PokerMatch.HumanSeat);
            }
            resultPanel.Show(rows, match.Round, match.MaxRounds, resultCoins, resultBalance, resultSaved,
                spectatorMode || !enableCoinRewards ? "コイン報酬なし" : "報酬保存失敗",
                StartMatch, ReturnFromResult, () => ReturnToSetup(true), () => ReturnToSetup(false));
        }

        /// <summary>対戦設定を保持して選択画面へ戻る。</summary>
        private void ReturnToSetup(bool characters)
        {
            var setup = activeSetup ?? new MatchSetupData();
            setup.Spectator = spectatorMode;
            setup.Abilities = enableAbilities;
            setup.Bonds = enableBonds;
            setup.Joker = includeJoker;
            setup.Raise = allowRaise;
            setup.Multiplier = useMultiplier;
            setup.Rounds = maxRounds;
            setup.InitialPoints = initialPoints;
            if (setup.SelectedIds == null) setup.SelectedIds = (string[])matchCharacterIds.Clone();
            string path = string.IsNullOrEmpty(setup.SetupScenePath) ? resultSetupScenePath : setup.SetupScenePath;
            if (resultNavigating || !Application.CanStreamedLevelBeLoaded(path)) { Debug.LogWarning("対戦設定シーンを確認してください: " + path, this); return; }
            MatchSetupData.Returning = setup;
            MatchSetupData.ReturnToCharacters = characters;
            if (!LoadResultScene(path)) MatchSetupData.Returning = null;
        }

        /// <summary>設定されたタイトルシーンへ戻る。</summary>
        private void ReturnFromResult()
        {
            LoadResultScene(string.IsNullOrEmpty(resultTitleScenePath) ? "Assets/Scenes/Title.unity" : resultTitleScenePath);
        }

        /// <summary>多重遷移を防ぎ、ロード失敗時は再操作を許可する。</summary>
        private bool LoadResultScene(string path)
        {
            if (resultNavigating || !Application.CanStreamedLevelBeLoaded(path)) return false;
            var loader = SceneLoader.Instance;
            if (loader != null && loader.IsLoading) return false;
            resultNavigating = true;
            if (loader != null)
            {
                loader.LoadingFailed += OnResultLoadingFailed;
                if (loader.LoadScene(path)) return true;
                OnResultLoadingFailed(path);
                return false;
            }
            if (SceneManager.LoadSceneAsync(path) != null) return true;
            resultNavigating = false;
            return false;
        }

        /// <summary>失敗した遷移の状態を解除する。</summary>
        private void OnResultLoadingFailed(string path)
        {
            if (SceneLoader.Instance != null) SceneLoader.Instance.LoadingFailed -= OnResultLoadingFailed;
            MatchSetupData.Returning = null;
            resultNavigating = false;
        }
    }
}
