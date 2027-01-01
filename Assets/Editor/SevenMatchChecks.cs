#if UNITY_EDITOR
using System;
using System.Linq;
using Game.Cards;
using Game.Seven;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>7並べの通常ルールを純粋モデルで確認。セーブデータ・シーンは変更しない。</summary>
    public static class SevenMatchChecks
    {
        [MenuItem("Tools/Card Games/Seven/Run Rule Checks")]
        public static void Run()
        {
            int played=0, pass=0, eliminated=0, jokers=0, replacements=0, connected=0;
            for(int seed=0;seed<24;seed++)
            {
                bool joker=seed%2==0,tunnel=seed%3!=0;
                var m=new SevenMatch(new SevenRules{Rounds=4,PassLimit=3,Joker=joker,Tunnel=tunnel},new System.Random(900+seed));
                for(int round=1;round<=4;round++)
                {
                    Require(m.Round==round&&m.PlacedCount==4,"7の初期配置");
                    Require(m.Board[6]==6&&m.Board[19]==19&&m.Board[32]==32&&m.Board[45]==45,"4マーク");
                    Require(m.Seats.All(s=>s.Passes==0&&s.Rank==0),"局開始リセット");
                    Require(!m.Play((m.Turn+1)%5,6)&&!m.Play(m.Turn,6)&&!m.Play(m.Turn,-1),"不正出札");
                    int steps=0;
                    while(m.Phase==SevenPhase.Playing)
                    {
                        Require(++steps<300,"進行停止なし");
                        int seat=m.Turn;
                        int id=SevenCpu.Choose(m,seat,out int target);
                        // ジョーカーの合法配置を明示的にテストする。
                        if(m.LegalCards(seat).Contains(52)&&round%2==0){id=52;target=m.JokerTargets().First();}
                        if(id>=0)
                        {
                            Require(m.CanPlay(seat,id,target)&&m.Play(seat,id,target),"合法配置");
                            played++;if(id==52)jokers++;if(m.LastReplacedJoker)replacements++;if(m.LastTunnel)connected++;
                        }
                        else
                        {
                            int before=m.Seats[seat].Passes;
                            Require(m.Pass(seat),"パス");pass++;
                            if(before==m.PassLimit){Require(m.LastEliminated&&m.Seats[seat].Eliminated&&m.Seats[seat].CardCount==0,"上限超過脱落");eliminated++;}
                            else Require(m.Seats[seat].Passes==before+1,"パス消費");
                        }
                        var physical=m.Seats.SelectMany(s=>s.CopyHand().Select(c=>c.Id))
                            .Concat(m.Board.Where(x=>x>=0)).Concat(m.Discarded).ToArray();
                        Require(physical.Length==(joker?53:52)&&physical.Distinct().Count()==physical.Length,"物理カード保存則");
                    }
                    Require(m.Phase==SevenPhase.RoundResult&&m.Seats.Select(s=>s.Rank).Distinct().Count()==5,"順位確定");
                    Require(m.Seats.Sum(s=>s.RoundPoints)==10&&m.Seats.Sum(s=>s.Points)==round*10,"順位点の再加算なし");
                    Require(m.Advance(),"次局または終了");
                }
                Require(m.Phase==SevenPhase.Finished&&!m.Advance(),"終了後に進まない");
            }
            // パス3回を使い切ってから次のパスで初めて脱落する。
            var p=new SevenMatch(new SevenRules{PassLimit=3},new System.Random(1));
            int start=p.Turn;
            for(int i=0;i<15;i++)Require(p.Pass(p.Turn)&&!p.LastEliminated,"3巡は脱落しない");
            Require(p.Turn==start&&p.Pass(start)&&p.LastEliminated&&p.Seats[start].Rank==5,"4回目は最下位");
            Require(played>0&&pass>0&&eliminated>0&&jokers>0,"代表処理到達");
            Debug.Log($"Seven Rule Checks: PASS / 配置 {played}, パス {pass}, 脱落 {eliminated}, JOKER {jokers}, 置換 {replacements}, トンネル {connected}");
        }
        private static void Require(bool ok,string label){if(!ok)throw new InvalidOperationException("Seven Rule Checks: FAIL / "+label);}
    }
}
#endif
