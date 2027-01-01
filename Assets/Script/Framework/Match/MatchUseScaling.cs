using System;

namespace Framework.Match
{
    /// <summary>試合全体で消費する能力の上限を予定局数に合わせて補正する共通設定。
    /// 局内回数・回復型・開始時補正の対象外判定は各ゲーム側で行う。</summary>
    [Serializable]
    public sealed class MatchUseScaling
    {
        /// <summary>補正を利用するか。</summary>
        public bool Enabled = true;
        /// <summary>原則として既存の回数設定が想定する局数。</summary>
        public int ReferenceRounds = 8;
        /// <summary>極端な長期戦での上限倍率。1なら実質変更なし。</summary>
        public float MaximumMultiplier = 3f;

        /// <summary>有限回数のみ増加。短い対戦では減らさず、端数は切り上げる。</summary>
        public int Resolve(int baseUses, int scheduledRounds)
        {
            if (!Enabled || baseUses <= 0) return baseUses;
            double ratio = Math.Max(1d, scheduledRounds / (double)Math.Max(1, ReferenceRounds));
            double maximum = float.IsNaN(MaximumMultiplier) || float.IsInfinity(MaximumMultiplier) ? 3d : Math.Max(1d, MaximumMultiplier);
            return (int)Math.Min(int.MaxValue, Math.Ceiling(baseUses * Math.Min(maximum, ratio)));
        }
    }
}
