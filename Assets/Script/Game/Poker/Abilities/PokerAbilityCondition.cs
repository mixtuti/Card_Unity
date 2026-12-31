namespace Game.Poker.Abilities
{
    /// <summary>局精算時に判定する発動条件。</summary>
    public enum PokerAbilityCondition
    {
        Win, Loss, Participation, EveryNthRound, LossStreak, PointsAtMost, Metric
    }
}
