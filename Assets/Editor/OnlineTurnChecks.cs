using System;
using System.Linq;
using Framework.Network.Integrations.Mirror;
using Game.Online;
using Game.Daifugo;
using Game.Seven;
using Game.Blackjack;
using Game.SevenBridge;
using Game.Snack;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>通信接続・ES3・シーン生成なしのホスト側ルール接続確認。</summary>
    public static class OnlineTurnChecks
    {
        [MenuItem("Tools/Card Games/Online/8. Test All Turn Games (No Save)")]
        public static void Run()=>RunSuite(false);

        /// <summary>既存の全ゲームテストを、ゲスト席のCPU代打付きでも実行する。</summary>
        public static void RunTakeoverTests()=>RunSuite(true);

        private static void RunSuite(bool takeover)
        {
            foreach(var game in new[]{LobbyGameKind.Daifugo,LobbyGameKind.Seven,LobbyGameKind.Blackjack,LobbyGameKind.SevenBridge,LobbyGameKind.Snack})
            {
                var rules=LobbyPokerRules.For(game);
                Require(rules.ValidFor(game),game+" default rules");
                int count=LobbyRoomPolicy.SeatCount(game);
                var seats=Enumerable.Range(0,count).Select(i=>new LobbyMatchSeat{Id=i,Name="Seat "+i,Cpu=true,
                    Appearance=new LobbyAppearance{CharacterId=new[]{"tianlu","bixie","sibuxiang","lizhi","liuxing"}[i]}}).ToArray();
                for(int seed=0;seed<4;seed++)
                {
                    // 通常ルールと能力ありを両方確認。全CPUで1局の終結まで進める。
                    bool skills=seed%2!=0;
                    var ids=OnlineTurnSession.Characters(seats);
                    object model;
                    switch(game)
                    {
                        case LobbyGameKind.Daifugo:
                            model=new DaifugoMatch(new DaifugoRules{Rounds=2,Joker=true,Run=true,EightCut=true,Revolution=true,SpadeThree=true,
                                ElevenBack=true,SevenGive=true,TenDiscard=true,SuitLock=true,RankLock=true,Abilities=skills,Bonds=skills},
                                new System.Random(seed),ids.Select(id=>DaifugoAbilityRule.Defaults().FirstOrDefault(r=>r.CharacterId==id)).ToArray(),characterIds:ids);break;
                        case LobbyGameKind.Seven:
                            model=new SevenMatch(new SevenRules{Rounds=2,Joker=true,Tunnel=true,Abilities=skills,Bonds=skills},new System.Random(seed),ids);break;
                        case LobbyGameKind.Blackjack:
                            model=new BlackjackMatch(new BlackjackRules{Rounds=2,Abilities=skills,RandomDealerEachRound=true},new System.Random(seed),ids);break;
                        case LobbyGameKind.SevenBridge:
                            model=new SevenBridgeMatch(2,true,random:new System.Random(seed),characters:ids,abilities:skills,enableBonds:skills);break;
                        default: model=new SnackMatch(4,seed,skills?ids:null,skills);break;
                    }
                    var matchSeats=seats.ToArray();
                    if(takeover)matchSeats[1].Cpu=false;
                    var session=OnlineTurnSession.Create(game,matchSeats,model);
                    bool replaced=false;
                    int moves=0;
                    while(session.Snapshot(0).Phase!=OnlinePokerPhase.Result&&moves++<2000)
                    {
                        var snap=session.Snapshot(0);
                        // 最初のゲスト手番、または進行中の切断を模擬。
                        if(takeover&&!replaced&&(session.Snapshot(1).CanAct||moves>=2))
                        {
                            Require(!session.TryTakeOver(0),game+" host takeover rejected");
                            Require(session.TryTakeOver(1),game+" guest takeover accepted");
                            Require(!session.TryTakeOver(1),game+" duplicate takeover rejected");
                            Require(!session.TryAct(1,snap.Step,OnlinePokerAction.GameAction,0,null),game+" old guest command rejected");
                            Require(session.Snapshot(0).Version>snap.Version,game+" takeover version");
                            replaced=true;
                        }
                        Require(snap.Seats.Length==count,game+" seat count");
                        Require(!session.TryAct(0,snap.Step,OnlinePokerAction.GameAction,0,null),game+" CPU command rejected");
                        if(game!=LobbyGameKind.Blackjack)
                            Require(snap.Seats.Skip(1).All(x=>x.Cards.Length==0),game+" other hands hidden");
                        else if(model is BlackjackMatch bj&&!bj.DealerRevealed)
                            Require(snap.Seats[bj.Dealer].Cards.Length<=1,game+" dealer hole card hidden");
                        Require(session.StepCpu(),game+" CPU progress, seed "+seed+", move "+moves);
                    }
                    Require(session.Snapshot(0).Phase==OnlinePokerPhase.Result,game+" round result");
                    if(takeover&&!replaced)Require(session.TryTakeOver(1),game+" result takeover");
                    // 人間にした場合、選択は本人の所持カードだけで許可される。
                    var humanSeats=seats.ToArray();humanSeats[0].Cpu=false;
                    if(game==LobbyGameKind.Snack)
                    {
                        var human=OnlineTurnSession.Create(game,humanSeats,new SnackMatch(4,seed));
                        var s=human.Snapshot(0);int card=s.Seats[0].Cards[0];
                        Require(!human.TryAct(0,s.Step-1,OnlinePokerAction.Select,0,new[]{card}),"stale input");
                        Require(!human.TryAct(0,s.Step,OnlinePokerAction.Select,0,new[]{53}),"invalid card");
                        Require(!human.TryAct(0,s.Step,OnlinePokerAction.Select,0,new[]{card,card}),"duplicate card");
                        Require(human.TryAct(0,s.Step,OnlinePokerAction.Select,0,new[]{card}),"own selection");
                        Require(human.Snapshot(1).Selection.Length==0,"private selection");
                        Require(human.Snapshot(0).Selection.Single()==card,"selection accepted");
                        Require(human.TryAct(0,s.Step,OnlinePokerAction.GameAction,0,null),"human submit");
                    }
                }
                Debug.Log("Online Turn Check: PASS / "+game+(takeover?" / CPU takeover":""));
            }
            Debug.Log("Online All Turn Games: PASS (No Save)");
        }
        private static void Require(bool ok,string label){if(!ok)throw new InvalidOperationException("Online Turn Check: FAIL / "+label);}
    }
}
