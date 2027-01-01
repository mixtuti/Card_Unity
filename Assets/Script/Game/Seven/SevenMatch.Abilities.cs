using System;
using System.Collections.Generic;
using System.Linq;
using Game.Cards;

namespace Game.Seven
{
    /// <summary>公開通知。手札確認の中身は含めない。</summary>
    public sealed class SevenNotice
    {
        public int Seat, Partner = -1;
        public string Id, Title, Detail;
        public bool Recovery, Progress;
    }
    public sealed class SevenAbilityOption
    {
        public string Command, Label;
        public int Card = -1, Target = -1;
    }

    public sealed partial class SevenMatch
    {
        private sealed class AbilityState
        {
            public SevenAbilityRule Rule;
            public int Uses, RecoverAt, Played, Suits, Colors, Gems, TurnSerial, DarkUntil, Reserved=-1;
            public int Activations, Gained, Spent, Recovered;
            public bool Passed, LastPass, Used, ManualUsed, Secondary, ChainUsed, Healed, Free, BridgeCredit, Diamond;
            public int IntelSeat=-1;
            public int[] Intel=Array.Empty<int>();
            public readonly HashSet<int> Peeked=new HashSet<int>();
        }
        private readonly AbilityState[] skillState=Enumerable.Range(0,SeatCount).Select(_=>new AbilityState()).ToArray();
        private readonly List<SevenNotice> notices=new List<SevenNotice>();
        private readonly int[] lockedBy=Enumerable.Repeat(-1,4).ToArray(), turnAllowed=Enumerable.Repeat(15,SeatCount).ToArray();
        private readonly bool[] hardLocks=new bool[4];
        private string[] characters;
        private int lastPlaced=-1,lastOwner=-1;
        private bool lastWasReal;
        private bool bonus;
        private int bonusSuit=-1;
        public int Direction { get; private set; }=1;
        public bool BonusTurn=>bonus;
        public IReadOnlyList<SevenNotice> Notices=>notices.AsReadOnly();
        public SevenAbilityRule AbilityRule(int seat)=>skillState[seat].Rule;
        public int AbilityActivations(int seat)=>skillState[seat].Activations;
        public int AbilityGained(int seat)=>skillState[seat].Gained;
        public int AbilitySpent(int seat)=>skillState[seat].Spent;
        public int AbilityRecovered(int seat)=>skillState[seat].Recovered;
        public bool Blackened(int seat)=>skillState[seat].DarkUntil>skillState[seat].TurnSerial;
        public bool IsLocked(int seat,int slot)=>Real(slot)&&!Unlocked(seat,slot);
        public string AbilityStatus(int seat)
        {
            var s=skillState[seat];var r=s.Rule;if(r==null)return "能力なし";
            string count=r.Scope==SevenScope.Repeat?"無制限":s.Uses>0?(r.Scope==SevenScope.Round?"局残り ":"試合残り ")+s.Uses+"回":
                s.RecoverAt>Round?"第"+s.RecoverAt+"局に回復":"使用済み";
            if(r.ResourceLimit>0)count+=" / 宝珠 "+s.Gems+"/"+r.ResourceLimit;
            if(r.MinSuits>0)count+=" / マーク "+CountBits(s.Suits)+"/"+r.MinSuits;
            if(r.MinPlayed>0)count+=" / 配置 "+s.Played+"/"+r.MinPlayed;
            if(Blackened(seat))count+=" / 黒化 "+Math.Max(1,s.DarkUntil-s.TurnSerial)+"手番";
            if(s.Reserved>=0)count+=" / 予約あり";
            return count;
        }
        public string PrivateReport(int viewer)
        {
            var s=skillState[viewer];return s.IntelSeat<0?"":"席 "+(s.IntelSeat+1)+"： "+string.Join("　",s.Intel.Select(CardLabel));
        }
        private static string CardLabel(int id){var c=CardData.FromId(id);return c.IsJoker?"JOKER":c.RankLabel+c.SuitSymbol;}
        private bool Is(int seat,string id)=>characters[seat]==id;
        private bool Available(int seat)=>skillState[seat].Rule!=null&&(skillState[seat].Rule.Scope==SevenScope.Repeat||skillState[seat].Uses>0);
        private int Scaled(int value)=>value+((rules.ScaleEveryRounds>0)?(rules.Rounds-1)/rules.ScaleEveryRounds*rules.ScaleBonus:0);
        private void ConfigureAbilities(string[] ids,SevenAbilityRule[] rr,SevenBondRule[] br)
        {
            characters=Enumerable.Range(0,SeatCount).Select(i=>ids!=null&&i<ids.Length?ids[i]:"").ToArray();
            var list=SevenAbilityRule.MergeDefaults(rr);
            if(rules.Abilities)for(int i=0;i<SeatCount;i++)skillState[i].Rule=list.FirstOrDefault(r=>r.CharacterId==characters[i]);
            ConfigureBonds(br);
        }
        private void ResetRoundAbilities()
        {
            Direction=1; bonus=false; bonusSuit=-1; lastPlaced=lastOwner=-1;lastWasReal=false;
            for(int j=0;j<4;j++){lockedBy[j]=-1;hardLocks[j]=false;}
            for(int i=0;i<SeatCount;i++)
            {
                turnAllowed[i]=15;var old=skillState[i];var r=old.Rule;
                var s=new AbilityState{Rule=r,Uses=old.Uses,RecoverAt=old.RecoverAt};skillState[i]=s;
                if(r==null)continue;
                if(r.Scope==SevenScope.Round)s.Uses=Math.Max(0,r.MaxUses);
                else if(Round==1)s.Uses=r.Scope==SevenScope.Match||r.Scope==SevenScope.Recharge?Scaled(Math.Max(0,r.MaxUses)):Math.Max(0,r.MaxUses);
                else if(r.Scope==SevenScope.Recharge&&s.Uses==0&&s.RecoverAt>0&&Round>=s.RecoverAt)
                {s.Uses=1;s.RecoverAt=0;s.Recovered++;AddNotice(i,"seven:"+characters[i],r.DisplayName,"能力が1回復！",recovery:true);}
                if(Is(i,"kingin"))AddNotice(i,"seven:rotation",Round%2==1?"金角の番":"银角の番",Round%2==1?"赤札が対象":"黒札が対象",progress:true);
            }
            ResetBondRound();
        }
        private void AddNotice(int seat,string id,string title,string detail,int partner=-1,bool recovery=false,bool progress=false)
        {notices.Add(new SevenNotice{Seat=seat,Id=id,Title=title,Detail=detail,Partner=partner,Recovery=recovery,Progress=progress});}
        private void Use(int seat,string message,bool spend=true,int gained=0,int spent=0)
        {
            var s=skillState[seat];var r=s.Rule;if(r==null)return;
            if(spend && r.Scope!=SevenScope.Repeat)
            {s.Uses=Math.Max(0,s.Uses-1);if(s.Uses==0&&r.Scope==SevenScope.Recharge)s.RecoverAt=Round+Math.Max(0,r.RechargeRounds)+1;}
            s.Used=true;s.Activations++;s.Gained+=gained;s.Spent+=spent;
            AddNotice(seat,"seven:"+characters[seat],r.DisplayName,message);
        }
        private static int CountBits(int bits){int n=0;while(bits>0){n+=bits&1;bits>>=1;}return n;}
        private bool Unlocked(int seat,int id)
        {
            if(!Real(id))return true;
            int s=Suit(id);return !hardLocks[s]&&(lockedBy[s]<0||lockedBy[s]==seat)&&(turnAllowed[seat]&Mask(id))!=0;
        }
        private void ReleaseLocks(int seat)
        {for(int s=0;s<4;s++)if(lockedBy[s]==seat){lockedBy[s]=-1;hardLocks[s]=false;}}
        private bool SelfTunnel(int seat,int id)=>Real(id)&&!Tunnel&&Is(seat,"sibuxiang-qilin")&&Available(seat)&&
            board[id]<0&&(Number(id)==1&&board[id+12]>=0||Number(id)==13&&board[id-12]>=0);
        private bool BridgeLegal(int seat,int id,int jump,bool overrideLock=false)
        {
            if(!Real(id)||board[id]>=0||!Owns(seat,id))return false;
            if(IsAdjacent(id))return overrideLock&&!Unlocked(seat,id);
            return Unlocked(seat,id)&&Enumerable.Range(Suit(id)*13,13).Any(x=>board[x]>=0&&Distance(id,x)>=2&&Distance(id,x)<=Math.Max(2,jump));
        }
        private void InvalidateIntel(int owner)
        {foreach(var s in skillState)if(s.IntelSeat==owner){s.IntelSeat=-1;s.Intel=Array.Empty<int>();}}
        private void TrackPlacement(int seat,int id,int slot)
        {
            InvalidateIntel(seat);lastPlaced=slot;lastOwner=seat;lastWasReal=Real(id);var s=skillState[seat];s.Played++;
            if(!Real(id))return;
            int old=CountBits(s.Suits);s.Suits|=Mask(id);s.Colors|=Mask(id);s.Diamond|=Mask(id)==4;
            if(s.Rule!=null&&Is(seat,"liuxing")&&old<CountBits(s.Suits)&&old<s.Rule.MinSuits)
            {s.Gained++;AddNotice(seat,"seven:progress","星の跳躍","マーク "+CountBits(s.Suits)+"/"+s.Rule.MinSuits,progress:true);}
        }
        private void BeginTurn(int seat)
        {
            var s=skillState[seat];s.TurnSerial++;s.ManualUsed=false;ReleaseLocks(seat);
            int reserved=s.Reserved;s.Reserved=-1;
            if(reserved>=0&&Owns(seat,reserved)&&NormalLegal(seat,reserved))
            {Put(seat,reserved);AddNotice(seat,"seven:"+characters[seat],s.Rule.DisplayName,CardLabel(reserved)+" を予約配置！",progress:true);}
            if(s.BridgeCredit)
            {
                s.BridgeCredit=false;int id=seats[seat].Cards.Select(c=>c.Id).Where(x=>BridgeLegal(seat,x,2)).DefaultIfEmpty(-1).First();
                if(id>=0){Put(seat,id);AddNotice(seat,"seven:"+characters[seat],s.Rule.DisplayName,"予約した飛び越え配置！",progress:true);}
            }
        }
        private bool Heal(int seat,int amount)
        {int n=Math.Min(seats[seat].Passes,Math.Max(0,amount));if(n==0)return false;seats[seat].Passes-=n;return true;}
        private bool Matches(int seat,int id)
        {
            var s=skillState[seat];var r=s.Rule;
            return (r.Ranks.Length==0||r.Ranks.Contains(Number(id)))&&(r.SuitMask&Mask(id))!=0&&
                (r.MaxHand==0||seats[seat].CardCount<=r.MaxHand)&&CountBits(s.Suits)>=r.MinSuits&&s.Played>=r.MinPlayed&&
                (r.MinPasses==0||PassLimit>0&&seats[seat].Passes>=Math.Min(r.MinPasses,PassLimit))&&
                (!Is(seat,"kingin")||Red(id)==(Round%2==1))&&
                (!Is(seat,"yongye")||((s.Colors&6)!=0&&(s.Colors&9)!=0));
        }
        private int FindCard(int seat,Func<int,bool> test)=>seats[seat].Cards.Select(c=>c.Id).Where(test).DefaultIfEmpty(-1).First();
        private void ApplyPlacementAbility(int seat,int id,int prior,int priorSeat,bool tunnel,ref int skip)
        {
            if(!Available(seat))return;var s=skillState[seat];var r=s.Rule;
            if(r.Manual||!Matches(seat,id)||Is(seat,"balingjun")&&s.Secondary)return;
            int q=NextSeat(seat),x=-1;bool done=false;string detail="";
            switch(r.Effect)
            {
                case SevenEffect.Extra:
                case SevenEffect.ColumnEnd:
                case SevenEffect.TunnelSelf:
                    if(r.Effect==SevenEffect.ColumnEnd&&!Enumerable.Range(Suit(id)*13,13).All(v=>board[v]==v))break;
                    if(r.Effect==SevenEffect.TunnelSelf&&!tunnel)break;
                    int other=r.Effect==SevenEffect.Extra?Suit(id):-1;
                    if(LegalCards(seat).Any(v=>other<0||Real(v)&&Suit(v)!=other))
                    {bonus=true;bonusSuit=other;done=true;detail="追加で1枚配置できる！";}break;
                case SevenEffect.Restore:
                    if(Heal(seat,r.Amount)){done=true;detail="消費パスを回復！";}
                    else if(r.ResourceLimit>0&&s.Gems<r.ResourceLimit)
                    {s.Gems++;Use(seat,"宝珠 "+s.Gems+"/"+r.ResourceLimit+" 獲得！",gained:1);return;}
                    else if(Is(seat,"hundun"))
                    {x=FindCard(seat,v=>Real(v)&&Suit(v)==Suit(id)&&Number(v)==14-Number(id));if(x>=0){s.Reserved=x;done=true;detail=CardLabel(x)+" を予約！";}}
                    break;
                case SevenEffect.Follow:
                    if(priorSeat!=seat&&Real(prior)&&board[prior]==prior&&Suit(prior)==Suit(id)&&Distance(prior,id)==1&&Heal(seat,r.Amount))
                    {done=true;detail="追走でパスを回復！";}break;
                case SevenEffect.Pair:
                case SevenEffect.Chain:
                case SevenEffect.Opposite:
                    x=FindCard(seat,v=>Real(v)&&NormalLegal(seat,v)&&(r.Effect==SevenEffect.Pair?
                        Number(v)==Number(id)&&Suit(v)!=Suit(id)&&(Is(seat,"xiangtai")?Red(v):true):
                        Suit(v)==Suit(id)&&(r.Effect==SevenEffect.Opposite?Number(v)==14-Number(id):Distance(v,id)==1)));
                    if(x<0&&Is(seat,"huangwu"))x=FindCard(seat,v=>Real(v)&&Number(v)==Number(id)&&Suit(v)!=Suit(id));
                    if(x<0&&r.SpecialRank>0&&Number(id)==r.SpecialRank&&seats[seat].CardCount<=r.SpecialHand)
                        x=FindCard(seat,v=>Real(v)&&Number(v)==r.SpecialRank&&Unlocked(seat,v)&&board[v]<0);
                    if(x>=0)
                    {
                        if(Is(seat,"huangwu")){s.Reserved=x;detail=CardLabel(x)+" を予約！";}
                        else
                        {
                            Put(seat,x);detail=CardLabel(x)+" を追加配置！";s.ChainUsed=true;
                            if(Is(seat,"taotao")&&!s.Healed&&Heal(seat,r.Amount)){s.Healed=true;detail+=" パス回復！";}
                            if(r.SecondarySuitMask>0&&q!=seat&&q>=0)turnAllowed[q]&=15^r.SecondarySuitMask;
                        }
                        done=true;
                    }
                    break;
                case SevenEffect.Lock:
                case SevenEffect.Lockall:
                    var cols=Enumerable.Range(0,4).Where(v=>lockedBy[v]<0&&(r.Effect==SevenEffect.Lock?v==Suit(id):v!=Suit(id)))
                        .Take(r.Effect==SevenEffect.Lock?1:Math.Max(0,r.Amount)).ToArray();
                    foreach(int col in cols){lockedBy[col]=seat;hardLocks[col]=Is(seat,"dafa");}
                    if(cols.Length>0){done=true;detail=string.Join(" ",cols.Select(v=>SuitLabel(v)))+"列を封鎖！";}break;
                case SevenEffect.Share:
                    int otherSeat=Enumerable.Range(0,SeatCount).Where(v=>v!=seat&&Active(v)&&seats[v].Passes>0).OrderByDescending(v=>seats[v].CardCount).DefaultIfEmpty(-1).First();
                    done=Heal(seat,r.Amount);if(otherSeat>=0)done|=Heal(otherSeat,r.Amount);detail="消費パスを回復！";break;
                case SevenEffect.Pressure:
                    if(q>=0&&q!=seat&&seats[q].Passes<PassLimit)
                    {
                        done=true;detail="次の相手のパスを減少！";
                        if(Is(q,"zhuangzhuang")&&Available(q)){Use(q,"騎士の盾で妨害を防いだ！");detail="パス減少を防がれた";}
                        else seats[q].Passes=Math.Min(PassLimit,seats[q].Passes+Math.Max(1,r.Amount));
                    }break;
                case SevenEffect.RestrictOnly:
                case SevenEffect.RestrictBlock:
                    if(q>=0&&q!=seat)
                    {
                        int col=r.Effect==SevenEffect.RestrictOnly?Suit(id):Enumerable.Range(0,4).Where(v=>v!=Suit(id)&&lockedBy[v]<0).DefaultIfEmpty(Suit(id)).First();
                        turnAllowed[q]&=r.Effect==SevenEffect.RestrictOnly?1<<col:15^(1<<col);s.Colors=0;
                        done=true;detail="次の相手の "+SuitLabel(col)+" 列を"+(r.Effect==SevenEffect.RestrictOnly?"指定":"制限")+"！";
                    }break;
                case SevenEffect.Skip:
                    if(q>=0&&q!=seat){ReleaseLocks(q);turnAllowed[q]=15;skip=q;done=true;detail="次の相手の手番を飛ばす！";}break;
            }
            if(done)Use(seat,detail);
        }
        private static string SuitLabel(int suit)=>new[]{"♠","♥","♦","♣"}[suit];

        /// <summary>公開可能な選択肢のみを返す。相手の交換候補札は通知しない。</summary>
        public IReadOnlyList<SevenAbilityOption> AbilityOptions(int seat)
        {
            var options=new List<SevenAbilityOption>();if(!CanPass(seat)||bonus||!Available(seat))return options;
            var s=skillState[seat];var r=s.Rule;
            if(Is(seat,"balingjun")&&!s.Secondary&&!s.ChainUsed)
            {
                options.Add(new SevenAbilityOption{Command="tunnel",Label="A↔Kトンネル "+(Tunnel?"OFF":"ON")});
                if(seats[seat].Passes>0)options.Add(new SevenAbilityOption{Command="restore",Label="パスを回復"});
            }
            if(!r.Manual||s.ManualUsed||r.MaxHand>0&&seats[seat].CardCount>r.MaxHand||s.Played<r.MinPlayed||CountBits(s.Suits)<r.MinSuits)return options;
            int q=NextSeat(seat);bool stuck=LegalCards(seat).Length==0;
            void CardOptions(Func<int,bool> test,string label)
            {foreach(int id in seats[seat].Cards.Select(c=>c.Id).Where(test))options.Add(new SevenAbilityOption{Command="card",Card=id,Label=label+" "+CardLabel(id)});}
            switch(r.Effect)
            {
                case SevenEffect.Bridge:
                    CardOptions(id=>BridgeLegal(seat,id,r.Jump,Is(seat,"dijiang")),"特殊配置");break;
                case SevenEffect.Lock:
                    if(seats[seat].CardCount>1)CardOptions(id=>Real(id)&&Mask(id)==r.SuitMask&&
                        (NormalLegal(seat,id)||IsAdjacent(id)&&lockedBy[Suit(id)]>=0&&(turnAllowed[seat]&Mask(id))!=0),"封鎖して配置");break;
                case SevenEffect.Swap:
                case SevenEffect.Trick:
                    if(q>=0&&q!=seat&&seats[q].CardCount>=r.TargetMin&&(r.Effect==SevenEffect.Swap||stuck&&SwapPool(seat,q,true).Length>0))
                        CardOptions(id=>r.Effect==SevenEffect.Trick||Real(id),"交換");break;
                case SevenEffect.Peek:
                    for(int i=0;i<SeatCount;i++)if(i!=seat&&Active(i)&&seats[i].CardCount>=r.TargetMin&&!s.Peeked.Contains(i))
                        options.Add(new SevenAbilityOption{Command="peek",Target=i,Label="席 "+(i+1)+" を確認"});break;
                case SevenEffect.Open:
                    if((!Is(seat,"huajiao")||stuck)&&FindOpen(seat,out _,out _))options.Add(new SevenAbilityOption{Command="open",Label="道を開く"});break;
                case SevenEffect.Undo:
                    if(lastWasReal&&lastOwner>=0&&lastOwner!=seat&&Active(lastOwner)&&Real(lastPlaced)&&board[lastPlaced]==lastPlaced&&Number(lastPlaced)!=7)
                        options.Add(new SevenAbilityOption{Command="undo",Label=CardLabel(lastPlaced)+" を戻す"});break;
            }
            return options;
        }
        private int[] SwapPool(int seat,int target,bool legal)=>seats[target].Cards.Select(c=>c.Id).Where(id=>!legal||NormalLegal(seat,id)&&NormalLegal(target,id)).ToArray();
        private bool FindOpen(int seat,out int target,out int card)
        {
            var r=skillState[seat].Rule;
            for(int i=1;i<SeatCount;i++)
            {
                int q=(seat+i*Direction+SeatCount)%SeatCount;
                if(!Active(q)||seats[q].CardCount<Math.Max(2,r.TargetMin)||Is(seat,"xiezhi")&&seats[q].CardCount<=seats[seat].CardCount)continue;
                int id=FindCard(q,v=>Real(v)&&NormalLegal(q,v)&&seats[seat].Cards.Any(c=>!c.IsJoker&&Suit(c.Id)==Suit(v)&&Distance(c.Id,v)==1&&!NormalLegal(seat,c.Id)&&Unlocked(seat,c.Id)));
                if(id>=0){target=q;card=id;return true;}
            }
            target=card=-1;return false;
        }
        public bool TryAbility(int seat,SevenAbilityOption input)
        {
            if(input==null)return false;
            var o=AbilityOptions(seat).FirstOrDefault(v=>v.Command==input.Command&&v.Card==input.Card&&v.Target==input.Target);
            if(o==null)return false;
            ResetAction(seat);var s=skillState[seat];var r=s.Rule;int q=NextSeat(seat);
            if(o.Command=="tunnel"||o.Command=="restore")
            {s.Secondary=true;if(o.Command=="tunnel")Tunnel=!Tunnel;else Heal(seat,r.Amount);Use(seat,o.Command=="tunnel"?"環蛇の道：トンネル "+(Tunnel?"ON":"OFF"):"環蛇の道：パス回復！",false);return true;}
            s.ManualUsed=true;
            switch(r.Effect)
            {
                case SevenEffect.Bridge:Use(seat,"特殊配置！ "+CardLabel(o.Card));ResolvePlacement(seat,o.Card,-1,true);break;
                case SevenEffect.Lock:
                    int col=Suit(o.Card),old=lockedBy[col]>=0?col:Array.FindIndex(lockedBy,x=>x>=0);
                    if(old>=0){lockedBy[old]=-1;hardLocks[old]=false;}
                    lockedBy[col]=seat;Use(seat,"スペード列を封鎖！");ResolvePlacement(seat,o.Card,-1,true);break;
                case SevenEffect.Swap:
                case SevenEffect.Trick:
                    var pool=SwapPool(seat,q,r.Effect==SevenEffect.Trick);
                    int received=pool.OrderBy(_=>random.Next()).Take(Math.Max(1,r.Sample)).OrderByDescending(id=>NormalLegal(seat,id)).First();
                    var a=seats[seat];var b=seats[q];a.Cards.RemoveAll(c=>c.Id==o.Card);b.Cards.RemoveAll(c=>c.Id==received);
                    a.Cards.Add(CardData.FromId(received));b.Cards.Add(CardData.FromId(o.Card));SortHand(a);SortHand(b);InvalidateIntel(seat);InvalidateIntel(q);
                    Use(seat,"次の相手と1枚交換！"+(r.Effect==SevenEffect.Swap?" 提示： "+CardLabel(o.Card):""));break;
                case SevenEffect.Peek:
                    q=o.Target;var hand=seats[q].CopyHand();s.Peeked.Add(q);s.IntelSeat=q;
                    s.Intel=(Is(seat,"diting")?hand.Where(c=>c.Suit==hand[0].Suit):hand.OrderBy(_=>random.Next()).Take(Math.Max(1,r.Sample))).Select(c=>c.Id).ToArray();
                    Use(seat,"相手の手札を確認！（内容非公開）");break;
                case SevenEffect.Open:
                    FindOpen(seat,out q,out int open);Put(q,open);if(Is(seat,"huajiao"))skillState[q].Free=true;
                    Use(seat,CardLabel(open)+" を場に導いた！");break;
                case SevenEffect.Undo:
                    int id=lastPlaced;q=lastOwner;board[id]=-1;seats[q].Cards.Add(CardData.FromId(id));SortHand(seats[q]);InvalidateIntel(q);
                    skillState[q].Played=Math.Max(0,skillState[q].Played-1);lastPlaced=lastOwner=-1;lastWasReal=false;
                    int alt=FindCard(q,v=>Real(v)&&v!=id&&NormalLegal(q,v));if(alt>=0)Put(q,alt);
                    Use(seat,CardLabel(id)+" を相手の手札へ戻した！");break;
            }
            return true;
        }
        /// <summary>CPUは自分の合法札、公開盤面、公開された残り枚数から能力を選ぶ。</summary>
        public SevenAbilityOption ChooseCpuAbility(int seat)
        {
            var options=AbilityOptions(seat);var s=skillState[seat];var r=s.Rule;if(options.Count==0||r==null)return null;
            bool stuck=LegalCards(seat).Length==0;
            var restore=options.FirstOrDefault(o=>o.Command=="restore");
            if(stuck&&restore!=null)return restore;
            var tunnel=options.FirstOrDefault(o=>o.Command=="tunnel");
            if(stuck&&tunnel!=null){Tunnel=!Tunnel;bool better=LegalCards(seat).Length>0;Tunnel=!Tunnel;if(better)return tunnel;}
            if(!r.Manual)return null;
            if(r.Effect==SevenEffect.Peek)return options.OrderBy(o=>seats[o.Target].CardCount).First();
            if(r.Effect==SevenEffect.Lock||r.Effect==SevenEffect.Open||r.Effect==SevenEffect.Undo&&lastOwner>=0&&seats[lastOwner].CardCount<=4||stuck||r.Effect==SevenEffect.Bridge&&seats[seat].CardCount<=3)return options.First();
            return null;
        }
        private bool TryAvoidPass(int seat)
        {
            var s=skillState[seat];var r=s.Rule;
            if(bonus){bonus=false;bonusSuit=-1;return true;}
            if(LegalCards(seat).Length==0&&seats[seat].Cards.Any(c=>NormalLegal(seat,c.Id,true)))
            {AddNotice(seat,"seven:lockpass","無料パス","列封鎖によるパス");return true;}
            if(s.Free){s.Free=false;AddNotice(seat,"seven:freepass","無料パス","道案内のお礼");return true;}
            if(s.Gems>0){s.Gems--;Use(seat,"宝珠を消費して無料パス！",false,spent:1);return true;}
            if(Available(seat)&&r.Effect==SevenEffect.Freepass&&(!Is(seat,"xielanlan")||s.LastPass))
            {Use(seat,"パスを消費せず手番を渡す！");return true;}
            return false;
        }
        private bool TryPreventElimination(int seat)
        {
            var s=skillState[seat];var r=s.Rule;
            if(Available(seat)&&r.Effect==SevenEffect.Guard&&(r.MaxHand==0||seats[seat].CardCount<=r.MaxHand))
            {if(Is(seat,"jiazhutao")){Heal(seat,r.Amount);s.BridgeCredit=true;}else seats[seat].Passes=0;Use(seat,"脱落を防ぎパス回復！");return true;}
            if(Available(seat)&&r.Effect==SevenEffect.Revive&&!Blackened(seat))
            {Heal(seat,r.Amount);s.DarkUntil=s.TurnSerial+Math.Max(0,r.Cooldown-(HasBond(seat,"knight")?1:0))+1;Use(seat,"厄払いで復活！ 黒化");return true;}
            return TryGuardBond(seat);
        }
        private void OnNormalPass(int seat)
        {
            if(ActiveCount==2&&seats[seat].Passes==PassLimit)
            {int q=NextSeat(seat);if(q!=seat&&q>=0&&Is(q,"kuloumao")&&Available(q)&&Heal(q,skillState[q].Rule.Amount))Use(q,"相手の最終パスで回復！");}
        }
        private void OnElimination(int seat)
        {for(int i=0;i<SeatCount;i++)if(Active(i)&&Available(i)&&skillState[i].Rule.Effect==SevenEffect.Outrestore&&Heal(i,skillState[i].Rule.Amount))Use(i,"他の神獣の脱落でパス回復！");}
    }
}
