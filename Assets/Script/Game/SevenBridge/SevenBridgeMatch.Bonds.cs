using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Abilities;
using Game.Cards;

namespace Game.SevenBridge
{
    [Serializable]
    public sealed class BridgeBondRule
    {
        public string Id, Name, First, Second, Description;
        public int MaxUses=1, Amount=1, MinTurns=3, MinHand=5;
        public static BridgeBondRule[] Defaults() => new[]
        {
            new BridgeBondRule { Id = "brothers", Name = "貔貅の絆", First = "tianlu", Second = "bixie", Description = "ドロー後に実物札1枚を山札と交換。", Amount = 1 },
            new BridgeBondRule { Id = "knight", Name = "騎士と花の約束", First = "zhuangzhuang", Second = "lizhi", Description = "壮壮の補給+1回・荔枝の黒化短縮。", Amount = 1 },
            new BridgeBondRule { Id = "dragons", Name = "龍猫兄弟の連携", First = "erliang", Second = "bajin", Description = "妨害無効化、または付け札後に追加捨て。", Amount = 1 },
            new BridgeBondRule { Id = "reunion", Name = "再会の誓い", First = "maomaolei", Second = "panhu", Description = "3自手番以降、手札5枚以上なら2枚交換。", Amount = 2 },
            new BridgeBondRule { Id = "friends", Name = "双尾と幻狐", First = "hetao", Second = "meimei", Description = "山札上2枚から1枚選んでドロー。", Amount = 2 },
            new BridgeBondRule { Id = "judge", Name = "地府の相棒", First = "diting", Second = "chugou", Description = "第1局の固有能力+1回。", Amount = 1 },
            new BridgeBondRule { Id = "harvest", Name = "福を呼ぶ便り", First = "fuzai", Second = "xiangtai", Description = "連番3枚以上公開後に追加捨て。", Amount = 1 },
            new BridgeBondRule { Id = "hospitality", Name = "鹿人店のおもてなし", First = "sibuxiang", Second = "tuye", Description = "7単独公開後に追加捨て。", Amount = 1 },
            new BridgeBondRule { Id = "family", Name = "小さな友の絆", First = "fuzai", Second = "hetao", Description = "同数字3枚以上公開後に追加捨て。", Amount = 1 },
            new BridgeBondRule { Id = "justice", Name = "正邪のせめぎ合い", First = "xiezhi", Second = "qiongqi", Description = "妨害無効化。", Amount = 1 },
            new BridgeBondRule { Id = "underworld", Name = "冥界のお守り", First = "diting", Second = "kuloumao", Description = "3自手番以降、捨て札と実物札1枚交換、または妨害無効化。", Amount = 1, MinHand = 2 },
            new BridgeBondRule { Id = "cheer", Name = "子供たちの声援", First = "xiaoshanque", Second = "chugou", Description = "3自手番以降、ドロー後手札6枚以上なら弱い札を交換。", Amount = 1, MinHand = 6 },
            new BridgeBondRule { Id = "snakeBloom", Name = "大蛇と彩花", First = "balingjun", Second = "yongye", Description = "赤マーク連番公開後に追加捨て。", Amount = 1 },
            new BridgeBondRule { Id = "snakeDragon", Name = "蛇龍の静寂", First = "balingjun", Second = "bahe", Description = "妨害無効化。", Amount = 1 },
            new BridgeBondRule { Id = "yellowBro", Name = "黄家の兄弟", First = "huangsi", Second = "huangwu", Description = "通常同数字公開後に追加捨て。", Amount = 1 },
            new BridgeBondRule { Id = "chaos48", Name = "穷奇48の突撃", First = "qiongdachang", Second = "qiongqi", Description = "3枚以上公開後に手番反転。", Amount = 1 },
            new BridgeBondRule { Id = "justice48", Name = "小さな正義", First = "xielanlan", Second = "xiezhi", Description = "数字・マーク等の妨害無効化。", Amount = 1 },
            new BridgeBondRule { Id = "watchBird", Name = "山神の見守り", First = "dafa", Second = "xiaoshanque", Description = "2自手番以降、次相手の手札5枚以下なら情報確認。", Amount = 1, MinTurns = 2, MinHand = 5 },
            new BridgeBondRule { Id = "uncle", Name = "孟極の家族", First = "jiazhutao", Second = "hetao", Description = "他者への付け札後に追加捨て。", Amount = 1 },
            new BridgeBondRule { Id = "primal", Name = "天地の調和", First = "dijiang", Second = "hundun", Description = "2自手番以降、上2枚から自動選択ドロー。", Amount = 1, MinTurns = 2 },
            new BridgeBondRule { Id = "tigerRabbit", Name = "猛虎と兎の絆", First = "zhanhu", Second = "tuye", Description = "7単独公開後に追加捨て。", Amount = 1 },
            new BridgeBondRule { Id = "fruit", Name = "果実の友情", First = "putao", Second = "lizhi", Description = "能力封印を防ぐ、または未公開でも赤札を付け札。", Amount = 1 },
            new BridgeBondRule { Id = "gem", Name = "招財宝珠", First = "tianlu", Second = "tubaoshu", Description = "ダイヤ含む組公開後に追加捨て。", Amount = 1 },
            new BridgeBondRule { Id = "desertGreen", Name = "砂漠を緑に", First = "shaguaizao", Second = "xiaoshanque", Description = "実物連番公開後に追加捨て。", Amount = 1 },
            new BridgeBondRule { Id = "desertRescue", Name = "砂嵐の救出", First = "shaguaizao", Second = "chugou", Description = "妨害無効化。", Amount = 1 },
            new BridgeBondRule { Id = "tanukiFriend", Name = "かけがえのない親友", First = "mu", Second = "xiangtai", Description = "他者への付け札後に追加捨て。", Amount = 1 },
            new BridgeBondRule { Id = "tanukiAngel", Name = "救いの天使", First = "mu", Second = "fuzai", Description = "7単独公開後に追加捨て。", Amount = 1 },
            new BridgeBondRule { Id = "gardenWine", Name = "不酔不帰", First = "yingzhao", Second = "sibuxiang", Description = "実物連番公開後に追加捨て。", Amount = 1 },
            new BridgeBondRule { Id = "birdKing", Name = "百鳥の王への声援", First = "fenghuang", Second = "bibi", Description = "絵札を含む組公開後に追加捨て。", Amount = 1 },
            new BridgeBondRule { Id = "fanClub", Name = "推し活仲間", First = "bibi", Second = "tuye", Description = "実物同数字組公開後に追加捨て。", Amount = 1 },
            new BridgeBondRule { Id = "qilinBrother", Name = "弟への想い", First = "sibuxiang-qilin", Second = "bixie", Description = "妨害無効化。", Amount = 1 },
            new BridgeBondRule { Id = "qilinPixiu", Name = "麒麟と貔貅の絆", First = "sibuxiang-qilin", Second = "tianlu", Description = "ダイヤ含む組公開後に追加捨て。", Amount = 1 },
        };
    }

    /// <summary>連携の試合中残数と局内発動数を各席で管理する。</summary>
    public sealed class BridgeBondState
    {
        public BridgeBondRule Rule { get; internal set; }
        public int Partner { get; internal set; }
        public int Remaining { get; internal set; }
        public int Count { get; internal set; }
    }
    public sealed partial class SevenBridgeMatch
    {
        private readonly List<BridgeBondState>[] bonds=Enumerable.Range(0,SeatCount).Select(_=>new List<BridgeBondState>()).ToArray();
        public IReadOnlyList<BridgeBondState> Bonds(int actor)=>bonds[actor].AsReadOnly();
        private void InitializeBonds(string[] ids,BridgeBondRule[] rules,bool enabled)
        {
            if(!enabled||ids==null||ids.Length!=SeatCount)return;
            var map=BridgeBondRule.Defaults().ToDictionary(x=>x.Id);
            if(rules!=null)foreach(var r in rules) if(r!=null&&!string.IsNullOrEmpty(r.Id))map[r.Id]=r;
            foreach(var r in map.Values)
                if(BondPairResolver.TryResolve(ids,r.First,r.Second,out int a,out int b))
                {
                    bonds[a].Add(new BridgeBondState{Rule=r,Partner=b,Remaining=Math.Max(0,r.MaxUses + (r.MaxUses>0 && r.Id!="knight" && r.Id!="judge"?Math.Max(0,(MaxRounds-1)/Math.Max(1,longMatchInterval))*Math.Max(0,longMatchBonus):0))});
                    bonds[b].Add(new BridgeBondState{Rule=r,Partner=a,Remaining=Math.Max(0,r.MaxUses + (r.MaxUses>0 && r.Id!="knight" && r.Id!="judge"?Math.Max(0,(MaxRounds-1)/Math.Max(1,longMatchInterval))*Math.Max(0,longMatchBonus):0))});
                }
        }
        private BridgeBondState Bond(int actor,string id)=>bonds[actor].FirstOrDefault(x=>x.Rule.Id==id&&x.Remaining>0);
        private bool SpendBond(int actor,string id,string detail)
        {
            var b=Bond(actor,id);if(b==null)return false;
            int old=b.Remaining--;b.Count++;
            notices.Enqueue(new AbilityActivation(Round,"bond:"+id,b.Rule.Name,actor,detail,b.Partner,new AbilityUsageChange(old,b.Remaining)));
            return true;
        }
        private void BeginBondRound()
        {
            for(int i=0;i<SeatCount;i++)
            {
                foreach(var b in bonds[i])b.Count=0;
                if(Round!=1||Rule(i)==null||Rule(i).Scope=="repeat")continue;
                string key=Rule(i).CharacterId=="zhuangzhuang"?"knight":"judge";
                var boost=Bond(i,key);
                if(boost!=null&&SpendBond(i,key,"固有能力の使用回数を追加"))skills[i].Left+=Math.Max(1,boost.Rule.Amount);
            }
        }
        private bool BondProtect(int actor,string kind)
        {
            string[] ids={"dragons","justice","underworld","snakeDragon","desertRescue","qilinBrother",kind=="seal"?"fruit":"justice48"};
            return ids.Any(id=>SpendBond(actor,id,"妨害を無効化"));
        }
        private bool FruitAttach(int actor,CardData c)=>c.IsValid&&!c.IsJoker&&c.IsRed&&skills[actor].Restriction!="seal"&&Bond(actor,"fruit")!=null;
        private void BondDrop(int actor,string id)
        {
            var b=Bond(actor,id); if(b==null||seats[actor].hand.Count<2)return;
            int n=Math.Max(1,b.Rule.Amount),used=0;
            while(used<n&&ExtraDrop(actor))used++;
            if(used>0)SpendBond(actor,id,used+"枚を追加で捨てた");
        }
        private void BondMeld(int actor,BridgeMeld m,CardData[] cards,bool special)
        {
            bool regular=!special&&cards.Length>=3, run=m.Kind==BridgeMeldKind.Run, set=m.Kind==BridgeMeldKind.Set, seven=m.Kind==BridgeMeldKind.Seven;
            bool real=cards.All(c=>!c.IsJoker);
            if(seven){BondDrop(actor,"hospitality");BondDrop(actor,"tanukiAngel");BondDrop(actor,"tigerRabbit");}
            if(regular&&run){BondDrop(actor,"harvest");if(real){BondDrop(actor,"desertGreen");BondDrop(actor,"gardenWine");}if(cards.Any(c=>!c.IsJoker&&c.IsRed))BondDrop(actor,"snakeBloom");}
            if(regular&&set){BondDrop(actor,"family");BondDrop(actor,"yellowBro");}
            if(set&&real)BondDrop(actor,"fanClub");
            if(cards.Any(c=>!c.IsJoker&&(int)c.Rank>=11))BondDrop(actor,"birdKing");
            if(cards.Any(c=>!c.IsJoker&&c.Suit==CardSuit.Diamonds)){BondDrop(actor,"qilinPixiu");BondDrop(actor,"gem");}
            if(cards.Length>=3&&seats[actor].hand.Count>0&&SpendBond(actor,"chaos48","手番順反転"))direction*=-1;
        }
        private bool BondDraw(int actor,out CardData card)
        {
            var b=Bond(actor,"primal");
            if(b!=null&&skills[actor].Clock>=b.Rule.MinTurns&&deck.RemainingCount>=2)
            {
                var best=deck.Peek(2).OrderByDescending(c=>Weight(actor,c)).First();
                deck.TryTake(best.Id,out card);SpendBond(actor,"primal","上2枚からドロー");return true;
            }
            card=default;return false;
        }
        private void AfterBondDraw(int actor)
        {
            var b=Bond(actor,"cheer");
            if(b!=null&&skills[actor].Clock>=b.Rule.MinTurns&&seats[actor].hand.Count>=b.Rule.MinHand&&WeakExchange(actor))SpendBond(actor,"cheer","弱い札を交換");
            b=Bond(actor,"watchBird");
            if(b!=null&&skills[actor].Clock>=b.Rule.MinTurns&&seats[NextSeat].hand.Count<=b.Rule.MinHand)
            {
                skills[actor].IntelTarget=NextSeat; skills[actor].Intel=string.Join(" / ",seats[NextSeat].hand.Select(x=>x.ToString()));
                SpendBond(actor,"watchBird","次の相手の手札を確認（内容は非公開）");
            }
        }
        public BridgeAbilityOption[] BondOptions(int actor,IEnumerable<int> ids,bool showPrivate=false)
        {
            var list=new List<BridgeAbilityOption>();
            if(actor!=Turn||(Phase!=BridgePhase.Draw&&Phase!=BridgePhase.Play)||skills[actor].Restriction=="seal")return list.ToArray();
            var cards=Selected(actor,ids);
            for(int j=0;j<bonds[actor].Count;j++)
            {
                var b=bonds[actor][j]; if(b.Remaining<=0)continue;
                string id=b.Rule.Id; int n=Math.Max(1,b.Rule.Amount);
                if(id=="friends"&&Phase==BridgePhase.Draw&&deck.RemainingCount>=n)
                    for(int k=0;k<Math.Min(10,n);k++) list.Add(new BridgeAbilityOption(j*100+k,b.Rule.Name+" / "+(showPrivate?deck.Peek(1,k)[0].ToString():"候補"+(k+1))));
                if(Phase!=BridgePhase.Play||cards.Any(c=>c.IsJoker))continue;
                if((id=="brothers"||id=="reunion")&&cards.Length==n&&deck.RemainingCount>=n&&(id=="brothers"||skills[actor].Clock>=b.Rule.MinTurns&&seats[actor].hand.Count>=b.Rule.MinHand))
                    list.Add(new BridgeAbilityOption(j*100,b.Rule.Name+" / "+n+"枚交換"));
                if(id=="underworld"&&skills[actor].Clock>=b.Rule.MinTurns&&seats[actor].hand.Count>=b.Rule.MinHand&&cards.Length==1&&discard.Count>0)
                    list.Add(new BridgeAbilityOption(j*100,b.Rule.Name+" / 捨て札交換"));
            }
            return list.ToArray();
        }
        public bool ActivateBond(int actor,IEnumerable<int> ids,int choice)
        {
            if(!BondOptions(actor,ids).Any(o=>o.Choice==choice))return false;
            var b=bonds[actor][choice/100]; var hand=seats[actor].hand; var cards=Selected(actor,ids); string id=b.Rule.Id;
            if(id=="friends")
            {
                var top=deck.Peek(Math.Max(1,b.Rule.Amount)); var c=top[choice%100];deck.TryTake(c.Id,out _);
                var unused=top.Where(x=>x.Id!=c.Id).ToArray();deck.ReorderTop(deck.Peek(deck.RemainingCount).Skip(unused.Length).Concat(unused).ToArray());
                hand.Add(c);Phase=BridgePhase.Play;
            }
            else if(id=="underworld")
            {
                var c=discard[discard.Count-1];discard.RemoveAt(discard.Count-1);discard.Add(cards[0]);hand.Remove(cards[0]);hand.Add(c);
            }
            else foreach(var c in cards){hand.Remove(c);discard.Add(c);deck.TryDraw(out var x);hand.Add(x);}
            Sort(seats[actor]);ClearIntel(actor);SpendBond(actor,id,"連携能力発動");Message=b.Rule.Name;return true;
        }
        private bool CpuBond(int actor)
        {
            var weak=seats[actor].hand.Where(c=>!c.IsJoker).OrderBy(c=>Weight(actor,c)).ToArray();
            foreach(var b in bonds[actor].Where(x=>x.Remaining>0))
            {
                var cards=weak.Take(b.Rule.Id=="friends"?0:Math.Max(1,b.Rule.Amount)).Select(c=>c.Id).ToArray();
                int j=bonds[actor].IndexOf(b);
                var options=BondOptions(actor,cards).Where(o=>o.Choice/100==j).ToArray();
                if(options.Length==0)continue;
                int value=options[0].Choice;
                if(b.Rule.Id=="friends")value=options.OrderByDescending(o=>Weight(actor,deck.Peek(1,o.Choice%100)[0])).First().Choice;
                if(b.Rule.Id=="underworld"&&Weight(actor,discard[discard.Count-1])<=Weight(actor,weak[0]))continue;
                return ActivateBond(actor,cards,value);
            }
            return false;
        }
    }
}
