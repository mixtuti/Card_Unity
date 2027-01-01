using System;
using System.Linq;
using System.Collections.Generic;
namespace Game.Snack
{
    /// <summary>Unityに依存しない、おやつ取り合いの対戦モデル。</summary>
    public sealed partial class SnackMatch
    {
        public const int SeatCount = 4;
        public const int ReferenceRounds = 7;
        public static readonly int[] RoundOptions = {4,7,10,13};
        private readonly Random rng;
        private readonly List<int>[] hands = Enumerable.Range(0,4).Select(_=>new List<int>()).ToArray();
        private readonly int[] choices = {-1,-1,-1,-1}, points = new int[4];
        private readonly int[] targets, rewards;
        public int Rounds {get;}
        public int Round {get; private set;}
        public int Target => targets[Round-1];
        public int Pot {get; private set;}
        public int Carry {get; private set;}
        public int RoundCarryIn {get; private set;}
        public int[] RoundStartScores {get; private set;}
        public bool HumanResourceFull {get; private set;}
        public int HumanCollisionRounds {get; private set;}
        public int NoWinnerStreak {get; private set;}
        public int PreviousNoWinnerStreak {get; private set;}
        public int Winner {get; private set;} = -1;
        public int Award {get; private set;}
        public bool Revealed {get; private set;}
        public bool Finished => Revealed && Round == Rounds;
        public double RewardMultiplier => Rounds / (double)ReferenceRounds;
        public static int Rank(int card) => card % 13 + 1;
        public static int Suit(int card) => card / 13;
        public static string Label(int card) => new[]{"♠","♥","♦","♣"}[Suit(card)] + (Rank(card)==1?"A":Rank(card)==11?"J":Rank(card)==12?"Q":Rank(card)==13?"K":Rank(card).ToString());
        public int[] Hand(int seat) => hands[seat].ToArray();
        public int Points(int seat) => points[seat];
        public bool Selected(int seat) => choices[seat]>=0;
        public int RevealedCard(int seat) => Revealed ? choices[seat] : -1;
        public bool Collision(int seat) => Revealed && choices.Count(c=>Rank(c)==Rank(choices[seat]))>1;
        public int Placement(int seat) => 1+points.Count(p=>p>points[seat]);
        public SnackMatch(int rounds=7, int? seed=null, string[] characterIds=null, bool bondsEnabled=false, SnackAbilityRule[] overrides=null, SnackBondRule[] bondOverrides=null)
        {
            if (!RoundOptions.Contains(rounds)) throw new ArgumentOutOfRangeException(nameof(rounds));
            Rounds=rounds; rng=seed.HasValue?new Random(seed.Value):new Random();
            var deck=Enumerable.Range(0,52).ToArray(); Shuffle(deck);
            for(int i=0;i<rounds*4;i++) hands[i%4].Add(deck[i]);
            foreach(var h in hands) h.Sort((a,b)=>Rank(a)!=Rank(b)?Rank(a)-Rank(b):Suit(a)-Suit(b));
            // 目標は独立した52枚山札から重複なしで抽選する。
            targets=Enumerable.Range(0,52).ToArray(); Shuffle(targets);
            var baseRewards=new[]{1,2,2,3,4,4,5};
            // 7局の配当分布を局数に合わせて等間隔で抽出する。
            rewards=Enumerable.Range(0,rounds).Select(i=>baseRewards[(int)Math.Round(i*6.0/(rounds-1),MidpointRounding.AwayFromZero)]).ToArray(); Shuffle(rewards);
            InitializeSkills(characterIds,bondsEnabled,overrides,bondOverrides);
            Advance();
        }
        private void Shuffle(int[] a) { for(int i=a.Length-1;i>0;i--){int j=rng.Next(i+1);int t=a[i];a[i]=a[j];a[j]=t;} }
        public bool Advance(){if(Round>=Rounds || (Round>0&&!Revealed))return false; RoundStartScores=(int[])points.Clone();HumanResourceFull=false;Round++; RoundCarryIn=Carry; Pot=rewards[Round-1]+Carry; Winner=-1; Award=0; Revealed=false; for(int i=0;i<4;i++)choices[i]=-1;BeginAbilityRound();return true;}
        public bool Choose(int seat,int card){if(seat<0||seat>=4||Revealed||Selected(seat)||!LegalCards(seat).Contains(card))return false;choices[seat]=card;if(choices.All(c=>c>=0))Resolve();return true;}
        private void Resolve(){
            // 同数字は全員失格。距離、同マーク、高い数字の順で判定する。
            Revealed=true;
            ResolveAbilitiesBefore();
            Winner=Enumerable.Range(0,SeatCount).Where(i=>eligible[i]).OrderBy(i=>distance[i])
                .ThenByDescending(i=>Suit(choices[i])==Suit(Target)).ThenByDescending(i=>Rank(choices[i])).ThenBy(i=>i).DefaultIfEmpty(-1).First();
            Award=Winner<0?0:Pot+(Suit(choices[Winner])==Suit(Target)?1:0);
            Carry=Winner<0?Pot:0;if(Winner>=0)points[Winner]+=Award;
            ResolveAbilitiesAfter();
            if(Collision(0))HumanCollisionRounds++;
            PreviousNoWinnerStreak=NoWinnerStreak;
            NoWinnerStreak=Winner<0?NoWinnerStreak+1:0;
            for(int i=0;i<4;i++){ hands[i].Remove(choices[i]); used.Add(choices[i]); }
        }
        /// <summary>公開された4枚と目標札から勝者を判定する。全員失格の場合は-1。</summary>
        public static int ResolveWinner(int target, IReadOnlyList<int> revealed)
        {
            if (target < 0 || target >= 52 || revealed == null || revealed.Count != SeatCount ||
                revealed.Any(c => c < 0 || c >= 52) || revealed.Distinct().Count() != SeatCount)
                throw new ArgumentException("公開札が不正です。");
            return Enumerable.Range(0,SeatCount)
                .Where(i=>revealed.Count(c=>Rank(c)==Rank(revealed[i]))==1)
                .OrderBy(i=>Math.Abs(Rank(revealed[i])-Rank(target)))
                .ThenByDescending(i=>Suit(revealed[i])==Suit(target))
                .ThenByDescending(i=>Rank(revealed[i])).DefaultIfEmpty(-1).First();
        }

        /// <summary>HTML版の能力なしCPU評価式。相手の選択札は参照しない。</summary>
        public bool CpuChoose(int seat)
        {
            if(seat<0||seat>=SeatCount||Revealed||Selected(seat))return false;
            double weight=Pot>=5?2.6:Pot<=2?1.4:2;
            CpuActivate(seat,weight);
            var card=LegalCards(seat).Select(c=>new{c,v=PreviewDistance(seat,c)*weight-(Suit(c)==Suit(Target)?1.5:0)
                +(RiskEligible(seat,c)?0:40)+IntelWeight(seat,c)+3*Math.Max(0,2-Raw(c))*.16+
                (hands[seat].Count>1&&Pot<=2?(6-Math.Abs(Rank(c)-7))*.24:0)+rng.NextDouble()*(Pot>=5?1.7:2.8)})
                .OrderBy(x=>x.v).First().c;
            return Choose(seat,card);
        }
    }
}
