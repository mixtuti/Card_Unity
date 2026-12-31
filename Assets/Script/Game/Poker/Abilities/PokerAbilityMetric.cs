namespace Game.Poker.Abilities
{
    /// <summary>局中の情報を数値化し、条件と段階的な加点に利用する。</summary>
    public enum PokerAbilityMetric
    {
        None, FinalRank, InitialRank, ImprovedRank, SuitCount, RankCount, DistinctSuits,
        ConsecutiveRanks, MinColorCount, RedPair, ExchangeCount, OpeningGap, OpeningLast,
        Paid, RoundParity, WinStreak, LossStreak, Counters, WinnerRankDifference, SpecialHand,
        ActionUsed
    }
}
