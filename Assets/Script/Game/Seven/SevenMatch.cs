using System;
using System.Collections.Generic;
using System.Linq;
using Game.Cards;

namespace Game.Seven
{
    [Serializable]
    public sealed class SevenRules
    {
        public int Rounds = 8, PassLimit = 3;
        public bool Joker, Tunnel, Abilities, Bonds;
        /// <summary>試合制限能力は基準局数ごとに初期回数を加算する。0で無効。</summary>
        public int ScaleEveryRounds = 8, ScaleBonus = 1;
        public SevenRules Copy() => new SevenRules
        {
            Rounds = Math.Max(1, Math.Min(100, Rounds)), PassLimit = Math.Max(0, Math.Min(20, PassLimit)),
            Joker = Joker, Tunnel = Tunnel, Abilities = Abilities, Bonds = Abilities && Bonds,
            ScaleEveryRounds = Math.Max(0, ScaleEveryRounds), ScaleBonus = Math.Max(0, ScaleBonus)
        };
    }
    public enum SevenPhase { Playing, RoundResult, Finished }
    public sealed class SevenSeat
    {
        internal readonly List<CardData> Cards = new List<CardData>();
        public int CardCount => Cards.Count;
        public int Passes { get; internal set; }
        public int Rank { get; internal set; }
        public int Points { get; internal set; }
        public int RoundPoints { get; internal set; }
        public bool Eliminated { get; internal set; }
        public bool Cleared { get; internal set; }
        public CardData[] CopyHand() => Cards.ToArray();
    }

    /// <summary>物理札・手番・順位を管理する。能力からも同じ札移動処理を使用する。</summary>
    public sealed partial class SevenMatch
    {
        public const int SeatCount = 5;
        private readonly SevenRules rules;
        private readonly Random random;
        private readonly SevenSeat[] seats = Enumerable.Range(0, SeatCount).Select(_ => new SevenSeat()).ToArray();
        private readonly int[] board = new int[CardData.StandardCardCount];
        private readonly List<int> finish = new List<int>(), eliminated = new List<int>(), discarded = new List<int>();
        public IReadOnlyList<SevenSeat> Seats => Array.AsReadOnly(seats);
        public IReadOnlyList<int> Board => Array.AsReadOnly(board);
        public IReadOnlyList<int> Discarded => discarded.AsReadOnly();
        public int Turn { get; private set; }
        public int Round { get; private set; }
        public int MaxRounds => rules.Rounds;
        public int PassLimit => rules.PassLimit;
        public bool Tunnel { get; private set; }
        public bool Joker => rules.Joker;
        public SevenPhase Phase { get; private set; }
        public int LastActor { get; private set; } = -1;
        public int LastSlot { get; private set; } = -1;
        public bool LastTunnel { get; private set; }
        public bool LastReplacedJoker { get; private set; }
        public bool LastEliminated { get; private set; }
        public bool LastCleared { get; private set; }
        public int HumanPassActions { get; private set; }
        public int[] RoundStartScores { get; private set; }
        public int HumanPlacements { get; private set; }
        public int HumanEdgePlacements { get; private set; }
        public int HumanLastPlacementRank { get; private set; }
        public int HumanRemainingAtElimination { get; private set; }
        public bool HumanGateAtElimination { get; private set; }
        public bool HumanJokerAtElimination { get; private set; }
        public int HumanJokerPlacements { get; private set; }
        public int HumanJokerReplacements { get; private set; }
        public int HumanTunnelPlacements { get; private set; }
        public int PlacedCount => board.Count(x => x >= 0);
        public SevenMatch(SevenRules settings = null, Random rng = null, string[] characterIds = null,
            SevenAbilityRule[] abilityRules = null, SevenBondRule[] bondRules = null)
        {
            rules = (settings ?? new SevenRules()).Copy(); random = rng ?? new Random();
            ConfigureAbilities(characterIds, abilityRules, bondRules); BeginRound();
        }

        /// <summary>全札を配り、4種の7を配置。ダイヤ7の元所有者から開始。</summary>
        private void BeginRound()
        {
            Round++; Phase = SevenPhase.Playing; Tunnel = rules.Tunnel;
            HumanPassActions=HumanJokerPlacements=HumanJokerReplacements=HumanTunnelPlacements=0;
            HumanPlacements=HumanEdgePlacements=HumanLastPlacementRank=HumanRemainingAtElimination=0;
            HumanGateAtElimination=HumanJokerAtElimination=false;
            RoundStartScores=seats.Select(x=>x.Points).ToArray();
            finish.Clear(); eliminated.Clear(); discarded.Clear(); ResetAction(-1);
            for (int i = 0; i < board.Length; i++) board[i] = -1;
            foreach (var seat in seats)
            { seat.Cards.Clear(); seat.Passes = seat.Rank = seat.RoundPoints = 0; seat.Eliminated = seat.Cleared = false; }
            var deck = new CardDeck(rules.Joker, random);
            deck.Shuffle();
            for (int i = 0; i < (rules.Joker ? 53 : 52); i++)
            {
                int owner = (i + Round - 1) % SeatCount;
                CardData card = deck.Draw();
                if (!card.IsJoker && card.Rank == CardRank.Seven)
                { board[card.Id] = card.Id; if (card.Suit == CardSuit.Diamonds) Turn = owner; }
                else seats[owner].Cards.Add(card);
            }
            foreach (var seat in seats) SortHand(seat);
            ResetRoundAbilities(); BeginTurn(Turn);
        }
        private static void SortHand(SevenSeat seat) => seat.Cards.Sort((a,b)=>a.Id.CompareTo(b.Id));
        private static int Suit(int id) => id / 13;
        private static int Number(int id) => id % 13 + 1;
        private static int Mask(int id) => 1 << Suit(id);
        private static bool Real(int id) => id >= 0 && id < 52;
        private static bool Red(int id) => Real(id) && (Mask(id) & 6) != 0;
        private int Distance(int a, int b) { int d=Math.Abs(Number(a)-Number(b)); return Tunnel?Math.Min(d,13-d):d; }

        public bool IsAdjacent(int slot)
        {
            if (!Real(slot) || board[slot] >= 0) return false;
            int rank = slot % 13;
            return (rank > 0 && board[slot - 1] >= 0) || (rank < 12 && board[slot + 1] >= 0) ||
                   (Tunnel && (rank == 0 && board[slot + 12] >= 0 || rank == 12 && board[slot - 12] >= 0));
        }
        private bool TunnelPlacement(int slot) => Real(slot) && board[slot]<0 && Tunnel &&
            (Number(slot)==1 && board[slot+12]>=0 && board[slot+1]<0 || Number(slot)==13 && board[slot-12]>=0 && board[slot-1]<0);
        private bool Owns(int seat,int id) => seats[seat].Cards.Any(c=>c.Id==id);
        private bool NormalLegal(int seat,int id,bool ignoreLocks=false)
        {
            if(id==52) return JokerTargets(seat,ignoreLocks).Length>0;
            if(!Real(id)) return false;
            return (IsAdjacent(id)||board[id]==52||SelfTunnel(seat,id)) && (ignoreLocks||Unlocked(seat,id)) &&
                (seat!=Turn||bonusSuit<0||Suit(id)!=bonusSuit);
        }
        public int[] JokerTargets() => JokerTargets(Turn,false);
        private int[] JokerTargets(int seat,bool ignoreLocks) => Enumerable.Range(0,52)
            .Where(id=>IsAdjacent(id)&&(ignoreLocks||Unlocked(seat,id))&&(seat!=Turn||bonusSuit<0)).ToArray();
        public int[] LegalCards(int seat) => seat<0||seat>=SeatCount||!Active(seat)?Array.Empty<int>():
            seats[seat].Cards.Where(c=>NormalLegal(seat,c.Id)).Select(c=>c.Id).ToArray();
        public bool CanPlay(int seat,int cardId,int target=-1) => Phase==SevenPhase.Playing && seat==Turn &&
            Owns(seat,cardId) && (cardId==52?JokerTargets().Contains(target):
            (target==-1||target==cardId)&&NormalLegal(seat,cardId));
        public bool CanPass(int seat) => Phase==SevenPhase.Playing && seat==Turn;
        public bool Play(int seat,int cardId,int target=-1)
        {
            if(!CanPlay(seat,cardId,target))return false;
            ResetAction(seat); ResolvePlacement(seat,cardId,target,false); return true;
        }
        /// <summary>使用可能性を検査済みの実物札を移動する。ジョーカーの重複回収を禁止。</summary>
        private void Put(int seat,int id,int target=-1)
        {
            int slot=id==52?target:id;
            bool selfTunnel=SelfTunnel(seat,id)&&!IsAdjacent(id);
            if(seat==0)
            {
                HumanPlacements++;HumanLastPlacementRank=id==52?0:Number(id);
                if(HumanLastPlacementRank==1||HumanLastPlacementRank==13)HumanEdgePlacements++;
                if(id==52)HumanJokerPlacements++;
                if(board[slot]==52)HumanJokerReplacements++;
                if(TunnelPlacement(slot)||selfTunnel)HumanTunnelPlacements++;
            }
            if(board[slot]==52) discarded.Add(52);
            board[slot]=id; seats[seat].Cards.RemoveAll(c=>c.Id==id);
            TrackPlacement(seat,id,slot);
            if(selfTunnel)Use(seat,"自分だけA↔Kトンネルを通過！");
        }
        private void ResolvePlacement(int seat,int id,int target,bool bypass)
        {
            int slot=id==52?target:id; bool wasBonus=bonus;
            int prior=lastPlaced, priorSeat=lastOwner;
            LastSlot=slot; LastTunnel=TunnelPlacement(slot); LastReplacedJoker=board[slot]==52;
            bonus=false; bonusSuit=-1; skillState[seat].LastPass=false;
            Put(seat,id,target); turnAllowed[seat]=15;
            if(seats[seat].CardCount==0){ MarkCleared(seat); AdvanceFrom(seat);return; }
            int skip=seat;
            if(id!=52 && !wasBonus)
            {
                ApplyPlacementBonds(seat,id);
                if(seats[seat].CardCount>0) ApplyPlacementAbility(seat,id,prior,priorSeat,LastTunnel,ref skip);
                if(seats[seat].CardCount>0&&!bonus) ApplyAfterBonds(seat,id,ref skip);
            }
            if(seats[seat].CardCount==0){MarkCleared(seat); bonus=false; bonusSuit=-1;}
            if(!bonus) AdvanceFrom(skip);
        }
        public bool Pass(int seat)
        {
            if(!CanPass(seat)) return false;
            if(seat==0)HumanPassActions++;
            ResetAction(seat);
            var player=seats[seat];
            if(TryAvoidPass(seat)){AdvanceFrom(seat);return true;}
            if(player.Passes<rules.PassLimit)
            { player.Passes++; skillState[seat].Passed=true; skillState[seat].LastPass=true; OnNormalPass(seat); }
            else if(!TryPreventElimination(seat))
            {
                if(seat==0)
                {
                    HumanRemainingAtElimination=player.CardCount;
                    HumanGateAtElimination=player.Cards.Any(c=>!c.IsJoker&&(c.Rank==CardRank.Six||c.Rank==CardRank.Eight));
                    HumanJokerAtElimination=player.Cards.Any(c=>c.IsJoker);
                }
                player.Eliminated=true; eliminated.Add(seat); player.Rank=SeatCount-eliminated.Count+1; LastEliminated=true;
                ReleaseLocks(seat); InvalidateIntel(seat);
                foreach(var c in player.Cards)
                { if(c.IsJoker)discarded.Add(52);else {if(board[c.Id]==52)discarded.Add(52);board[c.Id]=c.Id;} }
                player.Cards.Clear(); OnElimination(seat);
            }
            AdvanceFrom(seat);return true;
        }
        private void MarkCleared(int seat)
        {
            if(!Active(seat))return;
            seats[seat].Cleared=true; finish.Add(seat); seats[seat].Rank=finish.Count; ReleaseLocks(seat);
            LastCleared |= seat==LastActor;
            if(seat!=LastActor) AddNotice(seat,"seven:finish",seats[seat].Rank+"位・上がり！","予約札で手札を出し切りました");
        }
        private void ResetAction(int seat)
        { LastActor=seat; LastSlot=-1; LastTunnel=LastReplacedJoker=LastEliminated=LastCleared=false; notices.Clear(); }
        private bool Active(int i) => !seats[i].Cleared&&!seats[i].Eliminated;
        private int ActiveCount => Enumerable.Range(0,SeatCount).Count(Active);
        private int NextSeat(int from)
        {
            for(int j=1;j<=SeatCount;j++){int i=(from+j*Direction+SeatCount)%SeatCount;if(Active(i))return i;}
            return -1;
        }
        private void AdvanceFrom(int from)
        {
            turnAllowed[Turn]=15;
            // 予約札で上がる席が連続しても、同じ手番を二重に進めない。
            while(ActiveCount>1)
            {
                Turn=NextSeat(from);
                BeginTurn(Turn);
                if(seats[Turn].CardCount>0)return;
                MarkCleared(Turn);from=Turn;
            }
            var active=Enumerable.Range(0,SeatCount).Where(Active).ToArray();
            var order=finish.Concat(active).Concat(eliminated.AsEnumerable().Reverse()).ToArray();
            for(int i=0;i<order.Length;i++)
            { var seat=seats[order[i]];seat.Rank=i+1;seat.RoundPoints=SeatCount-i-1;seat.Points+=seat.RoundPoints; }
            SettleBonds(); Phase=SevenPhase.RoundResult; bonus=false;bonusSuit=-1;
        }
        public bool Advance()
        {
            if(Phase!=SevenPhase.RoundResult)return false;
            if(Round>=MaxRounds)Phase=SevenPhase.Finished;else BeginRound();return true;
        }
    }

    /// <summary>自分の手札と公開盤面から合法札を選ぶ。</summary>
    public static class SevenCpu
    {
        public static int Choose(SevenMatch match,int seat,out int target)
        {
            target=-1;var moves=match.LegalCards(seat);if(moves.Length==0)return -1;
            var hand=match.Seats[seat].CopyHand();
            int Score(int id)
            {
                if(id==52)return -100;int rank=id%13;
                return hand.Count(c=>!c.IsJoker&&c.Id/13==id/13&&(Math.Abs(c.Id-id)==1||match.Tunnel&&Math.Abs(c.Id-id)==12))*20+Math.Abs(rank-6);
            }
            int card=moves.OrderByDescending(Score).ThenBy(id=>id).First();
            if(card==52)target=match.JokerTargets().OrderByDescending(Score).ThenBy(id=>id).First();
            return card;
        }
    }
}
