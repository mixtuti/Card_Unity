namespace Framework.Match
{
    /// <summary>ゲームに依存しない自動進行の待機・速度・停止状態。</summary>
    public sealed class MatchPlaybackController
    {
        /// <summary>一時停止状態。</summary>
        public bool Paused { get; set; }
        /// <summary>再生速度。</summary>
        public float Speed { get; set; } = 1f;
        /// <summary>次回進行可能な時刻。</summary>
        private float nextTime;

        /// <summary>待機を初期化する。</summary>
        /// <param name="now">現在時刻</param>
        public void ResetClock(float now) { nextTime = now; }

        /// <summary>次の進行まで待機する。</summary>
        /// <param name="now">現在時刻</param>
        /// <param name="seconds">基準待機秒数</param>
        public void Delay(float now, float seconds)
        {
            nextTime = now + System.Math.Max(0f, seconds) / System.Math.Max(0.1f, Speed);
        }

        /// <summary>自動進行できるか判定する。</summary>
        /// <param name="now">現在時刻</param>
        /// <returns>進行可能ならtrue。</returns>
        public bool Ready(float now) => !Paused && now >= nextTime;
    }
}
