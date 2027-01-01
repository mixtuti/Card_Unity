using System;

namespace Framework.Match
{
    /// <summary>観戦するCPUの席と画面の位置を対応付ける。対戦モデルの席順や手番は変更しない。</summary>
    public sealed class SpectatorPerspective
    {
        public int SeatCount { get; }
        /// <summary>人間席の表示位置（画面の目立つ席）に表示する実際のCPU席。</summary>
        public int FocusSeat { get; private set; }

        public SpectatorPerspective(int seatCount)
        {
            if (seatCount < 2) throw new ArgumentOutOfRangeException(nameof(seatCount));
            SeatCount = seatCount;
        }

        public void Reset() => FocusSeat = 0;
        public void Next() => FocusSeat = (FocusSeat + 1) % SeatCount;
        /// <summary>実際の席番号から画面上の番号へ変換。</summary>
        public int SlotOf(int seat) => (seat - FocusSeat + SeatCount) % SeatCount;
        /// <summary>画面上の位置から実際の席番号へ変換。</summary>
        public int SeatAt(int slot) => (slot + FocusSeat) % SeatCount;
    }
}
