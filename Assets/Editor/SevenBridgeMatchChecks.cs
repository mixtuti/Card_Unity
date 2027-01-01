#if UNITY_EDITOR
using System;
using System.Linq;
using Game.Cards;
using Game.SevenBridge;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>通常対戦の組判定、違法操作、CPU終局、全カードの保存則を検査する。</summary>
    public static class SevenBridgeMatchChecks
    {
        private static CardData C(int suit, int rank) => new CardData((CardSuit)suit,(CardRank)rank);
        private static void Require(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("Seven Bridge Checks: FAIL / "+name);
        }

        [MenuItem("Tools/Card Games/Seven Bridge/Run Match Checks")]
        public static void Run()
        {
            var joker = CardData.FromId(CardData.JokerId);
            Require(BridgeMeld.Judge(new[]{C(1,7)})?.Kind==BridgeMeldKind.Seven,"単独7");
            Require(BridgeMeld.Judge(new[]{C(1,6)})==null,"単独6は不可");
            Require(BridgeMeld.Judge(new[]{C(1,7),C(2,7)})==null,"2枚は不可");
            Require(BridgeMeld.Judge(new[]{C(1,7),C(1,7),joker})==null,"重複不可");
            Require(BridgeMeld.Judge(new[]{C(1,13),C(1,1),C(1,2)})==null,"K-A-2不可");
            Require(BridgeMeld.Judge(new[]{C(1,3),C(2,3),C(3,3)})?.Kind==BridgeMeldKind.Set,"同数字");
            Require(BridgeMeld.Judge(new[]{C(1,3),C(1,4),C(1,5)})?.Kind==BridgeMeldKind.Run,"連番");
            Require(BridgeMeld.Judge(new[]{C(1,3),C(2,4),C(1,5)})==null,"混合マーク不可");
            var run=BridgeMeld.Judge(new[]{C(1,3),joker,C(1,5)});
            Require(run!=null&&run.WildAs.Equals(C(1,4)),"連番ジョーカー");
            var extended=run.Attach(C(1,2));
            Require(extended!=null&&extended.WildAs.Equals(C(1,4)),"代用固定");
            Require(run.Attach(C(1,4))==null&&run.Attach(C(2,6))==null,"付け札不可");
            Require(BridgeMeld.Judge(new[]{C(1,7)}).Attach(C(1,8))==null,"単独7は独立");
            var set=BridgeMeld.Judge(new[]{C(1,10),C(2,10),joker});
            Require(set!=null&&set.WildAs.Equals(C(3,10))&&set.Attach(C(4,10))!=null,"セットジョーカー");
            Require(set.Attach(C(3,10))==null,"代用マーク重複不可");

            var match=new SevenBridgeMatch(2,true,random:new System.Random(4));
            Require(match.Seats.All(s=>s.Hand.Count==7)&&match.StockCount==25,"初期配札");
            Require(!match.Draw(1)&&!match.Drop(0,match.Seats[0].Hand[0].Id),"不正な手番");
            Require(match.Draw(0)&&match.Seats[0].Hand.Count==8&&!match.Draw(0),"1手番1ドロー");
            Require(!match.Meld(0,new[]{100})&&!match.Attach(0,0,-1,0),"不正な公開・付け札");
            Require(match.HasValidCardInventory(),"カード総数");
            int id=match.Seats[0].Hand[0].Id;
            Require(match.Drop(0,id)&&match.Turn==1&&match.Phase==BridgePhase.Draw,"捨て札による手番移動");

            // ジョーカー有無それぞれ100試合、3局をCPUだけで完走させる。
            int wins=0,draws=0;
            for(int seed=0;seed<100;seed++)
                foreach(bool wild in new[]{false,true})
                {
                    var m=new SevenBridgeMatch(3,wild,250,2,new System.Random(seed));
                    int actions=0,awarded=0;
                    while(m.Phase!=BridgePhase.Finished)
                    {
                        Require(++actions<5000,"CPU停止防止");
                        if(m.Phase==BridgePhase.RoundResult)
                        {
                            if(m.Winner>=0){wins++;awarded+=2;Require(m.Seats[m.Winner].Hand.Count==0,"上がり");}
                            else draws++;
                            Require(m.Seats.Sum(s=>s.Points)==awarded,"得点の重複なし");
                            Require(m.Advance(),"次局");
                        }
                        else Require(m.StepCpu(),"CPU行動可能");
                        Require(m.HasValidCardInventory(),"カード消失・重複なし");
                    }
                    Require(m.Round==3&&!m.Advance()&&!m.StepCpu(),"終局");
                }
            Require(wins>0,"CPUが上がれる");
            Debug.Log("Seven Bridge Checks: PASS / 600局 / 上がり "+wins+" / 流局 "+draws);
        }
    }
}
#endif
