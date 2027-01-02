using System;
using System.Linq;
using Framework.Network.Integrations.Mirror;
using Game.Online;
using Game.Poker.Abilities;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>通信・シーン・セーブを使わず、切断代打と再配札防止を確認する。</summary>
    public static class OnlineTakeoverChecks
    {
        [MenuItem("Tools/Card Games/Online/9. Test CPU Takeover and Card Motion (No Save)")]
        public static void Run()
        {
            CheckMotion();
            CheckNormal();
            CheckAbility();
            OnlineTurnChecks.RunTakeoverTests();
            Debug.Log("Online CPU Takeover / Card Motion: PASS (No Save)");
        }

        private static void CheckMotion()
        {
            foreach(LobbyGameKind game in Enum.GetValues(typeof(LobbyGameKind)))
            {
                if(game==LobbyGameKind.None)continue;
                Require(OnlineCardMotionPolicy.IsNewDeal(game,false,0,1,OnlinePokerPhase.Bet),"first deal "+game);
                Require(!OnlineCardMotionPolicy.IsNewDeal(game,true,1,1,OnlinePokerPhase.Result),"no result redeal "+game);
                Require(!OnlineCardMotionPolicy.IsNewDeal(game,false,0,1,OnlinePokerPhase.Finished),"no final redeal "+game);
                Require(OnlineCardMotionPolicy.IsNewDeal(game,true,1,2,OnlinePokerPhase.Bet)==(game!=LobbyGameKind.Snack),"next round "+game);
            }
            Require(!OnlineCardMotionPolicy.IsArrival(new[]{2,10,3},3,0,false,false),"sort");
            Require(!OnlineCardMotionPolicy.IsArrival(new[]{2,-1},10,1,false,true),"BJ hole reveal");
            Require(OnlineCardMotionPolicy.IsArrival(new[]{2,-1},10,2,false,true),"BJ hit");
            Require(OnlineCardMotionPolicy.IsArrival(new[]{2,3},4,1,false,false),"exchange arrival");
            Require(!OnlineCardMotionPolicy.IsArrival(new[]{2,3,4},3,0,false,false),"Snack remaining card");
        }

        private static void CheckNormal()
        {
            var rules=LobbyPokerRules.Default;rules.Rounds=1;rules.Raise=false;
            // 参加料の確定後に切断しても、その希望額を取り消さない。
            var m=new OnlinePokerMatch(rules,new[]{false,false,true,true},new System.Random(31));
            Require(Act(m,1,OnlinePokerAction.Bet,1),"guest bet");
            Require(m.TryTakeOver(1),"bet takeover");
            Require(!m.TryTakeOver(0)&&!m.TryTakeOver(1),"duplicate/host rejected");
            Require(Act(m,0,OnlinePokerAction.Bet,3),"host bet");
            Require(m.Snapshot(0).EntryFee==1,"preserve committed bet");
            Require(!m.TryAct(1,m.Snapshot(0).Step,OnlinePokerAction.Exchange,0,null),"old guest rejected");
            Require(Act(m,0,OnlinePokerAction.Exchange),"exchange after takeover");
            Require(m.Snapshot(0).Phase==OnlinePokerPhase.Result,"normal result");
            Require(Act(m,0,OnlinePokerAction.Advance),"normal final");

            // レイズ・コールの途中退出でも手番待ちを解除する。
            rules.Raise=true;
            m=new OnlinePokerMatch(rules,new[]{false,false,true,true},new System.Random(71));
            Require(Act(m,0,OnlinePokerAction.Bet,1)&&Act(m,1,OnlinePokerAction.Bet,1),"raise bet");
            Require(Act(m,0,OnlinePokerAction.Exchange)&&Act(m,1,OnlinePokerAction.Exchange),"raise exchange");
            Require(Act(m,0,OnlinePokerAction.Raise,1),"host raise");
            Require(m.TryTakeOver(1),"raise takeover");
            Require(m.Snapshot(0).Phase==OnlinePokerPhase.Result,"raise/call result");
            m=new OnlinePokerMatch(rules,new[]{false,false,true,true},new System.Random(83));
            Require(Act(m,0,OnlinePokerAction.Bet,1)&&Act(m,1,OnlinePokerAction.Bet,1),"call bet");
            Require(Act(m,0,OnlinePokerAction.Exchange)&&Act(m,1,OnlinePokerAction.Exchange),"call exchange");
            Require(Act(m,0,OnlinePokerAction.Raise,1)&&Act(m,1,OnlinePokerAction.Raise,0),"call wait");
            Require(m.Snapshot(0).Phase==OnlinePokerPhase.Call,"call phase");
            Require(m.TryTakeOver(1)&&m.Snapshot(0).Phase==OnlinePokerPhase.Result,"call takeover");
        }

        private static void CheckAbility()
        {
            var rules=LobbyPokerRules.Default;rules.Rounds=1;rules.Raise=false;rules.Abilities=true;
            var sets=new[]{Set("host"),Set("guest",new PokerAbilityRule{AbilityId="choose",DisplayName="choose",
                Action=PokerAbilityAction.ChooseDraw,ActionAmount=2,MaxUses=1}),Set("third"),Set("cpu")};
            var m=new OnlinePokerAbilityMatch(rules,new[]{false,false,false,true},sets,null,random:new System.Random(94));
            for(int i=0;i<3;i++)Require(Act(m,i,OnlinePokerAction.Bet,1),"ability bet");
            Require(Act(m,0,OnlinePokerAction.Exchange),"host exchange");
            var guest=m.Snapshot(1);
            Require(m.TryAct(1,guest.Step,OnlinePokerAction.Ability,0,guest.Seats[1].Cards.Take(1).ToArray()),"pending draw choice");
            Require(m.Snapshot(1).AbilityMustChoose,"must choose");
            Require(m.TryTakeOver(1),"pending choice takeover");
            Require(string.IsNullOrEmpty(m.Snapshot(0).PrivateInfo),"guest private info hidden");
            Require(Act(m,2,OnlinePokerAction.Exchange),"third exchange after takeover");
            var result=m.Snapshot(0);
            Require(result.Phase==OnlinePokerPhase.Result,"ability result");
            Require(result.Seats[1].ExchangeCount==1,"no duplicate exchange");
            Require(result.Seats.SelectMany(s=>s.Cards).Distinct().Count()==20,"card uniqueness");

            // 既に交換確定していたゲストも、後続の人間操作時にもう一度交換しない。
            m=new OnlinePokerAbilityMatch(rules,new[]{false,false,false,true},sets,null,random:new System.Random(95));
            for(int i=0;i<3;i++)Require(Act(m,i,OnlinePokerAction.Bet,1),"second bet");
            Require(Act(m,0,OnlinePokerAction.Exchange),"second host exchange");
            Require(Act(m,1,OnlinePokerAction.Exchange),"guest skip exchange");
            Require(m.TryTakeOver(1),"completed exchange takeover");
            Require(Act(m,2,OnlinePokerAction.Exchange),"second third exchange");
            Require(m.Snapshot(0).Phase==OnlinePokerPhase.Result&&m.Snapshot(0).Seats[1].ExchangeCount==0,"no second exchange for committed seat");
        }

        private static PokerAbilitySetData Set(string id,params PokerAbilityRule[] rules)=>new PokerAbilitySetData(id,id,rules);
        private static bool Act(IOnlinePokerSession m,int seat,OnlinePokerAction action,int amount=0)
            =>m.TryAct(seat,m.Snapshot(seat).Step,action,amount,null);
        private static void Require(bool ok,string label){if(!ok)throw new InvalidOperationException("Online Takeover Check: FAIL / "+label);}
    }
}
