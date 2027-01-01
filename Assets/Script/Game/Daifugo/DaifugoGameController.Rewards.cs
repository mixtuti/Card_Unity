using System.Linq;
using Framework.Achievements;
using System;
using Framework.Match;
using UnityEngine;

namespace Game.Daifugo
{
    public sealed partial class DaifugoGameController
    {
        [Header("試合報酬")]
        [SerializeField] private bool enableCoinRewards = true;
        [SerializeField] private MatchRewardPolicy rewardPolicy;
        private string rewardMatchId;
        private bool rewardSettled, resultSaved;
        private int resultCoins;
        private long resultBalance;
        private string rewardMessage;

        /// <summary>新規試合にだけ新しい報酬IDを割り当てる。再表示では再発行しない。</summary>
        private void ResetDaifugoReward()
        {
            rewardMatchId = Guid.NewGuid().ToString("N");
            rewardSettled = resultSaved = false;
            resultCoins = 0; resultBalance = 0;
            rewardMessage = "";
        }

        /// <summary>最終結果の人間席だけに共通ウォレットへの報酬を保存する。</summary>
        private void SettleDaifugoReward(int humanRank)
        {
            if (rewardSettled || match == null || match.Phase != DaifugoPhase.Finished) return;
            rewardSettled = true;
            var facts=AchievementMatchFacts.Create(match.Round,match.MaxRounds,match.Seats.Select(s=>s.Points).ToArray(),
                identities.Select(c=>c!=null?c.CharacterId:"").ToArray(),!settings.Abilities&&!settings.Bonds,
                settings.Joker&&settings.Revolution&&settings.EightCut&&settings.SpadeThree&&settings.Run&&settings.SuitLock&&settings.RankLock&&settings.ElevenBack&&settings.SevenGive&&settings.TenDiscard&&settings.Exchange&&settings.Fall);
            if(spectatorMode)AchievementMatchFacts.RecordSpectated(rewardMatchId,AchievementGame.Daifugo,match.Round,facts.Scores,facts.Characters,facts.Winners);
            if (spectatorMode || !enableCoinRewards)
            {
                rewardMessage = spectatorMode ? "観戦実績のみ / 通常報酬なし" : "コイン報酬なし";
                return;
            }
            var policy = rewardPolicy;
            bool temporary = policy == null;
            if (temporary) policy = ScriptableObject.CreateInstance<MatchRewardPolicy>();
            try
            {
                int coins = policy.Calculate(humanRank, DaifugoMatch.SeatCount, match.Round);
                long balance = CoinWallet.Claim(rewardMatchId, coins, identities[0] != null ? identities[0].CharacterId : null,
                    humanRank, match.Round, match.Seats[0].Points, AchievementGame.Daifugo, facts);
                resultCoins = coins; resultBalance = balance; resultSaved = true;
                rewardMessage = "";
            }
            catch (Exception exception)
            {
                rewardMessage = "報酬保存失敗";
                Debug.LogError("大富豪の報酬保存に失敗: " + exception, this);
            }
            finally { if (temporary) Destroy(policy); }
        }
    }
}
