using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Seven
{
    public enum SevenScope { Round, Match, Repeat, Recharge }
    public enum SevenEffect { Extra, Restore, Freepass, Bridge, Swap, Pair, Share, Undo, Revive, Chain, Lock, Skip, Pressure, Guard, Trick, Open, Lockall, Peek, Opposite, RestrictOnly, RestrictBlock, Outrestore, ColumnEnd, Follow, TunnelSelf }
    /// <summary>7並べの固有能力。数値をInspectorで調整し、モデルはコピーを使用する。</summary>
    [Serializable]
    public sealed class SevenAbilityRule
    {
        public string CharacterId, DisplayName, Description;
        public SevenEffect Effect;
        public SevenScope Scope;
        public bool Manual;
        public int MaxUses, RechargeRounds = 1;
        /// <summary>量、発動条件、対象枚数、飛び越え距離など。0は条件なし。</summary>
        public int Amount = 1, MaxHand, MinPlayed, MinSuits, MinPasses, TargetMin = 1, Jump = 2;
        public int ResourceLimit, Cooldown, Sample, SpecialRank, SpecialHand, SecondarySuitMask;
        /// <summary>対象数字の一覧。空配列は全数字。マークは♠1、♥2、♦4、♣8のビット。</summary>
        public int[] Ranks = Array.Empty<int>();
        public int SuitMask = 15;
        public SevenAbilityRule Copy() { var copy = (SevenAbilityRule)MemberwiseClone(); copy.Ranks = (Ranks ?? Array.Empty<int>()).ToArray(); return copy; }
        public static SevenAbilityRule[] MergeDefaults(SevenAbilityRule[] existing)
        {
            var list = new List<SevenAbilityRule>();
            foreach (var r in existing ?? Array.Empty<SevenAbilityRule>()) if (r != null && !string.IsNullOrEmpty(r.CharacterId) && !list.Any(x=>x.CharacterId==r.CharacterId)) list.Add(r.Copy());
            foreach (var r in Defaults()) if (!list.Any(x=>x.CharacterId==r.CharacterId)) list.Add(r);
            return list.ToArray();
        }
        public static SevenAbilityRule[] Defaults() => new[]
        {
            new SevenAbilityRule { CharacterId = "tianlu", DisplayName = "招財のひとくち", Description = "実物のA・Kを置いた後、異なるマークの合法な実物札を追加で1枚置ける。", Effect = SevenEffect.Extra, MaxUses = 2, Scope = SevenScope.Round, Ranks = new[] {1, 13} },
            new SevenAbilityRule { CharacterId = "tubaoshu", DisplayName = "摩尼宝珠", Description = "5・9で消費パス1回復。満タン時は宝珠1個（最大1）を蓄え、次の通常パスを無料にする。", Effect = SevenEffect.Restore, MaxUses = 0, Scope = SevenScope.Repeat, Ranks = new[] {5, 9}, ResourceLimit = 1 },
            new SevenAbilityRule { CharacterId = "zhuangzhuang", DisplayName = "騎士の盾", Description = "通常のパスを無料にする、またはパス減少妨害を防ぐ（自動、共通各局2回）。", Effect = SevenEffect.Freepass, MaxUses = 2, Scope = SevenScope.Round },
            new SevenAbilityRule { CharacterId = "bixie", DisplayName = "邪祟の吞噬", Description = "場の札から1つ飛ばした実物札を選んで置ける。空白は残り、以後その両側から置ける。", Effect = SevenEffect.Bridge, MaxUses = 1, Scope = SevenScope.Recharge, Manual = true, RechargeRounds = 1 },
            new SevenAbilityRule { CharacterId = "sibuxiang", DisplayName = "鹿人店の仲介", Description = "選択した実物札を提示し、次の相手のランダム札1枚と強制交換。各局2回。", Effect = SevenEffect.Swap, MaxUses = 2, Scope = SevenScope.Round, Manual = true },
            new SevenAbilityRule { CharacterId = "hetao", DisplayName = "双尾の同調", Description = "同数字の別マークで置ける札があれば、もう1枚同時に置く。2を置き手札が残り6枚以下なら別マークの2を隣接条件を無視して同時配置できる（列封鎖有効）。各局2回。", Effect = SevenEffect.Pair, MaxUses = 2, Scope = SevenScope.Round, SpecialRank = 2, SpecialHand = 6 },
            new SevenAbilityRule { CharacterId = "tuye", DisplayName = "月の裏道", Description = "残り5枚以下で1空白を飛び越え配置。他者は空白の両側から置ける。各局1回。", Effect = SevenEffect.Bridge, MaxUses = 1, Scope = SevenScope.Round, Manual = true, MaxHand = 5 },
            new SevenAbilityRule { CharacterId = "fuzai", DisplayName = "豊穣のおすそ分け", Description = "♦配置で自分と最も手札が多い回復が必要な相手1体のパス1回復。各局2回。", Effect = SevenEffect.Share, MaxUses = 2, Scope = SevenScope.Round, SuitMask = 4 },
            new SevenAbilityRule { CharacterId = "meimei", DisplayName = "幻術・巻き戻し", Description = "直前の相手の実物札を戻す。相手に別の合法な実物札があれば自動で1枚代替配置。7・上がり済みは対象外。初期1回・1局休息。", Effect = SevenEffect.Undo, MaxUses = 1, Scope = SevenScope.Recharge, Manual = true, RechargeRounds = 1 },
            new SevenAbilityRule { CharacterId = "lizhi", DisplayName = "厄払いの花", Description = "パス上限で脱落しそうなとき、パスを1回回復。次の2自手番は黒化して再発動不可。", Effect = SevenEffect.Revive, MaxUses = 2, Scope = SevenScope.Round, Cooldown = 2 },
            new SevenAbilityRule { CharacterId = "kingin", DisplayName = "兄弟のおつかい", Description = "奇数局は金角（赤札）、偶数局は银角（黒札）が担当。対象色の札を置いた後、同マークで次に置ける隣の札が手札にあれば一緒に置く。", Effect = SevenEffect.Chain, MaxUses = 2, Scope = SevenScope.Round },
            new SevenAbilityRule { CharacterId = "xiaoshanque", DisplayName = "花咲く庭", Description = "ハートの6・8・9を置くと、次の自分の手番までハート列を相手だけ封鎖する。", Effect = SevenEffect.Lock, MaxUses = 1, Scope = SevenScope.Round, Ranks = new[] {6, 8, 9}, SuitMask = 2 },
            new SevenAbilityRule { CharacterId = "erliang", DisplayName = "飛脚の速達便", Description = "3・4配置で次相手を1回飛ばす（パス消費なし）。各局1回。", Effect = SevenEffect.Skip, MaxUses = 1, Scope = SevenScope.Round, Ranks = new[] {3, 4} },
            new SevenAbilityRule { CharacterId = "bajin", DisplayName = "龍吼", Description = "8を置くと次の相手の残りパスを1回減らす（残り0なら発動しない、即脱落なし）。", Effect = SevenEffect.Pressure, MaxUses = 2, Scope = SevenScope.Round, Ranks = new[] {8} },
            new SevenAbilityRule { CharacterId = "maomaolei", DisplayName = "永生・再起", Description = "パス上限を超えたとき、脱落を防ぎ消費したパスをすべて回復する。", Effect = SevenEffect.Guard, MaxUses = 1, Scope = SevenScope.Match },
            new SevenAbilityRule { CharacterId = "liuxing", DisplayName = "星の跳躍", Description = "自分で2種類のマークを置いた後、場の札から最大2つの空白を飛び越えて配置できる。紫の枠が対象。", Effect = SevenEffect.Bridge, MaxUses = 1, Scope = SevenScope.Round, Manual = true, MinSuits = 2, Jump = 3 },
            new SevenAbilityRule { CharacterId = "qiongqi", DisplayName = "混沌の手", Description = "合法札なしで次相手の合法札と交換（相手3枚以上）。条件を満たす札からランダム1枚。初期1回、1局休息。", Effect = SevenEffect.Trick, MaxUses = 1, Scope = SevenScope.Recharge, Manual = true, RechargeRounds = 1, TargetMin = 3 },
            new SevenAbilityRule { CharacterId = "xiezhi", DisplayName = "公正な裁き", Description = "自分より手札が多い相手の合法札1枚を強制配置し、自分の札を開ける（相手は2枚以上）。", Effect = SevenEffect.Open, MaxUses = 2, Scope = SevenScope.Round, Manual = true, TargetMin = 2 },
            new SevenAbilityRule { CharacterId = "panhu", DisplayName = "五色の神光", Description = "4種類配置で未封鎖の別列2つまで相手のみ一時封鎖。各局1回。", Effect = SevenEffect.Lockall, MaxUses = 1, Scope = SevenScope.Round, MinSuits = 4, Amount = 2 },
            new SevenAbilityRule { CharacterId = "bahe", DisplayName = "黒龍の封印", Description = "スペードの合法実物札を置き、既存封鎖1つを解除してスペード列を相手だけ封鎖。各局1回。", Effect = SevenEffect.Lock, MaxUses = 1, Scope = SevenScope.Round, Manual = true, SuitMask = 1 },
            new SevenAbilityRule { CharacterId = "suanni", DisplayName = "静坐の悟り", Description = "パスを2回以上使った後に実物札を置くと、パスを1回復。各局2回。上限1なら1回使用で発動。", Effect = SevenEffect.Restore, MaxUses = 2, Scope = SevenScope.Round, Amount = 1, MinPasses = 2 },
            new SevenAbilityRule { CharacterId = "huajiao", DisplayName = "旅の道案内", Description = "自分に合法札なしの時、相手の実物合法札を強制配置し、その相手の次の通常パスを無料化。各局1回。", Effect = SevenEffect.Open, MaxUses = 1, Scope = SevenScope.Round, Manual = true, TargetMin = 2 },
            new SevenAbilityRule { CharacterId = "diting", DisplayName = "真偽の看破", Description = "指定相手の1マーク分の札のみ確認（並び順先頭のマーク）。各局2回。", Effect = SevenEffect.Peek, MaxUses = 2, Scope = SevenScope.Round, Manual = true, TargetMin = 2 },
            new SevenAbilityRule { CharacterId = "qishiqi", DisplayName = "七のめぐり", Description = "6または8を置いた後、同じマークの反対側の8または6が合法なら追加配置する。", Effect = SevenEffect.Opposite, MaxUses = 2, Scope = SevenScope.Round, Ranks = new[] {6, 8} },
            new SevenAbilityRule { CharacterId = "linghuzi", DisplayName = "幻狐の反転", Description = "J・Q配置時、次相手は置いた札と同じ列のみ出せる。各局1回。", Effect = SevenEffect.RestrictOnly, MaxUses = 1, Scope = SevenScope.Round, Ranks = new[] {11, 12} },
            new SevenAbilityRule { CharacterId = "chugou", DisplayName = "怒りの火花", Description = "スペードの3〜6を置くと次の相手を1回飛ばす（パス消費なし）。", Effect = SevenEffect.Skip, MaxUses = 2, Scope = SevenScope.Round, Ranks = new[] {3, 4, 5, 6}, SuitMask = 1 },
            new SevenAbilityRule { CharacterId = "balingjun", DisplayName = "大蛇の連なり", Description = "置いた札と同マークで、直後に置ける隣の数字を持っていれば一緒に置く。副能力：A↔Kトンネル切替（局終了まで）またはパス1回回復を各局1回選択。連鎖と副能力は同じ局に併用不可。", Effect = SevenEffect.Chain, MaxUses = 2, Scope = SevenScope.Round },
            new SevenAbilityRule { CharacterId = "yongye", DisplayName = "彩花のめぐり", Description = "赤黒両色を配置後、次相手の別列1つをその手番だけ封鎖。各局1回。", Effect = SevenEffect.RestrictBlock, MaxUses = 1, Scope = SevenScope.Round },
            new SevenAbilityRule { CharacterId = "taotao", DisplayName = "大食い勝負", Description = "5・10で同列隣接1枚を追加。成功時に消費パス1回復（回復は局1回）。", Effect = SevenEffect.Chain, MaxUses = 0, Scope = SevenScope.Repeat, Ranks = new[] {5, 10} },
            new SevenAbilityRule { CharacterId = "taowu", DisplayName = "猛獣の連撃", Description = "残り手札5枚以下で札を置くと次の相手を1回飛ばす（パス消費なし）。", Effect = SevenEffect.Skip, MaxUses = 1, Scope = SevenScope.Recharge, RechargeRounds = 1, MaxHand = 5 },
            new SevenAbilityRule { CharacterId = "kuloumao", DisplayName = "骨のおまもり", Description = "他者脱落でパス1回復。各局1回。", Effect = SevenEffect.Outrestore, MaxUses = 1, Scope = SevenScope.Round },
            new SevenAbilityRule { CharacterId = "xiangtai", DisplayName = "おそろいのしるし", Description = "♥♦同数字の合法ペアを配置すると、次相手は黒札不可。封鎖しか原因がなければ無料パス。各局1回。", Effect = SevenEffect.Pair, MaxUses = 1, Scope = SevenScope.Round, SuitMask = 6, SecondarySuitMask = 9 },
            new SevenAbilityRule { CharacterId = "dafa", DisplayName = "厳格な管理", Description = "6・8配置時、その列を双方とも次の自手番まで封鎖。各局1回。", Effect = SevenEffect.Lock, MaxUses = 1, Scope = SevenScope.Round, Ranks = new[] {6, 8} },
            new SevenAbilityRule { CharacterId = "huangsi", DisplayName = "人心の交換", Description = "次相手から抽選した2枚のうち自分が置ける方を優先して選択札と交換。提示札を公開。相手2枚以上。", Effect = SevenEffect.Swap, MaxUses = 2, Scope = SevenScope.Round, Manual = true, TargetMin = 2, Sample = 2 },
            new SevenAbilityRule { CharacterId = "huangwu", DisplayName = "修練の連携", Description = "実物5・9・Jを置くと同数字の別マーク札を予約。次手番に合法なら自動追加配置。各局2回。", Effect = SevenEffect.Pair, MaxUses = 2, Scope = SevenScope.Round, Ranks = new[] {5, 9, 11} },
            new SevenAbilityRule { CharacterId = "qiongdachang", DisplayName = "隊長の猛進", Description = "3以下または10以上の札を置くと次の相手を1回飛ばす。", Effect = SevenEffect.Skip, MaxUses = 1, Scope = SevenScope.Round, Ranks = new[] {1, 2, 3, 10, 11, 12, 13} },
            new SevenAbilityRule { CharacterId = "xielanlan", DisplayName = "静かな歌声", Description = "連続2回目の通常パスを無料にする。各局1回。", Effect = SevenEffect.Freepass, MaxUses = 1, Scope = SevenScope.Round },
            new SevenAbilityRule { CharacterId = "putao", DisplayName = "噂の収集", Description = "指定相手のランダム4枚まで確認。各局同相手1回。", Effect = SevenEffect.Peek, MaxUses = 3, Scope = SevenScope.Round, Manual = true, Sample = 4, TargetMin = 2 },
            new SevenAbilityRule { CharacterId = "jiazhutao", DisplayName = "諦めない心", Description = "残り5枚以下で脱落寸前ならパス1回復し、次の自手番に可能なら1空白を飛び越え追加配置。試合1回。", Effect = SevenEffect.Guard, MaxUses = 1, Scope = SevenScope.Match, MaxHand = 5 },
            new SevenAbilityRule { CharacterId = "dijiang", DisplayName = "心眼の飛躍", Description = "3枚配置後、封鎖列の隣接実物札または1空白飛び越え札を配置。各局1回。", Effect = SevenEffect.Bridge, MaxUses = 1, Scope = SevenScope.Round, Manual = true, MinPlayed = 3, Jump = 2 },
            new SevenAbilityRule { CharacterId = "hundun", DisplayName = "静かな心", Description = "A・Kでパス1回復。満タンなら同列の反対端札を予約、次手番に合法なら追加配置。各局1回。", Effect = SevenEffect.Restore, MaxUses = 1, Scope = SevenScope.Round, Ranks = new[] {1, 13} },
            new SevenAbilityRule { CharacterId = "zhanhu", DisplayName = "猛虎の威圧", Description = "残り4枚以下で10以上を配置すると別列2つまで相手のみ封鎖。試合2回。", Effect = SevenEffect.Lockall, MaxUses = 2, Scope = SevenScope.Match, Ranks = new[] {10, 11, 12, 13}, MaxHand = 4, Amount = 2 },
            new SevenAbilityRule { CharacterId = "shaguaizao", DisplayName = "草方格", Description = "実物札を配置後、同列で隣接する合法な実物札があれば続けて1枚配置。各局2回。", Effect = SevenEffect.Chain, MaxUses = 2, Scope = SevenScope.Round },
            new SevenAbilityRule { CharacterId = "mu", DisplayName = "お守りのおすそ分け", Description = "5・9を配置すると自分と消費パスのある最も手札が多い相手のパス各1回復。各局1回。", Effect = SevenEffect.Share, MaxUses = 1, Scope = SevenScope.Round, Ranks = new[] {5, 9} },
            new SevenAbilityRule { CharacterId = "yingzhao", DisplayName = "庭園の巡回", Description = "3・4・10・Jを置くと消費済みパスを1回復。各局2回。", Effect = SevenEffect.Restore, MaxUses = 2, Scope = SevenScope.Round, Ranks = new[] {3, 4, 10, 11} },
            new SevenAbilityRule { CharacterId = "fenghuang", DisplayName = "百鳥の飛翔", Description = "同じ列の実物13枚が揃った時、追加で合法な1枚を配置できる。各局1回。", Effect = SevenEffect.ColumnEnd, MaxUses = 1, Scope = SevenScope.Round },
            new SevenAbilityRule { CharacterId = "bibi", DisplayName = "片翼の追走", Description = "直前の他者の配置札に同列で隣接する実物札を置くとパス1回復。各局2回。", Effect = SevenEffect.Follow, MaxUses = 2, Scope = SevenScope.Round },
            new SevenAbilityRule { CharacterId = "sibuxiang-qilin", DisplayName = "瑞雲の渡り", Description = "A↔KトンネルOFF時、自分だけA↔Kの隣接を利用して1枚配置可能。ON時はトンネルで置いた後に追加配置1枚。各局1回。", Effect = SevenEffect.TunnelSelf, MaxUses = 1, Scope = SevenScope.Round },
        };
    }
}
