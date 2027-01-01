using System;

namespace Game.Daifugo
{
    /// <summary>大富豪固有能力を識別する。既存のシリアライズ値は変更しない。</summary>
    public enum DaifugoAbilityEffect
    {
        None, FallGuard, TributeGuard, FinishBonus, AllSuitsClear, PassCountClear,
        MixedClear, RedClear, RunClear, RoyalClear, SameFollowDiscard, PassLead,
        KingDiscard, StopEight, SpadeCounter, Swap, Pair, Flip, Trick, Guard, HeartLock,
        SkipFive, Sandstorm, Star, Wild, Demand, Revolt, SplitAny, Recycle, Peek,
        SendSeven, Split, Reverse, Step, MixedDemand, Bomb, Skip, Undo, PairThree,
        GlobalDemand, SwapTarget, SixDiscard, TripleClear, Reserve, PeekCards, FlipStuck,
        MidLock, ReturnGuard, TigerDiscard, SandBarrier, Purify
    }

    /// <summary>ゲーム固有能力の調整データ。卓のInspectorで変更できる。</summary>
    [Serializable]
    public sealed class DaifugoAbilityRule
    {
        public string CharacterId, DisplayName;
        /// <summary>能力選択画面で表示する説明文。</summary>
        public string Description;
        public DaifugoAbilityEffect Effect;
        /// <summary>0は無制限。MatchLimitedなら試合全体で制限。</summary>
        public int MaxUses;
        public bool MatchLimited;
        /// <summary>パス能力の手札枚数条件を下限にする場合true、上限ならfalse。</summary>
        public bool RequireMinimumHand;
        /// <summary>効果に応じた条件値・追加点・保護枚数。各既定値は下の一覧を参照。</summary>
        public int Threshold, Amount = 1, SecondaryAmount = 2;
        /// <summary>使い切った後の休息局数（0は通常の回数制）。</summary>
        public int RechargeRounds;
        /// <summary>蓄積の上限と消費量。副能力の回数上限。</summary>
        public int ResourceLimit, ResourceCost = 1, SecondaryLimit = 1;
        /// <summary>補助条件（保護手札枚数、黒化手番数、抽選枚数など）。</summary>
        public int ExtraThreshold;

        public DaifugoAbilityRule Copy() => (DaifugoAbilityRule)MemberwiseClone();

        private static DaifugoAbilityRule Rule(string id, string name, DaifugoAbilityEffect effect, int uses = 0,
            int threshold = 0, int amount = 1, int secondary = 2, bool match = false, bool minimumHand = false, int recharge = 0, int resource = 0, int cost = 1, int extra = 0, string description = "")
            => new DaifugoAbilityRule { CharacterId = id, DisplayName = name, Description = description, Effect = effect,
                MaxUses = uses, Threshold = threshold, Amount = amount, SecondaryAmount = secondary, MatchLimited = match, RequireMinimumHand = minimumHand, RechargeRounds = recharge, ResourceLimit = resource, ResourceCost = cost, ExtraThreshold = extra };

        /// <summary>HTML版の大富豪固有能力の既定値。</summary>
        public static DaifugoAbilityRule[] Defaults() => new[]
        {
            Rule("maomaolei", "永生・再起", DaifugoAbilityEffect.FallGuard, 1, 4, match: true, description: "前局大富豪として都落ちする際に、都落ちを一度免れ、そのまま勝負を続ける。未発動で残り4枚以下、出せる札がない状態のパスでも場を流して再開できる。"),
            Rule("kingin", "紫金と羊脂の宝物", DaifugoAbilityEffect.TributeGuard, 1, amount: 1, description: "階級交換で下位側になったとき、最も強い札1枚を守り、次に強い札を代わりに渡す。未発動なら手札2枚を選び次の相手のランダムな2枚と交換できる。"),
            Rule("fuzai", "豊穣の福徳", DaifugoAbilityEffect.FinishBonus, threshold: 2, amount: 1, secondary: 2, description: "2位以内で上がり、実物の4種のマークを出していたら+2点、3種なら+1点（2人戦は1位のみ）。"),
            Rule("panhu", "五色の神光", DaifugoAbilityEffect.AllSuitsClear, threshold: 4, description: "実物の4種のマークを出すたびに場を流して自分から再開する。発動後はマークの記録をリセット。"),
            Rule("suanni", "香煙の静坐", DaifugoAbilityEffect.SplitAny, 1, 2, description: "パス2回後、場が組の時に強い実物単体を1枚出せる（縛り遵守）。各局1回、パス記録消費。"),
            Rule("yongye", "彩花のめぐり", DaifugoAbilityEffect.MixedDemand, 1, description: "赤黒混合の組を出すと次の相手も赤黒混合の同枚数組のみ出せる。パス可、各局1回。"),
            Rule("xiangtai", "おそろいのしるし", DaifugoAbilityEffect.PairThree, 1, description: "単体・2枚組の場に、同数字♥♦を含むより強い実物3枚組で対抗。縛り中不可。各局1回。"),
            Rule("yingzhao", "庭園の一本道", DaifugoAbilityEffect.RunClear, 1, 3, description: "実物のみの同マーク階段3枚以上を出すと場を流す。階段OFFなら実物3枚組で場を流す。各局1回。"),
            Rule("fenghuang", "百鳥の翔", DaifugoAbilityEffect.RoyalClear, 1, description: "実物J・Q・Kの同マーク階段を出すと場を流す。階段OFFなら実物Kのペアで場を流す。各局1回。"),
            Rule("bibi", "片翼の連なり", DaifugoAbilityEffect.SameFollowDiscard, 1, amount: 1, description: "前回自分が実物単体で出した数字と同じ数字を再び単体で合法出札した時、弱い実物札を1枚追加捨て（最後1枚保護）。各局1回。"),
            Rule("tubaoshu", "摩尼宝珠", DaifugoAbilityEffect.PassLead, 1, 5, secondary: 3, minimumHand: true, resource: 3, extra: 4, description: "手札が5枚以上、出せる札がない状態でパスすると場を流して自分の番に。副能力：♦を出すたび宝珠1（最大3）、1個で捨て札の♦交換、3個で場を流す（残り4枚以上）。各自手番1回。"),
            Rule("jiazhutao", "諦めない心", DaifugoAbilityEffect.FlipStuck, 1, 4, description: "残り4枚以下で合法札がない時、自分の次の出札のみ強弱反転（枚数・縛り遵守）。各局1回。"),
            Rule("tianlu", "招財のひとくち", DaifugoAbilityEffect.KingDiscard, 2, 2, description: "任意発動。Kを実物で出し、出した後の手札が2枚以上なら追加で1枚捨てる。"),
            Rule("zhuangzhuang", "騎士の盾・4止め", DaifugoAbilityEffect.StopEight, 0, 2, description: "相手の8切り直後、実物の4を1〜2枚出して切りを止める。出した4を新しい場札にし、パス・縛り・数字指定を解除。実物の4がある限り何度でも反応できる。副能力：合法な実物4の単体で4切り（各局1回）。"),
            Rule("bixie", "邪祟の一掃", DaifugoAbilityEffect.SpadeCounter, 0, description: "単体のジョーカーに対し、任意の実物スペード1枚で場を流し自分から再開する。ジョーカーOFF設定では単体の2にも使用可能。数字の特殊効果は発動しない。"),
            Rule("sibuxiang", "鹿人店の取引", DaifugoAbilityEffect.Swap, 2, recharge: 1, description: "実物札1枚を提示し、次の相手のランダム1枚と強制交換。初期2回・1局休息。"),
            Rule("hetao", "双尾の連携", DaifugoAbilityEffect.Pair, 2, description: "単体の場に、より強い同数字の実物2枚で対抗できる。実物の2のペアなら強弱を無視して場を流せる（ジョーカー、縛り中を除く）。"),
            Rule("tuye", "月宮の抜け道", DaifugoAbilityEffect.Flip, 2, description: "場に実物の単体札があるとき、自分の次の出し札だけ強弱を逆にする。出すかパスすると解除。"),
            Rule("meimei", "幻狐のすり替え", DaifugoAbilityEffect.Trick, 1, 5, recharge: 1, extra: 2, description: "残り5枚以下で相手から抽選した2枚の強い方と選択札を交換。初期1回、1局休息。"),
            Rule("lizhi", "厄払い", DaifugoAbilityEffect.Guard, 2, amount: 1, extra: 2, description: "7渡し・渡す能力で受け取る札1枚、または強制パス1回・数字指定を防ぐ。発動後は次の2自手番まで黒化し、防御不可。"),
            Rule("xiaoshanque", "花咲く小径", DaifugoAbilityEffect.HeartLock, 2, description: "任意発動。ハートの単体を出すとその場が流れるまでハート以外の実物札を出せなくする。ジョーカー・♠3返しを除く。"),
            Rule("erliang", "飛脚の疾走・5スキップ", DaifugoAbilityEffect.SkipFive, 2, description: "5の組でスキップ、実物3・4で反転（残り2人なら1回スキップ）。各局それぞれ1回。"),
            Rule("bajin", "龍吼・砂嵐", DaifugoAbilityEffect.Sandstorm, 1, 2, secondary: 3, description: "任意発動。場があるとき3を2〜3枚出し、数字・枚数・縛り・数字指定を無視して場を流す。ジョーカーは3の代用に1枚まで使える（実物の3が最低1枚必要）。"),
            Rule("liuxing", "星の軌跡", DaifugoAbilityEffect.Star, 1, 2, resource: 2, cost: 2, description: "合法札なしでパスすると星1（最大2）。2個で合法出札した後、同数字の実物札1枚を追加捨て（残り1枚保護）。各局1回。"),
            Rule("qiongqi", "混沌の切り札", DaifugoAbilityEffect.Wild, 1, 2, recharge: 2, description: "単体の場に対して、手札の実物札1枚を選びジョーカーとして出せる（残り2枚以上、ジョーカーなしの手札限定）。実物札の特殊効果は発動しない。"),
            Rule("xiezhi", "公正な裁き", DaifugoAbilityEffect.Demand, 2, 3, description: "任意発動。手札最多、または残り3枚以下の相手がいる時、単体の実物札を出すと、次の相手は1段強い数字を必ず出す（その札がなければパス）。ジョーカー不可。"),
            Rule("bahe", "黒龍の逆鱗", DaifugoAbilityEffect.Revolt, 2, 4, match: true, description: "任意発動。実物の同数字3枚組を出すと革命を起こす。残り手札4枚以下なら場も流し、逆転状態で先手を取る（通常革命OFFでも発動）。"),
            Rule("huajiao", "旅のごちそう", DaifugoAbilityEffect.Recycle, 1, description: "手札の実物札1枚を選び、現場札を除く公開済みの捨て札から、現在の強弱で最も強い実物札1枚と交換する。各局1回。革命中は回収候補も逆転。"),
            Rule("diting", "心を聴く耳", DaifugoAbilityEffect.Peek, 3, 2, description: "指定相手の合法出札の有無だけを確認。次相手が残り2枚以下かつ場主以外なら強制パス。各局3回・同相手1回。"),
            Rule("qishiqi", "七のめぐり", DaifugoAbilityEffect.SendSeven, 1, description: "任意発動。実物の7を出すと、通常の7渡しとは別に次の神獣にもう1枚渡す（追加分を渡した後も手札を1枚残す）。"),
            Rule("linghuzi", "幻狐の逆転術", DaifugoAbilityEffect.Split, 2, description: "2枚組の場に対して、より強い数字の実物札1枚を出せる。以後、場は単体になる。"),
            Rule("chugou", "怒りの火花", DaifugoAbilityEffect.Reverse, 1, recharge: 1, description: "場があるとき、11バックの有無を切り替える。全員の強弱が場が流れるまで反転する。"),
            Rule("balingjun", "大蛇の連なり", DaifugoAbilityEffect.Step, 2, description: "単体の場に対して、直前の札よりちょうど1つ弱い実物札を選んで出せる。特殊ルールも通常どおり。"),
            Rule("taotao", "大食いのQボンバー", DaifugoAbilityEffect.Bomb, 2, 2, match: true, description: "Qボンバー。指定数字を全員から捨てる。各自の最後1枚、および残り2枚以下の相手の札を自動保護。試合2回。"),
            Rule("taowu", "猛獣の連撃", DaifugoAbilityEffect.Skip, 1, 4, description: "任意発動。2枚以上の組を出したあと、次の相手をこの場でパスさせる（自分の残り4枚以下）。"),
            Rule("kuloumao", "骨のおまもり", DaifugoAbilityEffect.Undo, 1, 5, recharge: 1, description: "残り5枚以下で単体の場札を元の相手の手札に戻し、場を流して自分から再開する（上がった相手は対象外）。"),
            Rule("dafa", "厳格な数字指定", DaifugoAbilityEffect.GlobalDemand, 2, 5, secondary: 10, description: "親の時に任意発動。実物の5〜10の単体を出し、場が流れるまで全員を直前より1段強い数字に縛る。パス可、ジョーカー不可。指定中および8での発動時は8切り無効。副能力：8切り・7渡し・10捨て・11バック・階段出しの1つを局終了までON/OFF（各局1回）。"),
            Rule("huangsi", "人心のすり替え", DaifugoAbilityEffect.SwapTarget, 1, 4, description: "残り4枚以下、選択実物札と次相手（指定した相手も可）のランダム1枚を交換。各局1回。"),
            Rule("huangwu", "六の修練", DaifugoAbilityEffect.SixDiscard, 1, description: "実物6のペアを合法に出した後、弱い実物札1枚を追加で捨てる（最後1枚は保護）。各局1回。"),
            Rule("qiongdachang", "隊長の突破", DaifugoAbilityEffect.TripleClear, 1, description: "実物3枚組で場流し、次の親は単体から始める。各局1回。"),
            Rule("xielanlan", "臆病な歌声", DaifugoAbilityEffect.Reserve, 1, description: "合法札なしでパス時、実物札1枚を自動公開予約。次の手番だけその札のマーク縛りを無視。各局1回。"),
            Rule("putao", "噂の収集", DaifugoAbilityEffect.PeekCards, 3, amount: 3, description: "指定相手のランダム3枚を自分だけ確認。各局同相手1回、3回まで。"),
            Rule("dijiang", "心眼の光", DaifugoAbilityEffect.MidLock, 2, 6, secondary: 9, description: "任意発動。実物の6〜9の単体を出し、同じマークに場を縛る。"),
            Rule("hundun", "静かな防壁", DaifugoAbilityEffect.ReturnGuard, 2, description: "受取札1枚または強制パスを防ぐ。受取防御時は送り主に札を返し、返却札を公開。各局2回。"),
            Rule("zhanhu", "闘志の突撃", DaifugoAbilityEffect.TigerDiscard, 2, 2, extra: 9, description: "10以上の実物同数字組を出した後、3〜9の実物札1枚を追加捨て（最後1枚保護）。各局2回。"),
            Rule("shaguaizao", "砂嵐防止工事", DaifugoAbilityEffect.SandBarrier, 1, description: "任意発動。今の場が流れるまで8切り・7渡し・10捨て・11バックを停止。全てOFFなら自分の実物単体で同マーク縛り。各局1回。"),
            Rule("mu", "狸の物々交換", DaifugoAbilityEffect.Swap, 1, 3, recharge: 1, description: "双方の手札3枚以上で、実物札1枚を次の相手のランダム1枚と交換。初期1回・1局休息。"),
            Rule("sibuxiang-qilin", "瑞雲の浄化", DaifugoAbilityEffect.Purify, 1, description: "任意発動。革命・11バック・マーク縛り・数字指定のうち1つを優先順で解除（革命→11バック→マーク→数字）。各局1回。"),
        };

        /// <summary>既存Inspectorの調整を保持し、新規定義を補完。旧暫定効果4種と宝珠設定のみ移行する。</summary>
        public static DaifugoAbilityRule[] MergeDefaults(DaifugoAbilityRule[] existing)
        {
            var list = new System.Collections.Generic.List<DaifugoAbilityRule>();
            foreach (var rule in existing ?? Array.Empty<DaifugoAbilityRule>())
                if (rule != null && !list.Exists(x => x.CharacterId == rule.CharacterId)) list.Add(rule.Copy());
            foreach (var rule in Defaults())
            {
                int index = list.FindIndex(x => x.CharacterId == rule.CharacterId);
                if (index < 0) list.Add(rule);
                else
                {
                    var old = list[index];
                    bool legacy = (old.CharacterId == "suanni" && old.Effect == DaifugoAbilityEffect.PassCountClear) ||
                        (old.CharacterId == "yongye" && old.Effect == DaifugoAbilityEffect.MixedClear) ||
                        (old.CharacterId == "xiangtai" && old.Effect == DaifugoAbilityEffect.RedClear) ||
                        (old.CharacterId == "jiazhutao" && old.Effect == DaifugoAbilityEffect.PassLead);
                    if (legacy) list[index] = rule;
                    else if (old.CharacterId == "tubaoshu" && old.ResourceLimit <= 0)
                    { old.ResourceLimit = rule.ResourceLimit; old.ResourceCost = rule.ResourceCost; old.SecondaryAmount = rule.SecondaryAmount; old.ExtraThreshold = rule.ExtraThreshold; }
                }
            }
            foreach (var rule in list)
            {
                if (!string.IsNullOrEmpty(rule.Description)) continue;
                var standard = Array.Find(Defaults(), x => x.CharacterId == rule.CharacterId);
                if (standard != null) rule.Description = standard.Description;
            }
            return list.ToArray();
        }
    }
}
