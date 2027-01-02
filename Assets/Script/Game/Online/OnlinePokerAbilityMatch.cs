using System;
using Framework.Match;
using Framework.Network.Integrations.Mirror;
using Game.Poker;
using Game.Poker.Abilities;

namespace Game.Online
{
    /// <summary>能力ありの通信対戦を既存ポーカー本体へ接続する。</summary>
    public sealed class OnlinePokerAbilityMatch : IOnlinePokerSession
    {
        private readonly PokerMatch core;

        public OnlinePokerAbilityMatch(LobbyPokerRules rules, bool[] cpu, PokerAbilitySetData[] sets,
            PokerBondRule[] bonds, MatchUseScaling scaling = null, Random random = null)
        {
            if (!rules.Valid || !rules.Abilities || cpu == null || cpu.Length != PokerMatch.SeatCount ||
                sets == null || sets.Length != PokerMatch.SeatCount) throw new ArgumentException("能力戦設定が不正です。");
            core = new PokerMatch(rules.InitialPoints, rules.Rounds, rules.Joker, rules.Raise, rules.Multiplier,
                random, sets, rules.Bonds ? bonds : null, useScaling: scaling, networkCpu: cpu);
        }

        public OnlinePokerSnapshot Snapshot(int viewer) => core.OnlineSnapshot(viewer);
        public bool TryTakeOver(int seat) => core.OnlineTryTakeOver(seat);

        public bool TryAct(int seat, int step, OnlinePokerAction action, int amount, int[] cards)
            => core.OnlineTryAct(seat, step, action, amount, cards);
    }
}
