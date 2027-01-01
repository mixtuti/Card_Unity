using System;
using System.Linq;
using System.Collections.Generic;
using Framework.Abilities;

namespace Game.Snack
{
    /// <summary>固有能力の状態・任意発動・判定・連携を通常ルールから分離する。</summary>
    public sealed partial class SnackMatch
    {
        private sealed class Skill
        {
            public SnackAbilityRule Rule;
            public int Uses, RecoverAt, Loss, Wins, Resource, Previous=-1, DarkUntil, Armed=-1, LastSuit=-1;
            public int Count,Gained,Spent,Recovered,Delta;
            public bool ActiveUsed;
            public string Intel="", Restriction="", NextRestriction="";
            public int RestrictionValue,NextValue;
            public int FutureRank=-1; public int[] IntelRanks=Array.Empty<int>();
            public HashSet<int> Seen=new HashSet<int>(), Suits=new HashSet<int>();
        }

        public sealed class BondState
        {
            public SnackBondRule Rule;
            public int A,B,Remaining,LeftA,LeftB,CountA,CountB;
        }

        private readonly Skill[] skills=Enumerable.Range(0,SeatCount).Select(_=>new Skill()).ToArray();
        private readonly List<int> used=new List<int>();
        private readonly List<BondState> bonds=new List<BondState>();
        private readonly Queue<AbilityActivation> notices=new Queue<AbilityActivation>();
        private readonly bool[] eligible=new bool[SeatCount];
        private readonly int[] distance=new int[SeatCount];
        private int previousWinnerCard=-1;
        public SnackAbilityRule Rule(int i)=>skills[i].Rule;
        private string Id(int i)=>Rule(i)?.CharacterId??"";
        private string Effect(int i)=>Rule(i)?.Effect??"";
        public int RemainingAbility(int i)=>skills[i].Uses;
        public int ActivationCount(int i)=>skills[i].Count;
        public int ResourceGained(int i)=>skills[i].Gained;
        public int ResourceSpent(int i)=>skills[i].Spent;
        public int RecoveryCount(int i)=>skills[i].Recovered;
        public int AbilityDelta(int i)=>skills[i].Delta;
        public bool IsBlackened(int i)=>Round<skills[i].DarkUntil;
        public string PrivateIntel(int i)=>skills[i].Intel;
        public int JudgedDistance(int i)=>Revealed?distance[i]:-1;
        public bool IsEligible(int i)=>Revealed&&eligible[i];
        public IEnumerable<BondState> Bonds(int i)=>bonds.Where(b=>b.A==i||b.B==i);
        public bool TryTakeAbility(out AbilityActivation notice)
        {notice=notices.Count>0?notices.Dequeue():null;return notice!=null;}
        private static bool Red(int c)=>Suit(c)==1||Suit(c)==2;
        private int Raw(int c)=>Math.Abs(Rank(c)-Rank(Target));
        private int Scale(int n)=>n<=0?0:Math.Max(1,(int)Math.Round(n*RewardMultiplier,MidpointRounding.AwayFromZero));
        private bool Ready(int i)=>skills[i].Rule!=null&&skills[i].Uses!=0;
        private string ResourceName(int i)=>Id(i)=="liuxing"?"星":Id(i)=="tubaoshu"?"宝珠":Id(i)=="shaguaizao"?"お弁当":Id(i)=="mu"?"賽銭":"修練";
        private bool HasResource(int i)=>new[]{"liuxing","tubaoshu","shaguaizao","mu","huangwu"}.Contains(Id(i));

        /// <summary>局数による有限枠の補正は試合消費型だけ。回復型と各局型は別管理。</summary>
        private void InitializeSkills(string[] ids,bool enabled,SnackAbilityRule[] overrides,SnackBondRule[] bondOverrides)
        {
            if(ids==null)return;
            if(ids.Length!=SeatCount)throw new ArgumentException("参加者数が不正");
            var map=SnackAbilityRule.Merge(overrides);
            for(int i=0;i<SeatCount;i++)if(ids[i]!=null&&map.TryGetValue(ids[i],out var r))
            {
                skills[i].Rule=r;
                skills[i].Uses=r.Scope=="repeat"?-1:r.Scope=="match"?Scale(r.MaxUses):Math.Max(0,r.MaxUses);
            }
            if(!enabled)return;
            var all=SnackBondRule.Defaults().ToDictionary(r=>r.Id);
            if(bondOverrides!=null)foreach(var b in bondOverrides)if(b!=null&&!string.IsNullOrEmpty(b.Id))all[b.Id]=b;
            foreach(var b in all.Values)
            {
                int a=Array.IndexOf(ids,b.First),c=Array.IndexOf(ids,b.Second);
                if(a>=0&&c>=0&&a!=c&&b.MaxUses>0)bonds.Add(new BondState{Rule=b,A=a,B=c,Remaining=Scale(b.MaxUses),LeftA=Scale(b.MaxUses),LeftB=Scale(b.MaxUses)});
            }
        }

        private void BeginAbilityRound()
        {
            for(int i=0;i<SeatCount;i++)
            {
                var s=skills[i];var r=s.Rule;
                s.Count=s.Gained=s.Spent=s.Recovered=s.Delta=0;
                s.ActiveUsed=false;s.Armed=-1;s.Intel="";s.FutureRank=-1;s.IntelRanks=Array.Empty<int>();s.Restriction=s.NextRestriction;s.RestrictionValue=s.NextValue;s.NextRestriction="";
                if(r==null)continue;
                if(r.Scope=="round")s.Uses=Math.Max(0,r.MaxUses);
                if(r.Scope=="recharge"&&s.Uses==0&&s.RecoverAt>0&&Round>=s.RecoverAt)
                {
                    s.Uses=1;s.RecoverAt=0;s.Recovered++;
                    Notify(i,"能力が回復",new AbilityUsageChange(0,1),AbilityNotificationKind.Recovery);
                }
                if(Id(i)=="kingin")
                    notices.Enqueue(new AbilityActivation(Round,Round==1?"presentation:twinStart":"presentation:twinSwitch",Round%2==1?"金角の番":"银角の番",i,Round%2==1?"勝利で加点":"取り合い敗北で加点"));
            }
            foreach(var b in bonds)
            {
                b.CountA=b.CountB=0;
                if(Round==1&&b.Rule.Id=="knight"&&Rule(b.A)!=null)
                {
                    int old=skills[b.A].Uses;
                    if(old>=0){skills[b.A].Uses+=b.Rule.Amount;b.Remaining=0;BondNotice(b,b.A,"初期使用回数増加・黒化短縮",old,skills[b.A].Uses);}
                }
            }
        }

        private void Notify(int i,string detail,AbilityUsageChange change=null,AbilityNotificationKind kind=AbilityNotificationKind.Activation)
        {
            var r=Rule(i);if(r!=null)notices.Enqueue(new AbilityActivation(Round,"snack:"+r.CharacterId,r.Name,i,detail,usage:change,kind:kind));
        }
        private bool Use(int i,string detail,int beforeResource=-1)
        {
            if(!Ready(i))return false;
            var s=skills[i];var r=s.Rule;int old=s.Uses;
            if(s.Uses>0){s.Uses--;if(s.Uses==0&&r.Scope=="recharge")s.RecoverAt=Round+Math.Max(1,r.RestRounds)+1;}
            s.Count++;
            Notify(i,detail,new AbilityUsageChange(old<0?(int?)null:old,s.Uses<0?(int?)null:s.Uses,
                beforeResource<0?(int?)null:beforeResource,beforeResource<0?(int?)null:s.Resource,ResourceName(i)));
            return true;
        }

        private void GainResource(int i,int cap)
        {
            var s=skills[i];int old=s.Resource;
            s.Resource=Math.Min(Math.Max(1,cap),s.Resource+1);
            if(s.Resource==old)return;s.Gained++;
            if(i==0&&s.Resource>=Math.Max(1,cap))HumanResourceFull=true;
            Notify(i,ResourceName(i)+"を獲得",new AbilityUsageChange(null,null,old,s.Resource,ResourceName(i)),AbilityNotificationKind.ResourceGain);
        }

        private int Change(int i,int value)
        {
            int actual=Math.Max(0,points[i]+value)-points[i];points[i]+=actual;skills[i].Delta+=actual;return actual;
        }
        private bool Gain(int i,int value,string detail)
        {
            if(!Ready(i))return false;int actual=Change(i,value);
            return Use(i,detail+" "+(actual>=0?"+":"")+actual+"点");
        }
        private void Release(int i,int amount,string detail)
        {
            if(!Ready(i))return;
            var s=skills[i];int old=s.Resource;s.Resource=0;s.Spent+=old;
            int actual=Change(i,amount);Use(i,detail+" +"+actual+"点",old);
        }

        public string AbilityStatus(int i)
        {
            var s=skills[i];if(s.Rule==null)return "能力なし";
            string text=s.Uses<0?"条件ごと":s.Uses>0?"残り "+s.Uses+"回":s.RecoverAt>0?"第"+s.RecoverAt+"局に回復":"使用済";
            if(HasResource(i))text+=" / "+ResourceName(i)+" "+s.Resource;
            if(IsBlackened(i))text+=" / 黒化";
            if(Id(i)=="kingin")text+=" / "+(Round%2==1?"金角":"银角");
            if(s.Restriction!="")text+=" / 出札制限";
            return text;
        }

        /// <summary>出札制約を順に適用。該当札が無いときは出札不能にしない。</summary>
        public int[] LegalCards(int i)
        {
            var s=skills[i];IEnumerable<int> cards=hands[i];
            if(s.Restriction!="")
            {
                int v=s.RestrictionValue;
                var next=cards.Where(c=>s.Restriction=="rank"?Rank(c)==v:s.Restriction=="banSuit"?Suit(c)!=v:s.Restriction=="range"?v==0?Rank(c)<=6:Rank(c)>=8:Suit(c)==v).ToArray();
                if(next.Length>0)cards=next;
            }
            if(Effect(i)=="colorRisk")
            {
                var next=cards.Where(c=>Red(c)==Red(Target)).ToArray();if(next.Length>0)cards=next;
            }
            if(s.Armed>=0)cards=cards.Where(c=>c==s.Armed);
            return cards.ToArray();
        }

        private int Recycle()=>used.OrderBy(Raw).ThenByDescending(c=>Suit(c)==Suit(Target)).DefaultIfEmpty(-1).First();
        public int[] AbilityOptions(int i,int card)
        {
            if(i<0||i>=SeatCount||Revealed||Selected(i)||!Ready(i)||!Rule(i).Manual||skills[i].ActiveUsed)return Array.Empty<int>();
            var s=skills[i];var r=s.Rule;
            switch(r.Effect)
            {
                case "peekNext":return Rounds-Round>=Math.Max(1,r.Amount)?new[]{-1}:Array.Empty<int>();
                case "intel":
                    if(Id(i)=="putao"&&(Round<r.Threshold||Round>Rounds-r.Limit))return Array.Empty<int>();
                    return Enumerable.Range(0,SeatCount).Where(j=>j!=i&&hands[j].Count>0&&(Id(i)=="putao"||!s.Seen.Contains(j))).ToArray();
                case "recycle":return hands[i].Contains(card)&&Recycle()>=0?new[]{-1}:Array.Empty<int>();
                case "wild":case "mirror":case "reverse":return LegalCards(i).Contains(card)?new[]{-1}:Array.Empty<int>();
                default:return Array.Empty<int>();
            }
        }

        /// <summary>非公開情報は本人状態にのみ保有し、カットイン通知に含めない。</summary>
        public bool ActivateAbility(int i,int card=-1,int target=-1)
        {
            if(!AbilityOptions(i,card).Contains(target))return false;
            var s=skills[i];var r=s.Rule;s.ActiveUsed=true;string detail;
            switch(r.Effect)
            {
                case "peekNext":
                    s.Intel=Id(i)=="dijiang"?string.Join(" / ",Enumerable.Range(Round,Math.Max(1,r.Amount)).Select(j=>"第"+(j+1)+"局 "+rewards[j]+"点")):Label(targets[Round])+" / 基本配当 "+rewards[Round]+"点";
                    if(Id(i)!="dijiang")s.FutureRank=Rank(targets[Round]);detail="次局情報を確認（非公開）";break;
                case "intel":
                    s.Seen.Add(target);var cards=hands[target].AsEnumerable();
                    if(Id(i)=="putao")cards=cards.OrderBy(_=>rng.Next()).Take(Math.Max(1,r.Amount));
                    var seen=cards.ToArray();s.IntelRanks=seen.Select(Rank).ToArray();s.Intel="席"+(target+1)+"： "+string.Join(" / ",seen.Select(Label));detail="相手の手札を確認（非公開）";break;
                case "recycle":
                    int x=Recycle();used.Remove(x);used.Add(card);hands[i].Remove(card);hands[i].Add(x);
                    hands[i].Sort((a,b)=>Rank(a)!=Rank(b)?Rank(a)-Rank(b):Suit(a)-Suit(b));
                    foreach(var state in skills)if(state!=s){state.Intel="";state.IntelRanks=Array.Empty<int>();}
                    detail="使用済み札を回収："+Label(x);break;
                default:s.Armed=card;detail="特殊判定を予約";break;
            }
            return Use(i,detail);
        }

        private int Virtual(int i,int c)
        {
            int d=Raw(c);var r=Rule(i);
            if(r==null)return d;
            switch(r.Effect){case "wild":return d==0?0:Math.Max(1,d/Math.Max(1,r.Amount));case "mirror":return Math.Abs(r.Amount-Rank(c)-Rank(Target));case "reverse":return Math.Max(Rank(Target)-1,13-Rank(Target))-d;default:return d;}
        }
        private bool RiskEligible(int i,int c)=>Effect(i)=="evenRisk"?Rank(c)%2==0||Raw(c)==0:Effect(i)=="highRisk"?Rank(c)>=Rule(i).Threshold||Raw(c)==0:true;
        private int PreviewDistance(int i,int c)
        {
            var s=skills[i];var r=s.Rule;int d=Raw(c),n=d;if(r==null)return n;
            if(s.Armed==c)n=Virtual(i,c);
            switch(r.Effect)
            {
                case "gardenRisk":if(Ready(i)&&points[i]>=r.Secondary&&d>=r.Threshold&&d<=r.Limit)n-=r.Amount;break;
                case "heart":if(Suit(c)==1)n-=r.Amount;break;
                case "contrast":if(Red(c)!=Red(Target))n-=r.Amount;break;
                case "speed":if(Ready(i)&&d>=r.Threshold&&d<=r.Limit)n-=r.Amount;break;
                case "seven":if(Rank(c)==r.Threshold)n=0;break;
                case "chain":if(s.Previous>=0&&Math.Abs(s.Previous-Rank(c))==r.Threshold)n-=r.Amount;break;
            }
            return Math.Max(0,n);
        }

        private double IntelWeight(int i,int card)
        {
            var s=skills[i];return (s.IntelRanks.Contains(Rank(card))?1.1:0)+(s.FutureRank==Rank(card)&&hands[i].Count>=2?2.5:0);
        }
        private void CpuActivate(int i,double weight)
        {
            var r=Rule(i);if(r==null||!r.Manual||!Ready(i))return;
            var legal=LegalCards(i);if(legal.Length==0)return;
            int best=legal.Min(c=>PreviewDistance(i,c));
            if(r.Effect=="peekNext"){if(Round>=2||Id(i)=="dijiang")ActivateAbility(i);return;}
            if(r.Effect=="intel"){var opts=AbilityOptions(i,-1);if(opts.Length>0&&hands[opts[0]].Count<=5)ActivateAbility(i,-1,opts[0]);return;}
            if(r.Effect=="recycle"){int x=Recycle();if(x>=0&&Raw(x)<best)ActivateAbility(i,hands[i].OrderByDescending(Raw).First());return;}
            int card=legal.Where(c=>RiskEligible(i,c)).OrderBy(c=>Virtual(i,c)).DefaultIfEmpty(-1).First();
            if(card>=0&&(Pot>=3||Round>=Rounds-1)&&(best-Virtual(i,card))*weight>=3)ActivateAbility(i,card);
        }

        private bool Guard(int i)
        {return Effect(i)=="guard"&&Ready(i)&&Use(i,"妨害を無効化");}
        private bool Impose(int i,int target,string type,int value)
        {
            if(Round>=Rounds||skills[target].NextRestriction!=""||Guard(target)||!Ready(i))return false;
            skills[target].NextRestriction=type;skills[target].NextValue=value;return Use(i,"席"+(target+1)+"の次局出札を制限");
        }

        /// <summary>取り合いは実カードで判定した後、距離修正・妨害を適用する。</summary>
        private void ResolveAbilitiesBefore()
        {
            for(int i=0;i<SeatCount;i++)
            {
                int c=choices[i],d=Raw(c);var s=skills[i];var r=s.Rule;
                bool rescued=Collision(i)&&Effect(i)=="rescue"&&Use(i,"取り合いから復帰");
                eligible[i]=(!Collision(i)||rescued)&&RiskEligible(i,c);distance[i]=d;
                if(!eligible[i]||r==null)continue;
                if(s.Armed==c)distance[i]=Math.Max(0,Virtual(i,c));
                int n=PreviewDistance(i,c);
                if(n!=distance[i])
                {
                    if(r.Effect=="gardenRisk"){if(Ready(i)){Change(i,-r.Secondary);Use(i,"おやつを消費して距離短縮");distance[i]=n;}}
                    else if(r.Effect=="seven"){distance[i]=n;s.Count++;Notify(i,"7の距離を0に");}
                    else if(Use(i,"判定距離 "+distance[i]+" → "+n))distance[i]=n;
                }
                var bond=Bonds(i).FirstOrDefault(b=>b.Rule.Id=="dragons"&&d>=b.Rule.Threshold&&distance[i]>0&&(b.A==i?b.LeftA:b.LeftB)>0);
                if(bond!=null){int old=bond.A==i?bond.LeftA--:bond.LeftB--;distance[i]=Math.Max(0,distance[i]-bond.Rule.Amount);BondNotice(bond,i,"距離短縮",old,old-1);}
            }
            for(int i=0;i<SeatCount;i++)
            {
                if(!eligible[i]||Effect(i)!="roar"||!Ready(i)||Rank(choices[i])<Rule(i).Threshold)continue;
                int rival=Enumerable.Range(0,SeatCount).Where(j=>j!=i&&eligible[j]).OrderBy(j=>distance[j]).ThenBy(j=>j).DefaultIfEmpty(-1).First();
                if(rival>=0&&Use(i,"他の勝利候補の距離を悪化"))if(!Guard(rival))distance[rival]+=Rule(i).Amount;
            }
        }

        /// <summary>勝敗確定後の加点・資源・制約を処理する。勝者は変更しない。</summary>
        private void ResolveAbilitiesAfter()
        {
            for(int i=0;i<SeatCount;i++)
            {
                var s=skills[i];var r=s.Rule;int c=choices[i],d=Raw(c),rank=Rank(c),suit=Suit(c),oldLoss=s.Loss;
                bool win=Winner==i,collision=Collision(i),clean=!collision, same=suit==Suit(Target),last=Round==Rounds;
                s.Loss=win?0:s.Loss+1;s.Wins=win?s.Wins+1:0;s.Suits.Add(suit);
                if(r==null)continue;
                int a=r.Amount,b=r.Secondary,t=r.Threshold,l=r.Limit;
                switch(r.Effect)
                {
                    case "win":if(win||s.Loss>=t)Gain(i,win?a:-b,win?"招財":"食いしん坊");break;
                    case "collisionBonus":if(!win&&collision)GainResource(i,t);else if(win&&clean&&s.Resource>0)Release(i,s.Resource*a,"宝珠解放");break;
                    case "steal":if(win&&Ready(i)){int q=Enumerable.Range(0,SeatCount).Where(j=>j!=i&&points[j]>0).OrderByDescending(j=>points[j]).DefaultIfEmpty(-1).First();if(q>=0){int value=Math.Min(a,points[q]);points[q]-=value;Gain(i,value,"最多点の相手から獲得");}}break;
                    case "service":if(Round%Math.Max(1,t)==0){Gain(i,a,"店主のサービス");int q=Enumerable.Range(0,SeatCount).Where(j=>j!=i).OrderBy(j=>points[j]).First();points[q]+=b;}break;
                    case "evenRisk":if(win)Gain(i,rank%2==0?a:b,"挑戦成功");break;
                    case "highRisk":if(win)Gain(i,rank>=t?a:b,"挑戦成功");break;
                    case "loss2":if(Id(i)=="xielanlan"){if(win&&clean&&oldLoss>=t&&s.Previous>=0&&rank<s.Previous)Gain(i,a,"小さな歌声");}else if(s.Loss>=t&&Ready(i)){s.Loss=0;Gain(i,a,"連敗救済");}break;
                    case "harvest":if(Id(i)=="huangwu"){
                        if(clean&&d==t){GainResource(i,l);if(s.Resource>=l)Release(i,a,"修練達成");}
                        if(last&&s.Resource>0)Release(i,s.Resource*b,"残存修練精算");
                        }else if(clean&&d==t)Gain(i,a,"豊穣");break;
                    case "darkRescue":if(!win&&collision&&!IsBlackened(i)){int cool=Math.Max(0,t-(Bonds(i).Any(x=>x.Rule.Id=="knight")?1:0));if(Gain(i,a,"厄払い"))s.DarkUntil=Round+cool+1;}break;
                    case "siblings":if(Round%2==1&&win||Round%2==0&&!win&&collision)Gain(i,Round%2==1?a:b,"兄弟の応援");break;
                    case "rebirth":if(Id(i)=="jiazhutao"){if(win&&clean&&oldLoss>=t)Gain(i,oldLoss>=l?b:a,"連敗から勝利");}else if(s.Loss>=t&&Ready(i)){s.Loss=0;Gain(i,a,"連敗から復帰");}break;
                    case "stars":if(win&&s.Resource>=t)Release(i,s.Resource>=l?b:a,"星を解放");else if(!win)GainResource(i,l);break;
                    case "rankOrder":if(Winner>=0&&!win&&clean&&eligible[i]&&d<=t&&Ready(i)){
                        Change(i,a); if(!Impose(i,Winner,Id(i)=="huangsi"?"range":"rank",Id(i)=="huangsi"?(rank<=l?0:1):rank)){s.Count++;Notify(i,"惜敗 +"+a+"点");}
                        }break;
                    case "suitOrder":if(Winner>=0&&!win&&clean&&eligible[i]&&same&&Ready(i)){
                        if(last)Gain(i,a,"最終局の惜敗");else if(Id(i)=="yongye")Impose(i,Winner,"banSuit",suit);
                        else if(!hands[Winner].Any(x=>x!=choices[Winner]&&Suit(x)==suit))Gain(i,a,"指定不能の救済");else Impose(i,Winner,"suit",suit);
                        }break;
                    case "seven":if(rank==t&&collision&&!win)Gain(i,a,"取り合い救済");break;
                    case "guard":if(last&&!win&&clean&&s.Uses==Scale(r.MaxUses))Gain(i,a,"未使用のお守り");break;
                    case "suits":if(s.Suits.Count>=t)Gain(i,a,"全マーク達成");break;
                    case "colorRisk":if(win)Gain(i,Red(c)==Red(Target)?a:b,"香煙の縛り");break;
                    case "retaliate":if(!win&&collision&&Winner>=0&&points[Winner]>0&&Ready(i)){int value=Math.Min(a,points[Winner]);points[Winner]-=value;Gain(i,value,"勝者から獲得");}break;
                    case "carry":if(win&&(Pot>=t||Pot==l&&d==0))Gain(i,Pot>=t?a:b,"大逆転");break;
                    case "streak":if(s.Wins>=t)Gain(i,Math.Min(b,(s.Wins-1)*a),s.Wins+"連勝");break;
                    case "suitBonus":if(win&&s.LastSuit==suit)Gain(i,b,"前局からの同マーク勝利");s.LastSuit=-1;if(!win&&clean&&same){Gain(i,a,"同マーク");s.LastSuit=suit;}break;
                    case "bento":if(!win&&clean){GainResource(i,t);if(s.Resource>=t)Release(i,a,"お弁当発掘");}break;
                    case "offering":if(!win&&clean&&d<=t){GainResource(i,l);if(s.Resource>=l)Release(i,a,"賽銭達成");}if(last&&s.Resource>0)Release(i,s.Resource*b,"残存賽銭精算");break;
                    case "birdPraise":if(win&&clean&&same)Gain(i,a,"百鳥の喝采");break;
                    case "fan":if(win&&clean&&previousWinnerCard>=0&&Suit(previousWinnerCard)==suit&&Rank(previousWinnerCard)!=rank)Gain(i,a,"声援が届いた");break;
                    case "mercy":if(!win&&clean&&eligible[i]&&d<=t)Gain(i,a,"瑞獣の慈愛");break;
                }
            }
            ResolveBonds();
            for(int i=0;i<SeatCount;i++)skills[i].Previous=Rank(choices[i]);
            previousWinnerCard=Winner>=0?choices[Winner]:-1;
        }

        private void BondNotice(BondState b,int actor,string detail,int old,int left)
        {
            if(actor==b.A)b.CountA++;else b.CountB++;
            notices.Enqueue(new AbilityActivation(Round,"bond:"+b.Rule.Id,b.Rule.Name,actor,detail,actor==b.A?b.B:b.A,new AbilityUsageChange(old,left)));
        }
        private void ResolveBonds()
        {
            foreach(var b in bonds)
            {
                if(b.Remaining<=0)continue;
                int i=b.A,j=b.B,x=choices[i],y=choices[j],dx=Raw(x),dy=Raw(y),min=Math.Min(dx,dy),max=Math.Max(dx,dy),t=b.Rule.Threshold;
                bool cx=Collision(i),cy=Collision(j),clean=!cx&&!cy,w=Winner==i||Winner==j,red=Red(x)&&Red(y),black=!Red(x)&&!Red(y);
                bool ok=false;int amount=b.Rule.Amount;
                switch(b.Rule.Id)
                {
                    case "brothers":ok=w;break;
                    case "reunion":ok=!w&&Math.Max(skills[i].Loss,skills[j].Loss)>=t;break;
                    case "friends":case "justice":case "cheer":case "justice48":case "desertGreen":ok=clean&&max<=t;break;
                    case "judge":ok=cx||cy;break;
                    case "harvest":case "fruit":ok=red&&w;break;
                    case "hospitality":ok=!w&&clean;break;
                    case "family":ok=clean&&Rank(x)%2==0&&Rank(y)%2==0;break;
                    case "underworld":ok=!w&&(cx||cy);break;
                    case "snakeBloom":ok=red&&min<=t;break;
                    case "snakeDragon":ok=clean&&black;break;
                    case "yellowBro":case "gardenWine":ok=clean&&dx==dy;break;
                    case "chaos48":case "desertRescue":ok=cx!=cy;break;
                    case "watchBird":ok=clean&&Suit(x)==Suit(Target)&&Suit(y)==Suit(Target);break;
                    case "uncle":ok=!w&&(!cx&&dx<=t||!cy&&dy<=t);break;
                    case "primal":ok=clean&&(Rank(x)-Rank(Target))*(Rank(y)-Rank(Target))<0;break;
                    case "tigerRabbit":ok=Winner==i&&dy>=t||Winner==j&&dx>=t;break;
                    case "tanukiFriend":ok=clean&&w;break;
                    case "tanukiAngel":ok=clean&&!w&&min<=t;break;
                    case "birdKing":ok=clean&&w&&Suit(choices[Winner])==Suit(Target);break;
                    case "fanClub":ok=clean&&w&&Suit(x)==Suit(y);break;
                    case "qilinBrother":ok=clean&&w&&(Winner==i?dy:dx)<=t;break;
                    case "qilinPixiu":ok=clean&&Suit(x)==2&&Suit(y)==2;break;
                    case "gem":ok=clean&&(Suit(x)==2&&dy<=t||Suit(y)==2&&dx<=t||Suit(x)==2&&Suit(y)==2);if(Suit(x)!=2||Suit(y)!=2)amount=Math.Max(1,amount-1);break;
                }
                if(!ok)continue;
                points[i]+=amount;points[j]+=amount;int old=b.Remaining--;BondNotice(b,i,"双方 +"+amount+"点",old,b.Remaining);b.CountB++;
            }
        }
    }
}
