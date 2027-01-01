using System;
using System.Collections.Generic;
using System.Linq;
using Game.Cards;

namespace Game.SevenBridge
{
    public enum BridgePhase { Draw, Play, RoundResult, Finished }
    public enum BridgeMeldKind { Seven, Set, Run, Chaos }

    /// <summary>公開済みの組。ジョーカーの代用札は組の公開時に固定する。</summary>
    public sealed class BridgeMeld
    {
        public BridgeMeldKind Kind { get; }
        public IReadOnlyList<CardData> Cards { get; }
        public CardData WildAs { get; }
        internal int PrivateUntil;
        internal bool PrivateForever;
        internal static BridgeMeld Special(BridgeMeldKind kind, CardData[] cards) => new BridgeMeld(kind,cards);
        private BridgeMeld(BridgeMeldKind kind, IEnumerable<CardData> cards, CardData wildAs = default)
        {
            Kind = kind; WildAs = wildAs;
            Cards = Array.AsReadOnly(cards.OrderBy(c => c.IsJoker ? wildAs.Id : c.Id).ToArray());
        }

        /// <summary>カードの重複・数字・マークを検査し、成立すると新しい組を返す。</summary>
        public static BridgeMeld Judge(IEnumerable<CardData> source)
        {
            if (source == null) return null;
            var cards = source.ToArray();
            if (cards.Length == 0 || cards.Any(c => !c.IsValid) || cards.Select(c => c.Id).Distinct().Count() != cards.Length) return null;
            if (cards.Length == 1) return (int)cards[0].Rank == 7 ? new BridgeMeld(BridgeMeldKind.Seven, cards) : null;
            if (cards.Length < 3 || cards.Length > 13) return null;
            var real = cards.Where(c => !c.IsJoker).ToArray();
            bool wild = cards.Any(c => c.IsJoker);
            if (cards.Length <= 4 && real.All(c => c.Rank == real[0].Rank))
            {
                var substitute = wild ? Enumerable.Range(1, 4).Select(s => new CardData((CardSuit)s, real[0].Rank))
                    .First(c => !real.Contains(c)) : default;
                return new BridgeMeld(BridgeMeldKind.Set, cards, substitute);
            }
            if (real.Any(c => c.Suit != real[0].Suit)) return null;
            // HTML版と同様、代用の候補が複数なら最小の開始数字を採用。
            for (int lo = 1; lo + cards.Length - 1 <= 13; lo++)
            {
                int hi = lo + cards.Length - 1;
                if (real.Any(c => (int)c.Rank < lo || (int)c.Rank > hi)) continue;
                CardData substitute = wild ? new CardData(real[0].Suit, (CardRank)Enumerable.Range(lo, cards.Length)
                    .First(n => real.All(c => (int)c.Rank != n))) : default;
                return new BridgeMeld(BridgeMeldKind.Run, cards, substitute);
            }
            return null;
        }

        /// <summary>組の意味と既存の代用先を変えずに1枚だけ追加する。単独7への付け札は不可。</summary>
        public BridgeMeld Attach(CardData card)
        {
            if (!card.IsValid || Cards.Contains(card) || (Kind == BridgeMeldKind.Seven || Kind == BridgeMeldKind.Chaos)) return null;
            var effective = Cards.Select(c => c.IsJoker ? WildAs : c).ToArray();
            if (card.IsJoker && WildAs.IsValid) return null;
            CardData chosen = card;
            if (Kind == BridgeMeldKind.Set)
            {
                if (Cards.Count >= 4) return null;
                if (card.IsJoker)
                    chosen = Enumerable.Range(1, 4).Select(s => new CardData((CardSuit)s, effective[0].Rank)).First(c => !effective.Contains(c));
                if (chosen.Rank != effective[0].Rank || effective.Contains(chosen)) return null;
            }
            else
            {
                int lo = effective.Min(c => (int)c.Rank), hi = effective.Max(c => (int)c.Rank);
                if (card.IsJoker)
                {
                    int n = lo > 1 ? lo - 1 : hi < 13 ? hi + 1 : 0;
                    if (n == 0) return null;
                    chosen = new CardData(effective[0].Suit, (CardRank)n);
                }
                if (chosen.Suit != effective[0].Suit || ((int)chosen.Rank != lo - 1 && (int)chosen.Rank != hi + 1)) return null;
            }
            return new BridgeMeld(Kind, Cards.Concat(new[] { card }), card.IsJoker ? chosen : WildAs) { PrivateUntil=PrivateUntil, PrivateForever=PrivateForever };
        }
    }

    /// <summary>座席の手札・公開組・累積勝利点。変更は対戦モデルからのみ行う。</summary>
    public sealed class BridgeSeat
    {
        internal readonly List<CardData> hand = new List<CardData>();
        internal readonly List<BridgeMeld> melds = new List<BridgeMeld>();
        public IReadOnlyList<CardData> Hand => hand.AsReadOnly();
        public IReadOnlyList<BridgeMeld> Melds => melds.AsReadOnly();
        public int Points { get; internal set; }
        /// <summary>同点時の比較用に全局の終了時手札を累積。</summary>
        public int RemainingTotal { get; internal set; }
    }

    /// <summary>Unity非依存の簡易セブンブリッジ。引く→公開/付け札→捨てる。</summary>
    public sealed partial class SevenBridgeMatch
    {
        public const int SeatCount = 4;
        public const int InitialHandSize = 7;
        private readonly Random random;
        private readonly CardDeck deck;
        private readonly List<CardData> discard = new List<CardData>();
        private readonly BridgeSeat[] seats = Enumerable.Range(0, SeatCount).Select(i => new BridgeSeat()).ToArray();
        private readonly int maxMoves, winPoints;
        public IReadOnlyList<BridgeSeat> Seats => Array.AsReadOnly(seats);
        public IReadOnlyList<CardData> Discard => discard.AsReadOnly();
        public int StockCount => deck.RemainingCount;
        public int MaxRounds { get; }
        public int Round { get; private set; }
        public int Turn { get; private set; }
        public int Winner { get; private set; } = -1;
        public int Moves { get; private set; }
        public int HumanDropCount { get; private set; }
        public int[] RoundStartScores { get; private set; }
        private readonly HashSet<int> humanPublicSevens=new HashSet<int>();
        public int HumanPublicSevens=>humanPublicSevens.Count;
        public int HumanLongestRun { get; private set; }
        public int HumanFirstPublicMove { get; private set; }
        public bool HumanWinOnDrop { get; private set; }
        public bool HitMoveLimit { get; private set; }
        private void TrackHumanPublic(int actor,IEnumerable<CardData> cards,BridgeMeld meld)
        {
            if(actor!=0)return;
            if(HumanFirstPublicMove<0)HumanFirstPublicMove=Moves;
            foreach(var c in cards)if(!c.IsJoker&&c.Rank==CardRank.Seven)humanPublicSevens.Add(c.Id);
            if(meld.Kind==BridgeMeldKind.Run)HumanLongestRun=Math.Max(HumanLongestRun,meld.Cards.Count);
        }
        public int HumanAttachCount { get; private set; }
        public int HumanOtherAttachCount { get; private set; }
        public int HumanSetCount { get; private set; }
        public int HumanRunCount { get; private set; }
        public int HumanSevenCount { get; private set; }
        public int HumanJokerMeldCount { get; private set; }
        public int HumanLongRunCount { get; private set; }
        public int HumanSpecialMeldCount { get; private set; }
        public BridgePhase Phase { get; private set; }
        public string Message { get; private set; }
        public bool IsLastRound => Round >= MaxRounds;
        public SevenBridgeMatch(int rounds, bool joker = true, int maxMoves = 250, int winPoints = 1, Random random = null,
            string[] characters = null, BridgeAbilityRule[] abilityRules = null, bool abilities = false, int scaleInterval = 8, int scaleBonus = 1, bool enableBonds = false, BridgeBondRule[] bondRules = null)
        {
            MaxRounds = Math.Max(1, rounds); this.maxMoves = Math.Max(1, maxMoves); this.winPoints = Math.Max(1, winPoints);
            this.random = random ?? new Random(); deck = new CardDeck(joker, this.random);
            longMatchInterval=scaleInterval; longMatchBonus=scaleBonus;
            InitializeSkills(characters,abilityRules,abilities); InitializeBonds(characters,bondRules,abilities&&enableBonds);
            BeginRound();
        }
        private void BeginRound()
        {
            Round++; Turn = (Round - 1) % SeatCount; Winner = -1; Moves = 0;
            HumanDropCount=HumanAttachCount=HumanOtherAttachCount=HumanSetCount=HumanRunCount=HumanSevenCount=HumanJokerMeldCount=HumanLongRunCount=HumanSpecialMeldCount=0;
            RoundStartScores=seats.Select(x=>x.Points).ToArray();humanPublicSevens.Clear();HumanLongestRun=0;HumanFirstPublicMove=-1;HumanWinOnDrop=HitMoveLimit=false;
            deck.Reset(); deck.Shuffle(); discard.Clear();
            var dealt = deck.Deal(SeatCount, InitialHandSize);
            for (int i = 0; i < SeatCount; i++)
            {
                seats[i].hand.Clear(); seats[i].hand.AddRange(dealt[i]); Sort(seats[i]); seats[i].melds.Clear();
            }
            Phase = BridgePhase.Draw; Message = "7枚を配りました。"; BeginAbilityRound();
        }
        public bool Advance()
        {
            if (Phase != BridgePhase.RoundResult) return false;
            if (IsLastRound) Phase = BridgePhase.Finished; else BeginRound();
            return true;
        }
        private static void Sort(BridgeSeat seat) => seat.hand.Sort((a, b) => a.Id.CompareTo(b.Id));
        private bool Acting(int actor, BridgePhase phase) => actor == Turn && Phase == phase;
        /// <summary>山札を引く。枯渇時は捨て札の先頭1枚を残して再構築する。</summary>
        public bool Draw(int actor)
        {
            if (!Acting(actor, BridgePhase.Draw)) return false;
            bool recalled=RecallDraw(actor,out var card);
            if (!recalled && deck.IsEmpty && discard.Count > 1)
            {
                deck.ReturnAndShuffle(discard.Take(discard.Count - 1)); discard.RemoveRange(0, discard.Count - 1);
            }
            if (!recalled && !BondDraw(actor,out card) && !deck.TryDraw(out card)) { End(-1); return true; }
            seats[actor].hand.Add(card); Sort(seats[actor]); ClearIntel(actor); Phase = BridgePhase.Play; AfterBondDraw(actor);
            Message = "山札を1枚引きました。"; return true;
        }
        private CardData[] Selected(int actor, IEnumerable<int> ids)
        {
            if (ids == null) return Array.Empty<CardData>();
            var values = ids.ToArray();
            if (values.Distinct().Count() != values.Length || values.Any(id => seats[actor].hand.All(c => c.Id != id))) return Array.Empty<CardData>();
            return values.Select(id => seats[actor].hand.First(c => c.Id == id)).ToArray();
        }
        public bool CanMeld(int actor, IEnumerable<int> ids) => Acting(actor, BridgePhase.Play) && JudgeNormal(actor, Selected(actor, ids)) != null;
        public bool Meld(int actor, IEnumerable<int> ids)
        {
            if (!Acting(actor, BridgePhase.Play)) return false;
            var cards = Selected(actor, ids); var meld = JudgeNormal(actor,cards);
            if (meld == null) return false;
            Publish(actor,cards,meld,false); return true;
        }
        public bool CanAttach(int actor, int id, int owner, int index)
        {
            if (!Acting(actor, BridgePhase.Play) || owner < 0 || owner >= SeatCount ||
                index < 0 || index >= seats[owner].melds.Count) return false;
            var c = seats[actor].hand.FirstOrDefault(x => x.Id == id);
            return c.IsValid && (seats[actor].melds.Count>0||CanEarlyAttach(actor)||FruitAttach(actor,c)) && AttachAllowed(actor,owner,seats[owner].melds[index],c) && seats[owner].melds[index].Attach(c) != null;
        }
        public bool Attach(int actor, int id, int owner, int index)
        {
            if (!CanAttach(actor, id, owner, index)) return false;
            if(actor==0){HumanAttachCount++;if(owner!=actor)HumanOtherAttachCount++;}
            var c = seats[actor].hand.First(x => x.Id == id);
            bool early=seats[actor].melds.Count==0;
            seats[owner].melds[index] = seats[owner].melds[index].Attach(c); seats[actor].hand.Remove(c);
            TrackHumanPublic(actor,new[]{c},seats[owner].melds[index]);
            Message = c + " を付け札しました。"; AfterAttach(actor,owner,index,early,c); CheckWin(actor); return true;
        }
        public bool CanDrop(int actor, int id) => Acting(actor, BridgePhase.Play) && seats[actor].hand.Any(c => c.Id == id && DropAllowed(actor,c));
        public bool Drop(int actor, int id)
        {
            if (!CanDrop(actor, id)) return false;
            if(actor==0)HumanDropCount++;
            var c = seats[actor].hand.First(x => x.Id == id);
            seats[actor].hand.Remove(c); discard.Add(c); Moves++; AfterDrop(actor,c);
            Message = c + " を捨てました。";
            if (CheckWin(actor)) {if(actor==0)HumanWinOnDrop=true;return true;}
            if (Moves >= maxMoves) {HitMoveLimit=true;End(-1);}
            else { Turn = NextSeat; Phase = BridgePhase.Draw; BeginAbilityTurn(Turn); }
            return true;
        }
        private bool CheckWin(int actor)
        {
            if (seats[actor].hand.Count != 0) return false;
            End(actor); return true;
        }
        private void End(int winner)
        {
            Winner = winner; Phase = BridgePhase.RoundResult;
            foreach (var seat in seats) seat.RemainingTotal += seat.hand.Count;
            if (winner >= 0) seats[winner].Points += winPoints;
            Message = winner < 0 ? "流局" : "上がり！";
        }
        /// <summary>CPUは公開できる最大の組→付け札→組にしづらい札の捨て札を優先する。</summary>
        public bool StepCpu()
        {
            if (Phase == BridgePhase.Draw) return CpuBond(Turn) || CpuAbility(Turn) || Draw(Turn);
            if (Phase != BridgePhase.Play) return false;
            if(CpuBond(Turn)||CpuAbility(Turn)) return true;
            var hand = seats[Turn].hand;
            // 1手番最大8枚のため全組合せを試せる。将来の能力で枚数が増える場合は探索を変更する。
            BridgeMeld best = null;
            for (int mask = 1; mask < (1 << hand.Count); mask++)
            {
                var candidate = hand.Where((c, i) => (mask & (1 << i)) != 0).ToArray();
                if (best != null && best.Cards.Count >= candidate.Length) continue;
                var meld = JudgeNormal(Turn,candidate);
                if (meld != null) best = meld;
            }
            if (best != null) return Meld(Turn, best.Cards.Select(c => c.Id));
            foreach (var card in hand)
                for (int owner = 0; owner < SeatCount; owner++)
                    for (int i = 0; i < seats[owner].melds.Count; i++)
                        if (CanAttach(Turn, card.Id, owner, i)) return Attach(Turn, card.Id, owner, i);
            if (hand.Count == 0) { End(Turn); return true; }
            int Weight(CardData c) => c.IsJoker ? 100 : ((int)c.Rank == 7 ? 5 : 0) +
                hand.Count(x => x.Id != c.Id && !x.IsJoker && (x.Rank == c.Rank || x.Suit == c.Suit && Math.Abs((int)x.Rank - (int)c.Rank) <= 2));
            return Drop(Turn, hand.Where(c => CanDrop(Turn,c.Id)).OrderBy(Weight).ThenByDescending(c => (int)c.Rank).First().Id);
        }
        /// <summary>カードの消失・重複をチェックするテスト用の全領域検証。</summary>
        public bool HasValidCardInventory()
        {
            var all = deck.Peek(deck.RemainingCount).Concat(discard).Concat(seats.SelectMany(s => s.Hand))
                .Concat(seats.SelectMany(s => s.Melds).SelectMany(m => m.Cards)).Select(c => c.Id).ToArray();
            return all.Length == (deck.IncludesJoker ? 53 : 52) && all.Distinct().Count() == all.Length;
        }
    }
}
