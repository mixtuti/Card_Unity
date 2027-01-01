#if UNITY_EDITOR
using System;
using System.Linq;
using Game.Snack;
using UnityEditor;
using UnityEngine;
namespace Game.EditorTools
{
    public static class SnackMatchChecks
    {
        [MenuItem("Tools/Card Games/Snack/Run Rule Checks")]
        public static void Run(){
            // 目標 7♠。同数字は全員失格、同距離は同マーク、次に大きい数字。
            Require(SnackMatch.ResolveWinner(6,new[]{5,20,0,12})==0,"同マーク優先");
            Require(SnackMatch.ResolveWinner(6,new[]{18,20,0,12})==1,"高い数字優先");
            Require(SnackMatch.ResolveWinner(6,new[]{6,19,5,12})==2,"同数字の除外");
            Require(SnackMatch.ResolveWinner(6,new[]{6,19,5,18})==-1,"全員取り合い");

            foreach(int rounds in SnackMatch.RoundOptions)for(int seed=0;seed<100;seed++){
                var m=new SnackMatch(rounds,seed);
                if(Enumerable.Range(0,4).SelectMany(m.Hand).Distinct().Count()!=4*rounds)throw new Exception("Deal");
                int total=0; var targets=new System.Collections.Generic.HashSet<int>();
                for(int r=1;r<=rounds;r++){
                    if(m.Round!=r||m.Revealed)throw new Exception("Phase");
                    Require(targets.Add(m.Target),"目標札の重複");
                    Require(!m.Choose(0,-1),"不正札の拒否");
                    Require(!m.Advance(),"選択前の次局禁止");
                    for(int i=0;i<4;i++){if(m.Hand(i).Length!=rounds-r+1||!m.CpuChoose(i))throw new Exception("CPU");if(i<3&&m.Revealed)throw new Exception("Early reveal");
                        if(i<3)Require(m.RevealedCard(i)==-1,"選択札の秘匿");
                        Require(!m.Choose(i,m.Hand(i).FirstOrDefault()),"重複確定の禁止");}
                    int expected=Enumerable.Range(0,4).Where(i=>!m.Collision(i)).OrderBy(i=>Math.Abs(SnackMatch.Rank(m.RevealedCard(i))-SnackMatch.Rank(m.Target))).ThenByDescending(i=>SnackMatch.Suit(m.RevealedCard(i))==SnackMatch.Suit(m.Target)).ThenByDescending(i=>SnackMatch.Rank(m.RevealedCard(i))).DefaultIfEmpty(-1).First();
                    Require(m.Award==(expected<0?0:m.Pot+(SnackMatch.Suit(m.RevealedCard(expected))==SnackMatch.Suit(m.Target)?1:0)),"同マーク加点");
                    if(m.Winner!=expected||m.Carry!=(expected<0?m.Pot:0))throw new Exception("Result");total+=m.Award;
                    if(Enumerable.Range(0,4).Sum(m.Points)!=total)throw new Exception("Points");
                    if(m.Advance()!=(r<rounds))throw new Exception("Advance");
                }
                if(!m.Finished)throw new Exception("Finish");
            }
            Debug.Log("Snack rule checks PASS: 400 matches");
        }
        private static void Require(bool ok,string label){if(!ok)throw new InvalidOperationException("Snack: "+label);}
    }
}
#endif
