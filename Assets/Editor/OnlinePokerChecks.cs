using System;
using System.Linq;
using System.Collections.Generic;
using Framework.Network.Integrations.Mirror;
using Game.Online;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>通常ポーカーの通信契約・ロジックをセーブやサーバーなしで確認する。</summary>
    public static class OnlinePokerChecks
    {
        [MenuItem("Tools/Card Games/Online/5. Test Poker Match (No Save)")]
        public static void Run()
        {
            CheckTwoPlayers();
            CheckRaiseRefund();
            CheckShowdown();
            for(int humans=1;humans<=4;humans++)
                for(int seed=0;seed<40;seed++)Simulate(humans,seed);
            Debug.Log("Online Poker Match Check: PASS / 160 matches (No Save)");
        }

        private static void CheckTwoPlayers()
        {
            var m=new OnlinePokerMatch(LobbyPokerRules.Default,new[]{false,false,true,true},new System.Random(11));
            var host=m.Snapshot(0);var guest=m.Snapshot(1);
            Require(host.Seats[0].Cards.Length==5&&host.Seats.Skip(1).All(s=>s.Cards.Length==0),"ホスト視点の非公開");
            Require(guest.Seats[1].Cards.Length==5&&guest.Seats.Where((s,i)=>i!=1).All(s=>s.Cards.Length==0),"ゲスト視点の非公開");
            Require(!host.Seats[0].Cards.Intersect(guest.Seats[1].Cards).Any(),"重複なし");
            int original=host.Seats[0].Cards[0];host.Seats[0].Cards[0]=-999;
            Require(m.Snapshot(0).Seats[0].Cards[0]==original,"スナップショットはコピー");
            Require(!m.TryAct(0,host.Step-1,OnlinePokerAction.Bet,1,null),"古い段階を拒否");
            Require(!m.TryAct(2,host.Step,OnlinePokerAction.Bet,1,null),"CPU席の直接操作を拒否");
            Require(m.TryAct(0,host.Step,OnlinePokerAction.Bet,3,null),"参加料希望1");
            Require(!m.TryAct(0,host.Step,OnlinePokerAction.Bet,2,null),"参加料の二重送信");
            Require(m.TryAct(1,guest.Step,OnlinePokerAction.Bet,1,null),"同時段階の別人操作");
            host=m.Snapshot(0);guest=m.Snapshot(1);
            Require(host.Phase==OnlinePokerPhase.Exchange&&host.Pot==4&&host.EntryFee==1,"全員の最低希望額");
            Require(!m.TryAct(0,host.Step,OnlinePokerAction.Exchange,0,new[]{guest.Seats[1].Cards[0]}),"他人の札を拒否");
            Require(!m.TryAct(0,host.Step,OnlinePokerAction.Exchange,0,new[]{host.Seats[0].Cards[0],host.Seats[0].Cards[0]}),"交換重複拒否");
            Require(m.TryAct(0,host.Step,OnlinePokerAction.Exchange,0,new[]{host.Seats[0].Cards[0]}),"本人の交換");
            Require(!m.TryAct(0,host.Step,OnlinePokerAction.Exchange,0,Array.Empty<int>()),"交換二重送信");
            Require(m.TryAct(1,guest.Step,OnlinePokerAction.Exchange,0,Array.Empty<int>()),"交換なし");
        }

        private static OnlinePokerMatch Four(bool raise,bool multiplier,int seed=4)
        {
            var r=LobbyPokerRules.Default;r.Raise=raise;r.Multiplier=multiplier;r.Rounds=1;
            return new OnlinePokerMatch(r,new[]{false,false,false,false},new System.Random(seed));
        }

        private static void CheckRaiseRefund()
        {
            var m=Four(true,false);
            for(int i=0;i<4;i++)Require(m.TryAct(i,m.Snapshot(i).Step,OnlinePokerAction.Bet,1,null),"参加料");
            for(int i=0;i<4;i++)Require(m.TryAct(i,m.Snapshot(i).Step,OnlinePokerAction.Exchange,0,null),"交換なし");
            for(int i=0;i<4;i++)Require(m.TryAct(i,m.Snapshot(i).Step,OnlinePokerAction.Raise,i==0?3:0,null),"レイズ提案");
            var s=m.Snapshot(0);Require(s.Phase==OnlinePokerPhase.Call&&s.Pot==7&&s.Raiser==0,"追加点");
            for(int i=1;i<4;i++)Require(m.TryAct(i,m.Snapshot(i).Step,OnlinePokerAction.Fold,0,null),"コールせず降りる");
            s=m.Snapshot(0);
            Require(s.Phase==OnlinePokerPhase.Result&&s.FoldWin&&s.Prize==4&&s.Seats[0].Points==23,"未コール加点返却");
            Require(s.Seats.Skip(1).All(x=>x.Cards.Length==0),"フォールド札を公開しない");
            Require(!m.TryAct(1,s.Step,OnlinePokerAction.Advance,0,null),"ゲスト進行不可");
            Require(m.TryAct(0,s.Step,OnlinePokerAction.Advance,0,null)&&m.Snapshot(0).Phase==OnlinePokerPhase.Finished,"総合結果");
        }

        private static void CheckShowdown()
        {
            var m=Four(false,false);
            for(int i=0;i<4;i++)Require(m.TryAct(i,m.Snapshot(i).Step,OnlinePokerAction.Bet,2,null),"参加料2");
            for(int i=0;i<4;i++)Require(m.TryAct(i,m.Snapshot(i).Step,OnlinePokerAction.Exchange,0,null),"交換0");
            var s=m.Snapshot(2);
            Require(s.Phase==OnlinePokerPhase.Result&&s.Prize==8&&s.Seats.All(x=>x.Cards.Length==5),"全員公開");
            Require(s.Seats.SelectMany(x=>x.Cards).Distinct().Count()==20,"公開札重複なし");
            Require(s.Seats.Sum(x=>x.Points)==80,"倍率なしで点保存");
        }

        /// <summary>人数・ジョーカー・レイズ・倍率・短い持ち点を変えて、終局まで自動試験する。</summary>
        private static void Simulate(int humanCount,int seed)
        {
            var rules=LobbyPokerRules.Default;
            rules.Rounds=8;rules.InitialPoints=seed%3==0?3:20;
            rules.Joker=seed%2==0;rules.Raise=seed%4!=0;rules.Multiplier=seed%3!=0;
            var cpu=Enumerable.Range(0,4).Select(i=>i>=humanCount).ToArray();
            var m=new OnlinePokerMatch(rules,cpu,new System.Random(seed));
            var random=new System.Random(seed+923);
            int totalBonus=0;var measured=new HashSet<int>();
            for(int n=0;n<500;n++)
            {
                var s=m.Snapshot(0);
                if(s.Phase>=OnlinePokerPhase.Result&&measured.Add(s.Round))totalBonus+=s.Bonus;
                Require(s.Seats.All(x=>x.Points>=0)&&s.Pot>=0,"負点なし");
                Require(s.Seats.Sum(x=>x.Points)+s.Pot==rules.InitialPoints*4+totalBonus,"全点数とボーナスの整合");
                if(s.Phase==OnlinePokerPhase.Finished)return;
                if(s.Phase==OnlinePokerPhase.Result)
                {
                    Require(m.TryAct(0,s.Step,OnlinePokerAction.Advance,0,null),"局進行");
                    continue;
                }
                bool acted=false;
                for(int seat=0;seat<humanCount;seat++)
                {
                    var own=m.Snapshot(seat);
                    if(!own.CanAct)continue;
                    Require(own.Seats.Where((x,i)=>i!=seat).All(x=>x.Cards.Length==0),"途中の非公開");
                    bool ok;
                    switch(own.Phase)
                    {
                        case OnlinePokerPhase.Bet:ok=m.TryAct(seat,own.Step,OnlinePokerAction.Bet,random.Next(1,own.Limit+1),null);break;
                        case OnlinePokerPhase.Exchange:ok=random.Next(10)==0?
                            m.TryAct(seat,own.Step,OnlinePokerAction.Fold,0,null):
                            m.TryAct(seat,own.Step,OnlinePokerAction.Exchange,0,own.Seats[seat].Cards.Take(random.Next(4)).ToArray());break;
                        case OnlinePokerPhase.Raise:ok=m.TryAct(seat,own.Step,OnlinePokerAction.Raise,random.Next(own.Limit+1),null);break;
                        case OnlinePokerPhase.Call:ok=m.TryAct(seat,own.Step,random.Next(2)==0?OnlinePokerAction.Call:OnlinePokerAction.Fold,0,null);break;
                        default:throw new InvalidOperationException("操作段階想定外");
                    }
                    Require(ok,"有効な操作を受理");acted=true;break;
                }
                Require(acted,"人間の操作待ちで停止していない");
            }
            throw new InvalidOperationException("Online Poker Match Check: 終局しません");
        }

        private static void Require(bool condition,string label)
        {if(!condition)throw new InvalidOperationException("Online Poker Match Check: FAIL / "+label);}
    }
}
