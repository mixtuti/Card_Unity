using System;
using Mirror;

namespace Framework.Network.Integrations.Mirror
{
    public enum OnlinePokerPhase : byte { Bet, Exchange, AfterExchange, Raise, Call, Result, Finished }
    public enum OnlinePokerAction : byte { Bet, Exchange, Raise, Call, Fold, Advance, Ability, CycleOption, FinishAbilities, Select, GameAction }

    /// <summary>参加者に公開できる席状態。Cardsは本人または公開済みの手札のみ。</summary>
    [Serializable]
    public struct OnlinePokerSeatState
    {
        public int Points, CardCount, ExchangeCount, Delta;
        public bool Active, Folded, Submitted, Won;
        public int[] Cards;
        public string HandName, AbilityStatus, AbilityDescription;
        public bool Blackened;
    }

    /// <summary>全員へ配信可能な確定通知。非公開札は含めない。</summary>
    [Serializable]
    public struct OnlinePokerNotice
    {
        public int Serial, Round, Actor, Partner, Kind;
        public string Id, Name, Detail, Usage;
    }

    /// <summary>個別配信する盤面。Stepは同時操作の受付段階、Versionは画面更新番号。</summary>
    public struct OnlinePokerSnapshot : NetworkMessage
    {
        // ポーカー以外の共通盤面。公開領域と本人操作候補を分離する。
        public LobbyGameKind Game;
        public int Turn, Dealer, Stock;
        public int[] Board, Field, Selection;
        // 本人の出札可能IDのみ。おやつ取り合い専用。
        public int[] LegalSelection;
        public OnlineTableGroup[] Groups;
        public string TableMessage;
        public string[] Options;
        public int MatchId, Step, Version, Round, MaxRounds, Pot, EntryFee, RaiseAmount, Raiser, Prize, Bonus, Viewer, Limit;
        public bool CanAct, FoldWin, AbilityCanUse, AbilityMustChoose, ReverseNumbers, ReverseRoles;
        public int SelectionLimit;
        public string AbilityName, AbilityOption, PrivateInfo;
        // 終局でのみホストが確定する戦績用データ。試合中の非公開情報を含まない。
        public string FinalId;
        public int RoundWins, AbilityUses, BondUses;
        public bool Rematch, Comeback, CloseWin;
        public OnlinePokerNotice[] Notices;
        public OnlinePokerPhase Phase;
        public OnlinePokerSeatState[] Seats;
    }

    [Serializable]
    public struct OnlineTableGroup
    {
        public int Seat;
        public string Label;
        public int[] Cards;
    }

    /// <summary>本人の操作要求。席番号は送らず、ホストが接続元から解決。</summary>
    public struct OnlinePokerRequest : NetworkMessage
    {
        public int MatchId, Step, Serial, Amount;
        public OnlinePokerAction Action;
        public int[] Cards;
    }

    public struct OnlinePokerReply : NetworkMessage
    {
        public int MatchId, Serial;
        public bool Accepted;
        public string Message;
    }

    /// <summary>通信基盤からゲームロジックを分離するためのホスト専用契約。</summary>
    public interface IOnlineTurnSession : IOnlinePokerSession
    {
        bool StepCpu();
    }

    public interface IOnlinePokerSession
    {
        /// <summary>ゲスト席の状態を保持してCPU操作へ移行する。ホスト席は変更しない。</summary>
        bool TryTakeOver(int seat);
        OnlinePokerSnapshot Snapshot(int viewer);
        bool TryAct(int seat,int step,OnlinePokerAction action,int amount,int[] cards);
    }
}
