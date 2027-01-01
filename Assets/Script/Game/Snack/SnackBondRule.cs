using System;
namespace Game.Snack
{
    /// <summary>連携の判定と調整値。共有回数はペア単位で消費。</summary>
    [Serializable] public sealed class SnackBondRule
    {
        public string Id,Name,First,Second,Description;
        public int MaxUses=1,Amount=1,Threshold;
        public static SnackBondRule[] Defaults()=>new[]{
            new SnackBondRule{Id="brothers",Name="貔貅の絆",First="tianlu",Second="bixie",Description="片方勝利",MaxUses=2,Amount=1,Threshold=0},
            new SnackBondRule{Id="knight",Name="騎士と花の約束",First="zhuangzhuang",Second="lizhi",Description="壮壮の初期回数+1、荔枝の黒化短縮",MaxUses=1,Amount=1,Threshold=0},
            new SnackBondRule{Id="dragons",Name="龍猫兄弟の連携",First="erliang",Second="bajin",Description="距離2以上で距離−1（個別）",MaxUses=1,Amount=1,Threshold=2},
            new SnackBondRule{Id="reunion",Name="再会の誓い",First="maomaolei",Second="panhu",Description="双方敗北・どちらか2連敗",MaxUses=1,Amount=2,Threshold=2},
            new SnackBondRule{Id="friends",Name="双尾と幻狐",First="hetao",Second="meimei",Description="双方非衝突・距離2以内",MaxUses=2,Amount=1,Threshold=2},
            new SnackBondRule{Id="judge",Name="地府の相棒",First="diting",Second="chugou",Description="どちらか衝突",MaxUses=2,Amount=1,Threshold=0},
            new SnackBondRule{Id="harvest",Name="福を呼ぶ便り",First="fuzai",Second="xiangtai",Description="双方赤・片方勝利",MaxUses=1,Amount=1,Threshold=0},
            new SnackBondRule{Id="hospitality",Name="鹿人店のおもてなし",First="sibuxiang",Second="tuye",Description="双方敗北・非衝突",MaxUses=1,Amount=1,Threshold=0},
            new SnackBondRule{Id="family",Name="小さな友の絆",First="fuzai",Second="hetao",Description="双方偶数・非衝突",MaxUses=1,Amount=1,Threshold=0},
            new SnackBondRule{Id="justice",Name="正邪のせめぎ合い",First="xiezhi",Second="qiongqi",Description="双方非衝突・距離1以内",MaxUses=1,Amount=2,Threshold=1},
            new SnackBondRule{Id="underworld",Name="冥界のお守り",First="diting",Second="kuloumao",Description="双方敗北・どちらか衝突",MaxUses=1,Amount=1,Threshold=0},
            new SnackBondRule{Id="cheer",Name="子供たちの声援",First="xiaoshanque",Second="chugou",Description="双方非衝突・距離3以内",MaxUses=1,Amount=1,Threshold=3},
            new SnackBondRule{Id="snakeBloom",Name="大蛇と彩花",First="balingjun",Second="yongye",Description="双方赤・片方距離1以内",MaxUses=1,Amount=2,Threshold=1},
            new SnackBondRule{Id="snakeDragon",Name="蛇龍の静寂",First="balingjun",Second="bahe",Description="双方黒・非衝突",MaxUses=1,Amount=1,Threshold=0},
            new SnackBondRule{Id="yellowBro",Name="黄家の兄弟",First="huangsi",Second="huangwu",Description="非衝突・同距離別数字",MaxUses=1,Amount=2,Threshold=0},
            new SnackBondRule{Id="chaos48",Name="穷奇48の突撃",First="qiongdachang",Second="qiongqi",Description="片方だけ衝突",MaxUses=1,Amount=1,Threshold=0},
            new SnackBondRule{Id="justice48",Name="小さな正義",First="xielanlan",Second="xiezhi",Description="双方非衝突・距離2以内",MaxUses=1,Amount=1,Threshold=2},
            new SnackBondRule{Id="watchBird",Name="山神の見守り",First="dafa",Second="xiaoshanque",Description="双方非衝突・目標同マーク",MaxUses=1,Amount=2,Threshold=0},
            new SnackBondRule{Id="uncle",Name="孟極の家族",First="jiazhutao",Second="hetao",Description="双方敗北・片方非衝突距離2以内",MaxUses=1,Amount=1,Threshold=2},
            new SnackBondRule{Id="primal",Name="天地の調和",First="dijiang",Second="hundun",Description="非衝突・目標の両側",MaxUses=1,Amount=1,Threshold=0},
            new SnackBondRule{Id="tigerRabbit",Name="猛虎と兎の絆",First="zhanhu",Second="tuye",Description="片方勝利・もう片方距離2以上",MaxUses=1,Amount=1,Threshold=2},
            new SnackBondRule{Id="fruit",Name="果実の友情",First="putao",Second="lizhi",Description="双方赤・片方勝利",MaxUses=1,Amount=1,Threshold=0},
            new SnackBondRule{Id="gem",Name="招財宝珠",First="tianlu",Second="tubaoshu",Description="非衝突・双方ダイヤなら+2、片方ダイヤでもう片方距離1以内なら+1",MaxUses=1,Amount=2,Threshold=1},
            new SnackBondRule{Id="desertGreen",Name="砂漠を緑に",First="shaguaizao",Second="xiaoshanque",Description="双方非衝突・距離2以内",MaxUses=1,Amount=1,Threshold=2},
            new SnackBondRule{Id="desertRescue",Name="砂嵐の救出",First="shaguaizao",Second="chugou",Description="片方だけ衝突",MaxUses=1,Amount=1,Threshold=0},
            new SnackBondRule{Id="tanukiFriend",Name="かけがえのない親友",First="mu",Second="xiangtai",Description="非衝突・片方勝利",MaxUses=1,Amount=2,Threshold=0},
            new SnackBondRule{Id="tanukiAngel",Name="救いの天使",First="mu",Second="fuzai",Description="双方敗北・非衝突・片方距離1以内",MaxUses=1,Amount=2,Threshold=1},
            new SnackBondRule{Id="gardenWine",Name="不酔不帰",First="yingzhao",Second="sibuxiang",Description="非衝突・同距離",MaxUses=1,Amount=1,Threshold=0},
            new SnackBondRule{Id="birdKing",Name="百鳥の王への声援",First="fenghuang",Second="bibi",Description="非衝突・片方同マーク勝利",MaxUses=1,Amount=2,Threshold=0},
            new SnackBondRule{Id="fanClub",Name="推し活仲間",First="bibi",Second="tuye",Description="非衝突・双方同マーク・片方勝利",MaxUses=1,Amount=2,Threshold=0},
            new SnackBondRule{Id="qilinBrother",Name="弟への想い",First="sibuxiang-qilin",Second="bixie",Description="非衝突・片方勝利・もう片方距離1以内",MaxUses=1,Amount=2,Threshold=1},
            new SnackBondRule{Id="qilinPixiu",Name="麒麟と貔貅の絆",First="sibuxiang-qilin",Second="tianlu",Description="非衝突・双方ダイヤ",MaxUses=1,Amount=2,Threshold=0},
        };
    }
}
