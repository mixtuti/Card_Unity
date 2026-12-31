namespace Game.Poker.Abilities
{
    /// <summary>ポーカーで利用する連携の条件。数値はPokerBondRuleで調整する。</summary>
    public enum PokerBondCondition
    {
        EitherWins, StartModifier, BothDrawEitherImproves, BothLoseStreakOrLow,
        FirstEligibleSecondRank, LosingSameRoleAsWinner, BothRed, BothLose,
        FirstRankSecondEligible, EitherWinsWithRank, BothLoseLow,
        BothDrawEitherWins, BothMixedEitherRank, BothSameColor,
        BothRankEitherImproves, BothLoseSameRole, EitherSuitsOtherRank,
        BothDrawEitherRank, BothLoseExactRank, WinnerOtherLosesRank,
        BothSuitEitherLoses, BothSuitEitherMore, BothLoseEitherRank,
        ExactlyOneWins, ExactlyOneWinsWithRank, BothRankEitherLoses, BothSuit
    }
}
