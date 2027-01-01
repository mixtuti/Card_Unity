using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.SevenBridge
{
    /// <summary>HTML版の最終バランスを初期値とする固有能力設定。卓のInspectorから上書き可能。</summary>
    [Serializable]
    public sealed class BridgeAbilityRule
    {
        public string CharacterId, Name, Description, Effect, Scope, Kind;
        // 回数・休息自手番数・交換枚数等をInspectorで調節する。
        public bool Manual, RequirePair;
        public int MaxUses = 1, RestTurns, Amount = 1, MinHand, MinTurns, Rank, Suit;
        public int[] Ranks = Array.Empty<int>();
        public static BridgeAbilityRule[] Defaults() => new[]
        {
            new BridgeAbilityRule { CharacterId = "tianlu", Name = "招財の引き寄せ", Description = "山札を引く代わりに上2枚から1枚選ぶ。残りは山札の底へ。", Effect = "drawChoose", Scope = "recharge", Kind = "", MaxUses = 1, RestTurns = 1, Amount = 2, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "tubaoshu", Name = "宝珠の拾い物", Description = "手札の同数字の札が2枚ある時、捨て札の一番上と手札1枚を交換できる。試合3回。", Effect = "reclaim", Scope = "match", Kind = "", MaxUses = 3, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true, RequirePair = true },
            new BridgeAbilityRule { CharacterId = "zhuangzhuang", Name = "騎士の補給", Description = "手札2枚を捨て、山札から2枚補給。", Effect = "redraw", Scope = "recharge", Kind = "", MaxUses = 1, RestTurns = 2, Amount = 2, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "bixie", Name = "猛獣の威圧", Description = "次の相手の任意発動スキルを1手番封じる。通常のドロー・公開・捨て札は可能。", Effect = "sealSkill", Scope = "recharge", Kind = "", MaxUses = 1, RestTurns = 3, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "sibuxiang", Name = "鹿人店の取引", Description = "手札6枚以上なら次の相手と選んだ実物札1枚・ランダム実物札1枚を強制交換。試合2回。", Effect = "swap", Scope = "match", Kind = "", MaxUses = 2, RestTurns = 0, Amount = 1, MinHand = 6, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "hetao", Name = "双尾の契約", Description = "7を単独で公開できない代わりに、実物の同数字2枚で組を公開できる。", Effect = "risk", Scope = "repeat", Kind = "", MaxUses = 0, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = false },
            new BridgeAbilityRule { CharacterId = "tuye", Name = "月の差し入れ", Description = "引いた後、手札の実物札1枚を公開済みの捨て札の上3枚のうち1枚と交換する。出す札は捨て札の一番上へ。初期1回、1自手番休息で1回復。", Effect = "reclaimChoice", Scope = "recharge", Kind = "", MaxUses = 1, RestTurns = 1, Amount = 3, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "fuzai", Name = "豊穣の種", Description = "手札6枚以上の手番では1枚を捨て、1枚引ける。試合3回。", Effect = "redraw", Scope = "match", Kind = "", MaxUses = 3, RestTurns = 0, Amount = 1, MinHand = 6, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "meimei", Name = "幻術・先読み", Description = "ドロー前に山札上2枚を自分だけ確認し、順序を選択。初期1回、2自手番休息で回復。", Effect = "peek", Scope = "recharge", Kind = "", MaxUses = 1, RestTurns = 2, Amount = 2, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "lizhi", Name = "厄払い", Description = "数字指定・マーク縛り・スキル封印を受ける時に無効化。以後2自手番の間は黒化し防御不可。", Effect = "protect", Scope = "round", Kind = "", MaxUses = 2, RestTurns = 0, Amount = 2, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = false },
            new BridgeAbilityRule { CharacterId = "kingin", Name = "兄弟の連携", Description = "赤黒混合の実物同数字2枚を組として公開する。試合2回。", Effect = "short", Scope = "match", Kind = "set", MaxUses = 2, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "xiaoshanque", Name = "花の道しるべ", Description = "ハート連番2枚を公開し、次の自手番までその組への他者の付け札を禁止。試合2回。", Effect = "short", Scope = "match", Kind = "run", MaxUses = 2, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 2, Manual = true },
            new BridgeAbilityRule { CharacterId = "erliang", Name = "疾風の飛脚", Description = "自分の組をまだ公開していなくても他の組に1枚付けられる。各手番1回。", Effect = "earlyAttach", Scope = "round", Kind = "", MaxUses = 3, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = false },
            new BridgeAbilityRule { CharacterId = "bajin", Name = "龍吼の封印", Description = "実物札を選択し、次の相手の公開・付け札をそのマークだけに制限する。捨て札は自由。", Effect = "suitLock", Scope = "recharge", Kind = "", MaxUses = 1, RestTurns = 2, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "maomaolei", Name = "永生・転生", Description = "3自手番目以降、手札5枚以上なら4枚を一度に交換できる。", Effect = "redraw", Scope = "match", Kind = "", MaxUses = 1, RestTurns = 0, Amount = 4, MinHand = 5, MinTurns = 3, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "liuxing", Name = "落星の架け橋", Description = "異なるマークでも連続する数字3枚を一度だけ特殊組にできる。", Effect = "short", Scope = "match", Kind = "star", MaxUses = 1, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "qiongqi", Name = "混沌の切り札", Description = "異なるマークで数字差7以上の実物札2枚を特殊組として公開する。一度だけ、通常の組にできない札を処理できる。", Effect = "short", Scope = "match", Kind = "chaos", MaxUses = 1, RestTurns = 0, Amount = 7, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "xiezhi", Name = "公正な裁き", Description = "公開済み実物札の数字を指定し、次の相手の捨て札を制限。持っていなければ自由。", Effect = "publicRank", Scope = "recharge", Kind = "", MaxUses = 1, RestTurns = 2, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "panhu", Name = "五色の神光", Description = "山札の上3枚を見て1枚を選べる。残りは山札の底へ。", Effect = "drawChoose", Scope = "recharge", Kind = "", MaxUses = 1, RestTurns = 2, Amount = 3, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "bahe", Name = "黒龍の逆鱗", Description = "絵札を含む通常組を公開すると次の相手の組公開を1組までに制限。付け札・捨て札は可。試合1回。", Effect = "meldLimit", Scope = "match", Kind = "", MaxUses = 1, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = false, Ranks = new[] { 11, 12, 13 } },
            new BridgeAbilityRule { CharacterId = "suanni", Name = "香煙の静坐", Description = "自分の特殊2枚組は他者から付け札されない。他者の組への付け札はできないが、同マーク連番2枚を各手番1回公開できる。", Effect = "shortRisk", Scope = "repeat", Kind = "run", MaxUses = 0, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "huajiao", Name = "旅路の宝物", Description = "手札5枚以上なら捨て札の一番上と1枚交換できる。各手番1回。", Effect = "reclaim", Scope = "repeat", Kind = "", MaxUses = 0, RestTurns = 0, Amount = 1, MinHand = 5, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "diting", Name = "真偽の看破", Description = "指定相手の公開可能な通常組の種類のみ確認。同一相手1回。", Effect = "intel", Scope = "match", Kind = "", MaxUses = 5, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "qishiqi", Name = "七の連なり", Description = "実物7を2枚特殊公開し、残りを1枚残して弱い実物札を追加で捨てる。試合1回。", Effect = "short", Scope = "match", Kind = "set", MaxUses = 1, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 7, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "linghuzi", Name = "幻狐の取引", Description = "ドロー前に捨て札の上と山札の上を見ずに交換。試合1回。", Effect = "swapTop", Scope = "match", Kind = "", MaxUses = 1, RestTurns = 2, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "chugou", Name = "怒りの火花", Description = "次相手が直前の自分の捨て札と同数字を捨てた時、次自手番でその札を通常ドローの代わりに回収。試合1回。", Effect = "recallNext", Scope = "match", Kind = "", MaxUses = 1, RestTurns = 0, Amount = 1, MinHand = 5, MinTurns = 0, Rank = 0, Suit = 0, Manual = false },
            new BridgeAbilityRule { CharacterId = "balingjun", Name = "大蛇の連なり", Description = "連番2枚を公開。次の自手番に同じ組へ付け札すれば弱い実物札を追加で1枚捨てる。最後の1枚は保護。試合1回。", Effect = "short", Scope = "match", Kind = "run", MaxUses = 1, RestTurns = 2, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "yongye", Name = "彩花のめぐり", Description = "実物札の数字を選択。次の相手はその数字を含む組だけ公開・付け札できる。捨て札は自由。", Effect = "rankMeld", Scope = "recharge", Kind = "", MaxUses = 1, RestTurns = 2, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "taotao", Name = "大食の底力", Description = "手札3枚を山札の3枚と交換できる。", Effect = "redraw", Scope = "match", Kind = "", MaxUses = 1, RestTurns = 0, Amount = 3, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "taowu", Name = "猛獣の連撃", Description = "手札4枚以上なら同数字2枚・連番2枚をそれぞれ1回特殊公開。試合2回。", Effect = "short", Scope = "match", Kind = "any", MaxUses = 2, RestTurns = 0, Amount = 1, MinHand = 4, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "kuloumao", Name = "骨のおまもり", Description = "妨害を1回無効化し、仕掛けた相手の実物札1枚をランダムに確認。", Effect = "protect", Scope = "round", Kind = "", MaxUses = 1, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = false },
            new BridgeAbilityRule { CharacterId = "xiangtai", Name = "小さな幸運", Description = "山札上の1枚を確認して引くか、底に送り次を引く。試合2回。", Effect = "drawChoose", Scope = "match", Kind = "", MaxUses = 2, RestTurns = 0, Amount = 2, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "dafa", Name = "厳格な監督", Description = "次の相手の付け札を1手番禁止。公開・能力・捨て札は可。試合2回。", Effect = "attachBan", Scope = "match", Kind = "", MaxUses = 2, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "huangsi", Name = "人心のすり替え", Description = "手札4枚以上なら任意の相手と選択実物札・ランダム実物札を強制交換。試合1回。", Effect = "swap", Scope = "match", Kind = "", MaxUses = 1, RestTurns = 0, Amount = 1, MinHand = 4, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "huangwu", Name = "修練の選択", Description = "自分の通常組を4枚以上に伸ばした時、弱い実物札1枚と山札上1枚を交換。上がり時は発動しない。試合2回。", Effect = "attachReward", Scope = "match", Kind = "", MaxUses = 2, RestTurns = 1, Amount = 2, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = false },
            new BridgeAbilityRule { CharacterId = "qiongdachang", Name = "隊長の強行突破", Description = "同マークで数字差2以上の実物2枚を特殊公開。付け札不可。試合1回。", Effect = "short", Scope = "match", Kind = "chaos", MaxUses = 1, RestTurns = 0, Amount = 2, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "xielanlan", Name = "静かな歌声", Description = "妨害を無効化時、または2手番連続で公開・付け札なしの次手番に、1枚引いて弱い実物札を1枚捨てる。共通試合1回。", Effect = "protect", Scope = "match", Kind = "", MaxUses = 1, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 2, Rank = 0, Suit = 0, Manual = false },
            new BridgeAbilityRule { CharacterId = "putao", Name = "噂の収集", Description = "相手のランダム実物札を最大3枚確認。同一相手1回、手札変更で消去。", Effect = "intel", Scope = "match", Kind = "", MaxUses = 5, RestTurns = 0, Amount = 3, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "jiazhutao", Name = "諦めない心", Description = "2手番連続で公開・付け札なしなら手札2枚を選び、山札上3枚から組にしやすい2枚と交換。試合1回。", Effect = "redraw", Scope = "match", Kind = "", MaxUses = 1, RestTurns = 2, Amount = 2, MinHand = 0, MinTurns = 2, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "dijiang", Name = "心眼の光", Description = "山札上4枚から1枚を選びドロー。残りは組にしやすい順で山札上へ戻す。試合1回。", Effect = "drawChoose", Scope = "match", Kind = "", MaxUses = 1, RestTurns = 0, Amount = 4, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "hundun", Name = "静かな回収", Description = "自分の通常組から実物1枚を回収し、合法な組を保って手札から実物2枚を付ける。試合1回。", Effect = "rebuild", Scope = "match", Kind = "", MaxUses = 1, RestTurns = 0, Amount = 1, MinHand = 5, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "zhanhu", Name = "闘志の逆転", Description = "10・J・Q・Kを含む通常組の公開後、弱い実物札1枚を追加で捨てる（最後の1枚は保護）。試合1回。", Effect = "faceDiscard", Scope = "match", Kind = "", MaxUses = 1, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = false, Ranks = new[] { 10, 11, 12, 13 } },
            new BridgeAbilityRule { CharacterId = "shaguaizao", Name = "砂中の備蓄", Description = "引いた後、直近3枚の捨て札から1枚選び実物手札1枚と交換。初期1回・2自手番休息。", Effect = "reclaimChoice", Scope = "recharge", Kind = "", MaxUses = 1, RestTurns = 2, Amount = 3, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "mu", Name = "神社への賽銭", Description = "他者の組に付け札するたび賽銭1。2個で弱い実物札1枚を追加捨て（最後1枚保護）。", Effect = "offering", Scope = "repeat", Kind = "", MaxUses = 0, RestTurns = 0, Amount = 2, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = false },
            new BridgeAbilityRule { CharacterId = "yingzhao", Name = "庭園の収穫", Description = "実物の同マーク連番3枚以上を公開すると、弱い実物札1枚を山札と交換。各局2回。", Effect = "garden", Scope = "round", Kind = "", MaxUses = 2, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = false },
            new BridgeAbilityRule { CharacterId = "fenghuang", Name = "百鳥の集い", Description = "組を公開した時、自分の公開組に実物札4マーク全てが揃っていれば弱い実物札1枚追加捨て（最後1枚保護）。試合1回。", Effect = "birdGather", Scope = "match", Kind = "", MaxUses = 1, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = false },
            new BridgeAbilityRule { CharacterId = "bibi", Name = "片翼の組", Description = "実物同数字2枚を特別に組として公開。試合2回。", Effect = "short", Scope = "match", Kind = "set", MaxUses = 2, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
            new BridgeAbilityRule { CharacterId = "sibuxiang-qilin", Name = "瑞雲の環", Description = "同マークの実物K・A・2を特殊組として公開（付け札不可）。試合2回。", Effect = "short", Scope = "match", Kind = "cloudRun", MaxUses = 2, RestTurns = 0, Amount = 1, MinHand = 0, MinTurns = 0, Rank = 0, Suit = 0, Manual = true },
        };
        public static BridgeAbilityRule[] Merge(BridgeAbilityRule[] overrides)
        {
            var rules = Defaults().ToDictionary(r => r.CharacterId);
            if (overrides != null) foreach (var r in overrides)
                if (r != null && !string.IsNullOrEmpty(r.CharacterId)) rules[r.CharacterId] = r;
            return rules.Values.ToArray();
        }
    }
}
