using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Abilities;
using Game.Cards;

namespace Game.SevenBridge
{
    /// <summary>選択可能な任意能力の選択肢。非公開の表示文字列は要求した席だけに返す。</summary>
    public sealed class BridgeAbilityOption
    {
        public int Choice { get; }
        public string Label { get; }
        public BridgeAbilityOption(int choice, string label) { Choice = choice; Label = label; }
    }

    public sealed partial class SevenBridgeMatch
    {
        // 局をまたぐ回数と、手番ごとの予約・制限を分離する。
        private sealed class SkillState
        {
            public BridgeAbilityRule Rule;
            public int Left, Clock, RecoverAt, DarkUntil, MeldCount, Stalled, Offerings, Count, Recoveries, Gained, Spent;
            public int RewardIndex = -1, RewardTurn, Recall = -1, LastDiscard = -1;
            public bool Used, Progress;
            public string Restriction, Intel;
            public int Value, IntelTarget = -1;
            public readonly HashSet<int> Seen = new HashSet<int>();
            public readonly HashSet<BridgeMeldKind> ShortKinds = new HashSet<BridgeMeldKind>();
        }
        private readonly SkillState[] skills = Enumerable.Range(0, SeatCount).Select(_ => new SkillState()).ToArray();
        private readonly Queue<AbilityActivation> notices = new Queue<AbilityActivation>();
        
        private int direction = 1, longMatchInterval = 8, longMatchBonus = 1;
        private int NextSeat => (Turn + direction + SeatCount) % SeatCount;
        // 非公開メルドの表示可否はホスト上で判定する。
        public bool OnlineCanRevealMeld(int owner,int index,int viewer)
        {
            var m=seats[owner].melds[index];
            return owner==viewer || (!m.PrivateForever && m.PrivateUntil<=skills[owner].Clock);
        }
        public BridgeAbilityRule Rule(int actor) => skills[actor].Rule;
        public int ActivationCount(int actor) => skills[actor].Count;
        public int RecoveryCount(int actor) => skills[actor].Recoveries;
        public int ResourceGained(int actor) => skills[actor].Gained;
        public int ResourceSpent(int actor) => skills[actor].Spent;
        public bool IsBlackened(int actor) => Rule(actor)?.CharacterId == "lizhi" && skills[actor].Clock < skills[actor].DarkUntil;
        public bool TryTakeAbility(out AbilityActivation value)
        {
            if (notices.Count == 0) { value = null; return false; }
            value = notices.Dequeue(); return true;
        }
        private int Capacity(BridgeAbilityRule r) => Math.Max(0, r.MaxUses + (r.Scope == "match" ? Math.Max(0, (MaxRounds - 1) / Math.Max(1, longMatchInterval)) * Math.Max(0, longMatchBonus) : 0));
        private void InitializeSkills(string[] ids, BridgeAbilityRule[] rules, bool enabled)
        {
            if (!enabled || ids == null || ids.Length != SeatCount) return;
            var map = BridgeAbilityRule.Merge(rules).ToDictionary(r => r.CharacterId);
            for (int i = 0; i < SeatCount; i++) if (map.TryGetValue(ids[i], out var rule))
            {
                skills[i].Rule = rule; skills[i].Left = Capacity(rule);
            }
        }
        private void BeginAbilityRound()
        {
            direction = 1; notices.Clear();
            foreach (var s in skills)
            {
                if (s.Rule == null) continue;
                if (s.Rule.Scope != "match") s.Left = Capacity(s.Rule);
                s.Clock = s.RecoverAt = s.DarkUntil = s.MeldCount = s.Stalled = s.Offerings = s.Count = s.Recoveries = s.Gained = s.Spent = 0;
                s.RewardIndex = s.Recall = s.LastDiscard = s.IntelTarget = -1; s.RewardTurn = 0;
                s.Used = s.Progress = false; s.Restriction = s.Intel = null; s.Seen.Clear();
                if (Round == 1 || s.Rule.Scope != "match") s.ShortKinds.Clear();
            }
            BeginBondRound(); BeginAbilityTurn(Turn);
        }
        private void BeginAbilityTurn(int actor)
        {
            var s = skills[actor]; s.Clock++; s.Used = s.Progress = false; s.MeldCount = 0;
            var r = s.Rule;
            if (r == null) return;
            if (r.Scope == "recharge" && s.Left == 0 && s.RecoverAt > 0 && s.Clock >= s.RecoverAt)
            {
                int old = s.Left; s.Left++; s.Recoveries++; s.RecoverAt = 0;
                notices.Enqueue(new AbilityActivation(Round, "bridge:" + r.CharacterId, r.Name, actor, "能力回復", usage: new AbilityUsageChange(old,s.Left), kind: AbilityNotificationKind.Recovery));
            }
            if (r.CharacterId == "xielanlan" && s.Stalled >= Math.Max(1,r.MinTurns) && Available(actor) && Song(actor)) Use(actor,"静かな歌声：停滞から回復");
        }
        private bool Available(int actor) => Rule(actor) != null && (Rule(actor).Scope == "repeat" || skills[actor].Left > 0);
        private bool ManualReady(int actor)
        {
            var s = skills[actor]; var r = s.Rule;
            return actor == Turn && (Phase == BridgePhase.Draw || Phase == BridgePhase.Play) && r != null && r.Manual &&
                Available(actor) && !s.Used && s.Restriction != "seal" && seats[actor].hand.Count >= r.MinHand && s.Clock >= r.MinTurns;
        }
        private void Use(int actor, string detail, bool manual = false)
        {
            var s = skills[actor]; var r = s.Rule;
            int? before = r.Scope == "repeat" ? (int?)null : s.Left;
            if (before.HasValue) s.Left--;
            if (r.Scope == "recharge" && s.Left == 0) s.RecoverAt = s.Clock + Math.Max(1,r.RestTurns) + 1;
            if (manual) s.Used = true;
            s.Count++;
            notices.Enqueue(new AbilityActivation(Round, "bridge:" + r.CharacterId, r.Name, actor, detail,
                usage: new AbilityUsageChange(before,before.HasValue ? (int?)s.Left : null)));
        }
        public string AbilityStatus(int actor)
        {
            var s = skills[actor]; var r = s.Rule;
            if (r == null) return RestrictionText(s);
            string left = r.Scope == "repeat" ? "手番毎" : "残り " + s.Left + "回" + (r.Scope == "match" ? "/試合" : r.Scope == "round" ? "/局" : "（回復式）");
            if (r.Effect == "offering") left = "賽銭 " + s.Offerings;
            if (r.Scope == "recharge" && s.Left == 0) left += " / 回復まで" + Math.Max(0,s.RecoverAt-s.Clock-1) + "手番休息";
            return left + (s.Used ? " / 使用済" : "") + (s.Restriction == null ? "" : " / "+RestrictionText(s)) + (IsBlackened(actor) ? " / 黒化" : "");
        }
        private static string RestrictionText(SkillState s)
        {
            switch(s.Restriction)
            {
                case "seal": return "能力封印";
                case "attachBan": return "付け札禁止";
                case "meldLimit": return "公開1組まで";
                case "rank": return "捨て札指定 "+s.Value;
                case "meldRank": return "公開数字 "+s.Value;
                case "suit": return "マーク縛り "+((CardSuit)s.Value);
                default: return "";
            }
        }
        public string PrivateIntel(int actor) => skills[actor].Intel ?? "";
        private void ClearIntel(int changed)
        {
            for (int i=0;i<SeatCount;i++) if (i==changed || skills[i].IntelTarget==changed)
            { skills[i].Intel = null; skills[i].IntelTarget = -1; }
        }
        private int Weight(int actor, CardData c) => c.IsJoker ? 100 : ((int)c.Rank == 7 ? 5 : 0) +
            seats[actor].hand.Count(x => x.Id != c.Id && !x.IsJoker && (x.Rank == c.Rank || x.Suit == c.Suit && Math.Abs((int)x.Rank-(int)c.Rank)<=2));
        private CardData Weak(int actor) => seats[actor].hand.Where(c=>!c.IsJoker && DropAllowed(actor,c)).OrderBy(c=>Weight(actor,c)).ThenByDescending(c=>(int)c.Rank).FirstOrDefault();
        private bool ExtraDrop(int actor)
        {
            if (seats[actor].hand.Count < 2) return false;
            var c = Weak(actor); if (!c.IsValid) return false;
            seats[actor].hand.Remove(c); discard.Add(c); ClearIntel(actor); return true;
        }
        private bool WeakExchange(int actor)
        {
            if (seats[actor].hand.Count == 0 || deck.IsEmpty) return false;
            var c = Weak(actor); if (!c.IsValid || !deck.TryDraw(out var added)) return false;
            seats[actor].hand.Remove(c); seats[actor].hand.Add(added); discard.Add(c); Sort(seats[actor]); ClearIntel(actor); return true;
        }
        private bool Song(int actor)
        {
            if(seats[actor].hand.Count==0||!deck.TryDraw(out var added))return false;
            var p=seats[actor];p.hand.Add(added);
            var weak=Weak(actor);
            if(!weak.IsValid){p.hand.Remove(added);deck.ReturnToTop(added);return false;}
            p.hand.Remove(weak);discard.Add(weak);Sort(p);ClearIntel(actor);return true;
        }
        private bool DropAllowed(int actor,CardData c)
        {
            var s=skills[actor];
            return s.Restriction!="rank" || !seats[actor].hand.Any(x=>!x.IsJoker&&(int)x.Rank==s.Value) || !c.IsJoker&&(int)c.Rank==s.Value;
        }
        private bool MeldAllowed(int actor,CardData[] cards)
        {
            var s=skills[actor];
            return (s.Restriction!="suit" || cards.All(c=>c.IsJoker||(int)c.Suit==s.Value)) &&
                (s.Restriction!="meldRank" || cards.Any(c=>!c.IsJoker&&(int)c.Rank==s.Value));
        }
        private bool MeldLimit(int actor) => skills[actor].Restriction=="meldLimit" && skills[actor].MeldCount>=1;
        private BridgeMeld JudgeNormal(int actor, CardData[] cards)
        {
            if (!MeldAllowed(actor,cards) || MeldLimit(actor)) return null;
            if (Rule(actor)?.Effect=="risk")
            {
                if (cards.Length==1) return null;
                if (cards.Length==2 && cards.All(c=>!c.IsJoker) && cards[0].Rank==cards[1].Rank)
                    return BridgeMeld.Special(BridgeMeldKind.Set,cards);
            }
            return BridgeMeld.Judge(cards);
        }
        private BridgeMeld JudgeShort(int actor, CardData[] c)
        {
            var r=Rule(actor);
            if (c.Any(x=>x.IsJoker) || !MeldAllowed(actor,c) || MeldLimit(actor)) return null;
            BridgeMeld m=null;
            if (c.Length==3)
            {
                if (r.Kind=="star" && c.Select(x=>x.Rank).Distinct().Count()==3 && c.Max(x=>(int)x.Rank)-c.Min(x=>(int)x.Rank)==2 ||
                    r.Kind=="cloudRun" && c.Select(x=>x.Suit).Distinct().Count()==1 && c.Select(x=>(int)x.Rank).OrderBy(x=>x).SequenceEqual(new[]{1,2,13}))
                    m=BridgeMeld.Special(BridgeMeldKind.Chaos,c);
            }
            if (c.Length==2)
            {
                var a=c[0]; var b=c[1]; int diff=Math.Abs((int)a.Rank-(int)b.Rank);
                if (r.Kind=="chaos" && (r.CharacterId=="qiongdachang" ? a.Suit==b.Suit && diff>=Math.Max(1,r.Amount) : a.Suit!=b.Suit && diff>=Math.Max(1,r.Amount)))
                    m=BridgeMeld.Special(BridgeMeldKind.Chaos,c);
                else if ((r.Kind=="set"||r.Kind=="any") && diff==0 && (r.Rank==0||(int)a.Rank==r.Rank) && (r.CharacterId!="kingin"||a.IsRed!=b.IsRed))
                    m=BridgeMeld.Special(BridgeMeldKind.Set,c);
                else if ((r.Kind=="run"||r.Kind=="any") && diff==1 && a.Suit==b.Suit && (r.Suit==0||(int)a.Suit==r.Suit))
                    m=BridgeMeld.Special(BridgeMeldKind.Run,c);
            }
            if (m!=null && r.CharacterId=="taowu" && skills[actor].ShortKinds.Contains(m.Kind)) return null;
            return m;
        }
        private bool Restrict(int actor,int target,string kind,int value)
        {
            var s=skills[target]; var r=s.Rule;
            if (s.Restriction!=null) return false;
            if (r?.Effect=="protect" && Available(target) && !IsBlackened(target))
            {
                if (r.CharacterId=="lizhi") s.DarkUntil=s.Clock+3;
                if (r.CharacterId=="xielanlan") Song(target);
                if (r.CharacterId=="kuloumao")
                {
                    var cards=seats[actor].hand.Where(c=>!c.IsJoker).ToArray();
                    if (cards.Length>0) { s.IntelTarget=actor; s.Intel=cards[random.Next(cards.Length)].ToString(); }
                }
                Use(target,"妨害を無効化"); return true;
            }
            if(BondProtect(target,kind))return true;
            s.Restriction=kind; s.Value=value; return true;
        }
        private (int index, CardData take, CardData a, CardData b, BridgeMeld meld) Rebuild(int actor)
        {
            var p=seats[actor];
            if (skills[actor].Restriction=="attachBan") return (-1,default,default,default,null);
            for(int i=0;i<p.melds.Count;i++)
            {
                var m=p.melds[i]; if (m.Kind!=BridgeMeldKind.Set&&m.Kind!=BridgeMeldKind.Run) continue;
                foreach(var c in m.Cards.Where(c=>!c.IsJoker))
                {
                    var basis=BridgeMeld.Judge(m.Cards.Where(x=>x.Id!=c.Id)); if(basis==null||basis.Kind!=m.Kind||m.WildAs.IsValid && !basis.WildAs.Equals(m.WildAs)) continue;
                    foreach(var a in p.hand.Where(x=>!x.IsJoker))
                    foreach(var b in p.hand.Where(x=>!x.IsJoker&&x.Id!=a.Id))
                    {
                        if(!MeldAllowed(actor,new[]{a,b})) continue;
                        var n=basis.Attach(a)?.Attach(b);
                        if(n!=null) return (i,c,a,b,n);
                    }
                }
            }
            return (-1,default,default,default,null);
        }
        public BridgeAbilityOption[] AbilityOptions(int actor,IEnumerable<int> ids,bool showPrivate=false)
        {
            var list=new List<BridgeAbilityOption>();
            if(actor<0||actor>=SeatCount||!ManualReady(actor)) return list.ToArray();
            var r=Rule(actor); var s=skills[actor]; var c=Selected(actor,ids); var p=seats[actor]; int next=NextSeat;
            void Add(int value,string label)=>list.Add(new BridgeAbilityOption(value,label));
            if (r.Effect=="swapTop" && Phase==BridgePhase.Draw && !deck.IsEmpty && discard.Count>0) Add(0,"山札と捨て札を交換");
            if ((r.Effect=="drawChoose"||r.Effect=="peek") && Phase==BridgePhase.Draw && deck.RemainingCount>=2)
            {
                var top=deck.Peek(Math.Max(2,r.Amount));
                if(r.Effect=="peek") { Add(0,"順序維持"+(showPrivate?" "+string.Join(" / ",top.Select(x=>x.ToString())):"")); Add(1,"上2枚を入れ替える"); }
                else for(int i=0;i<top.Length;i++) Add(i,i==1&&r.CharacterId=="xiangtai"?"底へ送り次を引く":"引く "+(showPrivate?top[i].ToString():"候補"+(i+1)));
            }
            if(Phase!=BridgePhase.Play) return list.ToArray();
            switch(r.Effect)
            {
                case "intel":
                    for(int i=0;i<SeatCount;i++) if(i!=actor&&!s.Seen.Contains(i)&&seats[i].hand.Count>0) Add(i,"席"+(i+1)+"の情報を確認"); break;
                case "redraw":
                    if(c.Length==Math.Max(1,r.Amount)&&deck.RemainingCount>=Math.Max(r.Amount,r.CharacterId=="jiazhutao"?3:1)&&(r.CharacterId!="jiazhutao"||s.Stalled>=Math.Max(1,r.MinTurns))) Add(0,c.Length+"枚交換"); break;
                case "reclaimChoice":
                case "reclaim":
                    if(c.Length==1&&discard.Count>0&&(r.Effect!="reclaimChoice"||!c[0].IsJoker)&&(!r.RequirePair||p.hand.Where(x=>!x.IsJoker).GroupBy(x=>x.Rank).Any(g=>g.Count()>=2)))
                        for(int i=0;i<Math.Min(discard.Count,r.Effect=="reclaimChoice"?Math.Max(1,r.Amount):1);i++) Add(i,"回収 "+discard[discard.Count-1-i]); break;
                case "swap":
                    if(c.Length==1&&!c[0].IsJoker)
                        for(int i=0;i<SeatCount;i++) if(i!=actor&&(r.CharacterId=="huangsi"||i==next)&&seats[i].hand.Any(x=>!x.IsJoker)) Add(i,"席"+(i+1)+"と交換"); break;
                case "short": case "shortRisk":
                    if(JudgeShort(actor,c)!=null) Add(0,"特殊組を公開"); break;
                case "sealSkill": case "attachBan":
                    if(skills[next].Restriction==null) Add(0,"次の相手を妨害"); break;
                case "publicRank":
                    if(skills[next].Restriction==null) foreach(int rank in Enumerable.Range(0,SeatCount).SelectMany(i=>seats[i].melds.Where((m,j)=>OnlineCanRevealMeld(i,j,actor))).SelectMany(x=>x.Cards).Where(x=>!x.IsJoker).Select(x=>(int)x.Rank).Distinct().OrderBy(x=>x)) Add(rank,"数字 "+rank+" を指定"); break;
                case "forceDiscard": case "suitLock": case "rankMeld":
                    if(c.Length==1&&!c[0].IsJoker&&skills[next].Restriction==null) Add(r.Effect=="suitLock"?(int)c[0].Suit:(int)c[0].Rank,"次の相手に "+c[0]+" を指定"); break;
                case "rebuild":
                    if(Rebuild(actor).meld!=null) Add(0,"組を再構築"); break;
            }
            return list.ToArray();
        }
        public bool ActivateAbility(int actor,IEnumerable<int> ids,int choice)
        {
            if(actor<0||actor>=SeatCount)return false;
            var requested=ids?.ToArray()??Array.Empty<int>();
            var c=Selected(actor,requested); if(c.Length!=requested.Length)return false;
            if(!AbilityOptions(actor,c.Select(x=>x.Id)).Any(x=>x.Choice==choice)) return false;
            var s=skills[actor]; var r=s.Rule; var p=seats[actor];
            string detail="能力発動";
            switch(r.Effect)
            {
                case "drawChoose":
                    var top=deck.Peek(Math.Max(2,r.Amount)); var chosen=top[choice]; deck.TryTake(chosen.Id,out _);
                    var unused=top.Where(x=>x.Id!=chosen.Id).ToArray();
                    if(r.CharacterId=="dijiang") deck.ReorderTop(unused.OrderByDescending(x=>Weight(actor,x)).ToArray());
                    else deck.ReorderTop(deck.Peek(deck.RemainingCount).Skip(unused.Length).Concat(unused).ToArray());
                    p.hand.Add(chosen); Sort(p); ClearIntel(actor); Phase=BridgePhase.Play; detail="選んだ札をドロー"; break;
                case "peek":
                    if(choice==1) deck.ReorderTop(deck.Peek(2).Reverse().ToArray());
                    s.Intel=string.Join(" / ",deck.Peek(Math.Max(2,r.Amount)).Select(x=>x.ToString())); detail="山札を確認（内容は非公開）"; break;
                case "swapTop":
                    deck.TryDraw(out var old); var last=discard[discard.Count-1]; discard[discard.Count-1]=old;
                    // 回収札を山札先頭へ。追加順はCardDeckの専用メソッドを使用。
                    deck.ReturnToTop(last); detail="山札と捨て札の先頭を交換"; break;
                case "intel":
                    s.Seen.Add(choice); s.IntelTarget=choice;
                    var other=seats[choice].hand;
                    s.Intel=r.CharacterId=="diting"?string.Join(" / ",NormalKinds(other)):string.Join(" / ",other.Where(x=>!x.IsJoker).OrderBy(_=>random.Next()).Take(Math.Max(1,r.Amount)).Select(x=>x.ToString()));
                    if(string.IsNullOrEmpty(s.Intel)) s.Intel="公開可能な組なし";
                    detail="相手の情報を確認（内容は非公開）"; break;
                case "redraw":
                    var picks=deck.Peek(r.CharacterId=="jiazhutao"?Math.Max(3,c.Length):c.Length);
                    if(r.CharacterId=="jiazhutao") picks=picks.OrderByDescending(x=>Weight(actor,x)).Take(c.Length).ToArray();
                    foreach(var x in c) { p.hand.Remove(x); discard.Add(x); }
                    foreach(var x in picks) { deck.TryTake(x.Id,out _); p.hand.Add(x); }
                    Sort(p); ClearIntel(actor); detail=c.Length+"枚交換"; break;
                case "reclaim": case "reclaimChoice":
                    int ix=discard.Count-1-choice; var rec=discard[ix]; discard.RemoveAt(ix); discard.Add(c[0]);
                    p.hand.Remove(c[0]); p.hand.Add(rec); Sort(p); ClearIntel(actor); detail="捨て札と交換"; break;
                case "swap":
                    var target=seats[choice]; var real=target.hand.Where(x=>!x.IsJoker).ToArray(); var xcard=real[random.Next(real.Length)];
                    p.hand.Remove(c[0]); p.hand.Add(xcard); target.hand.Remove(xcard); target.hand.Add(c[0]); Sort(p); Sort(target);
                    ClearIntel(actor); ClearIntel(choice); detail="相手と実物札を交換"; break;
                case "short": case "shortRisk":
                    var meld=JudgeShort(actor,c);
                    if(r.CharacterId=="taowu") s.ShortKinds.Add(meld.Kind);
                    if(r.CharacterId=="xiaoshanque") meld.PrivateUntil=s.Clock+1;
                    if(r.CharacterId=="suanni") meld.PrivateForever=true;
                    if(r.CharacterId=="balingjun") { s.RewardIndex=p.melds.Count; s.RewardTurn=s.Clock+1; }
                    Use(actor,c.Length+"枚特殊公開",true); Publish(actor,c,meld,true); return true;
                case "rebuild":
                    var t=Rebuild(actor); p.melds[t.index]=t.meld; p.hand.Remove(t.a); p.hand.Remove(t.b); p.hand.Add(t.take); Sort(p); s.Progress=true; ClearIntel(actor);
                    Use(actor,"1枚回収・2枚付け直し",true); CheckWin(actor); return true;
                default:
                    string kind=r.Effect=="sealSkill"?"seal":r.Effect=="attachBan"?"attachBan":r.Effect=="suitLock"?"suit":r.Effect=="rankMeld"?"meldRank":"rank";
                    Use(actor,"次の相手に妨害を予約",true); Restrict(actor,NextSeat,kind,choice); Message="妨害を予約しました"; return true;
            }
            Use(actor,detail,true); Message=detail; return true;
        }
        private IEnumerable<string> NormalKinds(List<CardData> cards)
        {
            var set=new HashSet<BridgeMeldKind>();
            foreach(var group in Groups(cards,3)) {var m=BridgeMeld.Judge(group);if(m!=null)set.Add(m.Kind);}
            if(cards.Any(x=>(int)x.Rank==7))set.Add(BridgeMeldKind.Seven);
            return set.Select(x=>x==BridgeMeldKind.Run?"連番":x==BridgeMeldKind.Set?"セット":"7単独");
        }
        private static IEnumerable<CardData[]> Groups(IReadOnlyList<CardData> cards,int n,int start=0)
        {
            if(n==0){yield return Array.Empty<CardData>();yield break;}
            for(int i=start;i<=cards.Count-n;i++) foreach(var rest in Groups(cards,n-1,i+1)) yield return new[]{cards[i]}.Concat(rest).ToArray();
        }
        private bool CpuAbility(int actor)
        {
            if(!ManualReady(actor))return false;
            var r=Rule(actor); var p=seats[actor]; var s=skills[actor];
            IEnumerable<CardData[]> candidates=new[]{Array.Empty<CardData>()};
            if(r.Effect=="redraw") candidates=new[]{p.hand.OrderBy(x=>Weight(actor,x)).Take(Math.Max(1,r.Amount)).ToArray()};
            else if(r.Effect=="short"||r.Effect=="shortRisk") candidates=Groups(p.hand,r.Kind=="star"||r.Kind=="cloudRun"?3:2);
            else if(new[]{"reclaim","reclaimChoice","swap","forceDiscard","suitLock","rankMeld"}.Contains(r.Effect)) candidates=p.hand.OrderBy(x=>Weight(actor,x)).Select(x=>new[]{x});
            foreach(var candidate in candidates)
            {
                var opt=AbilityOptions(actor,candidate.Select(x=>x.Id)); if(opt.Length==0)continue;
                int choice=opt[0].Choice;
                if(r.Effect=="drawChoose") choice=opt.OrderByDescending(o=>Weight(actor,deck.Peek(1,o.Choice)[0])).First().Choice;
                if(r.Effect=="peek") choice=Weight(actor,deck.Peek(1,1)[0])>Weight(actor,deck.Peek(1)[0])?1:0;
                if(r.Effect=="reclaim"||r.Effect=="reclaimChoice")
                {
                    choice=opt.OrderByDescending(o=>Weight(actor,discard[discard.Count-1-o.Choice])).First().Choice;
                    if(Weight(actor,discard[discard.Count-1-choice])<=Weight(actor,candidate[0])) continue;
                }
                return ActivateAbility(actor,candidate.Select(x=>x.Id),choice);
            }
            return false;
        }
        private bool CanEarlyAttach(int actor)=>Rule(actor)?.Effect=="earlyAttach" && Available(actor)&&!skills[actor].Used&&skills[actor].Restriction!="seal";
        private bool AttachAllowed(int actor,int owner,BridgeMeld m,CardData c)
        {
            var s=skills[actor];
            return s.Restriction!="attachBan" && MeldAllowed(actor,new[]{c}) &&
                (owner==actor||(!m.PrivateForever&&m.PrivateUntil<=skills[owner].Clock&&Rule(actor)?.Effect!="shortRisk"));
        }
        private void Publish(int actor,CardData[] c,BridgeMeld m,bool special)
        {
            var s=skills[actor]; var p=seats[actor]; var r=s.Rule;
            TrackHumanPublic(actor,c,m);
            if(actor==0)
            {
                if(m.Kind==BridgeMeldKind.Set)HumanSetCount++;
                if(m.Kind==BridgeMeldKind.Run){HumanRunCount++;if(c.Length>=5)HumanLongRunCount++;}
                if(m.Kind==BridgeMeldKind.Seven)HumanSevenCount++;
                if(c.Any(x=>x.IsJoker))HumanJokerMeldCount++;
                if(special)HumanSpecialMeldCount++;
            }
            p.melds.Add(m); p.hand.RemoveAll(x=>c.Contains(x)); s.Progress=true; s.MeldCount++; ClearIntel(actor);
            Message="組を公開："+string.Join(" ",m.Cards);
            if(!special&&r?.Effect=="risk"&&c.Length==2) Use(actor,"実物2枚組を公開");
            if(special&&r?.CharacterId=="qishiqi") ExtraDrop(actor);
            if(Available(actor)&&p.hand.Count>0)
            {
                if(!special&&c.Length>=3&&r.Effect=="meldLimit"&&c.Any(x=>!x.IsJoker&&(int)x.Rank>=11)&&Restrict(actor,NextSeat,"meldLimit",1)) Use(actor,"次の相手の公開組数を制限");
                if(!special&&c.Length>=3&&r.Effect=="faceDiscard"&&c.Any(x=>!x.IsJoker&&(int)x.Rank>=10)&&ExtraDrop(actor)) Use(actor,"追加捨て札");
                if(!special&&m.Kind==BridgeMeldKind.Run&&c.Length>=3&&c.All(x=>!x.IsJoker)&&r.Effect=="garden"&&WeakExchange(actor)) Use(actor,"庭園から1枚補給");
                if(r.Effect=="birdGather"&&p.melds.SelectMany(x=>x.Cards).Where(x=>!x.IsJoker).Select(x=>x.Suit).Distinct().Count()==4&&ExtraDrop(actor)) Use(actor,"4マーク達成・追加捨て");
            }
            BondMeld(actor,m,c,special); CheckWin(actor);
        }
        private void AfterAttach(int actor,int owner,int index,bool early,CardData card)
        {
            var s=skills[actor]; var r=s.Rule; s.Progress=true; ClearIntel(actor);
            if(early&&CanEarlyAttach(actor)) Use(actor,"組公開前の付け札",true);
            else if(early&&FruitAttach(actor,card))SpendBond(actor,"fruit","未公開で赤札を付け札");
            if(r?.CharacterId=="balingjun"&&owner==actor&&index==s.RewardIndex&&s.Clock==s.RewardTurn)
            {s.RewardTurn=0; ExtraDrop(actor);}
            if(r?.Effect=="attachReward"&&owner==actor&&Available(actor)&&seats[owner].melds[index].Cards.Count>=4&&WeakExchange(actor)) Use(actor,"付け札の修練交換");
            BondDrop(actor,"dragons");
            if(owner!=actor){BondDrop(actor,"uncle");BondDrop(actor,"tanukiFriend");}
            if(r?.Effect=="offering"&&owner!=actor)
            {
                int before=s.Offerings; s.Offerings=Math.Min(Math.Max(1,r.Amount),s.Offerings+1); s.Gained+=s.Offerings-before;
                if(s.Offerings>before)notices.Enqueue(new AbilityActivation(Round,"bridge:"+r.CharacterId,r.Name,actor,"賽銭獲得",usage:new AbilityUsageChange(null,null,before,s.Offerings,"賽銭"),kind:AbilityNotificationKind.ResourceGain));
                int cost=Math.Max(1,r.Amount);
                if(s.Offerings>=cost&&ExtraDrop(actor)){s.Offerings-=cost;s.Spent+=cost;Use(actor,"賽銭を使い追加捨て");}
            }
        }
        private bool RecallDraw(int actor,out CardData c)
        {
            var s=skills[actor]; int i=discard.FindIndex(x=>x.Id==s.Recall);
            if(Rule(actor)?.Effect=="recallNext"&&Available(actor)&&i>=0)
            {c=discard[i];discard.RemoveAt(i);s.Recall=-1;Use(actor,"同数字の捨て札を回収");return true;}
            c=default;return false;
        }
        private void AfterDrop(int actor,CardData card)
        {
            var s=skills[actor]; s.Stalled=s.Progress?0:s.Stalled+1; s.Restriction=null; ClearIntel(actor);
            s.LastDiscard=card.IsJoker?-1:(int)card.Rank;
            int prev=(actor-direction+SeatCount)%SeatCount;
            if(Rule(prev)?.Effect=="recallNext"&&Available(prev)&&!card.IsJoker&&skills[prev].LastDiscard==(int)card.Rank) skills[prev].Recall=card.Id;
        }
    }
}
