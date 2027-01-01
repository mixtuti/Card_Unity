#if UNITY_EDITOR
using System;
using System.Linq;
using Game.Cards;
using Game.Seven;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>固有能力・連携を含むモデルの検査。シーンや既存セーブは書き換えない。</summary>
    public static class SevenAbilityChecks
    {
        [MenuItem("Tools/Card Games/Seven/Run Ability Checks")]
        public static void Run()
        {
            var abilities=SevenAbilityRule.Defaults();var bonds=SevenBondRule.Defaults();
            Require(abilities.Length==48&&abilities.Select(a=>a.CharacterId).Distinct().Count()==48,"48キャラ定義");
            Require(bonds.Length==32&&bonds.Select(b=>b.Id).Distinct().Count()==32,"32連携定義");
            Require(bonds.All(b=>abilities.Any(a=>a.CharacterId==b.First)&&abilities.Any(a=>a.CharacterId==b.Second)),"連携ID一致");
            // 全能力を対象に、乱数固定でCPU対戦。連携全組を組み込む。
            var rng=new System.Random(14201);int actions=0,skillEvents=0,bondEvents=0;
            for(int n=0;n<80;n++)
            {
                var ids=n<bonds.Length?new[]{bonds[n].First,bonds[n].Second}:Enumerable.Range(0,5).Select(i=>abilities[((n-32)*5+i)%abilities.Length].CharacterId).ToArray();
                ids=ids.Concat(abilities.Select(a=>a.CharacterId).Where(id=>!ids.Contains(id)).OrderBy(_=>rng.Next())).Take(5).ToArray();
                bool joker=n%2==0;
                var match=new SevenMatch(new SevenRules{Rounds=4,PassLimit=n%5==0?1:3,Joker=joker,Tunnel=n%3==0,Abilities=true,Bonds=true},
                    new System.Random(n+177),ids);
                for(int round=1;round<=4;round++)
                {
                    Require(match.Round==round&&match.PlacedCount==4,"初期4枚");
                    Require(match.Seats.All(s=>s.Passes==0&&s.Rank==0),"局のリセット");
                    int guard=0;
                    while(match.Phase==SevenPhase.Playing)
                    {
                        Require(++guard<400,"CPU進行停止なし");
                        int seat=match.Turn;
                        Require(match.Seats[seat].Rank==0&&match.Seats[seat].CardCount>0,"有効手番");
                        Require(!match.TryAbility((seat+1)%5,new SevenAbilityOption{Command="open"}),"他人の能力発動拒否");
                        var option=match.ChooseCpuAbility(seat);
                        if(option!=null)Require(match.TryAbility(seat,option),"任意能力");
                        else
                        {
                            int id=SevenCpu.Choose(match,seat,out int target);
                            Require(id<0?match.Pass(seat):match.Play(seat,id,target),"合法手番");
                        }
                        var physical=match.Seats.SelectMany(s=>s.CopyHand().Select(c=>c.Id)).Concat(match.Board.Where(id=>id>=0)).Concat(match.Discarded).ToArray();
                        Require(physical.Length==(joker?53:52)&&physical.Distinct().Count()==physical.Length,"物理札の重複・消失なし");
                        Require(match.Board.Select((v,i)=>v<0||v==52||v==i).All(x=>x),"別の実物で代用しない");
                        Require(match.Seats.All(s=>s.Passes>=0&&s.Passes<=match.PassLimit),"パス範囲");
                        foreach(var e in match.Notices){if(e.Id.StartsWith("bond:"))bondEvents++;else if(e.Id.StartsWith("seven:")&&!e.Progress)skillEvents++;}
                        actions++;
                    }
                    Require(match.Seats.Select(s=>s.Rank).Distinct().Count()==5,"順位確定");
                    Require(match.Seats.Sum(s=>s.RoundPoints)==10+Enumerable.Range(0,5).Sum(i=>match.BondStatuses(i).Sum(b=>b.Points)),"連携加点の整合");
                    Require(match.Advance(),"次局");
                }
                Require(match.Phase==SevenPhase.Finished&&!match.Advance(),"試合終了");
            }
            // 任意手札確認：公開通知は手札の実物を含まない。
            var peek=new SevenMatch(new SevenRules{Abilities=true},new System.Random(11),Enumerable.Repeat("diting",5).ToArray());
            int who=peek.Turn;var o=peek.AbilityOptions(who).First(x=>x.Command=="peek");
            Require(peek.TryAbility(who,o)&&peek.PrivateReport(who).Length>0,"本人の確認結果");
            Require(peek.Notices.All(e=>!e.Detail.Contains(peek.PrivateReport(who)))&&peek.PrivateReport((who+1)%5)=="","非公開情報の分離");
            Require(!peek.TryAbility(who,o),"同じ手番の連続使用不可");
            // 通常ルールでは能力・連携を完全に無効にする。
            var normal=new SevenMatch(new SevenRules{Abilities=false,Bonds=true},new System.Random(1),new[]{"tianlu","bixie","diting","chugou","kingin"});
            Require(normal.AbilityRule(0)==null&&normal.BondStatuses(0).Length==0&&normal.AbilityOptions(normal.Turn).Count==0,"通常対戦");
            Require(skillEvents>0&&bondEvents>0,"能力・連携イベント到達");
            Debug.Log($"Seven Ability Checks: PASS / {actions}手 / 能力通知 {skillEvents} / 連携 {bondEvents}");
        }
        private static void Require(bool ok,string label){if(!ok)throw new InvalidOperationException("Seven Ability Checks: FAIL / "+label);}
    }
}
#endif
