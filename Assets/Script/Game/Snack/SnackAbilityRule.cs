using System;
using System.Linq;
using System.Collections.Generic;
namespace Game.Snack
{
    /// <summary>能力の調整値。Inspectorの配列に登録すると同じIDの既定値を上書きする。</summary>
    [Serializable]
    public sealed class SnackAbilityRule
    {
        public string CharacterId, Name, Description, Effect, Scope;
        public bool Manual;
        public int MaxUses, RestRounds, Amount, Secondary, Threshold, Limit;
        public static SnackAbilityRule[] Defaults()=>new[]{
            new SnackAbilityRule { CharacterId="tianlu", Name="招財のひとくち", Description="勝利時、2人戦は+2点、3人戦は+3点、4人戦は+3点、5人戦は+4点。2連敗目以降におやつを1点食べる（0点未満にはならない）。", Effect="win", Scope="repeat", MaxUses=0, RestRounds=0, Amount=3, Secondary=1, Threshold=2, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="tubaoshu", Name="摩尼宝珠", Description="実物同数字の取り合いで敗北すると宝珠1（最大2）。非衝突勝利で全消費、1個につき+2点。", Effect="collisionBonus", Scope="repeat", MaxUses=0, RestRounds=0, Amount=2, Secondary=0, Threshold=2, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="zhuangzhuang", Name="騎士の盾", Description="取り合いになっても、その札を勝利候補に残せる。通常の距離・同マーク判定はそのまま。", Effect="rescue", Scope="recharge", MaxUses=1, RestRounds=1, Amount=1, Secondary=0, Threshold=0, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="bixie", Name="おやつの吞噬", Description="勝利した時、他の持ち点最多の神獣から最大2点を奪う。", Effect="steal", Scope="recharge", MaxUses=1, RestRounds=1, Amount=2, Secondary=0, Threshold=0, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="sibuxiang", Name="鹿人店のサービス", Description="第3・6局の終了時、本人+2点、最下位の他の1体にも+1点。", Effect="service", Scope="repeat", MaxUses=0, RestRounds=0, Amount=2, Secondary=1, Threshold=3, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="hetao", Name="双尾の挑戦", Description="偶数札なら通常通り勝利でき、勝利時+3点。奇数札は目標と同じ数字の時だけ勝利可能、勝利時+5点。", Effect="evenRisk", Scope="repeat", MaxUses=0, RestRounds=0, Amount=3, Secondary=5, Threshold=0, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="tuye", Name="月からの差し入れ", Description="2連敗すると+3点を獲得。発動して連敗数をリセット。", Effect="loss2", Scope="match", MaxUses=2, RestRounds=0, Amount=3, Secondary=0, Threshold=2, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="fuzai", Name="豊穣の実り", Description="取り合いせず目標との実物の距離が1なら、勝敗を問わず+1点。", Effect="harvest", Scope="repeat", MaxUses=0, RestRounds=0, Amount=1, Secondary=0, Threshold=1, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="meimei", Name="幻術・先読み", Description="次の局の目標カードと基本配当を自分だけ確認できる。試合2回（最終局は不可）。", Effect="peekNext", Scope="match", MaxUses=2, RestRounds=0, Amount=1, Secondary=0, Threshold=0, Limit=0, Manual=true },
            new SnackAbilityRule { CharacterId="lizhi", Name="厄払いの花", Description="取り合いで敗北したら+2点。その後1局は黒化し再発動不可（壮壮との連携で短縮）。", Effect="darkRescue", Scope="repeat", MaxUses=0, RestRounds=0, Amount=2, Secondary=0, Threshold=1, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="kingin", Name="兄弟のおつかい", Description="奇数局は金角が勝利+2、偶数局は银角が衝突敗北+1。", Effect="siblings", Scope="repeat", MaxUses=0, RestRounds=0, Amount=2, Secondary=1, Threshold=0, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="xiaoshanque", Name="花の導き", Description="ハートの札を出すと判定距離を1縮める（最小0）。取り合い判定は実物数字のまま。", Effect="heart", Scope="repeat", MaxUses=0, RestRounds=0, Amount=1, Secondary=0, Threshold=0, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="erliang", Name="飛脚の加速", Description="取り合いせず目標との実物距離が2なら0、3なら1にする。", Effect="speed", Scope="recharge", MaxUses=1, RestRounds=1, Amount=2, Secondary=0, Threshold=2, Limit=3, Manual=false },
            new SnackAbilityRule { CharacterId="bajin", Name="龍吼", Description="取り合いせず8以上の札を出すと、最も近い他の勝利候補の判定距離を2増やす。", Effect="roar", Scope="recharge", MaxUses=1, RestRounds=2, Amount=2, Secondary=0, Threshold=8, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="maomaolei", Name="永生・転生", Description="3連敗すると+5点。", Effect="rebirth", Scope="match", MaxUses=1, RestRounds=0, Amount=5, Secondary=0, Threshold=3, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="liuxing", Name="星のかけら", Description="負けるたび星を1個（最大3）集める。星2個で勝利+3点、3個で+6点、星を全消費。", Effect="stars", Scope="repeat", MaxUses=0, RestRounds=0, Amount=3, Secondary=6, Threshold=2, Limit=3, Manual=false },
            new SnackAbilityRule { CharacterId="qiongqi", Name="混沌の切り札", Description="選んだ実物札の判定距離を半分（切り捨て、実物距離1以上は最低1）にする。取り合い自体は無効化できない。", Effect="wild", Scope="recharge", MaxUses=1, RestRounds=1, Amount=2, Secondary=0, Threshold=0, Limit=0, Manual=true },
            new SnackAbilityRule { CharacterId="xiezhi", Name="公正な裁き", Description="非衝突・実物距離1以内で惜敗すると+1点。次局の勝者に出した数字を指定（持っていなければ自由）。試合2回。", Effect="rankOrder", Scope="match", MaxUses=2, RestRounds=0, Amount=1, Secondary=0, Threshold=1, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="panhu", Name="五色の神光", Description="勝敗を問わず4種類の実物マークを出し終えた時+4点。", Effect="suits", Scope="match", MaxUses=1, RestRounds=0, Amount=4, Secondary=0, Threshold=4, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="bahe", Name="黒龍の反転", Description="選んだ実物札について、その局の最大可能距離から実物距離を引いた値を判定距離にする。遠い札が強くなる。", Effect="reverse", Scope="recharge", MaxUses=1, RestRounds=2, Amount=1, Secondary=0, Threshold=0, Limit=0, Manual=true },
            new SnackAbilityRule { CharacterId="suanni", Name="香煙の縛り", Description="目標と同色の札が手札にあれば、その色のみ選べる。同色札で勝利+3点、同色なしで勝利+1点。", Effect="colorRisk", Scope="repeat", MaxUses=0, RestRounds=0, Amount=3, Secondary=1, Threshold=0, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="huajiao", Name="旅路の交換", Description="第2局以降、過去の出札（目標札を除く）から現目標に最も近い実物札と選択手札を交換。初期1回、1局休息。", Effect="recycle", Scope="recharge", MaxUses=1, RestRounds=1, Amount=1, Secondary=0, Threshold=2, Limit=0, Manual=true },
            new SnackAbilityRule { CharacterId="diting", Name="心を聴く耳", Description="未確認の相手1体の残り手札を見る。相手の選択札は知らせない。同一対象は試合中1回。", Effect="intel", Scope="match", MaxUses=2, RestRounds=0, Amount=0, Secondary=0, Threshold=0, Limit=0, Manual=true },
            new SnackAbilityRule { CharacterId="qishiqi", Name="七の導き", Description="非衝突の7は毎局距離0。7の取り合いで敗北した場合は+2点（試合1回）。", Effect="seven", Scope="match", MaxUses=1, RestRounds=0, Amount=2, Secondary=0, Threshold=7, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="linghuzi", Name="幻狐の鏡", Description="選んだ札の数字を14−実物数字に見立てて距離を判定。取り合いは実物数字。", Effect="mirror", Scope="recharge", MaxUses=1, RestRounds=2, Amount=14, Secondary=0, Threshold=0, Limit=0, Manual=true },
            new SnackAbilityRule { CharacterId="chugou", Name="怒りの火花", Description="同数字の取り合いで勝てず、別の勝者がいる局に、その勝者から最大2点を奪う。", Effect="retaliate", Scope="match", MaxUses=2, RestRounds=0, Amount=2, Secondary=0, Threshold=0, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="balingjun", Name="大蛇の連なり", Description="直前の自分の実物札と数字が1違いなら判定距離を2縮める（最小0）。", Effect="chain", Scope="repeat", MaxUses=0, RestRounds=0, Amount=2, Secondary=0, Threshold=1, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="yongye", Name="彩花の封印", Description="非衝突・目標同マークで惜敗した場合、次局の勝者のそのマークを禁止。他マークがなければ自由。試合2回。最終局は+1点。", Effect="suitOrder", Scope="match", MaxUses=2, RestRounds=0, Amount=1, Secondary=0, Threshold=0, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="taotao", Name="大食いの大逆転", Description="持ち越し込み配当6以上で勝利+4、配当5で実物数字一致勝利+2。試合2回。", Effect="carry", Scope="match", MaxUses=2, RestRounds=0, Amount=4, Secondary=2, Threshold=6, Limit=5, Manual=false },
            new SnackAbilityRule { CharacterId="taowu", Name="猛獣の連撃", Description="2連勝+2点、3連勝+4点、4連勝以降+6点が上限。負けるとリセット。", Effect="streak", Scope="repeat", MaxUses=0, RestRounds=0, Amount=2, Secondary=6, Threshold=2, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="kuloumao", Name="骨のおまもり", Description="他者の次局制約・距離悪化を最初の1件無効（試合2回）。未使用なら第7局の非衝突敗北で+1点。", Effect="guard", Scope="match", MaxUses=2, RestRounds=0, Amount=1, Secondary=0, Threshold=0, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="xiangtai", Name="小さな幸運", Description="非衝突・目標同マークで敗北+1。その直後の局に同じマークで勝利なら+2。毎局条件ごと。", Effect="suitBonus", Scope="repeat", MaxUses=0, RestRounds=0, Amount=1, Secondary=2, Threshold=0, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="dafa", Name="厳格な指定", Description="非衝突・目標同マークで惜敗すると勝者の次局マークを指定。指定不能なら+1。初期1回・1局休息。最終局は+1。", Effect="suitOrder", Scope="recharge", MaxUses=1, RestRounds=1, Amount=1, Secondary=0, Threshold=0, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="huangsi", Name="人心の指定", Description="非衝突・実物距離1以内の惜敗時+1、勝者を次局A〜6または8〜Kに指定（出札の数字に応じる）。該当札なしは自由。初期1回・1局休息。", Effect="rankOrder", Scope="recharge", MaxUses=1, RestRounds=1, Amount=1, Secondary=0, Threshold=1, Limit=7, Manual=false },
            new SnackAbilityRule { CharacterId="huangwu", Name="修練の実り", Description="取り合いせず実物距離1で修練1。3個で即+4点、全消費。最終局に残存1個につき+1点。", Effect="harvest", Scope="repeat", MaxUses=0, RestRounds=0, Amount=4, Secondary=1, Threshold=1, Limit=3, Manual=false },
            new SnackAbilityRule { CharacterId="qiongdachang", Name="隊長の咆哮", Description="取り合いせず8以上を出すと、最も近い他候補の距離を+1。", Effect="roar", Scope="match", MaxUses=3, RestRounds=0, Amount=1, Secondary=0, Threshold=8, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="xielanlan", Name="小さな歌声", Description="前局敗北後、前局より小さい実物数字で非衝突勝利なら+3点。試合2回。", Effect="loss2", Scope="match", MaxUses=2, RestRounds=0, Amount=3, Secondary=0, Threshold=1, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="putao", Name="噂の収集", Description="第2〜6局の選択前、指定相手の残り手札からランダム2枚まで確認。試合3回・同相手可。", Effect="intel", Scope="match", MaxUses=3, RestRounds=0, Amount=2, Secondary=0, Threshold=2, Limit=1, Manual=true },
            new SnackAbilityRule { CharacterId="jiazhutao", Name="諦めない心", Description="2連敗後に非衝突で勝利+4点、3連敗以上から勝利+6点。試合1回。", Effect="rebirth", Scope="match", MaxUses=1, RestRounds=0, Amount=4, Secondary=6, Threshold=2, Limit=3, Manual=false },
            new SnackAbilityRule { CharacterId="dijiang", Name="心眼の光", Description="第1〜5局、次の2局の基本配当だけ確認。試合2回。", Effect="peekNext", Scope="match", MaxUses=2, RestRounds=0, Amount=2, Secondary=0, Threshold=0, Limit=0, Manual=true },
            new SnackAbilityRule { CharacterId="hundun", Name="静かな調和", Description="目標と異色の札を非衝突で出すと距離−1（最小0）。同色は変化なし。", Effect="contrast", Scope="repeat", MaxUses=0, RestRounds=0, Amount=1, Secondary=0, Threshold=0, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="zhanhu", Name="猛虎の挑戦", Description="8以上の札は通常どおり勝利でき、勝利時+3点。7以下の札は目標と同数字の場合のみ勝利可能、勝利時+5点。", Effect="highRisk", Scope="repeat", MaxUses=0, RestRounds=0, Amount=3, Secondary=5, Threshold=8, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="shaguaizao", Name="お弁当の発掘", Description="非衝突の敗北でお弁当1個。2個で+3点を獲得して全消費。", Effect="bento", Scope="repeat", MaxUses=0, RestRounds=0, Amount=3, Secondary=0, Threshold=2, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="mu", Name="小さな賽銭箱", Description="非衝突・距離2以内の敗北で賽銭1。3個で+4点、残りは最終局に1個1点で精算。", Effect="offering", Scope="repeat", MaxUses=0, RestRounds=0, Amount=4, Secondary=1, Threshold=2, Limit=3, Manual=false },
            new SnackAbilityRule { CharacterId="yingzhao", Name="哈哈草の一杯", Description="実物距離2〜3の非衝突札で1点消費し距離−2。おやつが1点以上の時のみ、各局1回。", Effect="gardenRisk", Scope="round", MaxUses=1, RestRounds=0, Amount=2, Secondary=1, Threshold=2, Limit=3, Manual=false },
            new SnackAbilityRule { CharacterId="fenghuang", Name="百鳥の喝采", Description="非衝突の同マーク勝利時+3点。試合2回。", Effect="birdPraise", Scope="match", MaxUses=2, RestRounds=0, Amount=3, Secondary=0, Threshold=0, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="bibi", Name="推しへの声援", Description="前局の勝者が出したマークと同じマーク・別数字の非衝突札で勝利すると+2点。毎局。", Effect="fan", Scope="repeat", MaxUses=0, RestRounds=0, Amount=2, Secondary=0, Threshold=0, Limit=0, Manual=false },
            new SnackAbilityRule { CharacterId="sibuxiang-qilin", Name="瑞獣の慈愛", Description="非衝突・実物距離1以内で惜敗すると+1点。毎局。", Effect="mercy", Scope="repeat", MaxUses=0, RestRounds=0, Amount=1, Secondary=0, Threshold=1, Limit=0, Manual=false },
        };
        public static Dictionary<string,SnackAbilityRule> Merge(SnackAbilityRule[] overrides)
        {
            var map=Defaults().ToDictionary(r=>r.CharacterId);
            if(overrides!=null)foreach(var r in overrides)if(r!=null&&!string.IsNullOrEmpty(r.CharacterId))map[r.CharacterId]=r;
            return map;
        }
    }
}
