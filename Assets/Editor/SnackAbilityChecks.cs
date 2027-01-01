#if UNITY_EDITOR
using System;
using System.Linq;
using Game.Snack;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>全キャラの組合せ・全局数、任意発動とCPUの完走を検査する。</summary>
    public static class SnackAbilityChecks
    {
        [MenuItem("Tools/Card Games/Snack/Run Ability Checks")]
        public static void Run()
        {
            var all=SnackAbilityRule.Defaults().Select(x=>x.CharacterId).ToArray();
            Require(all.Length==48&&all.Distinct().Count()==48,"固有能力定義");
            var pairs=SnackBondRule.Defaults();
            Require(pairs.Length==32&&pairs.All(b=>all.Contains(b.First)&&all.Contains(b.Second)),"連携定義");
            int matches=0,events=0;
            foreach(int rounds in SnackMatch.RoundOptions)
            foreach(var pair in pairs)
            for(int seed=0;seed<12;seed++)
            {
                var ids=new[]{pair.First,pair.Second}.Concat(all.Where(x=>x!=pair.First&&x!=pair.Second).Skip((seed*3)%44).Take(2)).ToArray();
                var m=new SnackMatch(rounds,seed,ids,true);
                for(int round=1;round<=rounds;round++)
                {
                    Require(m.Round==round&&!m.Revealed,"局状態");
                    for(int i=0;i<4;i++)
                    {
                        Require(m.Hand(i).Length==rounds-round+1,"手札数");
                        Require(m.LegalCards(i).Length>0,"出札可能");
                        Require(m.CpuChoose(i),"CPU確定");
                        if(i<3)Require(m.RevealedCard(i)==-1&&!m.Revealed,"非公開");
                    }
                    Require(m.Revealed&&Enumerable.Range(0,4).All(i=>m.Points(i)>=0),"決着・点数");
                    Require(Enumerable.Range(0,4).SelectMany(m.Hand).Distinct().Count()==(rounds-round)*4,"カード重複");
                    Require(Enumerable.Range(0,4).Select(m.RevealedCard).Distinct().Count()==4,"公開札重複");
                    while(m.TryTakeAbility(out var notice)){Require(notice.ActorSeat>=0&&notice.ActorSeat<4,"通知席");events++;}
                    Require(m.Advance()==(round<rounds),"次局");
                }
                Require(m.Finished,"完走");matches++;
            }
            // 任意発動のカード予約。選択札情報が公開されるまで漏れない。
            var test=new SnackMatch(7,123,new[]{"qiongqi","diting","meimei","huajiao"},true);
            int card=test.Hand(0)[0];Require(test.ActivateAbility(0,card),"任意発動");
            Require(test.LegalCards(0).SequenceEqual(new[]{card}),"特殊判定の予約");
            Require(!test.ActivateAbility(0,card),"二重発動禁止");
            Require(test.ActivateAbility(1,target:0),"手札情報");Require(test.PrivateIntel(1).Length>0,"本人確認");
            Require(test.PrivateIntel(0).Length==0&&test.RevealedCard(0)==-1,"情報分離");
            Debug.Log("Snack Ability Checks: PASS / "+matches+" matches / "+events+" notices");
        }
        private static void Require(bool ok,string label){if(!ok)throw new InvalidOperationException("Snack Ability Checks: FAIL / "+label);}
    }
}
#endif
