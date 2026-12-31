using Game.Poker.Abilities;
using Game.Poker;
using Game.Cards;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>初期能力設定をScriptableObjectとして登録する。</summary>
    public static class PokerAbilityPresetTools
    {
        /// <summary>能力プリセットの格納先。</summary>
        private const string Folder = "Assets/Data/Characters/Abilities/Poker";

        /// <summary>既存アセットを上書きせず、全48体分の能力を作る。</summary>
        [MenuItem("Tools/Poker/Create Ability Presets")]
        public static void CreatePresets()
        {
            EnsureFolder(Folder);
            Create("tianlu", "天禄",
                Rule("win_bonus", "招財", PokerAbilityCondition.Win, Effect(4)),
                Rule("appetite", "食いしん坊", PokerAbilityCondition.Participation, Effect(-1), priority: 5));
            Create("bixie", "辟邪", Rule("devour", "おやつの吞噬", PokerAbilityCondition.Win,
                Effect(-2, PokerAbilityTarget.HighestOther), priority: 10));
            Create("sibu", "四不像", Rule("shop_service", "鹿人店のサービス", PokerAbilityCondition.EveryNthRound,
                Effect(3), value: 3, additional: Effect(1, PokerAbilityTarget.LowestOther)));
            Create("tuye", "兔爷", Rule("gift", "気前のいい差し入れ", PokerAbilityCondition.LossStreak,
                Effect(3), value: 2, uses: 2, priority: 20));
            Create("fuzai", "福仔", Rule("harvest", "豊穣の恵み", PokerAbilityCondition.EveryNthRound,
                new PokerAbilityEffect { Type = PokerAbilityEffectType.SoleLastBonus, Points = 2, SoleLastPoints = 3 }, value: 3));
            var purify = Rule("purify", "厄払い", PokerAbilityCondition.Loss,
                new PokerAbilityEffect { Type = PokerAbilityEffectType.RefundPaid, RefundPercent = 100 }, cooldown: 2);
            purify.CooldownVisual = PokerCooldownVisual.Blackened;
            Create("lizhi", "荔枝", purify);
            Create("maomaolei", "猫猫泪", Rule("rebirth", "永生・転生", PokerAbilityCondition.PointsAtMost,
                Effect(8), value: 10, uses: 1, priority: 30));
            CreateRemaining();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("ポーカー能力プリセットを生成しました。既存データは変更していません。");
        }

        /// <summary>ブラウザ版v2.19.2の追加能力。既存アセットは上書きしない。</summary>
        private static void CreateRemaining()
        {
            var r = Action("gems", "摩尼宝珠", PokerAbilityAction.ExtraDraw, 0, 0, 1);
            r.CounterLimit = 2; r.ActionCounterCost = 2;
            Create("tubaoshu", "吐宝鼠", r);
            r = Action("extra_draw", "騎士の一手", PokerAbilityAction.ExtraDraw, 2, 1, 2);
            r.Minimum = 1;
            Create("zhuangzhuang", "壮壮", r);
            r = Metric("special", "双尾の大逆転", PokerAbilityMetric.SpecialHand, 1, new PokerAbilityEffect { Points = 2, WinBonus = 8 });
            r.RequireSpecialHand = true; r.SameRankPriority = true; r.MetricRank = CardRank.Two;
            Create("hetao", "核桃", r);
            Create("meimei", "美美", Action("foresight", "幻術・先読み", PokerAbilityAction.ReorderDeck, 1, 2, 3));
            Create("kingin", "金角 & 银角",
                Metric("gold", "金角のおつかい", PokerAbilityMetric.RoundParity, 1, Effect(3), PokerAbilityOutcome.Win, maximum: 1),
                Metric("silver", "银角のおつかい", PokerAbilityMetric.RoundParity, 0, Effect(2), PokerAbilityOutcome.Loss, maximum: 0));
            r = Metric("flower", "花咲く手札", PokerAbilityMetric.SuitCount, 3, Table(3, 2, 4, 3));
            r.MetricSuit = CardSuit.Hearts;
            Create("xiaoshanque", "小山雀", r);
            Create("erliang", "二两", Metric("improve", "飛脚の速達便", PokerAbilityMetric.ImprovedRank, 1, new PokerAbilityEffect { Points = 1, WinBonus = 3 }));
            Create("bajin", "八斤", Action("shuffle", "龍吼・大暴れ", PokerAbilityAction.ShuffleOthers, 1, 3, 1));
            r = Metric("stars", "星のかけら", PokerAbilityMetric.Counters, 2, Table(2, 4, 3, 8), PokerAbilityOutcome.Win);
            r.CounterLimit = 3; r.SpendCounterOnSettlement = true;
            Create("liuxing", "流星", r);
            Create("qiongqi", "穷奇", Action("joker", "混沌の切り札", PokerAbilityAction.AttractJoker, 1, 3, 2));
            Create("xiezhi", "獬豸", Metric("justice", "公正な裁き", PokerAbilityMetric.OpeningGap, 1, Table(1, 3, 10, 5), PokerAbilityOutcome.Win, uses: 2));
            Create("panhu", "盘湖", Metric("suits", "五色の神光", PokerAbilityMetric.DistinctSuits, 4, Effect(2)));
            Create("bahe", "巴赫", Action("reverse_numbers", "黒龍の逆鱗", PokerAbilityAction.ReverseNumbers, 2, 2, 1));
            r = Rule("meditation_win", "香煙の静坐", PokerAbilityCondition.Win, Effect(5)); r.NormalDrawLimit = 1; r.LimitNormalDraw = true;
            Create("suanni", "狻猊", r, Metric("meditation_loss", "静坐の恵み", PokerAbilityMetric.ExchangeCount, 0, Effect(2), PokerAbilityOutcome.Loss, maximum: 0));
            Create("huajiao", "花椒", Action("recycle", "旅の拾い物", PokerAbilityAction.Recycle, 2, 1, 3));
            r = Action("peek_role", "真偽の看破", PokerAbilityAction.PeekRole, 3, 0, 1); r.TargetCooldown = 2;
            Create("diting", "谛听", r);
            r = Metric("seven", "七のめぐり", PokerAbilityMetric.RankCount, 1, Table(1, 1, 2, 3, 3, 6)); r.MetricRank = CardRank.Seven;
            Create("qishiqi", "七十七", r);
            Create("linghuzi", "令狐紫", Action("reverse_roles", "幻狐の逆転", PokerAbilityAction.ReverseRoles, 1, 3, 1));
            r = Metric("spark", "怒りの火花", PokerAbilityMetric.WinnerRankDifference, 0, new PokerAbilityEffect { Type = PokerAbilityEffectType.TransferWinner, Points = 2 },
                PokerAbilityOutcome.Loss, maximum: 1, uses: 3); r.Priority = 12;
            Create("chugou", "刍狗", r);
            Create("balingjun", "巴陵君", Metric("run", "大蛇の連なり", PokerAbilityMetric.ConsecutiveRanks, 3, Table(3, 1, 4, 2, 5, 3)));
            r = Action("colors", "彩花のめぐり", PokerAbilityAction.ChooseDraw, 0, 0, 2); r.Minimum = 2;
            Create("yongye", "永夜", r);
            Create("taotao", "桃桃", Metric("bet_win", "大食い勝負", PokerAbilityMetric.Paid, 2,
                new PokerAbilityEffect { Type = PokerAbilityEffectType.PaidBonus, Points = 1, MaximumPoints = 4 }, PokerAbilityOutcome.Win, uses: 2));
            Create("taowu", "梼杌", Metric("streak", "猛獣の連撃", PokerAbilityMetric.WinStreak, 2, Table(2, 2, 3, 4)));
            Create("kuloumao", "骷髅猫", Metric("last", "骨のおまもり", PokerAbilityMetric.OpeningLast, 1, Effect(2), uses: 3));
            r = Action("red_pair", "おそろいのしるし", PokerAbilityAction.ExtraDraw, 3, 0, 1); r.ProtectRedPair = true;
            Create("xiangtai", "翔太", r);
            r = Metric("declare_two", "厳格な進行", PokerAbilityMetric.ExchangeCount, 2, Effect(5), PokerAbilityOutcome.Win, maximum: 2);
            r.Action = PokerAbilityAction.DeclareTwo; r.SettleAfterAction = true; r.SecondaryMetric = PokerAbilityMetric.ActionUsed; r.SecondaryMinimum = 1;
            Create("dafa", "大发", r);
            r = Metric("trade", "人心の掌握", PokerAbilityMetric.ActionUsed, 1, Effect(1), PokerAbilityOutcome.Win, uses: 1);
            r.Action = PokerAbilityAction.Trade; r.RechargeRounds = 2; r.SettleAfterAction = true;
            Create("huangsi", "黄四", r);
            Create("huangwu", "黄五", Metric("improve", "修練の成果", PokerAbilityMetric.ImprovedRank, 1, Table(1, 1, 2, 2)));
            Create("qiongdachang", "穷大长", Action("shuffle_all", "隊長の大暴れ", PokerAbilityAction.ShuffleAll, 1, 3, 1));
            Create("xielanlan", "谢兰兰", Metric("song", "小さな歌声", PokerAbilityMetric.Paid, 1, Effect(1), PokerAbilityOutcome.Loss, maximum: 2, uses: 3));
            r = Action("rumor", "噂の収集", PokerAbilityAction.PeekOpponentCards, 3, 0, 3); r.TargetCooldown = -1;
            Create("putao", "葡萄", r);
            r = Rule("persevere", "諦めない心", PokerAbilityCondition.LossStreak, Effect(5), value: 3, uses: 1);
            r.Action = PokerAbilityAction.ExtraDraw; r.ActionLossStreak = 2; r.ActionAmount = 1; r.SettleAfterAction = true;
            Create("jiazhutao", "夹竹桃", r);
            Create("dijiang", "帝江", Action("peek_deck", "心眼の光", PokerAbilityAction.PeekDeck, 3, 1, 3));
            Create("hundun", "混沌", Metric("calm", "静かな心", PokerAbilityMetric.ExchangeCount, 0, new PokerAbilityEffect { Points = 1, WinBonus = 3 }, maximum: 0));
            r = Metric("risk", "闘志の賭け", PokerAbilityMetric.ActionUsed, 1, new PokerAbilityEffect { Points = -1, WinBonus = 6 }, uses: 2);
            r.Action = PokerAbilityAction.DeclareRisk; r.Minimum = 1; r.SecondaryMetric = PokerAbilityMetric.Paid; r.SecondaryMinimum = 3; r.SettleAfterAction = true;
            Create("zhanhu", "战虎", r);
            Create("shaguaizao", "沙拐枣", Action("dig", "砂中の発掘", PokerAbilityAction.Recycle, 1, 1, 3));
            r = Metric("offering", "小さな神社", PokerAbilityMetric.Counters, 2, new PokerAbilityEffect { Type = PokerAbilityEffectType.RefundCapped, MaximumPoints = 2 });
            r.CounterLimit = 2; r.CounterMinRole = (int)PokerHandRank.OnePair; r.SpendCounterOnSettlement = true;
            Create("mu", "牧", r);
            Create("yingzhao", "英招",
                Metric("garden_cost", "庭園の手入れ", PokerAbilityMetric.ExchangeCount, 3, Effect(-1), maximum: 3),
                Metric("garden_win", "庭園の収穫", PokerAbilityMetric.ExchangeCount, 3, Effect(4), PokerAbilityOutcome.Win, maximum: 3),
                Metric("garden_small", "庭園の収穫", PokerAbilityMetric.ExchangeCount, 0, Effect(2), PokerAbilityOutcome.Win, maximum: 1));
            Create("fenghuang", "凤皇", Metric("king", "百鳥の王", PokerAbilityMetric.FinalRank, (int)PokerHandRank.Straight, Effect(4), PokerAbilityOutcome.Win, uses: 2));
            r = Metric("wish", "片翼の願い", PokerAbilityMetric.FinalRank, (int)PokerHandRank.TwoPair, new PokerAbilityEffect { Points = 2, WinBonus = 1 });
            r.SecondaryMetric = PokerAbilityMetric.InitialRank; r.SecondaryMinimum = r.SecondaryMaximum = (int)PokerHandRank.OnePair;
            Create("bibi", "比比", r);
            r = Metric("bless", "瑞雲の祝福", PokerAbilityMetric.FinalRank, (int)PokerHandRank.TwoPair, Effect(2));
            r.SecondaryMetric = PokerAbilityMetric.MinColorCount; r.SecondaryMinimum = 2;
            Create("sibuxiang-qilin", "四不相", r);
        }

        /// <summary>数値条件の簡易プリセット。</summary>
        private static PokerAbilityRule Metric(string id, string name, PokerAbilityMetric metric, int minimum, PokerAbilityEffect effect,
            PokerAbilityOutcome outcome = PokerAbilityOutcome.Any, int maximum = -1, int uses = 0)
            => new PokerAbilityRule { AbilityId = id, DisplayName = name, Condition = PokerAbilityCondition.Metric,
                Metric = metric, Minimum = minimum, Maximum = maximum, Effects = new[] { effect }, Outcome = outcome, MaxUses = uses };

        /// <summary>任意発動能力を生成する。</summary>
        private static PokerAbilityRule Action(string id, string name, PokerAbilityAction action, int uses, int recharge, int amount)
            => new PokerAbilityRule { AbilityId = id, DisplayName = name, Action = action, MaxUses = uses, RechargeRounds = recharge, ActionAmount = amount };

        /// <summary>指標のしきい値・点数の組を生成する。</summary>
        private static PokerAbilityEffect Table(params int[] pairs)
        {
            var thresholds = new PokerAbilityThreshold[pairs.Length / 2];
            for (int i = 0; i < thresholds.Length; i++)
                thresholds[i] = new PokerAbilityThreshold { Minimum = pairs[i * 2], Points = pairs[i * 2 + 1] };
            return new PokerAbilityEffect { Type = PokerAbilityEffectType.MetricPoints, Thresholds = thresholds };
        }

        /// <summary>通常の点数効果の初期値を生成する。</summary>
        /// <param name="points">変更点数</param>
        /// <param name="target">対象</param>
        /// <returns>効果設定</returns>
        private static PokerAbilityEffect Effect(int points, PokerAbilityTarget target = PokerAbilityTarget.Self)
            => new PokerAbilityEffect { Points = points, Target = target };

        /// <summary>能力プリセット用の初期設定を生成する。調整は生成後のInspectorで行う。</summary>
        /// <param name="id">能力ID</param>
        /// <param name="name">表示名</param>
        /// <param name="condition">条件</param>
        /// <param name="effect">主効果</param>
        /// <param name="value">条件値</param>
        /// <param name="uses">試合中の上限（0=無制限）</param>
        /// <param name="cooldown">休止局数</param>
        /// <param name="priority">発動優先度</param>
        /// <param name="additional">追加効果</param>
        /// <returns>能力ルール</returns>
        private static PokerAbilityRule Rule(string id, string name, PokerAbilityCondition condition,
            PokerAbilityEffect effect, int value = 1, int uses = 0, int cooldown = 0, int priority = 0,
            PokerAbilityEffect additional = null)
        {
            return new PokerAbilityRule
            {
                AbilityId = id, DisplayName = name, Condition = condition, ConditionValue = value,
                MaxUses = uses, CooldownRounds = cooldown, Priority = priority,
                Effects = additional == null ? new[] { effect } : new[] { effect, additional }
            };
        }

        /// <summary>IDごとのアセットを新規作成する。既存の場合は何もしない。</summary>
        /// <param name="id">キャラクターID</param>
        /// <param name="name">表示名</param>
        /// <param name="rules">能力設定</param>
        private static void Create(string id, string name, params PokerAbilityRule[] rules)
        {
            string path = Folder + "/" + id + ".asset";
            if (AssetDatabase.LoadMainAssetAtPath(path) != null) return;
            PokerAbilityDefinition asset = ScriptableObject.CreateInstance<PokerAbilityDefinition>();
            asset.Configure(id, name, rules);
            AssetDatabase.CreateAsset(asset, path);
        }

        /// <summary>必要なUnityフォルダーを再帰的に作成する。</summary>
        /// <param name="path">Assetsからのパス</param>
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
