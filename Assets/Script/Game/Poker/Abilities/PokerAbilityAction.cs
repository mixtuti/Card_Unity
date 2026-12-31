namespace Game.Poker.Abilities
{
    /// <summary>手札・山札・情報・宣言に関する任意発動能力。</summary>
    public enum PokerAbilityAction
    {
        None, ExtraDraw, PeekDeck, ReorderDeck, AttractJoker, ChooseDraw,
        ShuffleOthers, ShuffleAll, ReverseNumbers, ReverseRoles, Recycle,
        PeekRole, PeekOpponentCards, Trade, DeclareTwo, DeclareRisk
    }
}
