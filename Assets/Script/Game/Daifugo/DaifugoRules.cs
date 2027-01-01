using System;

namespace Game.Daifugo
{
    /// <summary>大富豪の対戦設定。試合開始時にコピーして使用する。</summary>
    [Serializable]
    public sealed class DaifugoRules
    {
        /// <summary>52枚にジョーカー1枚を追加する。</summary>
        public bool Joker = true;
        /// <summary>同数字4枚で革命を起こす。</summary>
        public bool Revolution = true;
        /// <summary>8を含む組を出した場合、場を流す。</summary>
        public bool EightCut = true;
        /// <summary>単独ジョーカーをスペード3で返せる。</summary>
        public bool SpadeThree = true;
        /// <summary>試合の局数。</summary>
        public int Rounds = 8;
        // ローカルルール。共通準備画面で個別に設定する。
        public bool Run;
        public bool SuitLock;
        public bool RankLock;
        public bool ElevenBack;
        public bool SevenGive;
        public bool TenDiscard;
        /// <summary>前局の階級に応じた強制カード交換。</summary>
        public bool Exchange;
        /// <summary>前局大富豪が先に上がれなければ最下位に確定。</summary>
        public bool Fall;
        /// <summary>固有能力の有効化。</summary>
        public bool Abilities;
        /// <summary>成立したペアの連携能力を有効にする。</summary>
        public bool Bonds;
        /// <summary>大富豪・富豪の交換枚数。</summary>
        public int RichExchangeCount = 2;
        public int NobleExchangeCount = 1;
        /// <summary>CPUが同数字をまとめて処理する優先度。</summary>
        public int CpuGroupPreference = 32;
        /// <summary>CPUがジョーカーを温存する優先度。</summary>
        public int CpuJokerPenalty = 65;

        /// <summary>試合中に外部から設定が変更されないようにコピーする。</summary>
        public DaifugoRules Copy() => new DaifugoRules
        {
            Joker = Joker, Revolution = Revolution, EightCut = EightCut, Exchange = Exchange, Fall = Fall, Abilities = Abilities, Bonds = Bonds,
            RichExchangeCount = Math.Max(0, Math.Min(5, RichExchangeCount)), NobleExchangeCount = Math.Max(0, Math.Min(5, NobleExchangeCount)),
            SpadeThree = SpadeThree, Run = Run, SuitLock = SuitLock, RankLock = RankLock,
            ElevenBack = ElevenBack, SevenGive = SevenGive, TenDiscard = TenDiscard, Rounds = Math.Max(1, Math.Min(100, Rounds)),
            CpuGroupPreference = Math.Max(0, Math.Min(10000, CpuGroupPreference)),
            CpuJokerPenalty = Math.Max(0, Math.Min(10000, CpuJokerPenalty))
        };
    }

    /// <summary>大富豪の局面。</summary>
    public enum DaifugoExtraAction { None, Give, Discard }
    public enum DaifugoPhase { Playing, RoundResult, Finished, Choosing, Exchanging, Reaction }
}
