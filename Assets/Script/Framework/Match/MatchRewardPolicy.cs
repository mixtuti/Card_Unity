using UnityEngine;

namespace Framework.Match
{
    /// <summary>順位と実際の消化局数から報酬を計算する共通設定。</summary>
    [CreateAssetMenu(menuName = "Card Games/Rewards/Match Reward Policy")]
    public sealed class MatchRewardPolicy : ScriptableObject
    {
        [Min(0)] public int FirstPlace = 100;
        [Min(0)] public int LastPlace = 20;
        [Min(1)] public int ReferenceRounds = 8;
        [Min(0)] public float MinimumMultiplier = 0.25f;
        [Min(0)] public float MaximumMultiplier = 3f;

        /// <summary>順位報酬を実消化局数で補正する。</summary>
        public int Calculate(int rank, int participants, int rounds)
        {
            if (participants < 2 || rank < 1 || rank > participants || rounds < 1) return 0;
            float raw = Mathf.Lerp(FirstPlace, LastPlace, (rank - 1f) / (participants - 1));
            float basis = Mathf.Round(raw / 10f) * 10f;
            float factor = Mathf.Clamp((float)rounds / Mathf.Max(1, ReferenceRounds),
                Mathf.Max(0, MinimumMultiplier), Mathf.Max(MinimumMultiplier, MaximumMultiplier));
            return Mathf.Max(0, Mathf.RoundToInt(basis * factor));
        }
    }
}
