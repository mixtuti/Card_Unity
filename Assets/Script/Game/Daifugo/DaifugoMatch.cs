using System;
using System.Collections.Generic;
using System.Linq;
using Game.Cards;
using Framework.Match;

namespace Game.Daifugo
{
    /// <summary>5人の大富豪を管理する純粋なゲームロジック。入力・表示・保存と分離する。</summary>
    public sealed partial class DaifugoMatch
    {
        public const int SeatCount = 5;
        public const int HumanSeat = 0;
        private static readonly string[] RankNames = { "大富豪", "富豪", "平民", "貧民", "大貧民" };
        private DaifugoRules rules;
        private readonly DaifugoRules originalRules;
        private readonly Random random;
        private readonly DaifugoSeat[] seats = new DaifugoSeat[SeatCount];
        private readonly List<CardData> field = new List<CardData>();
        private readonly List<CardData> spent = new List<CardData>();
        private readonly List<int> order = new List<int>();
        private readonly HashSet<int> passed = new HashSet<int>();
        private DaifugoGroup? fieldGroup;
        private int fieldOwner = -1;
        private int nextStarter = -1;

        /// <summary>試合状態。場札はspentの一部であり、二重に物理札を持たない。</summary>
        public DaifugoPhase Phase { get; private set; }
        public int Round { get; private set; }
        public int[] RoundStartScores { get; private set; }
        public int HumanPlayCount { get; private set; }
        public bool HumanJokerFinish { get; private set; }
        public bool HumanResourceFull { get; private set; }
        public bool HumanRevolutionReturned { get; private set; }
        private bool humanRaisedRevolution;
        public int[] RevolutionCounts { get; } = new int[SeatCount];
        public int MaxRounds => rules.Rounds;
        public int Turn { get; private set; }
        public bool RevolutionActive { get; private set; }
        public bool BackActive { get; private set; }
        public bool Reversed => RevolutionActive ^ BackActive;
        public bool RunEnabled => rules.Run || (fieldGroup.HasValue && fieldGroup.Value.IsRun);
        public bool SevenGiveEnabled => rules.SevenGive;
        public bool TenDiscardEnabled => rules.TenDiscard;
        public bool ElevenBackEnabled => rules.ElevenBack;
        public int SuitLockMask { get; private set; }
        public bool RankLocked { get; private set; }
        public bool LastElevenBack { get; private set; }
        public bool LastSuitLock { get; private set; }
        public bool LastRankLock { get; private set; }
        public DaifugoExtraAction ExtraAction { get; private set; }
        public int ExtraCount { get; private set; }
        public int ExtraTarget { get; private set; } = -1;
        private bool clearAfterExtra;
        public bool JokerEnabled => rules.Joker;
        public bool RevolutionEnabled => rules.Revolution;
        public bool EightCutEnabled => rules.EightCut;
        public bool SpadeThreeEnabled => rules.SpadeThree;
        public int CpuGroupPreference => rules.CpuGroupPreference;
        public int CpuJokerPenalty => rules.CpuJokerPenalty;
        public int FieldOwner => fieldOwner;
        public int LastActor { get; private set; } = -1;
        public bool LastFieldCleared { get; private set; }
        public bool LastRevolution { get; private set; }
        public bool LastEightCut { get; private set; }
        public bool LastSpadeReturn { get; private set; }
        public bool LastRoundEnded { get; private set; }
        public IReadOnlyList<DaifugoSeat> Seats => Array.AsReadOnly(seats);
        public IReadOnlyList<CardData> Field => field.AsReadOnly();
        public IReadOnlyList<CardData> Spent => spent.AsReadOnly();
        public IReadOnlyList<int> FinishOrder => order.AsReadOnly();
        public bool HasPassed(int seat) => passed.Contains(seat);

        /// <summary>新規試合を開始する。seed付き乱数を指定すれば再現可能。</summary>
        public DaifugoMatch(DaifugoRules settings = null, Random rng = null, DaifugoAbilityRule[] abilityRules = null, DaifugoBondRule[] bondRules = null, string[] characterIds = null, MatchUseScaling useScaling = null)
        {
            originalRules = (settings ?? new DaifugoRules()).Copy();
            rules = originalRules.Copy();
            random = rng ?? new Random();
            for (int i = 0; i < seats.Length; i++) seats[i] = new DaifugoSeat();
            InitializeAbilities(abilityRules, useScaling);
            InitializeBonds(bondRules, characterIds, abilityRules, useScaling);
            BeginRound();
        }

        /// <summary>順位文字列を取得する。</summary>
        public static string RankName(int rank) => rank >= 1 && rank <= SeatCount ? RankNames[rank - 1] : "";

        /// <summary>局結果から次局へ進む。最終局後は試合終了状態になる。</summary>
        public bool Advance()
        {
            if (Phase != DaifugoPhase.RoundResult) return false;
            if (Round >= MaxRounds) Phase = DaifugoPhase.Finished;
            else BeginRound();
            return true;
        }

        /// <summary>山札全枚を1枚ずつ配布し、端数の配札開始席を局ごとに変える。</summary>
        private void BeginRound()
        {
            Round++;
            humanRuleCounts.Clear();
            RoundStartScores=seats.Select(x=>x.Points).ToArray();
            HumanPlayCount=0;HumanJokerFinish=HumanResourceFull=HumanRevolutionReturned=humanRaisedRevolution=false;
            Array.Clear(RevolutionCounts,0,RevolutionCounts.Length);
            rules = originalRules.Copy();
            ResetAbilityField(true);
            Phase = DaifugoPhase.Playing;
            order.Clear(); passed.Clear(); spent.Clear(); field.Clear();
            fieldGroup = null; fieldOwner = -1; RevolutionActive = BackActive = RankLocked = false; SuitLockMask = 0;
            ExtraAction = DaifugoExtraAction.None; ExtraCount = 0; ExtraTarget = -1;
            ResetAction(-1);
            var deck = new CardDeck(rules.Joker, random);
            deck.Shuffle();
            foreach (DaifugoSeat seat in seats)
            {
                seat.PreviousRank = seat.Rank; seat.Fallen = false; seat.BonusPoints = 0;
                seat.Cards.Clear(); seat.Rank = 0; seat.RoundPoints = 0;
            }
            BeginAbilityRound();
            BeginBondRound();
            int index = (Round - 1) % SeatCount;
            while (deck.TryDraw(out CardData card))
            {
                seats[index].Cards.Add(card);
                index = (index + 1) % SeatCount;
            }
            foreach (DaifugoSeat seat in seats) seat.Cards.Sort(DaifugoCardEvaluator.CompareCards);
            Turn = nextStarter;
            if (Turn < 0)
                for (int i = 0; i < SeatCount; i++)
                    if (seats[i].Cards.Exists(c => c.Suit == CardSuit.Diamonds && c.Rank == CardRank.Three)) { Turn = i; break; }
            BeginExchanges();
            if (Phase == DaifugoPhase.Playing && (!rules.Exchange || Round <= 1)) EnterTurn(Turn);
        }

        /// <summary>手番・実カードの所有・組の強さを検査する。状態は一切変更しない。</summary>
        public bool CanPlay(int seat, IReadOnlyList<int> ids) => TryResolve(seat, ids, out _);

        private bool TryResolve(int seat, IReadOnlyList<int> ids, out CardData[] cards)
        {
            cards = null;
            if (Phase != DaifugoPhase.Playing || seat != Turn || !TryOwned(seat, ids, out var chosen) ||
                !CanPlayCards(seat, chosen)) return false;
            cards = chosen;
            return true;
        }

        /// <summary>カードの所有確認。場の強さの判定とは独立する。</summary>
        private bool TryOwned(int seat, IReadOnlyList<int> ids, out CardData[] cards)
        {
            cards = null;
            if (seat < 0 || seat >= SeatCount || seats[seat].Rank != 0 || ids == null || ids.Count < 1 || ids.Count > 13 ||
                ids.Distinct().Count() != ids.Count) return false;
            var chosen = new List<CardData>();
            foreach (int id in ids)
            {
                var card = seats[seat].Cards.Find(c => c.Id == id);
                if (!card.IsValid) return false;
                chosen.Add(card);
            }
            cards = chosen.ToArray(); return true;
        }

        internal bool CanPlayFor(int seat, IReadOnlyList<int> ids) =>
            TryOwned(seat, ids, out var cards) && CanPlayCards(seat, cards);

        private bool CanPlayCards(int seat, CardData[] cards, bool invert = false)
        {
            if (!DaifugoCardEvaluator.TryGroup(cards, out var group, RunEnabled)) return false;
            if (singleLead && !fieldGroup.HasValue && group.Count != 1) return false;
            if (mixedSeat == seat && (!IsMixed(group) || group.UsesJoker)) return false;
            if (demandSeat == seat && (group.Count != 1 || group.UsesJoker || group.Rank != demandRank)) return false;
            int lockMask = SuitLockMask;
            var state = abilityStates[seat];
            if (state != null && state.ReservedId >= 0 && cards.Length == 1 && cards[0].Id == state.ReservedId &&
                state.ReservedTurn == state.Turns) lockMask = 0;
            return DaifugoCardEvaluator.CanBeat(cards, fieldGroup, EffectiveReversed(seat) ^ invert,
                rules.SpadeThree, RunEnabled, lockMask, RankLocked);
        }

        /// <summary>現在の席からカードを出す。不正な提出は手札や場を変更しない。</summary>
        public bool Play(int seat, IReadOnlyList<int> ids)
        {
            if (!TryResolve(seat, ids, out CardData[] cards)) return false;
            DaifugoCardEvaluator.TryGroup(cards, out DaifugoGroup group, RunEnabled);
            return PlayResolved(seat, cards, group, DaifugoAbilityCommand.Primary, false, -1);
        }

        /// <summary>通常・能力出札ともに同じ物理札移動と終了処理を通す。</summary>
        private bool PlayResolved(int seat, CardData[] cards, DaifugoGroup group, DaifugoAbilityCommand command, bool skill, int target)
        {
            ResetAction(seat);
            var effect = skill ? abilityStates[seat].Rule.Effect : DaifugoAbilityEffect.None;
            bool special = skill && (effect == DaifugoAbilityEffect.SpadeCounter || effect == DaifugoAbilityEffect.Wild ||
                effect == DaifugoAbilityEffect.Sandstorm || effect == DaifugoAbilityEffect.StopEight && command == DaifugoAbilityCommand.Reaction);
            bool reversedBefore = EffectiveReversed(seat);
            LastSpadeReturn = !special && fieldGroup.HasValue && fieldGroup.Value.JokerSingle;
            // 階段では革命だけ発生する。7/8/10/Jは実物の同数字札のみ数える。
            int Count(CardRank rank) => group.IsRun || special ? 0 : Array.FindAll(cards, c => c.Rank == rank).Length;
            LastEightCut = rules.EightCut && !globalDemand && effect != DaifugoAbilityEffect.GlobalDemand && Count(CardRank.Eight) > 0;
            LastRevolution = !special && rules.Revolution && (group.IsRun ? group.Count >= 4 : group.Count == 4);
            if (!special && fieldGroup.HasValue && !group.UsesJoker && !fieldGroup.Value.UsesJoker)
            {
                var previous = fieldGroup.Value;
                if (rules.SuitLock && SuitLockMask == 0 && group.SuitMask != 0 && group.SuitMask == previous.SuitMask)
                { SuitLockMask = group.SuitMask; LastSuitLock = true; }
                if (rules.RankLock && !RankLocked && group.Count == 1 &&
                    DaifugoCardEvaluator.Strength(group.Rank, reversedBefore) == DaifugoCardEvaluator.Strength(previous.Rank, reversedBefore) + 1)
                { RankLocked = true; LastRankLock = true; }
            }
            if (LastRevolution)
            {
                RevolutionActive = !RevolutionActive;RevolutionCounts[seat]++;
                if(seat!=0&&humanRaisedRevolution&&!RevolutionActive)HumanRevolutionReturned=true;
                if(seat==0&&RevolutionActive)humanRaisedRevolution=true;
                if(!RevolutionActive)humanRaisedRevolution=false;
                if(seat==0&&seats[0].PreviousRank==SeatCount)CountHumanRule("revFromBottom");
            }
            LastElevenBack = rules.ElevenBack && Count(CardRank.Jack) > 0;
            if (LastElevenBack) BackActive = !BackActive;
            // 実際に成立したルールだけを通知。追加操作の確定待ちで再通知しない。
            if (group.IsRun) PublishRule(seat, "run", "階段出し", group.Count + "枚の階段");
            if(seat==0)
            {
                if(group.IsRun&&LastRevolution)CountHumanRule("runRevolution");
                if(group.Count>=4)CountHumanRule("fourCards");
                if(group.IsRun&&group.Count>=5)CountHumanRule("longRun");
                if(LastRevolution&&LastElevenBack)CountHumanRule("doubleReverse");
            }
            if (LastRevolution) PublishRule(seat, "revolution", RevolutionActive ? "革命" : "革命返し",
                RevolutionActive ? "数字の強さが反転" : "革命状態が解除");
            if (LastElevenBack) PublishRule(seat, "eleven", "11バック", BackActive ? "場が流れるまで強さを反転" : "11バック解除");
            if (LastSuitLock) PublishRule(seat, "suitLock", "マーク縛り", "同じマークの組のみ出せる");
            if (LastRankLock) PublishRule(seat, "rankLock", "数字縛り", "次に強い数字のみ出せる");
            if (LastEightCut) PublishRule(seat, "eight", "8切り", "場を流す（4止めで阻止される場合あり）");
            if (LastSpadeReturn) PublishRule(seat, "spadeThree", "スペ3返し", "ジョーカーを返して場を流す");
            if(seat==0)
            {
                HumanPlayCount++;
                if(cards.Length==seats[0].CardCount&&cards.Length==1&&cards[0].IsJoker)HumanJokerFinish=true;
            }
            foreach (CardData card in cards) { seats[seat].Cards.Remove(card); spent.Add(card); }
            field.Clear(); field.AddRange(cards); fieldGroup = group; fieldOwner = seat;
            RecordBondPlay(seat, cards);
            clearAfterExtra = LastSpadeReturn || LastEightCut;
            ResetTurnEffects(seat);
            extraTasks.Clear();
            int count = rules.SevenGive ? Count(CardRank.Seven) : 0;
            if (count > 0) QueueExtra(DaifugoExtraAction.Give, count, NextActive(seat), false, 0);
            if (rules.TenDiscard && Count(CardRank.Ten) > 0)
                QueueExtra(DaifugoExtraAction.Discard, Count(CardRank.Ten), -1, false, 0);
            if (skill) ApplyManualPlay(seat, group, cards, command, target);
            ApplyPlayAbility(seat, group, cards);
            if (StartNextExtra(seat)) return true;
            CompletePlay(seat);
            return true;
        }

        /// <summary>追加操作は同じ席の手札から指定枚数だけ確定する。渡した札は公開捨て札に含めない。</summary>
        public bool CanChoose(int seat, IReadOnlyList<int> ids)
        {
            if (Phase != DaifugoPhase.Choosing || seat != Turn || ids == null || ids.Count != ExtraCount) return false;
            var unique = new HashSet<int>();
            foreach (int id in ids)
                if (!unique.Add(id) || !CanChooseCard(seat, id)) return false;
            return true;
        }

        public bool ChooseExtra(int seat, IReadOnlyList<int> ids)
        {
            if (!CanChoose(seat, ids)) return false;
            foreach (int id in ids)
            {
                CardData card = CardData.FromId(id);
                seats[seat].Cards.Remove(card);
                if (ExtraAction == DaifugoExtraAction.Give) seats[ExtraTarget].Cards.Add(card);
                else spent.Add(card);
            }
            if (ExtraAction == DaifugoExtraAction.Give) seats[ExtraTarget].Cards.Sort(DaifugoCardEvaluator.CompareCards);
            if (!StartNextExtra(seat)) CompletePlay(seat);
            return true;
        }

        /// <summary>追加処理の終了後にだけ順位・次の手番を確定する。</summary>
        private void CompletePlay(int seat)
        {
            ExtraAction = DaifugoExtraAction.None; ExtraCount = 0; ExtraTarget = -1;
            Phase = DaifugoPhase.Playing;
            ApplyBondPlay(seat);
            if (seats[seat].CardCount == 0)
            {
                FinishSeat(seat, true);
                ApplyFinishAbility(seat);
                TryFall(seat);
            }
            // 都落ちは最下位に予約し、通常の上がり順とは分離する。
            if (ActiveCount <= 1)
            {
                for (int i = 0; i < SeatCount; i++) if (seats[i].Rank == 0) FinishSeat(i);
                if (FallenSeat >= 0) order.Add(FallenSeat);
                CompleteRound(); return;
            }
            if (LastEightCut && clearAfterExtra && OfferReaction(seat)) return;
            if (clearAfterExtra) ClearField(seat);
            else if (skipCountAfter > 0) MoveSkipping(seat, skipCountAfter);
            else
            {
                MoveAfter(seat);
                if (!LastFieldCleared && Turn != seat)
                {
                    if (mixedAfter) mixedSeat = Turn;
                    if (demandRankAfter != CardRank.None && !GuardEffect(Turn, "数字指定を防御", true))
                    { demandSeat = Turn; demandRank = demandRankAfter; }
                }
            }
        }

        /// <summary>場がある時だけパスできる。流れるまでパス済み席は飛ばす。</summary>
        public bool CanPass(int seat) => Phase == DaifugoPhase.Playing && seat == Turn && field.Count > 0 &&
            (demandSeat != seat || DaifugoCpu.LegalMoves(this, seat).Count == 0);

        /// <summary>パスを確定し次の席へ進む。</summary>
        public bool Pass(int seat)
        {
            if (!CanPass(seat)) return false;
            ResetAction(seat);
            bondPasses[seat]++;
            if (ApplyPassAbility(seat)) { ResetTurnEffects(seat); return true; }
            ResetTurnEffects(seat, true);
            passed.Add(seat);
            MoveAfter(seat);
            return true;
        }

        /// <summary>場の提出者以外の未上がり・未パス席を探す。</summary>
        private void MoveAfter(int from)
        {
            for (int step = 1; step <= SeatCount; step++)
            {
                int candidate = (from + Direction * step + SeatCount * 2) % SeatCount;
                if (candidate != fieldOwner && seats[candidate].Rank == 0 && !passed.Contains(candidate))
                {
                    EnterTurn(candidate);
                    return;
                }
            }
            ClearField(fieldOwner);
        }

        /// <summary>全員パスまたは特殊効果で場を流し、提出者（上がり済みなら次の席）から再開。</summary>
        private void ClearField(int leader)
        {
            field.Clear(); passed.Clear(); fieldGroup = null; fieldOwner = -1;
            BackActive = RankLocked = false; SuitLockMask = 0;
            ResetAbilityField(false);
            LastFieldCleared = true;
            for (int step = 0; step < SeatCount; step++)
            {
                int candidate = (leader + Direction * step + SeatCount * 2) % SeatCount;
                if (seats[candidate].Rank == 0) { EnterTurn(candidate); return; }
            }
        }

        /// <summary>重複しない上がり順位を確定する。最下位は手札を保持して終了。</summary>
        private void FinishSeat(int seat, bool clearedHand = false)
        {
            if (seats[seat].Rank != 0) return;
            order.Add(seat);
            seats[seat].Rank = order.Count;
            passed.Remove(seat);
            if (clearedHand && seats[seat].CardCount == 0 && !seats[seat].Fallen)
                PublishFinish(seat, seats[seat].Rank);
        }

        /// <summary>順位点を1回だけ加算。5人の場合は4/3/2/1/0点。</summary>
        private void CompleteRound()
        {
            Phase = DaifugoPhase.RoundResult;
            LastRoundEnded = true;
            nextStarter = order[order.Count - 1];
            ApplyBondSettlement();
            foreach (DaifugoSeat seat in seats)
            {
                seat.RoundPoints = SeatCount - seat.Rank + seat.BonusPoints;
                seat.Points += seat.RoundPoints;
            }
        }

        private void ResetAction(int actor)
        {
            LastActor = actor;
            LastFieldCleared = LastRevolution = LastEightCut = LastSpadeReturn = LastRoundEnded = false;
            LastElevenBack = LastSuitLock = LastRankLock = false;
            clearAfterExtra = false;
            skipCountAfter = 0; mixedAfter = false; demandRankAfter = CardRank.None;
            LastFallenSeat = -1;
        }
    }
}
