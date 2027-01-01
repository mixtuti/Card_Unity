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
            if (spectatorMode || !enableCoinRewards)
            {
                rewardMessage = spectatorMode ? "CPU観戦・コイン報酬なし" : "コイン報酬なし";
                return;
            }
            var policy = rewardPolicy;
            bool temporary = policy == null;
            if (temporary) policy = ScriptableObject.CreateInstance<MatchRewardPolicy>();
            try
            {
                int coins = policy.Calculate(humanRank, DaifugoMatch.SeatCount, match.Round);
                long balance = CoinWallet.Claim(rewardMatchId, coins, identities[0] != null ? identities[0].CharacterId : null,
                    humanRank, match.Round, match.Seats[0].Points);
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
