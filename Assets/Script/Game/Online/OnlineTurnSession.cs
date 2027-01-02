using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Abilities;
using Framework.Network.Integrations.Mirror;
using Game.Cards;
using Game.Daifugo;
using Game.Seven;
using Game.Blackjack;
using Game.SevenBridge;
using Game.Snack;

namespace Game.Online
{
    /// <summary>ホスト専用の対戦アダプター。既存ルールを実行し、受信者ごとの表示に変換する。</summary>
    public sealed class OnlineTurnSession : IOnlineTurnSession
    {
        private readonly LobbyGameKind game;
        private readonly LobbyMatchSeat[] seats;
        private readonly int[][] selected;
        private readonly string[] privateReports;
        private readonly List<OnlinePokerNotice> notices=new List<OnlinePokerNotice>();
        private readonly DaifugoMatch daifugo;
        private readonly SevenMatch seven;
        private readonly BlackjackMatch blackjack;
        private readonly SevenBridgeMatch bridge;
        private readonly SnackMatch snack;
        private int step=1,version=1,serial;
        private bool snackCompleted;
        private OnlineTurnSession(LobbyGameKind game,LobbyMatchSeat[] seats,object match)
        {
            if(seats.Length!=LobbyRoomPolicy.SeatCount(game))throw new ArgumentException("席数");
            this.game=game;this.seats=seats.ToArray();
            selected=seats.Select(_=>Array.Empty<int>()).ToArray();privateReports=new string[seats.Length];
            daifugo=match as DaifugoMatch;seven=match as SevenMatch;blackjack=match as BlackjackMatch;
            bridge=match as SevenBridgeMatch;snack=match as SnackMatch;
            CaptureNotices();
        }
        public static OnlineTurnSession Create(LobbyGameKind game,LobbyMatchSeat[] seats,object match)=>new OnlineTurnSession(game,seats,match);
        public static string[] Characters(LobbyMatchSeat[] seats)=>seats.Select(s=>s.Appearance.CharacterId).ToArray();
        private static int[] Ids(IEnumerable<CardData> cards)=>cards.Select(c=>c.Id).ToArray();
        private bool Valid(int i)=>i>=0&&i<seats.Length;
        private bool Cpu(int i)=>Valid(i)&&seats[i].Cpu;
        private int Round=>daifugo?.Round??seven?.Round??blackjack?.Round??bridge?.Round??snack.Round;
        private int MaxRounds=>daifugo?.MaxRounds??seven?.MaxRounds??blackjack?.MaxRounds??bridge?.MaxRounds??snack.Rounds;
        private int Turn=>daifugo?.Turn??seven?.Turn??blackjack?.Turn??bridge?.Turn??-1;
        private bool Result=>daifugo?.Phase==DaifugoPhase.RoundResult||seven?.Phase==SevenPhase.RoundResult||
            blackjack?.Phase==BlackjackPhase.RoundResult||bridge?.Phase==BridgePhase.RoundResult||snack!=null&&snack.Revealed&&!snackCompleted;
        private bool Finished=>daifugo?.Phase==DaifugoPhase.Finished||seven?.Phase==SevenPhase.Finished||
            blackjack?.Phase==BlackjackPhase.Finished||bridge?.Phase==BridgePhase.Finished||snackCompleted;
        private bool Acting(int i)=>Valid(i)&&!Result&&!Finished&&(snack!=null?!snack.Selected(i):
            i==Turn&&(blackjack==null||blackjack.Phase!=BlackjackPhase.Dealing));
        private int[] Hand(int i)=>daifugo!=null?Ids(daifugo.Seats[i].CopyHand()):seven!=null?Ids(seven.Seats[i].CopyHand()):
            blackjack!=null?Ids(blackjack.Seats[i].Hand.Take(i==blackjack.Dealer&&!blackjack.DealerRevealed?1:int.MaxValue)):
            bridge!=null?Ids(bridge.Seats[i].Hand):snack.Hand(i);
        private sealed class Option
        {
            public string Label;
            public Func<bool> Apply;
        }
        /// <summary>操作候補は現在の本人手札と確定局面から生成する。クライアントは番号のみ返す。</summary>
        private List<Option> Options(int i)
        {
            var list=new List<Option>();
            if(!Acting(i))return list;
            var ids=selected[i];int one=ids.Length==1?ids[0]:-1;
            void Add(string label,Func<bool> apply)=>list.Add(new Option{Label=label,Apply=apply});
            if(daifugo!=null)
            {
                var m=daifugo;
                if(m.Phase==DaifugoPhase.Exchanging){if(m.CanExchange(i,ids))Add("カード交換",()=>m.ExchangeCards(i,ids));}
                else if(m.Phase==DaifugoPhase.Choosing){if(m.CanChoose(i,ids))Add(m.ExtraAction==DaifugoExtraAction.Give?"7渡し：確定":"10捨て：確定",()=>m.ChooseExtra(i,ids));}
                else if(m.Phase==DaifugoPhase.Reaction){if(ids.Length>0&&m.CanReact(i,ids))Add("反応：確定",()=>m.React(i,ids));Add("見送る",()=>m.React(i,Array.Empty<int>()));}
                else
                {
                    if(m.CanPlay(i,ids))Add("出す",()=>m.Play(i,ids));
                    if(m.CanPass(i))Add("パス",()=>m.Pass(i));
                    foreach(var o in m.GetAbilityOptions(i,ids))Add("能力 / "+o.Label+(o.Target>=0&&o.Target<seats.Length&&(o.Label.Contains("相手")||o.Label.Contains("指定相手"))?" / "+seats[o.Target].Name:""),()=>m.TryAbility(i,ids,o.Command,o.Target));
                }
            }
            else if(seven!=null)
            {
                var m=seven;
                if(one==52)foreach(int target in m.JokerTargets())Add("JOKER → "+DaifugoMatch.CardLabel(CardData.FromId(target)),()=>m.Play(i,one,target));
                else if(one>=0&&m.CanPlay(i,one))Add("並べる",()=>m.Play(i,one));
                if(m.CanPass(i))Add("パス",()=>m.Pass(i));
                foreach(var o in m.AbilityOptions(i))Add("能力 / "+o.Label,()=>m.TryAbility(i,o));
            }
            else if(blackjack!=null)
            {
                var m=blackjack;
                if(m.Phase==BlackjackPhase.Betting)foreach(int bet in m.LegalBets())Add("賭け "+bet+"点",()=>m.Bet(i,bet));
                else if(m.Phase==BlackjackPhase.Insurance)
                {
                    Add("保険なし",()=>m.Insure(i,0));int max=m.MaxInsurance(i);
                    for(int a=1;a<=max;a++){int amount=a;Add("保険 "+amount+"点",()=>m.Insure(i,amount));}
                }
                else
                {
                    if(m.CanHit(i))Add("HIT",()=>m.Hit(i));
                    if(m.CanStand(i))Add("STAND",()=>m.Stand(i));
                    int max=m.MaxDouble(i);for(int a=1;a<=max;a++){int amount=a;Add("DOUBLE +"+amount,()=>m.Double(i,amount));}
                    if(m.CanSplit(i))Add("SPLIT",()=>m.Split(i));
                    if(m.CanSurrender(i))Add("SURRENDER",()=>m.Surrender(i));
                    foreach(var o in m.AbilityOptions(i,true))Add("能力 / "+o.Label,()=>m.TryAbility(i,o));
                }
            }
            else if(bridge!=null)
            {
                var m=bridge;
                if(m.Phase==BridgePhase.Draw)Add("ドロー",()=>m.Draw(i));
                if(m.CanMeld(i,ids))Add("公開",()=>m.Meld(i,ids));
                if(one>=0)
                {
                    if(m.CanDrop(i,one))Add("捨てる",()=>m.Drop(i,one));
                    for(int j=0;j<seats.Length;j++)for(int k=0;k<m.Seats[j].Melds.Count;k++)
                    {int owner=j,index=k;if(m.CanAttach(i,one,owner,index))Add("付け札 / "+seats[owner].Name+" "+(index+1),()=>m.Attach(i,one,owner,index));}
                }
                foreach(var o in m.AbilityOptions(i,ids,true))Add("能力 / "+o.Label,()=>m.ActivateAbility(i,ids,o.Choice));
                foreach(var o in m.BondOptions(i,ids,true))Add("連携 / "+o.Label,()=>m.ActivateBond(i,ids,o.Choice));
            }
            else if(snack!=null)
            {
                if(one>=0&&snack.LegalCards(i).Contains(one))Add("札を確定",()=>snack.Choose(i,one));
                foreach(int target in snack.AbilityOptions(i,one))
                    Add("能力 / "+(target>=0?seats[target].Name:"発動"),()=>snack.ActivateAbility(i,one,target));
            }
            return list;
        }
        /// <summary>席のルール状態は変更せず、未確定の本人選択だけを解除する。</summary>
        public bool TryTakeOver(int seat)
        {
            if(seat<=0||!Valid(seat)||Cpu(seat))return false;
            seats[seat].Cpu=true;seats[seat].Substituted=true;seats[seat].Id=-1-seat;
            selected[seat]=Array.Empty<int>();privateReports[seat]=null;
            // 他の人の同時選択を保持し、通常のCPU進行へ引き継ぐ。
            version++;return true;
        }
        public bool TryAct(int seat,int requestedStep,OnlinePokerAction action,int amount,int[] cards)
        {
            if(!Valid(seat)||seats[seat].Cpu||requestedStep!=step)return false;
            if(action==OnlinePokerAction.Advance)
            {
                if(seat!=0||!Result||amount!=0||(cards!=null&&cards.Length!=0))return false;
                int old=Round;
                bool ok=daifugo?.Advance()??seven?.Advance()??blackjack?.Advance()??bridge?.Advance()??AdvanceSnack();
                if(ok){if(Round!=old)Array.Clear(privateReports,0,privateReports.Length);Changed();}
                return ok;
            }
            if(!Acting(seat))return false;
            if(action==OnlinePokerAction.Select)
            {
                if(amount!=0)return false;
                var ids=cards??Array.Empty<int>();
                if(ids.Length!=ids.Distinct().Count()||ids.Any(id=>!Hand(seat).Contains(id)))return false;
                if((seven!=null||snack!=null)&&ids.Length>1)return false;
                if(snack!=null&&ids.Any(id=>!snack.LegalCards(seat).Contains(id)))return false;
                selected[seat]=ids.ToArray();version++;return true;
            }
            if(action!=OnlinePokerAction.GameAction||(cards!=null&&cards.Length!=0))return false;
            var options=Options(seat);
            if(amount<0||amount>=options.Count||!options[amount].Apply())return false;
            Changed();return true;
        }
        private bool AdvanceSnack(){if(snack.Finished){snackCompleted=true;return true;}return snack.Advance();}
        /// <summary>CPUは通常ゲームの判断を利用し、人間の手番には操作しない。</summary>
        public bool StepCpu()
        {
            if(Result||Finished)return false;
            int i=Turn;bool ok=false;
            if(snack!=null)
            {
                i=Enumerable.Range(0,seats.Length).Where(j=>Cpu(j)&&!snack.Selected(j)).DefaultIfEmpty(-1).First();
                if(i>=0)ok=snack.CpuChoose(i);
            }
            else if(blackjack!=null&&blackjack.Phase==BlackjackPhase.Dealing)ok=blackjack.DealNext(out _);
            else if(!Cpu(i))return false;
            else if(daifugo!=null)
            {
                var m=daifugo;
                if(m.Phase==DaifugoPhase.Exchanging)ok=m.ExchangeCards(i,m.ChooseExchange(i));
                else if(m.Phase==DaifugoPhase.Choosing)ok=m.ChooseExtra(i,DaifugoCpu.ChooseExtra(m,i));
                else if(m.Phase==DaifugoPhase.Reaction)ok=m.React(i,DaifugoCpu.ChooseReaction(m,i));
                else if(DaifugoCpu.TryChooseAbility(m,i,out var ids,out var o))ok=m.TryAbility(i,ids,o.Command,o.Target);
                else {var move=DaifugoCpu.Choose(m,i);ok=move.Length>0?m.Play(i,move):m.Pass(i);}
            }
            else if(seven!=null)
            {
                var o=seven.ChooseCpuAbility(i);
                if(o!=null)ok=seven.TryAbility(i,o);
                else {int card=SevenCpu.Choose(seven,i,out int target);ok=card>=0?seven.Play(i,card,target):seven.Pass(i);}
            }
            else if(blackjack!=null)ok=blackjack.StepCpu();
            else if(bridge!=null)ok=bridge.StepCpu();
            if(ok)Changed();return ok;
        }
        private void Changed()
        {
            step++;version++;
            // 同時選択のゲームでは別参加者の有効な選択を保持する。
            for(int i=0;i<selected.Length;i++)
                selected[i]=snack!=null&&Acting(i)?selected[i].Where(id=>snack.LegalCards(i).Contains(id)).ToArray():Array.Empty<int>();
            CaptureNotices();
        }
        private void AddNotice(int actor,int partner,string id,string title,string detail,int kind,string usage="")
        {
            notices.Add(new OnlinePokerNotice{Serial=++serial,Round=Round,Actor=actor,Partner=partner,Id=id,Name=title,Detail=kind==0?"能力発動":detail,Kind=id!=null&&id.StartsWith("presentation:")?3:kind,Usage=usage});
            if(notices.Count>64)notices.RemoveAt(0);
        }
        private void AddNotice(AbilityActivation n)=>AddNotice(n.ActorSeat,n.PartnerSeat,n.AbilityId,n.DisplayName,n.Detail,(int)n.Kind,n.Usage?.Describe()??"");
        private void CaptureNotices()
        {
            if(daifugo!=null)
            {
                while(daifugo.Activations.TryTake(out var n))AddNotice(n);
                while(daifugo.RuleActivations.TryTake(out var rule))AddNotice(rule.ActorSeat,-1,rule.AbilityId,rule.DisplayName,rule.Detail,3);
                while(daifugo.FinishActivations.TryTake(out var finish))AddNotice(finish.ActorSeat,-1,finish.AbilityId,finish.DisplayName,finish.Detail,3);
                for(int i=0;i<seats.Length;i++){var report=daifugo.TakePrivateReport(i);if(!string.IsNullOrEmpty(report))privateReports[i]=report;}
            }
            if(seven!=null)foreach(var n in seven.Notices)AddNotice(n.Seat,n.Partner,n.Id,n.Title,n.Detail,n.Recovery?2:n.Progress?1:0);
            if(blackjack!=null)foreach(var n in blackjack.Notices)AddNotice(n.Seat,-1,"blackjack",n.Title,n.Detail,n.Resource?1:0);
            if(bridge!=null)while(bridge.TryTakeAbility(out var b))AddNotice(b);
            if(snack!=null)while(snack.TryTakeAbility(out var s))AddNotice(s);
        }
        private static string Describe(string name,string description,IEnumerable<string> bonds)
        {
            var lines=bonds.ToArray();
            return (string.IsNullOrEmpty(name)?"固有能力なし":name+"\n"+description)+(lines.Length==0?"":"\n\n【連携能力】\n"+string.Join("\n",lines));
        }
        /// <summary>他席の手札・伏せ札・山札・非公開能力情報は絶対に送信しない。</summary>
        public OnlinePokerSnapshot Snapshot(int viewer)
        {
            if(!Valid(viewer))throw new ArgumentOutOfRangeException(nameof(viewer));
            var s=new OnlinePokerSnapshot{Game=game,Step=step,Version=version,Round=Round,MaxRounds=MaxRounds,Viewer=viewer,Turn=Turn,Dealer=-1,
                Phase=Finished?OnlinePokerPhase.Finished:Result?OnlinePokerPhase.Result:OnlinePokerPhase.Bet,CanAct=Acting(viewer)&&!Cpu(viewer),
                LegalSelection=snack!=null&&Acting(viewer)&&!Cpu(viewer)?snack.LegalCards(viewer):Array.Empty<int>(),
                Selection=selected[viewer].ToArray(),Options=Cpu(viewer)?Array.Empty<string>():Options(viewer).Select(o=>o.Label).ToArray(),Notices=notices.ToArray(),
                Seats=new OnlinePokerSeatState[seats.Length],Board=Array.Empty<int>(),Field=Array.Empty<int>(),Groups=Array.Empty<OnlineTableGroup>()};
            for(int i=0;i<seats.Length;i++)
            {
                var x=new OnlinePokerSeatState{Active=true,Cards=i==viewer?Hand(i):Array.Empty<int>(),CardCount=Hand(i).Length};
                if(daifugo!=null)
                {
                    var a=daifugo.Seats[i];x.Points=a.Points;x.Delta=a.RoundPoints;x.Active=a.Rank==0;x.Won=a.Rank==1;
                    x.HandName=a.Rank>0?DaifugoMatch.RankName(a.Rank):daifugo.HasPassed(i)?"パス":DaifugoMatch.RankName(a.PreviousRank);
                    var rule=daifugo.AbilityRule(i);x.AbilityDescription=Describe(rule?.DisplayName,rule?.Description,daifugo.BondStatus(i).Select(b=>b.DisplayName+" / "+b.Description));
                    x.AbilityStatus=daifugo.AbilityStatus(i);if(i!=viewer)x.AbilityStatus=System.Text.RegularExpressions.Regex.Replace(x.AbilityStatus,@"予約 [^/]+","予約あり ");x.Blackened=daifugo.IsDarkened(i);
                }
                else if(seven!=null)
                {
                    var a=seven.Seats[i];x.Points=a.Points;x.Delta=a.RoundPoints;x.Active=!a.Eliminated&&!a.Cleared;x.Won=a.Rank==1;
                    x.HandName=a.Eliminated?"脱落":a.Cleared?a.Rank+"位":"パス "+a.Passes+"/"+seven.PassLimit;
                    var rule=seven.AbilityRule(i);x.AbilityDescription=Describe(rule?.DisplayName,rule?.Description,seven.BondStatuses(i).Select(b=>b.Rule.DisplayName+" / "+b.Rule.Description));
                    x.AbilityStatus=seven.AbilityStatus(i);x.Blackened=seven.Blackened(i);
                }
                else if(blackjack!=null)
                {
                    var a=blackjack.Seats[i];bool hidden=i==blackjack.Dealer&&!blackjack.DealerRevealed;
                    x.Points=a.Points;x.Delta=a.Delta;x.Won=a.Outcome==BlackjackOutcome.Win||a.Delta>0;
                    x.Cards=hidden?Ids(a.Hand.Take(1)):Ids(a.Hand);x.CardCount=a.Hand.Count;
                    x.HandName=(i==blackjack.Dealer?"ディーラー / ":"")+(hidden?"伏せ札あり":a.Current.Total+"点 "+(a.Natural?"BLACK JACK":a.State.ToString().ToUpperInvariant()))+" / 賭け "+a.Bet;
                    var rule=blackjack.AbilityRule(i);x.AbilityDescription=Describe(rule?.DisplayName,rule?.Description,Array.Empty<string>());x.AbilityStatus=blackjack.AbilityStatus(i);
                }
                else if(bridge!=null)
                {
                    var a=bridge.Seats[i];x.Points=a.Points;x.Won=bridge.Winner==i;x.HandName="公開 "+a.Melds.Count+"組";var rule=bridge.Rule(i);x.AbilityDescription=Describe(rule?.Name,rule?.Description,bridge.Bonds(i).Select(b=>b.Rule.Name+" / "+b.Rule.Description));x.AbilityStatus=bridge.AbilityStatus(i);x.Blackened=bridge.IsBlackened(i);
                }
                else
                {
                    x.Points=snack.Points(i);x.Submitted=snack.Selected(i);x.Won=snack.Winner==i;x.HandName=snack.Revealed?(snack.Collision(i)&&!snack.IsEligible(i)?"取り合い":"距離 "+snack.JudgedDistance(i)):x.Submitted?"選択済み":"選択中";
                    if(snack.Revealed&&i!=viewer)x.Cards=new[]{snack.RevealedCard(i)};
                    var rule=snack.Rule(i);x.AbilityDescription=Describe(rule?.Name,rule?.Description,snack.Bonds(i).Select(b=>b.Rule.Name+" / "+b.Rule.Description));x.AbilityStatus=snack.AbilityStatus(i);x.Blackened=snack.IsBlackened(i);
                }
                s.Seats[i]=x;
            }
            if(daifugo!=null){s.Field=Ids(daifugo.Field);s.ReverseNumbers=daifugo.RevolutionActive;s.ReverseRoles=daifugo.BackActive;s.PrivateInfo=privateReports[viewer];s.TableMessage=daifugo.Phase==DaifugoPhase.Exchanging?"階級交換 "+daifugo.ExchangeCount+"枚":daifugo.Phase==DaifugoPhase.Choosing?daifugo.ExtraAction+" "+daifugo.ExtraCount+"枚":"場札 / "+(daifugo.Reversed?"革命・反転中":"通常");}
            if(seven!=null){s.Board=seven.Board.ToArray();s.PrivateInfo=seven.PrivateReport(viewer);s.TableMessage="配置 "+seven.PlacedCount+"/52 / トンネル "+(seven.Tunnel?"ON":"OFF");}
            if(blackjack!=null){s.Dealer=blackjack.Dealer;s.Stock=blackjack.RemainingCards;s.PrivateInfo=blackjack.PrivateReport(viewer);s.TableMessage=blackjack.Phase.ToString();s.Groups=Enumerable.Range(0,seats.Length).SelectMany(i=>blackjack.Seats[i].Hands.Select((h,j)=>new OnlineTableGroup{Seat=i,Label="H"+(j+1)+(i==blackjack.Dealer&&!blackjack.DealerRevealed?"":" / "+h.Total+"点 "+(h.Natural?"BLACK JACK":h.State.ToString().ToUpperInvariant())),Cards=i==blackjack.Dealer&&!blackjack.DealerRevealed?Ids(h.Hand.Take(1)).Concat(Enumerable.Repeat(-1,Math.Max(0,h.Hand.Count-1))).ToArray():Ids(h.Hand)})).ToArray();}
            if(bridge!=null){s.Stock=bridge.StockCount;s.Field=Ids(bridge.Discard.Skip(Math.Max(0,bridge.Discard.Count-1)));s.PrivateInfo=bridge.PrivateIntel(viewer);s.TableMessage=bridge.Phase+" / 山札 "+bridge.StockCount;s.Groups=Enumerable.Range(0,seats.Length).SelectMany(i=>bridge.Seats[i].Melds.Select((m,j)=>new OnlineTableGroup{Seat=i,Label=bridge.OnlineCanRevealMeld(i,j,viewer)?(m.Kind==BridgeMeldKind.Seven?"7単独":m.Kind==BridgeMeldKind.Set?"同数字":m.Kind==BridgeMeldKind.Chaos?"特殊組":"連番"):"非公開組",Cards=bridge.OnlineCanRevealMeld(i,j,viewer)?Ids(m.Cards):Enumerable.Repeat(-1,m.Cards.Count).ToArray()})).ToArray();}
            if(snack!=null){s.Field=new[]{snack.Target};s.Pot=snack.Pot;s.PrivateInfo=snack.PrivateIntel(viewer);s.TableMessage="目標 / 配当 "+snack.Pot+"点";if(snack.Revealed){s.Groups=Enumerable.Range(0,seats.Length).Select(i=>new OnlineTableGroup{Seat=i,Label=seats[i].Name,Cards=new[]{snack.RevealedCard(i)}}).ToArray();s.ReverseNumbers=Enumerable.Range(0,seats.Length).Any(snack.Collision);}}
            return s;
        }
    }
}
