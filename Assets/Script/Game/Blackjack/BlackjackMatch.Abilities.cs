using System;
using System.Collections.Generic;
using System.Linq;
using Game.Cards;

namespace Game.Blackjack
{
    /// <summary>選択候補のIDと表示文。実行時に同じ候補がまだ合法か再検証する。</summary>
    public sealed class BlackjackAbilityOption
    {
        public readonly int Own, Target, TargetHand, Other, Choice;
        public readonly string Label;
        public BlackjackAbilityOption(string label,int own=-1,int target=-1,int targetHand=0,int other=-1,int choice=0)
        {Label=label;Own=own;Target=target;TargetHand=targetHand;Other=other;Choice=choice;}
        internal bool Same(BlackjackAbilityOption x)=>x!=null&&Own==x.Own&&Target==x.Target&&TargetHand==x.TargetHand&&Other==x.Other&&Choice==x.Choice;
    }
    public sealed class BlackjackNotice
    {
        public readonly int Seat;
        public readonly string Title, Detail;
        public readonly bool Resource;
        public BlackjackNotice(int seat,string title,string detail,bool resource=false){Seat=seat;Title=title;Detail=detail;Resource=resource;}
    }

    public sealed partial class BlackjackMatch
    {
        private readonly BlackjackAbilityRule[,] roleRules=new BlackjackAbilityRule[SeatCount,2];
        private readonly int[,] matchUses=new int[SeatCount,2];
        private readonly int[] roundUses=new int[SeatCount],resourceGains=new int[SeatCount],resourceSpends=new int[SeatCount];
        private readonly string[] privateReports=new string[SeatCount];
        private readonly int[] knownNext=Enumerable.Repeat(-1,SeatCount).ToArray();
        private readonly List<BlackjackNotice> notices=new List<BlackjackNotice>();
        private int limitBonus;
        private BlackjackHand specialTarget;
        private bool earlyGuard;
        public IReadOnlyList<BlackjackNotice> Notices=>notices.AsReadOnly();

        private void InitializeAbilities(string[] ids,BlackjackAbilityRule[] custom,int scaleRounds,int scaleBonus)
        {
            var definitions=BlackjackAbilityRule.MergeDefaults(custom);
            limitBonus=scaleRounds>0?Math.Max(0,(MaxRounds-1)/scaleRounds)*Math.Max(0,Math.Min(100,scaleBonus)):0;
            if(ids==null)return;
            for(int i=0;i<SeatCount&&i<ids.Length;i++)for(int role=0;role<2;role++)
                roleRules[i,role]=definitions.FirstOrDefault(x=>x.CharacterId==ids[i]&&x.Dealer==(role==1))?.Copy();
        }
        private void ClearActionNotices(){notices.Clear();Array.Clear(privateReports,0,SeatCount);for(int i=0;i<SeatCount;i++)knownNext[i]=-1;}
        private void ResetRoundAbilities()
        {ClearActionNotices();Array.Clear(roundUses,0,SeatCount);Array.Clear(resourceGains,0,SeatCount);Array.Clear(resourceSpends,0,SeatCount);specialTarget=null;earlyGuard=false;}
        private int Role(int seat)=>seat==Dealer?1:0;
        public BlackjackAbilityRule AbilityRule(int actor,bool dealer)=>actor>=0&&actor<SeatCount?roleRules[actor,dealer?1:0]:null;
        public BlackjackAbilityRule AbilityRule(int actor)=>AbilityRule(actor,actor==Dealer);
        public int AbilityActivations(int actor)=>roundUses[actor];
        public int ResourceGain(int actor)=>resourceGains[actor];
        public int ResourceSpend(int actor)=>resourceSpends[actor];
        public string PrivateReport(int actor)=>privateReports[actor]??"";
        public int RemainingAbility(int actor)
        {
            var r=AbilityRule(actor);if(!abilities||r==null||!r.Implemented)return 0;
            int remaining=Math.Max(0,r.UsesPerRound-roundUses[actor]);
            if(r.MatchLimit>0)remaining=Math.Min(remaining,Math.Max(0,r.MatchLimit+limitBonus-matchUses[actor,Role(actor)]));
            return remaining;
        }
        public string AbilityStatus(int actor)
        {
            var r=AbilityRule(actor);if(!abilities)return "能力OFF";
            if(r==null)return "定義なし";if(!r.Implemented)return "次回実装予定";
            string result="残り "+RemainingAbility(actor)+"回 / 局";
            if(r.MatchLimit>0)result+="・試合 "+Math.Max(0,r.MatchLimit+limitBonus-matchUses[actor,Role(actor)])+"回";
            if(r.CharacterId=="huangwu"&&actor!=Dealer)result+=" / 修練 "+seats[actor].Training;
            if(r.CharacterId=="liuxing"&&actor==Dealer)result+=" / 星 "+seats[actor].Stars;
            if(r.CharacterId=="mu"&&actor!=Dealer)result+=" / 賽銭 "+seats[actor].Offerings;
            return result;
        }
        private bool EffectIs(int actor,BlackjackEffect effect)=>RemainingAbility(actor)>0&&AbilityRule(actor).Effect==effect;
        private void Use(int actor,string detail)
        {
            var r=AbilityRule(actor);roundUses[actor]++;matchUses[actor,Role(actor)]++;
            notices.Add(new BlackjackNotice(actor,r.DisplayName,detail));
        }
        private void Resource(int actor,string title,int gain,int spend)
        {
            resourceGains[actor]+=gain;resourceSpends[actor]+=spend;
            if(gain>0)notices.Add(new BlackjackNotice(actor,title,title+" +"+gain,true));
        }
        private static bool Within(int total,BlackjackAbilityRule r)=>total>=r.MinTotal&&total<=r.MaxTotal;
        private bool CommonCondition(int actor,BlackjackAbilityRule r,BlackjackHand h)
        {
            int min=r.MinTotal,max=r.MaxTotal;
            if(r.CharacterId=="taowu"&&!r.Dealer&&r.Effect==BlackjackEffect.Risk&&seats[actor].LastPlayer>0)min--;
            if(r.CharacterId=="jiazhutao"&&r.Dealer&&seats[actor].LastDealer<0)max++;
            if(r.CharacterId=="zhanhu"&&r.Dealer&&seats[actor].LastDealer>0)max++;
            return h.Value.Total>=min&&h.Value.Total<=max&&h.Cards.Count>=r.MinCards&&h.Cards.Count<=r.MaxCards&&
                (!r.HardOnly||!h.Value.Soft)&&(!r.FirstOnly||h.FirstAction&&!h.Split);
        }
        private int BoostAmount(int actor,BlackjackAbilityRule r,BlackjackHand h)
        {
            int v=h.Value.Total,amount=r.Amount;string id=r.CharacterId;
            if(id=="xiaoshanque"&&!r.Dealer&&h.Cards.Count(c=>c.Suit==CardSuit.Hearts)>=r.Threshold)amount=r.SecondaryAmount;
            else if(id=="panhu"&&!r.Dealer&&h.Cards.Select(c=>c.Suit).Distinct().Count()>=r.Threshold)amount=r.SecondaryAmount;
            else if(id=="qishiqi"&&!r.Dealer)
            {
                if(v<=r.Threshold&&h.Cards.Any(c=>c.Rank==CardRank.Seven))return Math.Max(0,Math.Min(r.SecondaryAmount,20-v));
                if(v<18)return 0;
            }
            else if((id=="balingjun"&&!r.Dealer||id=="fuzai"&&r.Dealer)&&h.Cards.Count>=r.Threshold&&v>=17)amount=r.SecondaryAmount;
            if(id=="huangwu"&&!r.Dealer&&seats[actor].Training<r.ResourceCost)return 0;
            return Math.Max(0,Math.Min(amount,21-v));
        }
        private static IEnumerable<int> Positions(BlackjackHand h,BlackjackCardPolicy policy)
        {
            if(h.Cards.Count==0)return Array.Empty<int>();
            if(policy==BlackjackCardPolicy.First)return new[]{0};
            if(policy==BlackjackCardPolicy.Last)return new[]{h.Cards.Count-1};
            return Enumerable.Range(0,h.Cards.Count);
        }
        private bool PublicTarget(int actor,int target,BlackjackHand h)=>actor!=target&&target!=Dealer&&
            (h.State==BlackjackHandState.Playing||h.State==BlackjackHandState.Stand)&&!h.Natural&&h.Total<=21;
        private IEnumerable<(int seat,int index,BlackjackHand hand)> Targets(int actor)
        {
            foreach(int i in participants)for(int j=0;j<seats[i].Hands.Count;j++)
                if(PublicTarget(actor,i,seats[i].Hands[j]))yield return (i,j,seats[i].Hands[j]);
        }
        private bool CanRisk(int actor,BlackjackHand h,bool winOnly=false,int mult=2)
        {
            if(!h.Normal||h.Bet<=0||mult<2)return false;
            long extra=(long)h.Bet*(mult-1);
            return extra<=SpareDealer&&extra<=Available(actor);
        }
        private int ReplaceTotal(BlackjackHand h,int index,CardData replacement)
        {
            var cards=h.Cards.ToArray();cards[index]=replacement;return BlackjackValue.Evaluate(cards,h.Overrides).Total+h.Bonus;
        }
        private static string CardText(CardData c)=>c.RankLabel+c.SuitSymbol;
        private string TopText(int i,bool reveal)=>reveal&&deck.RemainingCount>i?CardText(deck.Peek(i+1)[i]):"山札"+(i+1)+"枚目";

        /// <summary>本人の選択画面のみshowPrivate=true。通常の一覧やカットインに伏せ札は渡さない。</summary>
        public BlackjackAbilityOption[] AbilityOptions(int actor,bool showPrivate=false)
        {
            var result=new List<BlackjackAbilityOption>();
            if(actor!=Turn||RemainingAbility(actor)==0||!(IsPlayerTurn(actor)||IsDealerTurn(actor)))return result.ToArray();
            var r=AbilityRule(actor);var h=seats[actor].Current;
            if(!r.Manual||h.Natural||h.State==BlackjackHandState.Bust||h.Total>21||h.RiskGoal>0||h.Doubled||
                !CommonCondition(actor,r,h)||r.Dealer&&MustDealerHit)return result.ToArray();
            var e=r.Effect;int v=h.Value.Total;string id=r.CharacterId;int count=deck.RemainingCount;
            void Add(string label,int own=-1,int target=-1,int th=0,int other=-1,int choice=0)
                =>result.Add(new BlackjackAbilityOption(label,own,target,th,other,choice));
            var policy=id=="kingin"&&!r.Dealer?(Round%2==1?BlackjackCardPolicy.First:BlackjackCardPolicy.Last):r.OwnPolicy;
            switch(e)
            {
                case BlackjackEffect.Boost:case BlackjackEffect.Boost2:
                    int amount=BoostAmount(actor,r,h);if(amount>0)Add("比較点 +"+amount+" → STAND");break;
                case BlackjackEffect.ForceDealer:case BlackjackEffect.ForceDealerLate:
                    if(forcedDealerMin==0&&count>0&&(e==BlackjackEffect.ForceDealerLate||
                        seats[Dealer].Hand[0].Rank==CardRank.Ace||(int)seats[Dealer].Hand[0].Rank>=10))Add("強制HITを予約してSTAND");break;
                case BlackjackEffect.Peek:
                    if(count>=Math.Max(1,r.Amount))Add("次の札を確認");break;
                case BlackjackEffect.Refresh2:
                    if(count>=2)Add("2枚を引き直す");break;
                case BlackjackEffect.Stand16:
                    if(!(forcedDealerMin>0&&id=="xiaoshanque"))Add("特別STAND");break;
                case BlackjackEffect.Hit17:case BlackjackEffect.SevenHit:
                    if(count>0)Add("追加HIT");break;
                case BlackjackEffect.DealerLook:
                    if(count>0){Add("HIT "+TopText(0,showPrivate));Add("STAND",choice:2);}break;
                case BlackjackEffect.ColorHit:
                    if(count>0)Add("追加HIT"+(showPrivate?(deck.Peek(1)[0].IsRed?"（赤）":"（黒）"):""));break;
                case BlackjackEffect.LookHit:case BlackjackEffect.OrderHit:
                    if(count>=2&&(e!=BlackjackEffect.LookHit||!r.Dealer||h.Cards.Select(c=>c.Suit).Distinct().Count()>=r.Threshold)&&
                        (id!="bibi"||!r.Dealer||h.Cards[0].Rank==h.Cards[1].Rank))
                    {
                        Add(TopText(0,showPrivate)+" をHIT");
                        Add(e==BlackjackEffect.LookHit?"先頭を底へ送りHIT":TopText(1,showPrivate)+" をHIT",choice:1);
                    }break;
                case BlackjackEffect.SafeDraw:
                    if(count>=2)
                    {
                        if(r.TwoChoices){Add(TopText(0,showPrivate)+" をHIT");Add(TopText(1,showPrivate)+" をHIT",choice:1);}
                        else {Add("2枚から自動選択");if(id=="qishiqi")Add("7採用時+1・STAND",choice:2);}
                    }break;
                case BlackjackEffect.InvertCard:
                    foreach(int i in Positions(h,policy).Where(i=>(int)h.Cards[i].Rank>=2&&(int)h.Cards[i].Rank<=9))
                        Add(CardText(h.Cards[i])+" の点を反転",own:i);break;
                case BlackjackEffect.Swap:
                    if(id=="mu"&&seats[actor].Offerings<r.ResourceCost)break;
                    bool two=r.TwoChoices||id=="liuxing"&&r.Dealer&&seats[actor].Stars>=r.ResourceCost&&count>=2;
                    if(count<(two?2:1))break;
                    foreach(int i in Positions(h,policy))
                    {
                        Add(CardText(h.Cards[i])+" ↔ "+TopText(0,showPrivate&&(r.Preview||two)),own:i);
                        if(two)Add(CardText(h.Cards[i])+" ↔ "+TopText(1,showPrivate),own:i,choice:1);
                        else if(id=="huajiao"&&!r.Dealer)Add(CardText(h.Cards[i])+" ↔ 同マーク時+1選択",own:i,choice:2);
                    }break;
                case BlackjackEffect.Veil:case BlackjackEffect.Upswap:
                    if(!r.Dealer&&!DealerRevealed)foreach(int i in Positions(h,policy))
                        Add(CardText(h.Cards[i])+" ↔ "+(e==BlackjackEffect.Veil?"ディーラー伏せ札":CardText(seats[Dealer].Hand[0])),own:i);break;
                case BlackjackEffect.Steal:
                    var targets=Targets(actor).ToArray();
                    foreach(int i in Positions(h,policy))foreach(var t in targets)foreach(int j in Positions(t.hand,r.TargetPolicy))
                    {
                        if(r.Dealer&&ReplaceTotal(h,i,t.hand.Cards[j])>r.Threshold)continue;
                        if(r.Dealer&&id=="putao"&&ReplaceTotal(t.hand,j,h.Cards[i])>t.hand.Total)continue;
                        Add(CardText(h.Cards[i])+" ↔ 席"+(t.seat+1)+" H"+(t.index+1)+" "+CardText(t.hand.Cards[j]),i,t.seat,t.index,j);
                    }
                    if(id=="meimei"&&!r.Dealer&&targets.Length==0&&count>0)
                        foreach(int i in Positions(h,policy))Add(CardText(h.Cards[i])+" ↔ 山札",i);
                    break;
                case BlackjackEffect.Risk:
                    int mult=Math.Max(2,Math.Min(3,r.Amount));
                    if(r.Dealer)
                    {
                        var ts=Targets(actor).Where(t=>seats[t.seat].Hands.Count==1&&t.hand.State==BlackjackHandState.Stand&&CanRisk(t.seat,t.hand,false,mult));
                        if(id=="qiongqi")ts=ts.OrderByDescending(t=>t.hand.Bet).ThenBy(t=>t.seat).Take(1);
                        if(count>0)foreach(var t in ts)Add("席"+(t.seat+1)+" 収支×"+mult+" / HIT"+(r.Preview?" "+TopText(0,showPrivate):""),target:t.seat,th:t.index);
                    }
                    else if(seats[actor].Hands.Count==1&&CanRisk(actor,h,false,mult)&&
                        (id!="hetao"||h.Cards[0].IsRed==h.Cards[1].IsRed))
                    {
                        Add("収支×"+mult+" / "+r.Threshold+"までHIT",choice:0);
                        if(id=="zhanhu")Add("勝利利益×"+mult+" / "+(r.Threshold+1)+"までHIT",choice:1);
                    }break;
                case BlackjackEffect.Press:
                    if(count>0)foreach(var t in Targets(actor).Where(t=>seats[t.seat].Hands.Count==1&&t.hand.Normal&&
                        t.hand.State==BlackjackHandState.Stand&&t.hand.Total>=r.TargetMin&&t.hand.Total<=r.TargetMax))
                        Add("席"+(t.seat+1)+" に強制HIT",target:t.seat,th:t.index);break;
                case BlackjackEffect.Scramble:case BlackjackEffect.Reset:case BlackjackEffect.Chaos:
                    result.AddRange(GroupOptions(actor,r));break;
                case BlackjackEffect.Pact:
                    if(seats[actor].Hands.Count==1&&count>=2&&CanRisk(actor,h,true,Math.Max(2,Math.Min(3,r.Amount))))Add("禁断契約");break;
            }
            return result.ToArray();
        }

        private bool Protect(int actor,int target,BlackjackHand h,bool group=false)
        {
            if(actor==target||h.State==BlackjackHandState.Bust)return false;
            if(EffectIs(target,BlackjackEffect.Shield)||group&&EffectIs(target,BlackjackEffect.Anchor)&&AbilityRule(target).CharacterId=="suanni")
            {Use(target,"相手のカード操作を防いだ");return true;}return false;
        }
        private void MarkChanged(BlackjackHand h)
        {
            h.Modified=true;h.Bonus=0;
            if(h.Total>21)h.State=BlackjackHandState.Bust;
            else if(h.State==BlackjackHandState.Bust||h.State==BlackjackHandState.Natural||h.Total==21)h.State=BlackjackHandState.Stand;
        }
        private void SwapCards(BlackjackHand a,int i,BlackjackHand b,int j)
        {
            var old=a.Cards[i];a.Overrides.Remove(old.Id);b.Overrides.Remove(b.Cards[j].Id);
            a.Cards[i]=b.Cards[j];b.Cards[j]=old;a.Modified=b.Modified=true;
        }
        private CardData SelectTop(int choice,bool remainingToBottom,bool discardOther=false)
        {
            var a=deck.Draw();var b=deck.Draw();var kept=choice==1?b:a;var rest=choice==1?a:b;
            if(discardOther)discard.Add(rest);else if(remainingToBottom)deck.Bottom(rest);else deck.Top(rest);
            return kept;
        }
        private void Replace(BlackjackHand h,int i,CardData card,bool bottom)
        {
            var old=h.Cards[i];h.Overrides.Remove(old.Id);h.Cards[i]=card;h.Modified=true;
            if(bottom)deck.Bottom(old);else discard.Add(old);
        }
        public bool TryAbility(int actor,BlackjackAbilityOption requested)
        {
            var o=AbilityOptions(actor).FirstOrDefault(x=>x.Same(requested));if(o==null)return false;
            ClearActionNotices();var r=AbilityRule(actor);var h=seats[actor].Current;string id=r.CharacterId;var e=r.Effect;
            if(e==BlackjackEffect.Scramble||e==BlackjackEffect.Reset||e==BlackjackEffect.Chaos)
                return TryGroupAbility(actor,r,o);
            Use(actor,"能力発動");
            switch(e)
            {
                case BlackjackEffect.Boost:case BlackjackEffect.Boost2:
                    h.Bonus=BoostAmount(actor,r,h);h.Modified=true;
                    if(id=="huangwu"&&!r.Dealer){seats[actor].Training-=r.ResourceCost;Resource(actor,"修練",0,r.ResourceCost);}
                    FinishHand(actor);break;
                case BlackjackEffect.ForceDealer:case BlackjackEffect.ForceDealerLate:
                    forcedDealerMin=r.Threshold;FinishHand(actor);break;
                case BlackjackEffect.Peek:
                    var seen=deck.Peek(Math.Max(1,r.Amount));privateReports[actor]=string.Join(" / ",seen.Select(CardText));knownNext[actor]=seen[0].Id;break;
                case BlackjackEffect.Refresh2:
                    discard.AddRange(h.Cards);h.Cards.Clear();h.Overrides.Clear();h.Modified=true;h.Cards.Add(deck.Draw());h.Cards.Add(deck.Draw());AfterDraw(actor,false);break;
                case BlackjackEffect.Stand16:
                    if(id=="xiaoshanque"){h.Bonus=Math.Max(0,Math.Min(r.Amount,21-h.Value.Total));h.Modified=true;}
                    if(id=="dafa")earlyGuard=true;FinishHand(actor);break;
                case BlackjackEffect.Hit17:case BlackjackEffect.SevenHit:
                    var drawn=deck.Draw();h.Cards.Add(drawn);
                    bool bonus=h.Value.Total<=21&&(id=="hetao"&&drawn.Rank==CardRank.Two||id=="yingzhao"&&((int)drawn.Rank<=5&&drawn.Rank!=CardRank.Ace)||e==BlackjackEffect.SevenHit&&drawn.Rank==CardRank.Seven);
                    if(bonus){h.Bonus=Math.Min(r.Amount,21-h.Value.Total);h.Modified=true;}
                    AfterDraw(actor,bonus);break;
                case BlackjackEffect.DealerLook:
                    if(o.Choice==2)FinishHand(actor);else{h.Cards.Add(deck.Draw());AfterDraw(actor,false);}break;
                case BlackjackEffect.ColorHit:
                    h.Cards.Add(deck.Draw());AfterDraw(actor,true);break;
                case BlackjackEffect.LookHit:
                    if(o.Choice==1)deck.Bottom(deck.Draw());h.Cards.Add(deck.Draw());AfterDraw(actor,false);break;
                case BlackjackEffect.OrderHit:
                    h.Cards.Add(SelectTop(o.Choice,false));AfterDraw(actor,false);break;
                case BlackjackEffect.SafeDraw:
                    CardData selected;
                    if(r.TwoChoices)
                    {
                        bool bottom=id=="fuzai"||id=="yingzhao";
                        selected=SelectTop(o.Choice,bottom);
                        if(id=="yingzhao")h.WinCost=r.Amount;
                    }
                    else
                    {
                        var pair=deck.Peek(2);int best=Enumerable.Range(0,2).OrderBy(i=>BlackjackValue.Evaluate(h.Cards.Concat(new[]{pair[i]})).Total>21?1:0)
                            .ThenBy(i=>{
                                int t=BlackjackValue.Evaluate(h.Cards.Concat(new[]{pair[i]})).Total;
                                if(id=="qishiqi"&&pair[i].Rank==CardRank.Seven&&t<=21)return -100;
                                return t>21||id=="shaguaizao"?t:-t;
                            }).First();
                        selected=SelectTop(best,false,true);
                    }
                    h.Cards.Add(selected);
                    bool safeBoost=id=="qishiqi"&&o.Choice==2&&selected.Rank==CardRank.Seven&&h.Value.Total>=17&&h.Value.Total<=20;
                    if(safeBoost){h.Bonus=Math.Min(r.Amount,21-h.Value.Total);h.Modified=true;}
                    AfterDraw(actor,safeBoost);break;
                case BlackjackEffect.InvertCard:
                    h.Overrides[h.Cards[o.Own].Id]=Math.Min(10,14-(int)h.Cards[o.Own].Rank);h.Modified=true;AfterDraw(actor,false);break;
                case BlackjackEffect.Swap:
                    bool two=r.TwoChoices||id=="liuxing"&&r.Dealer&&seats[actor].Stars>=r.ResourceCost&&deck.RemainingCount>=2;
                    var before=h.Cards[o.Own];
                    var card=two?SelectTop(o.Choice,true):deck.Draw();
                    Replace(h,o.Own,card,id=="huajiao"&&!r.Dealer);
                    if(id=="liuxing"&&r.Dealer&&two){seats[actor].Stars-=r.ResourceCost;Resource(actor,"星",0,r.ResourceCost);}
                    if(id=="mu"){seats[actor].Offerings-=r.ResourceCost;Resource(actor,"賽銭",0,r.ResourceCost);}
                    if(id=="taotao"&&!r.Dealer)h.WinCost=r.Amount;
                    if(id=="xiangtai"&&r.Dealer&&before.Rank==card.Rank&&!deck.IsEmpty)Replace(h,o.Own,deck.Draw(),false);
                    bool sameBoost=id=="huajiao"&&!r.Dealer&&o.Choice==2&&before.Suit==card.Suit&&h.Value.Total>=17&&h.Value.Total<=20;
                    if(sameBoost)h.Bonus=Math.Min(r.Amount,21-h.Value.Total);
                    AfterDraw(actor,sameBoost||id=="dafa"&&!r.Dealer&&h.Value.Total>=17);break;
                case BlackjackEffect.Veil:case BlackjackEffect.Upswap:
                    if(!Protect(actor,Dealer,seats[Dealer].Current))
                    {SwapCards(h,o.Own,seats[Dealer].Current,e==BlackjackEffect.Veil?1:0);AfterDraw(actor,false);}break;
                case BlackjackEffect.Steal:
                    if(o.Target<0){Replace(h,o.Own,deck.Draw(),false);AfterDraw(actor,false);}
                    else
                    {
                        var other=seats[o.Target].Hands[o.TargetHand];
                        if(!Protect(actor,o.Target,other)){SwapCards(h,o.Own,other,o.Other);MarkChanged(other);AfterDraw(actor,false);}
                    }break;
                case BlackjackEffect.Risk:
                    if(r.Dealer)
                    {seats[o.Target].Hands[o.TargetHand].Multiplier=Math.Max(2,Math.Min(3,r.Amount));h.Cards.Add(deck.Draw());AfterDraw(actor,false);}
                    else
                    {
                        h.Multiplier=Math.Max(2,Math.Min(3,r.Amount));h.WinOnlyMultiplier=o.Choice==1;h.RiskGoal=r.Threshold+o.Choice;
                        if(h.Total>=h.RiskGoal)FinishHand(actor);
                    }break;
                case BlackjackEffect.Press:
                    var pressedHand=seats[o.Target].Hands[o.TargetHand];pressedHand.Cards.Add(deck.Draw());
                    bool stop=true;if(pressedHand.Total>21)TryRecoverBust(o.Target,ref stop);
                    pressedHand.State=pressedHand.Total>21?BlackjackHandState.Bust:BlackjackHandState.Stand;break;
                case BlackjackEffect.Pact:
                    discard.AddRange(h.Cards);h.Cards.Clear();h.Overrides.Clear();h.Modified=true;
                    var pool=deck.Peek(deck.RemainingCount).Where(c=>c.Rank==CardRank.Ace||(int)c.Rank>=11).OrderBy(c=>random.Next()).Take(3).ToArray();
                    foreach(var c in pool)if(deck.Take(c.Id,out var physical))h.Cards.Add(physical);
                    int ace=h.Cards.FindIndex(c=>c.Rank==CardRank.Ace),face=h.Cards.FindIndex(c=>(int)c.Rank>=11);
                    if(ace>=0&&face>=0)
                    {
                        var keepA=h.Cards[ace];var keepB=h.Cards[face];discard.AddRange(h.Cards.Where(c=>c.Id!=keepA.Id&&c.Id!=keepB.Id));
                        h.Cards.Clear();h.Cards.Add(keepA);h.Cards.Add(keepB);h.Multiplier=Math.Max(2,Math.Min(3,r.Amount));h.WinOnlyMultiplier=true;FinishHand(actor);
                    }
                    else{h.State=BlackjackHandState.Failed;AdvancePlayer(actor);}break;
                default:return false;
            }
            return true;
        }

        private void TryRecoverBust(int actor,ref bool forceStand)
        {
            var h=seats[actor].Current;var r=AbilityRule(actor);
            if(RemainingAbility(actor)==0||r==null||h.Cards.Count<r.MinCards||!Within(h.Total,r))return;
            if(r.CharacterId=="jiazhutao"&&!r.Dealer&&!(seats[actor].LastPlayer<0)||r.CharacterId=="taowu"&&r.Dealer&&!(seats[actor].LastDealer<0))return;
            if(r.Effect!=BlackjackEffect.Rescue&&r.Effect!=BlackjackEffect.Retry)return;
            if(r.Effect==BlackjackEffect.Retry&&deck.IsEmpty)return;
            var removed=h.Cards[h.Cards.Count-1];h.Cards.RemoveAt(h.Cards.Count-1);h.Overrides.Remove(removed.Id);discard.Add(removed);h.Modified=true;
            if(r.Effect==BlackjackEffect.Rescue){forceStand=true;Use(actor,"BUSTを回避・末尾札を破棄");}
            else{h.Cards.Add(deck.Draw());Use(actor,"BUST時に1枚引き直し");}
        }

        private IEnumerable<(int seat,BlackjackHand hand)> NormalStanding()=>participants.SelectMany(i=>seats[i].Hands
            .Where(h=>h.Normal&&h.State==BlackjackHandState.Stand&&h.Total<=21).Select(h=>(i,h)));
        private void PrepareSettlementAbilities()
        {
            specialTarget=null;var r=AbilityRule(Dealer);
            if(RemainingAbility(Dealer)==0||r==null||seats[Dealer].Natural)return;
            int dv=seats[Dealer].Current.Total;
            var normal=NormalStanding().ToArray();
            switch(r.Effect)
            {
                case BlackjackEffect.TruthGuard:
                    if(Within(dv,r))specialTarget=normal.Where(x=>x.hand.Total==21).OrderByDescending(x=>x.hand.Bet).ThenBy(x=>x.seat).Select(x=>x.hand).FirstOrDefault();break;
                case BlackjackEffect.SingleBoost:
                    if(Within(dv,r))specialTarget=normal.OrderBy(x=>x.hand.Bet).ThenBy(x=>x.seat).Select(x=>x.hand).FirstOrDefault();break;
                case BlackjackEffect.TieWin:
                    if(Within(dv,r))specialTarget=normal.Where(x=>x.hand.Total==dv).OrderBy(x=>x.hand.Bet).ThenBy(x=>x.seat).Select(x=>x.hand).FirstOrDefault();break;
                case BlackjackEffect.Shield:
                    if(r.CharacterId=="hundun"&&dv>21)specialTarget=normal.OrderBy(x=>x.hand.Bet).ThenBy(x=>x.seat).Select(x=>x.hand).FirstOrDefault();break;
                case BlackjackEffect.SmallGuard:
                    if(dv==17)specialTarget=normal.Where(x=>x.hand.Total==18).Select(x=>x.hand).FirstOrDefault();break;
            }
        }

        /// <summary>能力で変えるのは各ハンドの純収支。資金予約を超える効果は使わない。</summary>
        private int ApplySettlementAbility(int actor,BlackjackHand h,int delta)
        {
            if(h.State==BlackjackHandState.Surrender||h.State==BlackjackHandState.Failed)return delta;
            var p=AbilityRule(actor);var d=AbilityRule(Dealer);int v=h.Total,dv=seats[Dealer].Current.Total;
            bool dn=seats[Dealer].Natural,normal=!h.Natural&&!dn&&v<=21&&dv<=21;
            if(RemainingAbility(actor)>0&&delta<0&&p!=null)
            {
                int adjust=delta;
                if(dn&&!h.Natural&&h.Value.Total<=21)
                {
                    if(p.Effect==BlackjackEffect.BjGuard)adjust=-h.Bet/2;
                    else if(p.Effect==BlackjackEffect.BjParry&&h.Cards.Count==2&&Within(v,p)||
                        p.Effect==BlackjackEffect.QilinParry&&h.Cards.Count==2&&Within(v,p)&&h.Cards[0].Suit==h.Cards[1].Suit)adjust=0;
                }
                else if(normal&&dv-v==1)
                {
                    if(p.Effect==BlackjackEffect.Push||p.Effect==BlackjackEffect.Shield||p.Effect==BlackjackEffect.BjParry&&v==20&&dv==21)adjust=0;
                    else if(p.Effect==BlackjackEffect.BjGuard)adjust=-h.Bet/2;
                }
                if(normal&&delta<0&&h.State==BlackjackHandState.Stand&&dv>v&&Within(v,p))
                {
                    if(p.Effect==BlackjackEffect.Anchor)adjust=Math.Min(0,delta+(p.CharacterId=="xielanlan"&&dv-v==1?p.SecondaryAmount:p.Amount));
                    else if(p.Effect==BlackjackEffect.LossGuard&&h.Normal&&dv-v<=p.Threshold)adjust=Math.Min(0,delta+p.Amount);
                }
                if(h.Normal&&v>21&&Within(v,p)&&p.Effect==BlackjackEffect.BustGuard)adjust=Math.Min(0,delta+p.Amount);
                if(adjust!=delta){delta=adjust;Use(actor,"敗北の収支を軽減");}
            }
            if(RemainingAbility(Dealer)>0&&d!=null)
            {
                int adjust=delta;
                if(h==specialTarget)
                {
                    if(d.Effect==BlackjackEffect.TruthGuard)adjust=dv==20?0:h.Bet/2;
                    else if(d.Effect==BlackjackEffect.SingleBoost){int n=Math.Min(21,dv+d.Amount);adjust=v>n?h.Bet:v<n?-h.Bet:0;}
                    else if(d.Effect==BlackjackEffect.TieWin)adjust=-h.Bet;
                    else if(d.Effect==BlackjackEffect.Shield)adjust=Math.Max(0,delta-d.Amount);
                    else if(d.Effect==BlackjackEffect.SmallGuard&&delta>0)adjust=0;
                }
                if(delta>0&&normal)
                {
                    if(v-dv==1&&(d.Effect==BlackjackEffect.Push||d.Effect==BlackjackEffect.Shield&&d.CharacterId!="hundun"))adjust=0;
                    if(d.Effect==BlackjackEffect.Judge&&Within(dv,d)&&v-dv==d.Threshold)adjust=0;
                    if(h.Normal&&seats[Dealer].State==BlackjackHandState.Stand&&Within(dv,d))
                    {
                        if(d.Effect==BlackjackEffect.LossGuard&&v-dv<=d.Threshold)adjust=Math.Max(0,delta-d.Amount);
                        if(d.Effect==BlackjackEffect.WideGuard&&v-dv>=d.Threshold)adjust=Math.Max(0,delta-d.Amount);
                        if(d.Effect==BlackjackEffect.SmallGuard&&specialTarget==null)adjust=Math.Max(0,delta-d.Amount);
                    }
                }
                if(d.Effect==BlackjackEffect.RoyalPay&&h.Natural&&Within(dv,d)&&delta>h.Bet)adjust=h.Bet;
                if(adjust!=delta){delta=adjust;Use(Dealer,"ディーラーの収支を修正");}
            }
            if(earlyGuard&&delta>0&&normal){earlyGuard=false;delta=Math.Max(0,delta-1);}
            return delta;
        }
        private void ResolveResources()
        {
            if(!abilities)return;
            foreach(int i in participants)
            {
                var r=AbilityRule(i);if(r==null||!r.Implemented)continue;
                if(r.CharacterId=="huangwu"&&seats[i].Hands.Any(h=>h.Normal&&!h.Modified&&h.State==BlackjackHandState.Stand&&Within(h.Value.Total,r)))
                {int before=seats[i].Training;seats[i].Training=Math.Min(r.ResourceMax,before+1);Resource(i,"修練",seats[i].Training-before,0);}
                if(r.CharacterId=="mu"&&seats[i].LastPlayer<0)
                {int before=seats[i].Offerings;seats[i].Offerings=Math.Min(r.ResourceMax,before+1);Resource(i,"賽銭",seats[i].Offerings-before,0);}
            }
            var d=AbilityRule(Dealer);
            if(d!=null&&d.CharacterId=="liuxing"&&roundUses[Dealer]==0&&!seats[Dealer].Natural&&seats[Dealer].State==BlackjackHandState.Stand)
            {int before=seats[Dealer].Stars;seats[Dealer].Stars=Math.Min(d.ResourceMax,before+1);Resource(Dealer,"星",seats[Dealer].Stars-before,0);}
        }

        /// <summary>CPUは能力の合法候補を利用。能力で公開できない山札・伏せ札の内容は判断に使わない。</summary>
        private bool TryCpuAbility(int actor)
        {
            var options=AbilityOptions(actor);if(options.Length==0)return false;
            var r=AbilityRule(actor);var h=seats[actor].Current;
            if(r.Effect==BlackjackEffect.Scramble||r.Effect==BlackjackEffect.Reset||r.Effect==BlackjackEffect.Chaos)
                return TryCpuGroup(actor,r,options);
            if(r.Effect==BlackjackEffect.Steal)
            {
                var chosen=options.Where(o=>o.Target>=0&&ReplaceTotal(h,o.Own,seats[o.Target].Hands[o.TargetHand].Cards[o.Other])<=21&&
                    ReplaceTotal(h,o.Own,seats[o.Target].Hands[o.TargetHand].Cards[o.Other])>h.Total)
                    .OrderByDescending(o=>ReplaceTotal(h,o.Own,seats[o.Target].Hands[o.TargetHand].Cards[o.Other])).FirstOrDefault();
                return chosen!=null?TryAbility(actor,chosen):options[0].Target<0&&TryAbility(actor,options[0]);
            }
            if(r.Effect==BlackjackEffect.Upswap)
            {
                var chosen=options.Where(o=>ReplaceTotal(h,o.Own,seats[Dealer].Hand[0])<=21&&ReplaceTotal(h,o.Own,seats[Dealer].Hand[0])>h.Total)
                    .OrderByDescending(o=>ReplaceTotal(h,o.Own,seats[Dealer].Hand[0])).FirstOrDefault();
                return chosen!=null&&TryAbility(actor,chosen);
            }
            if(r.Effect==BlackjackEffect.InvertCard)
            {
                var chosen=options.FirstOrDefault(o=>{var c=h.Cards[o.Own];int t=h.Total-(int)c.Rank+Math.Min(10,14-(int)c.Rank);return t<=21&&t>h.Total;});
                return chosen!=null&&TryAbility(actor,chosen);
            }
            if(r.Effect==BlackjackEffect.Risk&&r.Dealer)
            {
                var target=options.Where(o=>o.Target>=0&&seats[o.Target].Hands[o.TargetHand].Total>=h.Total)
                    .OrderByDescending(o=>seats[o.Target].Hands[o.TargetHand].Bet).FirstOrDefault();
                if(target==null)return false;
                if(r.Preview&&BlackjackValue.Evaluate(h.Cards.Concat(deck.Peek(1)),h.Overrides).Total>21)return false;
                return TryAbility(actor,target);
            }
            if(r.Effect==BlackjackEffect.Hit17||r.Effect==BlackjackEffect.ColorHit)
            {
                // 公開中の相手ハンドに負けている場合だけ、追加HITを検討する。
                if(!r.Dealer||h.Total>=19||!Targets(actor).Any(t=>t.hand.Total>h.Total))return false;
                return TryAbility(actor,options[0]);
            }
            if(r.Effect==BlackjackEffect.Swap||r.Effect==BlackjackEffect.Veil)
            {
                if(h.Total>16)return false;
                return TryAbility(actor,options.OrderBy(o=>Math.Min(10,(int)h.Cards[o.Own].Rank)).First());
            }
            if(r.Effect==BlackjackEffect.LookHit||r.Effect==BlackjackEffect.OrderHit)
            {
                var first=deck.Peek(1)[0];int after=BlackjackValue.Evaluate(h.Cards.Concat(new[]{first})).Total;
                return TryAbility(actor,after>21&&options.Length>1?options[1]:options[0]);
            }
            if(r.Effect==BlackjackEffect.DealerLook)
            {
                var first=deck.Peek(1)[0];int after=BlackjackValue.Evaluate(h.Cards.Concat(new[]{first})).Total;
                return TryAbility(actor,after<=21?options[0]:options[1]);
            }
            if(r.Effect==BlackjackEffect.SafeDraw&&r.TwoChoices)
            {
                var pair=deck.Peek(2);
                return TryAbility(actor,options.OrderBy(o=>BlackjackValue.Evaluate(h.Cards.Concat(new[]{pair[o.Choice]})).Total>21?1:0)
                    .ThenByDescending(o=>BlackjackValue.Evaluate(h.Cards.Concat(new[]{pair[o.Choice]})).Total).First());
            }
            if(r.Effect==BlackjackEffect.Pact&&h.Total>16)return false;
            return TryAbility(actor,options[0]);
        }
    }
}
