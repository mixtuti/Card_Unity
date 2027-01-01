#if UNITY_EDITOR
using System;
using System.Linq;
using Game.SevenBridge;
using Game.Cards;
using UnityEditor;
using UnityEngine;
namespace Game.EditorTools
{
    /// <summary>固有・連携のカード保存則、CPU進行、同点判定用データを検査する。</summary>
    public static class SevenBridgeAbilityChecks
    {
        private static void Need(bool value,string label)
        {if(!value)throw new InvalidOperationException("Seven Bridge Ability Checks: FAIL / "+label);}
        [MenuItem("Tools/Card Games/Seven Bridge/Run Ability Checks")]
        public static void Run()
        {
            var rules=BridgeAbilityRule.Defaults();
            var bonds=BridgeBondRule.Defaults();
            Need(rules.Length==48&&rules.Select(r=>r.CharacterId).Distinct().Count()==48,"48キャラクター設定");
            Need(bonds.Length==32&&bonds.Select(r=>r.Id).Distinct().Count()==32,"32連携設定");
            var m=new SevenBridgeMatch(1,characters:new[]{"tianlu","bixie","hetao","meimei"},abilities:true,enableBonds:true,random:new System.Random(13));
            var options=m.AbilityOptions(0,Array.Empty<int>(),true);
            Need(options.Length==2,"天禄の選択ドロー");
            Need(!m.ActivateAbility(0,Array.Empty<int>(),99),"不正な選択を拒否");
            int stock=m.StockCount;
            Need(m.ActivateAbility(0,Array.Empty<int>(),0)&&m.Phase==BridgePhase.Play&&m.StockCount==stock-1&&m.Seats[0].Hand.Count==8,"能力によるドロー");
            Need(!m.ActivateAbility(0,Array.Empty<int>(),0)&&m.HasValidCardInventory(),"二重発動防止・カード保存");
            Need(m.TryTakeAbility(out var notice)&&notice.ActorSeat==0&&notice.Usage!=null,"消費カットイン");
            Need(m.Bonds(0).Any(b=>b.Rule.Id=="brothers"&&b.Partner==1),"連携ペア解決");
            var off=new SevenBridgeMatch(1,characters:new[]{"tianlu","bixie","hetao","meimei"},abilities:false,enableBonds:true);
            Need(off.Rule(0)==null&&off.Bonds(0).Count==0&&off.AbilityOptions(0,null).Length==0,"通常モード");
            int rounds=0,events=0,bondEvents=0;
            // 全48能力を少なくとも複数回参加させる。連携は32の全ペアも試す。
            for(int i=0;i<rules.Length+bonds.Length;i++)
            {
                string[] ids=i<rules.Length?Enumerable.Range(0,4).Select(k=>rules[(i+k*13)%rules.Length].CharacterId).ToArray():
                    new[]{bonds[i-rules.Length].First,bonds[i-rules.Length].Second,"tianlu","meimei"};
                var game=new SevenBridgeMatch(3,i%2==0,250,1,new System.Random(i+100),ids,abilities:true,enableBonds:true);
                int steps=0;var totals=new int[SevenBridgeMatch.SeatCount];int winners=0;
                while(game.Phase!=BridgePhase.Finished)
                {
                    Need(++steps<6000,"CPU進行 "+string.Join(",",ids));
                    if(game.Phase==BridgePhase.RoundResult)
                    {
                        rounds++; if(game.Winner>=0){winners++;Need(game.Seats[game.Winner].Hand.Count==0,"上がり成立");}
                        for(int a=0;a<totals.Length;a++){totals[a]+=game.Seats[a].Hand.Count;Need(game.Seats[a].RemainingTotal==totals[a],"残り手札累計");}
                        Need(game.Seats.Sum(s=>s.Points)==winners,"勝利点重複なし");Need(game.Advance(),"局進行");
                    }
                    else Need(game.StepCpu(),"CPU合法行動 "+string.Join(",",ids));
                    Need(game.HasValidCardInventory(),"札の重複・消失 "+string.Join(",",ids));
                    while(game.TryTakeAbility(out var n)){if(n.IsProgress)continue;if(n.IsBond)bondEvents++;else events++;}
                }
            }
            Need(events>0&&bondEvents>0,"固有・連携の発動");
            Debug.Log("Seven Bridge Ability Checks: PASS / "+rounds+"局 / 固有 "+events+" / 連携 "+bondEvents);
        }
    }
}
#endif
