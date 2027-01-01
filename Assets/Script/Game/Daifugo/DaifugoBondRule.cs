using System;
using System.Collections.Generic;

namespace Game.Daifugo
{
    public enum DaifugoBondEffect
    {
        HighSingleDiscard, KnightBoost, GuardAll, Reunion, FriendsBoost, BothAbilities, BothDiamond,
        Hospitality, EitherFirst, PassDiscard, RedSingleClear, PairDiscard, GroupSkip, GuardPass,
        Watch, Uncle, Reverse, RoyalPassClear, GuardReceipt, DiamondTop, PassTop,
        SafePass, AbilityTop, SafeFirst, PassFirst, FirstLast, SafeDiamond
    }

    /// <summary>連携の調整値。試合ごとにコピーし、設定アセット自体は消費しない。</summary>
    [Serializable]
    public sealed class DaifugoBondRule
    {
        public string Id, DisplayName, FirstCharacterId, SecondCharacterId;
        public string Description;
        public DaifugoBondEffect Effect;
        public bool Shared;
        /// <summary>試合全体の最大使用回数。0で無効。</summary>
        public int MaxUses = 1;
        /// <summary>追加枚数・得点・短縮手番数などの効果量。</summary>
        public int Amount = 1;
        /// <summary>発動に必要なパス数、組枚数、上位順位など。</summary>
        public int Threshold = 1;
        /// <summary>残り手札数・対象人数などの追加条件。</summary>
        public int SecondaryThreshold = 2;

        public DaifugoBondRule Copy() => (DaifugoBondRule)MemberwiseClone();
        private static DaifugoBondRule Rule(string id, string name, string first, string second, DaifugoBondEffect effect,
            string description, bool shared = false, int amount = 1, int threshold = 1, int secondary = 2) =>
            new DaifugoBondRule { Id = id, DisplayName = name, FirstCharacterId = first, SecondCharacterId = second,
                Effect = effect, Description = description, Shared = shared, Amount = amount, Threshold = threshold,
                SecondaryThreshold = secondary };

        /// <summary>HTML版の32組。発動回数は試合単位、共有型は双方で同じ残量。</summary>
        public static DaifugoBondRule[] Defaults() => new[]
        {
            Rule("brothers","貔貅の絆","tianlu","bixie",DaifugoBondEffect.HighSingleDiscard,"J/Q/K/A/2の実物単体の後、手札が2枚以上なら弱い実物札を追加捨て。",threshold:11),
            Rule("knight","騎士と花の約束","zhuangzhuang","lizhi",DaifugoBondEffect.KnightBoost,"第1局の壮壮の4切りを追加。荔枝の黒化を短縮。",true),
            Rule("dragons","龍猫兄弟の連携","erliang","bajin",DaifugoBondEffect.GuardAll,"受取・強制パス・数字指定のいずれかを防御。"),
            Rule("reunion","再会の誓い","maomaolei","panhu",DaifugoBondEffect.Reunion,"双方1位以外で、片方が下位2人なら双方に加点。",true,threshold:2),
            Rule("friends","双尾と幻狐","hetao","meimei",DaifugoBondEffect.FriendsBoost,"第1局に固有能力の使用回数を追加。"),
            Rule("judge","地府の相棒","diting","chugou",DaifugoBondEffect.BothAbilities,"同じ局で双方が固有能力を発動すると双方に加点。",true),
            Rule("harvest","福を呼ぶ便り","fuzai","xiangtai",DaifugoBondEffect.BothDiamond,"双方が実物の♦を出した局で双方に加点。",true),
            Rule("hospitality","鹿人店のおもてなし","sibuxiang","tuye",DaifugoBondEffect.Hospitality,"双方がパスし、最下位でなければ双方に加点。",true),
            Rule("family","小さな友の絆","fuzai","hetao",DaifugoBondEffect.EitherFirst,"どちらかが1位なら双方に加点。",true),
            Rule("justice","正邪のせめぎ合い","xiezhi","qiongqi",DaifugoBondEffect.GuardAll,"受取・強制パス・数字指定のいずれかを防御。"),
            Rule("underworld","冥界のお守り","diting","kuloumao",DaifugoBondEffect.BothAbilities,"双方が固有能力を発動した局で双方に加点。",true),
            Rule("cheer","子供たちの声援","xiaoshanque","chugou",DaifugoBondEffect.PassDiscard,"パス2回以上の後、手札2枚以上なら弱い実物札を追加捨て。",threshold:2),
            Rule("snakeBloom","大蛇と彩花","balingjun","yongye",DaifugoBondEffect.RedSingleClear,"♥と♦を出した局の実物単体で場を流す（数字指定・場流し時を除く）。"),
            Rule("snakeDragon","蛇龍の静寂","balingjun","bahe",DaifugoBondEffect.GuardAll,"受取・強制パス・数字指定のいずれかを防御。"),
            Rule("yellowBro","黄家の兄弟","huangsi","huangwu",DaifugoBondEffect.PairDiscard,"実物2枚組を出した後、手札2枚以上なら弱い実物札を追加捨て。",threshold:2),
            Rule("chaos48","穷奇48の突撃","qiongdachang","qiongqi",DaifugoBondEffect.GroupSkip,"3枚以上の組の後、手札が残り場が流れなければ次の手番を飛ばす。",threshold:3),
            Rule("justice48","小さな正義","xielanlan","xiezhi",DaifugoBondEffect.GuardPass,"強制パスまたはスキップを防御。"),
            Rule("watchBird","山神の見守り","dafa","xiaoshanque",DaifugoBondEffect.Watch,"2回目以降の出札で次の相手が残り5枚以下なら本人だけ手札を確認。",threshold:2,secondary:5),
            Rule("uncle","孟極の家族","jiazhutao","hetao",DaifugoBondEffect.Uncle,"片方が1位、他方が最下位・都落ちでなければ双方に加点。",true),
            Rule("primal","天地の調和","dijiang","hundun",DaifugoBondEffect.Reverse,"3種類の実物マークを出し、3人以上が残っていると進行方向反転。",threshold:3,secondary:3),
            Rule("tigerRabbit","猛虎と兎の絆","zhanhu","tuye",DaifugoBondEffect.RoyalPassClear,"パス後、残り4枚以下でJ/Q/Kの実物単体を出すと場を流す。",secondary:4),
            Rule("fruit","果実の友情","putao","lizhi",DaifugoBondEffect.GuardReceipt,"渡し札の受取を防御。"),
            Rule("gem","招財宝珠","tianlu","tubaoshu",DaifugoBondEffect.DiamondTop,"双方が♦を出し、片方が2位以内なら双方に加点。",true,2,2),
            Rule("desertGreen","砂漠を緑に","shaguaizao","xiaoshanque",DaifugoBondEffect.DiamondTop,"双方が♦を出し、片方が2位以内なら双方に加点。",true,threshold:2),
            Rule("desertRescue","砂嵐の救出","shaguaizao","chugou",DaifugoBondEffect.PassTop,"双方がパスし、片方が2位以内なら双方に加点。",true,threshold:2),
            Rule("tanukiFriend","かけがえのない親友","mu","xiangtai",DaifugoBondEffect.EitherFirst,"どちらかが1位なら双方に加点。",true,2),
            Rule("tanukiAngel","救いの天使","mu","fuzai",DaifugoBondEffect.SafePass,"双方が最下位・都落ちを免れ、片方がパスすれば双方に加点。",true),
            Rule("gardenWine","不酔不帰","yingzhao","sibuxiang",DaifugoBondEffect.AbilityTop,"双方が固有能力を発動し、片方が2位以内なら双方に加点。",true,threshold:2),
            Rule("birdKing","百鳥の王への声援","fenghuang","bibi",DaifugoBondEffect.SafeFirst,"双方が最下位・都落ちを免れ、片方が1位なら双方に加点。",true),
            Rule("fanClub","推し活仲間","bibi","tuye",DaifugoBondEffect.PassFirst,"双方がパスし、片方が1位なら双方に加点。",true,2),
            Rule("qilinBrother","弟への想い","sibuxiang-qilin","bixie",DaifugoBondEffect.FirstLast,"片方が1位、他方が最下位・都落ちなら双方に加点。",true,2),
            Rule("qilinPixiu","麒麟と貔貅の絆","sibuxiang-qilin","tianlu",DaifugoBondEffect.SafeDiamond,"双方が♦を出し、最下位・都落ちを免れれば双方に加点。",true,2)
        };

        /// <summary>既存調整を保持し、新規の連携だけ追加。</summary>
        public static DaifugoBondRule[] MergeDefaults(DaifugoBondRule[] existing)
        {
            var list = new List<DaifugoBondRule>();
            foreach (var rule in existing ?? Array.Empty<DaifugoBondRule>())
                if (rule != null && !string.IsNullOrEmpty(rule.Id) && !list.Exists(x => x.Id == rule.Id)) list.Add(rule.Copy());
            foreach (var rule in Defaults()) if (!list.Exists(x => x.Id == rule.Id)) list.Add(rule);
            return list.ToArray();
        }
    }

    /// <summary>UI・統計へ渡す公開スナップショット。物理札や非公開情報を含まない。</summary>
    public sealed class DaifugoBondStatus
    {
        public string Id, DisplayName, Description;
        public int PartnerSeat, Remaining, Maximum, Activations, Eligible, Blocked, Points;
        public int Amount, Threshold, SecondaryThreshold;
        public bool Shared;
    }
}
