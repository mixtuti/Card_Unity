using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Seven
{
    /// <summary>連携は個別または共有の試合回数で管理。消費・加点は調整可能。</summary>
    [Serializable]
    public sealed class SevenBondRule
    {
        public string Id, DisplayName, First, Second, Description;
        public bool Shared;
        public int MaxUses = 1, Amount = 1, Threshold = 1, SecondaryThreshold = 3;
        public SevenBondRule Copy() => (SevenBondRule)MemberwiseClone();
        public static SevenBondRule[] MergeDefaults(SevenBondRule[] existing)
        {
            var list=new List<SevenBondRule>();
            foreach(var r in existing??Array.Empty<SevenBondRule>())if(r!=null&&!string.IsNullOrEmpty(r.Id)&&!list.Any(x=>x.Id==r.Id))list.Add(r.Copy());
            foreach(var r in Defaults())if(!list.Any(x=>x.Id==r.Id))list.Add(r);
            return list.ToArray();
        }
        public static SevenBondRule[] Defaults()=>new[]
        {
            new SevenBondRule { Id = "brothers", DisplayName = "貔貅の絆", First = "tianlu", Second = "bixie", Description = "A・K配置時、パス1回復。", Shared = false, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "knight", DisplayName = "騎士と花の約束", First = "zhuangzhuang", Second = "lizhi", Description = "壮壮は第1局の能力+1回、荔枝の黒化1手番短縮。", Shared = false, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "dragons", DisplayName = "龍猫兄弟の連携", First = "erliang", Second = "bajin", Description = "上限超過パスを防ぐ。", Shared = false, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "reunion", DisplayName = "再会の誓い", First = "maomaolei", Second = "panhu", Description = "双方1位でなく、片方が下位2人なら双方+1点。", Shared = true, Amount = 1, Threshold = 2, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "friends", DisplayName = "双尾と幻狐", First = "hetao", Second = "meimei", Description = "残り4枚以下で合法実物札を1枚追加配置。", Shared = false, Amount = 1, Threshold = 4, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "judge", DisplayName = "地府の相棒", First = "diting", Second = "chugou", Description = "双方が固有能力を発動すれば双方+1点。", Shared = true, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "harvest", DisplayName = "福を呼ぶ便り", First = "fuzai", Second = "xiangtai", Description = "双方が♦を配置すれば双方+1点。", Shared = true, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "hospitality", DisplayName = "鹿人店のおもてなし", First = "sibuxiang", Second = "tuye", Description = "双方がパスし脱落しなければ双方+1点。", Shared = true, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "family", DisplayName = "小さな友の絆", First = "fuzai", Second = "hetao", Description = "片方が1位なら双方+1点。", Shared = true, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "justice", DisplayName = "正邪のせめぎ合い", First = "xiezhi", Second = "qiongqi", Description = "上限超過パスを防ぐ。", Shared = false, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "underworld", DisplayName = "冥界のお守り", First = "diting", Second = "kuloumao", Description = "双方が固有能力を発動すれば双方+1点。", Shared = true, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "cheer", DisplayName = "子供たちの声援", First = "xiaoshanque", Second = "chugou", Description = "パス2回以上使用後、配置でパス1回復。", Shared = false, Amount = 1, Threshold = 2, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "snakeBloom", DisplayName = "大蛇と彩花", First = "balingjun", Second = "yongye", Description = "赤札配置で同列隣接の実物札を追加配置。", Shared = false, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "snakeDragon", DisplayName = "蛇龍の静寂", First = "balingjun", Second = "bahe", Description = "黒札配置でパス1回復。", Shared = false, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "yellowBro", DisplayName = "黄家の兄弟", First = "huangsi", Second = "huangwu", Description = "別マークの同数字を追加配置。", Shared = false, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "chaos48", DisplayName = "穷奇48の突撃", First = "qiongdachang", Second = "qiongqi", Description = "A・K配置で次の手番を飛ばす（3人以上）。", Shared = false, Amount = 1, Threshold = 3, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "justice48", DisplayName = "小さな正義", First = "xielanlan", Second = "xiezhi", Description = "上限超過パスを防ぐ。", Shared = false, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "watchBird", DisplayName = "山神の見守り", First = "dafa", Second = "xiaoshanque", Description = "2枚目以降の配置で次相手が5枚以下なら手札を本人だけ確認。", Shared = false, Amount = 1, Threshold = 2, SecondaryThreshold = 5 },
            new SevenBondRule { Id = "uncle", DisplayName = "孟極の家族", First = "jiazhutao", Second = "hetao", Description = "片方1位、双方が脱落・最下位を免れれば双方+1点。", Shared = true, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "primal", DisplayName = "天地の調和", First = "dijiang", Second = "hundun", Description = "3種のマークを配置し3人以上なら逆回り。", Shared = false, Amount = 1, Threshold = 3, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "tigerRabbit", DisplayName = "猛虎と兎の絆", First = "zhanhu", Second = "tuye", Description = "A・K配置後、合法実物札を1枚追加配置。", Shared = false, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "fruit", DisplayName = "果実の友情", First = "putao", Second = "lizhi", Description = "赤黒を配置しパス1回復。", Shared = false, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "gem", DisplayName = "招財宝珠", First = "tianlu", Second = "tubaoshu", Description = "双方♦を配置し片方が2位以内なら双方+2点。", Shared = true, Amount = 2, Threshold = 2, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "desertGreen", DisplayName = "砂漠を緑に", First = "shaguaizao", Second = "xiaoshanque", Description = "双方♦を配置し片方が2位以内なら双方+1点。", Shared = true, Amount = 1, Threshold = 2, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "desertRescue", DisplayName = "砂嵐の救出", First = "shaguaizao", Second = "chugou", Description = "双方パスし片方が2位以内なら双方+1点。", Shared = true, Amount = 1, Threshold = 2, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "tanukiFriend", DisplayName = "かけがえのない親友", First = "mu", Second = "xiangtai", Description = "片方1位なら双方+2点。", Shared = true, Amount = 2, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "tanukiAngel", DisplayName = "救いの天使", First = "mu", Second = "fuzai", Description = "双方が脱落・最下位を免れ片方がパスなら双方+1点。", Shared = true, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "gardenWine", DisplayName = "不酔不帰", First = "yingzhao", Second = "sibuxiang", Description = "双方能力発動し片方2位以内なら双方+1点。", Shared = true, Amount = 1, Threshold = 2, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "birdKing", DisplayName = "百鳥の王への声援", First = "fenghuang", Second = "bibi", Description = "双方が脱落・最下位を免れ片方1位なら双方+1点。", Shared = true, Amount = 1, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "fanClub", DisplayName = "推し活仲間", First = "bibi", Second = "tuye", Description = "双方パスし片方1位なら双方+2点。", Shared = true, Amount = 2, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "qilinBrother", DisplayName = "弟への想い", First = "sibuxiang-qilin", Second = "bixie", Description = "片方1位、片方最下位または脱落なら双方+2点。", Shared = true, Amount = 2, Threshold = 1, SecondaryThreshold = 3 },
            new SevenBondRule { Id = "qilinPixiu", DisplayName = "麒麟と貔貅の絆", First = "sibuxiang-qilin", Second = "tianlu", Description = "双方♦を配置し脱落・最下位を免れれば双方+2点。", Shared = true, Amount = 2, Threshold = 1, SecondaryThreshold = 3 },
        };
    }
    public sealed class SevenBondStatus
    {
        public SevenBondRule Rule;
        public int Partner, Remaining, Activations, Points;
    }
}
