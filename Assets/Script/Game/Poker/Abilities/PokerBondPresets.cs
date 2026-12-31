using Game.Cards;

namespace Game.Poker.Abilities
{
    /// <summary>ブラウザ版v2.19.2相当の初期調整値。Inspectorのカタログが優先される。</summary>
    public static class PokerBondPresets
    {
        /// <summary>既定の32組のルールを新規生成する。</summary>
        public static PokerBondRule[] Create()
        {
            var knight = Rule("knight", "騎士と花の約束", "zhuangzhuang", "lizhi", PokerBondCondition.StartModifier, 0, unfolded: false);
            knight.FirstAbilityId = "extra_draw"; knight.SecondAbilityId = "purify";
            knight.ExtraUses = 1; knight.CooldownReduction = 1;
            return new[]
            {
                Rule("brothers", "貔貅の絆", "tianlu", "bixie", PokerBondCondition.EitherWins, 1, 2, false),
                knight,
                Rule("dragons", "龍猫兄弟の連携", "erliang", "bajin", PokerBondCondition.BothDrawEitherImproves, 1, 2, false),
                Rule("reunion", "再会の誓い", "maomaolei", "panhu", PokerBondCondition.BothLoseStreakOrLow, 2, unfolded: false),
                Rule("friends", "双尾と幻狐", "hetao", "meimei", PokerBondCondition.FirstEligibleSecondRank, 1, 2, false),
                Rule("judge", "地府の相棒", "diting", "chugou", PokerBondCondition.LosingSameRoleAsWinner, 1, 2, false),
                Rule("harvest", "福を呼ぶ便り", "fuzai", "xiangtai", PokerBondCondition.BothRed, 1, unfolded: false, cards: 2),
                Rule("hospitality", "鹿人店のおもてなし", "sibu", "tuye", PokerBondCondition.BothLose, 1, unfolded: false),
                Rule("family", "小さな友の絆", "fuzai", "hetao", PokerBondCondition.FirstRankSecondEligible, 1, unfolded: false),
                Rule("justice", "正邪のせめぎ合い", "xiezhi", "qiongqi", PokerBondCondition.EitherWinsWithRank, 1, unfolded: false, rank: PokerHandRank.TwoPair),
                Rule("underworld", "冥界のお守り", "diting", "kuloumao", PokerBondCondition.BothLoseLow, 2, unfolded: false),
                Rule("cheer", "子供たちの声援", "xiaoshanque", "chugou", PokerBondCondition.BothDrawEitherWins, 1),
                Rule("snakeBloom", "大蛇と彩花", "balingjun", "yongye", PokerBondCondition.BothMixedEitherRank, 1, rank: PokerHandRank.Straight),
                Rule("snakeDragon", "蛇龍の静寂", "balingjun", "bahe", PokerBondCondition.BothSameColor, 2, cards: 4),
                Rule("yellowBro", "黄家の兄弟", "huangsi", "huangwu", PokerBondCondition.BothRankEitherImproves, 1),
                Rule("chaos48", "穷奇48の突撃", "qiongdachang", "qiongqi", PokerBondCondition.EitherWinsWithRank, 2, rank: PokerHandRank.ThreeOfAKind),
                Rule("justice48", "小さな正義", "xielanlan", "xiezhi", PokerBondCondition.BothLoseSameRole, 1),
                Rule("watchBird", "山神の見守り", "dafa", "xiaoshanque", PokerBondCondition.EitherSuitsOtherRank, 2, cards: 4),
                Rule("uncle", "孟極の家族", "jiazhutao", "hetao", PokerBondCondition.BothDrawEitherRank, 1, draw: 2),
                Rule("primal", "天地の調和", "dijiang", "hundun", PokerBondCondition.BothLoseExactRank, 2, rank: PokerHandRank.HighCard),
                Rule("tigerRabbit", "猛虎と兎の絆", "zhanhu", "tuye", PokerBondCondition.WinnerOtherLosesRank, 1),
                Rule("fruit", "果実の友情", "putao", "lizhi", PokerBondCondition.BothSuitEitherLoses, 1, suit: CardSuit.Hearts),
                Rule("gem", "招財宝珠", "tianlu", "tubaoshu", PokerBondCondition.BothSuitEitherMore, 3),
                Rule("desertGreen", "砂漠を緑に", "shaguaizao", "xiaoshanque", PokerBondCondition.BothDrawEitherRank, 1, draw: 2),
                Rule("desertRescue", "砂嵐の救出", "shaguaizao", "chugou", PokerBondCondition.BothLoseEitherRank, 1),
                Rule("tanukiFriend", "かけがえのない親友", "mu", "xiangtai", PokerBondCondition.ExactlyOneWins, 2),
                Rule("tanukiAngel", "救いの天使", "mu", "fuzai", PokerBondCondition.BothLoseLow, 2, low: 15),
                Rule("gardenWine", "不酔不帰", "yingzhao", "sibu", PokerBondCondition.BothDrawEitherImproves, 1),
                Rule("birdKing", "百鳥の王への声援", "fenghuang", "bibi", PokerBondCondition.EitherWinsWithRank, 2, rank: PokerHandRank.Straight),
                Rule("fanClub", "推し活仲間", "bibi", "tuye", PokerBondCondition.BothRankEitherLoses, 1),
                Rule("qilinBrother", "弟への想い", "sibuxiang-qilin", "bixie", PokerBondCondition.ExactlyOneWinsWithRank, 2, rank: PokerHandRank.TwoPair),
                Rule("qilinPixiu", "麒麟と貔貅の絆", "sibuxiang-qilin", "tianlu", PokerBondCondition.BothSuit, 2, cards: 2)
            };
        }

        /// <summary>個別条件に対応した初期設定を生成する。</summary>
        private static PokerBondRule Rule(string id, string name, string first, string second, PokerBondCondition condition,
            int points, int uses = 1, bool unfolded = true, int cards = 1, int draw = 1,
            PokerHandRank rank = PokerHandRank.OnePair, int low = 12, CardSuit suit = CardSuit.Diamonds)
        {
            return new PokerBondRule { BondId = id, DisplayName = name, FirstCharacterId = first,
                SecondCharacterId = second, Condition = condition, Points = points, MaxUses = uses,
                RequireUnfolded = unfolded, CardMinimum = cards, DrawMinimum = draw,
                RankMinimum = rank, PointsMaximum = low, Suit = suit };
        }
    }
}
