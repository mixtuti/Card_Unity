using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Seven
{
    public sealed partial class SevenMatch
    {
        private sealed class BondPair
        {
            public SevenBondRule Rule;
            public int A,B;
            public int[] Left=new int[2], Activated=new int[2], Points=new int[2];
            public int Index(int seat)=>seat==A?0:1;
            public int Other(int seat)=>seat==A?B:A;
            public bool Contains(int seat)=>A==seat||B==seat;
        }
        private readonly List<BondPair> pairs=new List<BondPair>();
        private void ConfigureBonds(SevenBondRule[] rr)
        {
            if(!rules.Bonds)return;
            foreach(var r in SevenBondRule.MergeDefaults(rr))
            {
                int a=Array.IndexOf(characters,r.First),b=Array.IndexOf(characters,r.Second);
                if(a<0||b<0||a==b||r.MaxUses<=0)continue;
                var p=new BondPair{Rule=r,A=a,B=b};p.Left[0]=p.Left[1]=Scaled(r.MaxUses);pairs.Add(p);
            }
        }
        public SevenBondStatus[] BondStatuses(int seat)=>pairs.Where(p=>p.Contains(seat)).Select(p=>
            new SevenBondStatus{Rule=p.Rule,Partner=p.Other(seat),Remaining=p.Left[p.Index(seat)],
                Activations=p.Activated[p.Index(seat)],Points=p.Points[p.Index(seat)]}).ToArray();
        private BondPair Bond(int seat,string id)=>pairs.Find(p=>p.Rule.Id==id&&p.Contains(seat));
        private bool HasBond(int seat,string id)=>Bond(seat,id)!=null;
        private bool BondReady(int seat,string id){var p=Bond(seat,id);return p!=null&&p.Left[p.Index(seat)]>0;}
        private bool SpendBond(int seat,string id,string detail)
        {
            var p=Bond(seat,id);if(p==null||p.Left[p.Index(seat)]<=0)return false;
            int i=p.Index(seat);p.Left[i]--;p.Activated[i]++;
            if(p.Rule.Shared){p.Left[1-i]--;p.Activated[1-i]++;}
            AddNotice(seat,"bond:"+id,p.Rule.DisplayName,detail,p.Other(seat));return true;
        }
        private void ResetBondRound()
        {
            foreach(var p in pairs){Array.Clear(p.Activated,0,2);Array.Clear(p.Points,0,2);}
            if(Round!=1)return;
            for(int i=0;i<SeatCount;i++)if(Is(i,"zhuangzhuang")&&skillState[i].Rule!=null&&BondReady(i,"knight"))
            {
                var r=Bond(i,"knight").Rule;
                if(SpendBond(i,"knight","固有能力 +"+r.Amount+"回"))skillState[i].Uses+=Math.Max(0,r.Amount);
            }
        }
        private bool TryGuardBond(int seat)
        {foreach(string id in new[]{"dragons","justice","justice48"})if(SpendBond(seat,id,"パス上限超過を防いだ！"))return true;return false;}
        private void ApplyPlacementBonds(int seat,int id)
        {
            var s=skillState[seat];
            void HealBond(string key,bool condition)
            {if(condition&&BondReady(seat,key)&&Heal(seat,Bond(seat,key).Rule.Amount))SpendBond(seat,key,"消費パスを回復！");}
            void PlaceBond(string key,Func<int,bool> condition)
            {
                if(!BondReady(seat,key)||seats[seat].CardCount==0)return;
                int x=FindCard(seat,v=>Real(v)&&NormalLegal(seat,v)&&condition(v));if(x<0)return;
                if(SpendBond(seat,key,CardLabel(x)+" を連携で追加配置！"))Put(seat,x);
            }
            bool end=Number(id)==1||Number(id)==13;
            HealBond("brothers",end);
            HealBond("cheer",BondReady(seat,"cheer")&&seats[seat].Passes>=Bond(seat,"cheer").Rule.Threshold);
            HealBond("snakeDragon",!Red(id));
            HealBond("fruit",(s.Suits&6)!=0&&(s.Suits&9)!=0);
            if(Red(id))PlaceBond("snakeBloom",x=>Suit(x)==Suit(id)&&Distance(x,id)==1);
            PlaceBond("yellowBro",x=>Number(x)==Number(id)&&Suit(x)!=Suit(id));
            if(end)PlaceBond("tigerRabbit",x=>true);
            if(seats[seat].CardCount==0)return;
            if(BondReady(seat,"primal")&&ActiveCount>=Bond(seat,"primal").Rule.SecondaryThreshold&&
                CountBits(s.Suits)>=Bond(seat,"primal").Rule.Threshold&&SpendBond(seat,"primal","手番方向を反転！"))Direction*=-1;
            if(BondReady(seat,"watchBird")&&s.Played>=Bond(seat,"watchBird").Rule.Threshold)
            {
                int q=NextSeat(seat);
                if(q>=0&&q!=seat&&seats[q].CardCount<=Bond(seat,"watchBird").Rule.SecondaryThreshold&&!s.Peeked.Contains(q)&&
                    SpendBond(seat,"watchBird","次の相手の手札を確認！（内容非公開）"))
                {s.Peeked.Add(q);s.IntelSeat=q;s.Intel=seats[q].CopyHand().Select(c=>c.Id).ToArray();}
            }
        }
        private void ApplyAfterBonds(int seat,int id,ref int skip)
        {
            if(BondReady(seat,"friends")&&seats[seat].CardCount<=Bond(seat,"friends").Rule.Threshold)
            {
                int x=FindCard(seat,v=>Real(v)&&NormalLegal(seat,v));
                if(x>=0&&SpendBond(seat,"friends",CardLabel(x)+" を連携で追加配置！"))Put(seat,x);
            }
            if(seats[seat].CardCount==0||skip!=seat)return;
            if((Number(id)==1||Number(id)==13)&&BondReady(seat,"chaos48")&&ActiveCount>=Bond(seat,"chaos48").Rule.Threshold)
            {
                int q=NextSeat(seat);if(q>=0&&q!=seat&&SpendBond(seat,"chaos48","次の手番を飛ばす！"))
                {ReleaseLocks(q);turnAllowed[q]=15;skip=q;}
            }
        }
        private void SettleBonds()
        {
            foreach(var p in pairs)
            {
                var r=p.Rule;if(!r.Shared||p.Left[0]<=0)continue;
                var a=seats[p.A];var b=seats[p.B];var x=skillState[p.A];var y=skillState[p.B];
                int best=Math.Min(a.Rank,b.Rank),worst=Math.Max(a.Rank,b.Rank);
                bool safe=!a.Eliminated&&!b.Eliminated&&worst<SeatCount,first=best==1,top=best<=r.Threshold;
                bool bothPass=x.Passed&&y.Passed,diamond=x.Diamond&&y.Diamond,used=x.Used&&y.Used;
                bool ok=false;
                switch(r.Id)
                {
                    case "reunion":ok=!first&&worst>SeatCount-r.Threshold;break;
                    case "judge":case "underworld":ok=used;break;
                    case "harvest":ok=diamond;break;
                    case "hospitality":ok=bothPass&&!a.Eliminated&&!b.Eliminated;break;
                    case "family":case "tanukiFriend":ok=first;break;
                    case "uncle":case "birdKing":ok=first&&safe;break;
                    case "gem":case "desertGreen":ok=diamond&&top;break;
                    case "desertRescue":ok=bothPass&&top;break;
                    case "tanukiAngel":ok=safe&&(x.Passed||y.Passed);break;
                    case "gardenWine":ok=used&&top;break;
                    case "fanClub":ok=bothPass&&first;break;
                    case "qilinBrother":ok=first&&!safe;break;
                    case "qilinPixiu":ok=diamond&&safe;break;
                }
                int amount=Math.Max(0,r.Amount);
                if(ok&&amount>0&&SpendBond(p.A,r.Id,"双方 +"+amount+"点！"))
                {a.Points+=amount;b.Points+=amount;a.RoundPoints+=amount;b.RoundPoints+=amount;p.Points[0]+=amount;p.Points[1]+=amount;}
            }
        }
    }
}
