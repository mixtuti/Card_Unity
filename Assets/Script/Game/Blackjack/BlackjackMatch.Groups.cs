using System;
using System.Collections.Generic;
using System.Linq;
using Game.Cards;

namespace Game.Blackjack
{
    public sealed partial class BlackjackMatch
    {
        /// <summary>妨害対象。ディーラーの伏せ札は枚数のみを候補判定に使う。</summary>
        private sealed class GroupRow
        {
            public int Seat, Index;
            public BlackjackHand Hand;
            public bool Hidden;
            public string Label => "席"+(Seat+1)+" H"+(Index+1);
        }

        private sealed class GroupChoice
        {
            public BlackjackAbilityOption Option;
            public GroupRow[] Rows;
        }

        private IEnumerable<GroupRow> GroupRows(bool chaos)
        {
            foreach(int i in participants)
            for(int j=0;j<seats[i].Hands.Count;j++)
            {
                var h=seats[i].Hands[j];
                bool normal=(h.State==BlackjackHandState.Playing||h.State==BlackjackHandState.Stand)&&!h.Natural&&h.Total<=21;
                bool special=chaos&&(h.State==BlackjackHandState.Natural||h.State==BlackjackHandState.Bust||h.State==BlackjackHandState.Stand&&h.Natural);
                if(h.Cards.Count>=2&&(normal||special))
                    yield return new GroupRow{Seat=i,Index=j,Hand=h};
            }
        }

        /// <summary>候補表示時は消費せず、防御の有無だけを判定する。</summary>
        private bool CanGroupProtect(int actor,GroupRow row)
        {
            if(actor==row.Seat||row.Hand.State==BlackjackHandState.Bust)return false;
            return EffectIs(row.Seat,BlackjackEffect.Shield)||
                EffectIs(row.Seat,BlackjackEffect.Anchor)&&AbilityRule(row.Seat).CharacterId=="suanni";
        }

        private GroupRow[] Unprotected(int actor,GroupRow[] rows)
            =>rows.Where(row=>!CanGroupProtect(actor,row)).ToArray();

        /// <summary>復活した手が勝利する最悪条件まで予約。ナチュラルは再配牌後は通常21。</summary>
        private bool CanChaosRows(int actor,GroupRow[] rows)
        {
            var safe=Unprotected(actor,rows);
            if(safe.Length<2)return true; // 防御で無効化される場合も発動可能。
            long required=ReservedDealer;
            foreach(var row in safe)required+=(long)row.Hand.Bet*row.Hand.Multiplier-Liability(row.Hand);
            return required<=seats[Dealer].Points;
        }

        /// <summary>対象候補。山札の実物や伏せ札の点数は一切参照しない。</summary>
        private IEnumerable<GroupChoice> GroupChoices(int actor,BlackjackAbilityRule r)
        {
            if(r.Effect==BlackjackEffect.Scramble)
            {
                var rows=GroupRows(false).ToArray();
                if(rows.Length>=2)yield return new GroupChoice
                {Option=new BlackjackAbilityOption(rows.Length+"ハンドの末尾札を"+(r.CharacterId=="bahe"?"席順に循環":"シャッフル")),Rows=rows};
                yield break;
            }
            if(r.Effect==BlackjackEffect.Reset)
            {
                var rows=GroupRows(false).Where(row=>row.Seat!=actor);
                if(r.CharacterId=="kingin"&&r.Dealer)
                {
                    bool red=Round%2==1;
                    rows=rows.Where(row=>row.Hand.Cards.Count(c=>c.IsRed==red)*2>=row.Hand.Cards.Count);
                }
                foreach(var row in rows)
                {
                    GroupRow[] target;
                    if(!r.Dealer)
                    {
                        // 穷大长のP能力は指定Pとディーラーの2枚。保険判定は変更しない。
                        if(r.CharacterId!="qiongdachang"||DealerRevealed||!insuranceClosed||
                            seats[Dealer].Hand.Count!=2)continue;
                        target=new[]{row,new GroupRow{Seat=Dealer,Index=0,Hand=seats[Dealer].Current,Hidden=true}};
                    }
                    else target=new[]{row};
                    int count=Unprotected(actor,target).Sum(x=>x.Hand.Cards.Count);
                    if(deck.RemainingCount<count)continue;
                    yield return new GroupChoice{Rows=target,Option=new BlackjackAbilityOption(
                        row.Label+(r.Dealer?"":"＋ディーラー")+" を再配牌（"+count+"枚）",target:row.Seat,targetHand:row.Index)};
                }
                yield break;
            }
            if(r.Effect==BlackjackEffect.Chaos)
            {
                var rows=GroupRows(true).ToArray();
                if(r.Dealer)
                {
                    // 穷大长Dは別の席に属する2ハンドを指定。
                    for(int i=0;i<rows.Length;i++)for(int j=i+1;j<rows.Length;j++)
                    {
                        var a=rows[i];var b=rows[j];
                        if(a.Seat==b.Seat)continue;
                        var pair=new[]{a,b};if(!CanChaosRows(actor,pair))continue;
                        yield return new GroupChoice{Rows=pair,Option=new BlackjackAbilityOption(
                            a.Label+" と "+b.Label+" の全札を混ぜる",own:b.Seat,target:a.Seat,targetHand:a.Index,other:b.Index)};
                    }
                }
                else if(rows.Length>=2&&CanChaosRows(actor,rows))
                    yield return new GroupChoice{Rows=rows,Option=new BlackjackAbilityOption(rows.Length+"ハンドの全札を混ぜる（BUST・BJ含む）")};
            }
        }

        private BlackjackAbilityOption[] GroupOptions(int actor,BlackjackAbilityRule r)
            =>GroupChoices(actor,r).Select(x=>x.Option).ToArray();

        /// <summary>同一キャラの複数ハンドを同時に守る。能力回数は1回だけ消費。</summary>
        private GroupRow[] ProtectGroup(int actor,GroupRow[] rows)
        {
            var blocked=rows.Where(x=>CanGroupProtect(actor,x)).ToArray();
            foreach(var group in blocked.GroupBy(x=>x.Seat))
            {
                foreach(var row in group)row.Hand.Interference="妨害防御";
                Use(group.Key,"全体妨害を防御・手札維持");
            }
            return rows.Where(x=>!blocked.Contains(x)).ToArray();
        }

        private void ShuffleGroup<T>(IList<T> values)
        {
            for(int i=values.Count-1;i>0;i--)
            {
                int j=random.Next(i+1);T old=values[i];values[i]=values[j];values[j]=old;
            }
        }

        /// <summary>再配牌後の手を再評価。過ぎた手番は再開しない。伏せ札は表示しない。</summary>
        private void ApplyGroupState(GroupRow row,BlackjackHandState old,bool wasNatural,string detail)
        {
            var h=row.Hand;h.Modified=true;h.Interference=detail;
            if(row.Hidden)return;
            if(h.Total>21)h.State=BlackjackHandState.Bust;
            else
            {
                h.State=old==BlackjackHandState.Playing&&h.Total<21?BlackjackHandState.Playing:BlackjackHandState.Stand;
                if(old==BlackjackHandState.Bust)h.Interference="BUSTから復活";
                else if(wasNatural)h.Interference="BJ消滅";
            }
        }

        private bool TryGroupAbility(int actor,BlackjackAbilityRule r,BlackjackAbilityOption option)
        {
            var choice=GroupChoices(actor,r).FirstOrDefault(x=>x.Option.Same(option));
            if(choice==null)return false;
            // 候補を再検証してから発動を記録。防御による失敗も正規の発動とする。
            Use(actor,choice.Rows.Length+"ハンドを対象に"+(r.Effect==BlackjackEffect.Reset?"再配牌":r.Effect==BlackjackEffect.Chaos?"大博打":"末尾札シャッフル"));
            var rows=ProtectGroup(actor,choice.Rows);
            if(rows.Length==0||r.Effect!=BlackjackEffect.Reset&&rows.Length<2)return true;

            var oldStates=rows.Select(x=>x.Hand.State).ToArray();
            var natural=rows.Select(x=>x.Hand.Natural).ToArray();
            if(r.Effect==BlackjackEffect.Reset)
            {
                // 全対象を先に捨て、同枚数を配り直す。部分実行・保険再判定は行わない。
                int[] counts=rows.Select(x=>x.Hand.Cards.Count).ToArray();
                foreach(var row in rows)
                {discard.AddRange(row.Hand.Cards);row.Hand.Cards.Clear();row.Hand.Overrides.Clear();}
                for(int i=0;i<rows.Length;i++)for(int k=0;k<counts[i];k++)rows[i].Hand.Cards.Add(deck.Draw());
            }
            else if(r.Effect==BlackjackEffect.Chaos)
            {
                int[] counts=rows.Select(x=>x.Hand.Cards.Count).ToArray();
                var cards=rows.SelectMany(x=>x.Hand.Cards).ToList();
                var overrides=rows.SelectMany(x=>x.Hand.Overrides).ToDictionary(x=>x.Key,x=>x.Value);
                ShuffleGroup(cards);int cursor=0;
                for(int i=0;i<rows.Length;i++)
                {
                    var h=rows[i].Hand;h.Cards.Clear();h.Overrides.Clear();
                    for(int k=0;k<counts[i];k++)
                    {
                        var c=cards[cursor++];h.Cards.Add(c);
                        if(overrides.TryGetValue(c.Id,out int adjusted))h.Overrides[c.Id]=adjusted;
                    }
                }
            }
            else
            {
                // 巴赫は固定席順。その他はランダム順で循環させ、元の末尾札は戻さない。
                var cycle=r.CharacterId=="bahe"?rows.OrderBy(x=>x.Seat).ThenBy(x=>x.Index).ToArray():rows.ToArray();
                if(r.CharacterId!="bahe")ShuffleGroup(cycle);
                var cards=cycle.Select(x=>x.Hand.Cards[x.Hand.Cards.Count-1]).ToArray();
                var overrides=cycle.SelectMany(x=>x.Hand.Overrides).ToDictionary(x=>x.Key,x=>x.Value);
                for(int i=0;i<cycle.Length;i++)
                {
                    var h=cycle[i].Hand;h.Overrides.Remove(cards[i].Id);
                    var c=cards[(i+1)%cards.Length];h.Cards[h.Cards.Count-1]=c;
                    if(overrides.TryGetValue(c.Id,out int adjusted))h.Overrides[c.Id]=adjusted;
                }
            }
            for(int i=0;i<rows.Length;i++)ApplyGroupState(rows[i],oldStates[i],natural[i],
                r.Effect==BlackjackEffect.Reset?"全札引き直し":r.Effect==BlackjackEffect.Chaos?"大博打で再配牌":"末尾札交換");

            // 他者の手番は再開せず、発動者の現在のハンドが終了した場合のみ次へ。
            if(Phase==BlackjackPhase.Player&&seats[actor].Current.State!=BlackjackHandState.Playing)AdvancePlayer(actor);
            return true;
        }

        /// <summary>CPU判断は公開札だけ。未知の再配牌結果や伏せ札を先読みしない。</summary>
        private bool TryCpuGroup(int actor,BlackjackAbilityRule r,BlackjackAbilityOption[] options)
        {
            var choices=GroupChoices(actor,r).ToArray();
            int value=seats[actor].Current.Total;
            if(r.Effect==BlackjackEffect.Scramble)
            {
                if(r.Dealer&&!GroupRows(false).Any(x=>x.Hand.Total>=Math.Max(18,value))||!r.Dealer&&value>16)return false;
                return TryAbility(actor,options[0]);
            }
            if(r.Effect==BlackjackEffect.Chaos&&!r.Dealer)
            {
                if(value>16&&!GroupRows(true).Any(x=>x.Seat!=actor&&x.Hand.Natural))return false;
                return TryAbility(actor,options[0]);
            }
            var best=choices.OrderByDescending(x=>x.Rows.Where(y=>!y.Hidden).Sum(y=>
                y.Hand.State==BlackjackHandState.Bust?-20:y.Hand.Natural?25:y.Hand.Total)).FirstOrDefault();
            if(best==null)return false;
            if(r.Dealer&&!best.Rows.Any(x=>!x.Hidden&&x.Hand.State!=BlackjackHandState.Bust&&x.Hand.Total>=Math.Max(18,value)))return false;
            if(!r.Dealer&&!best.Rows.Any(x=>!x.Hidden&&x.Hand.Total>=18)&&(int)seats[Dealer].Hand[0].Rank<10&&seats[Dealer].Hand[0].Rank!=CardRank.Ace)return false;
            return TryAbility(actor,best.Option);
        }
    }
}
