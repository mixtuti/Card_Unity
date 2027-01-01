using System;
using System.Collections.Generic;
using System.Linq;
using Game.Characters;
using Game.Poker.Abilities;
using Game.Daifugo;
using Game.Seven;
using Game.Blackjack;
using Game.SevenBridge;
using Game.Snack;

namespace Framework.Achievements
{
    /// <summary>実際の対戦行動・観戦・収集・将来オンライン実績の初期定義。旧IDは変更しない。</summary>
    public static class AchievementChallengeDefaults
    {
        public static AchievementDefinition[] Build(CharacterCatalog characters)
        {
            var list=new List<AchievementDefinition>();
            AchievementDefinition Add(string id,string title,string desc,AchievementEvent ev,AchievementGame game,int target,
                AchievementRarity rarity,AchievementCategory category=AchievementCategory.Special,string detail="",string character="",bool hidden=false)
            {
                // 数値・報酬は生成後にInspectorで編集できる。
                int coins=rarity==AchievementRarity.Legend?5000:rarity==AchievementRarity.Platinum?2000:rarity==AchievementRarity.Gold?750:rarity==AchievementRarity.Silver?250:80;
                // 発動の初回・大量のキャラ別実績は報酬を少なめにし、コイン経済の急激な変化を抑える。
                if(category==AchievementCategory.Character&&target==1)coins=Math.Min(coins,100);
                var d=new AchievementDefinition{Id="challenge."+id,Title=title,Description=desc,Event=ev,Game=game,
                    Target=target,Rarity=rarity,Coins=coins,Category=category,Detail=detail,CharacterId=character,HiddenUntilUnlocked=hidden};
                list.Add(d);return d;
            }
            void Rule(AchievementGame game,string id,string title,string desc,AchievementRarity rarity,int target=1,bool defeat=false,bool hidden=false)
            {
                Add(game+"."+id+"."+target,title+(target==1?"":" "+target),desc+(target==1?"":"（累計"+target+"回）"),
                    AchievementEvent.RuleFeature,game,target,rarity,defeat?AchievementCategory.Defeat:AchievementCategory.Special,id,hidden:hidden);
            }
            void Match(AchievementGame game,string id,string title,string desc,AchievementRarity rarity,bool defeat=false,bool hidden=false)
                =>Add("match."+game+"."+id,title,desc,AchievementEvent.MatchFeature,game,1,rarity,
                    defeat?AchievementCategory.Defeat:AchievementCategory.Special,id,hidden:hidden);
            void Master(string id,string name,string desc,string[] required, AchievementCategory category,string character="")
            {
                if(required.Length==0)return;
                var d=Add(id,name,desc,AchievementEvent.RequiredAchievements,AchievementGame.Any,required.Length,AchievementRarity.Legend,category,character:character);
                d.RequiredIds=required;
            }
            Rule(AchievementGame.Poker,"maxDrawWin","総入れ替え","その局で許可された通常交換の上限まで交換して勝つ",AchievementRarity.Silver,1,false,false);
            Rule(AchievementGame.Poker,"oneDrawMiracle","一枚の奇跡","通常交換1枚で交換直後にストレートまたはフラッシュを成立",AchievementRarity.Gold,1,false,false);
            Rule(AchievementGame.Poker,"highToFull","化けた手札","通常交換でハイカードからフルハウス以上へ変化",AchievementRarity.Platinum,1,false,true);
            Rule(AchievementGame.Poker,"closeHandWin","紙一重","同じ役の相手を抑えて公開勝利",AchievementRarity.Silver,1,false,false);
            Rule(AchievementGame.Poker,"raisedWin","強気の一手","レイズして局勝利",AchievementRarity.Silver,1,false,false);
            Rule(AchievementGame.Poker,"raisedWin","強気の一手","レイズして局勝利",AchievementRarity.Silver,10,false,false);
            Rule(AchievementGame.Poker,"raisedWin","強気の一手","レイズして局勝利",AchievementRarity.Silver,50,false,false);
            Rule(AchievementGame.Poker,"raisedWin3","攻め続ける者","同一試合でレイズした局を3局連続勝利",AchievementRarity.Gold,1,false,false);
            Rule(AchievementGame.Poker,"noDrawStrictWin","ポーカーフェイス","通常交換・自分による交換系能力なしで公開勝利",AchievementRarity.Gold,1,false,false);
            Rule(AchievementGame.Poker,"highCard3","不運な手札","同一試合でハイカードを3局連続公開",AchievementRarity.Silver,1,true,false);
            Rule(AchievementGame.Poker,"fullLoss","悲劇のフルハウス","フルハウスで公開敗北",AchievementRarity.Gold,1,true,false);
            Rule(AchievementGame.Poker,"fourLoss","上には上がいる","フォーカードで公開敗北",AchievementRarity.Platinum,1,true,false);
            Rule(AchievementGame.Poker,"royalLoss","王の敗北","ロイヤルフラッシュで公開敗北（反転・より強い役等）",AchievementRarity.Legend,1,true,true);
            Rule(AchievementGame.Poker,"weakerDrawLoss","裏目の交換","通常交換で役が弱くなり敗北",AchievementRarity.Silver,1,true,false);
            Rule(AchievementGame.Poker,"maxRaiseLoss","強気の代償","最大レイズを行って敗北",AchievementRarity.Silver,1,true,false);
            Rule(AchievementGame.Poker,"broke","一文無し","自分の残り点が0になる",AchievementRarity.Silver,1,true,false);
            Rule(AchievementGame.Daifugo,"revFromBottom","大革命","前局大貧民の状態で革命または革命返しを発動",AchievementRarity.Gold,1,false,false);
            Rule(AchievementGame.Daifugo,"seven","おすそわけ","7渡しを実行する",AchievementRarity.Silver,30,false,false);
            Rule(AchievementGame.Daifugo,"ten","断捨離","10捨てを実行する",AchievementRarity.Silver,30,false,false);
            Rule(AchievementGame.Daifugo,"jokerFinish","最後の切り札","最後の1枚をジョーカーで出して上がる",AchievementRarity.Gold,1,false,false);
            Rule(AchievementGame.Daifugo,"revolutionLast","革命の犠牲者","自分が革命系を発動した局で最下位になる",AchievementRarity.Gold,1,true,false);
            Rule(AchievementGame.Daifugo,"returnedLast","裏切りの革命","自分が起こした革命を相手に返され、その局で最下位",AchievementRarity.Platinum,1,true,true);
            Rule(AchievementGame.Daifugo,"noPlayLoss","出番なし","一度も出札せず局1位以外になる",AchievementRarity.Gold,1,true,true);
            Rule(AchievementGame.Daifugo,"jokerLeftLast","手放せない切り札","ジョーカーを手札に残して最下位",AchievementRarity.Silver,1,true,false);
            Rule(AchievementGame.Seven,"gateWin","門番","6または8を最後の出札として1位上がり",AchievementRarity.Gold,1,false,true);
            Rule(AchievementGame.Seven,"edge","端まで一直線","AまたはKを場に置く",AchievementRarity.Silver,50,false,false);
            Rule(AchievementGame.Seven,"allOthersOut","最後の一人","他の4席全員が脱落し自分が脱落していない",AchievementRarity.Platinum,1,false,true);
            Rule(AchievementGame.Seven,"noPlaceLoss","何もできなかった","自分で一度も札を置かずにパス超過で脱落",AchievementRarity.Platinum,1,true,true);
            Rule(AchievementGame.Seven,"oneLeftLoss","あと一枚だったのに","残り1枚の状態でパス超過脱落",AchievementRarity.Gold,1,true,false);
            Rule(AchievementGame.Seven,"gateLoss","開かずの門","6または8を手札に残した状態で脱落",AchievementRarity.Silver,1,true,false);
            Rule(AchievementGame.Seven,"jokerLoss","孤独な道化師","ジョーカーを手札に残した状態で脱落",AchievementRarity.Gold,1,true,false);
            Rule(AchievementGame.Seven,"pass","パスの達人","パスを操作する",AchievementRarity.Bronze,100,false,false);
            Rule(AchievementGame.Seven,"leftLast","巻き添え","他の全員が上がり自分だけ最下位になる",AchievementRarity.Silver,1,true,false);
            Rule(AchievementGame.Blackjack,"lowStandWin","鉄の心","17未満で自らSTANDしそのハンドで勝つ",AchievementRarity.Gold,1,false,false);
            Rule(AchievementGame.Blackjack,"riskyHit","勇者","18以上から通常HITしバーストせずに済む",AchievementRarity.Gold,1,false,false);
            Rule(AchievementGame.Blackjack,"riskyHit","勇者","18以上から通常HITしバーストせずに済む",AchievementRarity.Gold,10,false,false);
            Rule(AchievementGame.Blackjack,"three21","ぴったり","3枚以上で21点に到達",AchievementRarity.Silver,1,false,false);
            Rule(AchievementGame.Blackjack,"three21","ぴったり","3枚以上で21点に到達",AchievementRarity.Silver,10,false,false);
            Rule(AchievementGame.Blackjack,"three21","ぴったり","3枚以上で21点に到達",AchievementRarity.Silver,50,false,false);
            Rule(AchievementGame.Blackjack,"surrender","引き際","サレンダーを実行する",AchievementRarity.Silver,10,false,false);
            Rule(AchievementGame.Blackjack,"dealerBustWin","親の不運","ディーラーのバーストでハンド勝利",AchievementRarity.Silver,1,false,false);
            Rule(AchievementGame.Blackjack,"dealerBustWin","親の不運","ディーラーのバーストでハンド勝利",AchievementRarity.Silver,10,false,false);
            Rule(AchievementGame.Blackjack,"dealerBustWin","親の不運","ディーラーのバーストでハンド勝利",AchievementRarity.Silver,50,false,false);
            Rule(AchievementGame.Blackjack,"bust22","悲しき二十二","22点でバースト",AchievementRarity.Silver,1,true,false);
            Rule(AchievementGame.Blackjack,"splitBust","二重の悲劇","スプリットした全ハンドがバースト",AchievementRarity.Gold,1,true,true);
            Rule(AchievementGame.Blackjack,"doubleLoss","倍返しされた","ダブルダウンしたハンドで敗北",AchievementRarity.Silver,1,true,false);
            Rule(AchievementGame.Blackjack,"insuranceLoss","保険の無駄遣い","インシュランスで損失を出す",AchievementRarity.Silver,1,true,false);
            Rule(AchievementGame.Blackjack,"insuranceLoss","保険の無駄遣い","インシュランスで損失を出す",AchievementRarity.Silver,10,true,false);
            Rule(AchievementGame.Blackjack,"dealerAllLose","親の涙","ディーラーとして全参加者の純収支がプラスになる",AchievementRarity.Gold,1,true,true);
            Rule(AchievementGame.Blackjack,"bustRescue","転生の瞬間","BUST直前の能力処理で21点以下へ復帰する",AchievementRarity.Gold,1,false,true);
            Rule(AchievementGame.SevenBridge,"attach","付け札名人","付け札を行う",AchievementRarity.Silver,100,false,false);
            Rule(AchievementGame.SevenBridge,"oneTurnMeldWin","一気上がり","最初の公開操作から同一手番内で上がる",AchievementRarity.Platinum,1,false,true);
            Rule(AchievementGame.SevenBridge,"allSevens","七並び","実物7を4種類すべて自分で公開・付け札する",AchievementRarity.Legend,1,false,true);
            Rule(AchievementGame.SevenBridge,"longRun6","長い橋・六連","6枚以上のランを公開または付け札で作る",AchievementRarity.Gold,1,false,false);
            Rule(AchievementGame.SevenBridge,"noPublicLoss","橋は架からなかった","一度も公開・付け札をせず敗北",AchievementRarity.Silver,1,true,false);
            Rule(AchievementGame.SevenBridge,"oneLeftLoss","あと一歩の橋","手札残り1枚で相手が上がる",AchievementRarity.Gold,1,true,false);
            Rule(AchievementGame.SevenBridge,"fourSevensLoss","孤独な七","実物7を4枚保持した状態で相手が上がる",AchievementRarity.Legend,1,true,true);
            Rule(AchievementGame.SevenBridge,"moveLimit","長すぎた戦い","最大手数上限まで進んで流局",AchievementRarity.Gold,1,true,false);
            Rule(AchievementGame.Snack,"aceWin","小さな勝利","Aを選んだ局で勝つ",AchievementRarity.Silver,1,false,false);
            Rule(AchievementGame.Snack,"aceWin","小さな勝利","Aを選んだ局で勝つ",AchievementRarity.Silver,10,false,false);
            Rule(AchievementGame.Snack,"kingWin","王様のおやつ","Kを選んだ局で勝つ",AchievementRarity.Silver,1,false,false);
            Rule(AchievementGame.Snack,"kingWin","王様のおやつ","Kを選んだ局で勝つ",AchievementRarity.Silver,10,false,false);
            Rule(AchievementGame.Snack,"allCollision","人気者のおやつ","全4席が同じ数字を出す",AchievementRarity.Platinum,1,false,true);
            Rule(AchievementGame.Snack,"exactCollisionLoss","悲しき完全一致","目標と同じ実物札を出し取り合いで敗北",AchievementRarity.Gold,1,true,true);
            Rule(AchievementGame.Snack,"collision3","取り合いの常連","同じ試合で3局連続取り合いになる",AchievementRarity.Gold,1,true,false);
            Match(AchievementGame.Poker,"soleSurvivor","一人勝ち","他席の残り点がすべて0で試合終了",AchievementRarity.Platinum);
            Match(AchievementGame.Daifugo,"peaceWin","平和な世界","4局以上の試合で誰も革命を発動せず優勝",AchievementRarity.Gold);
            Match(AchievementGame.Daifugo,"lostThenWin","七転び八起き","大貧民になった局があり、総合優勝する",AchievementRarity.Gold);
            Match(AchievementGame.Daifugo,"allLast","永遠の大貧民","4局以上の試合で全局大貧民になる",AchievementRarity.Platinum,true,true);
            Match(AchievementGame.Seven,"fewPassWin","我慢比べ","設定パス上限が指定値以下（初期値1）で総合優勝",AchievementRarity.Gold);
            Match(AchievementGame.Seven,"allDrop","完全なる敗北","4局以上の試合ですべて脱落する",AchievementRarity.Platinum,true,true);
            Match(AchievementGame.Blackjack,"lowPointsComeback","大逆転","局開始時に初期点の指定割合以下（初期値10%）から総合単独優勝",AchievementRarity.Legend);
            Match(AchievementGame.SevenBridge,"noRemaining","身軽","4局以上の全局を手札0枚で終える（現行方式）",AchievementRarity.Platinum);
            Match(AchievementGame.SevenBridge,"noRoundWins","未完成の物語","一度も上がらず試合を完了",AchievementRarity.Silver,true);
            Match(AchievementGame.Snack,"lastSnackComeback","最後のひとくち","最終局で劣勢から獲得し単独逆転優勝",AchievementRarity.Platinum);
            Match(AchievementGame.Snack,"longWin","長期戦の覇者","13局の試合で総合優勝",AchievementRarity.Gold);
            Match(AchievementGame.Snack,"noRoundWins","はらぺこ","おやつ獲得の局勝利なしで試合を完了",AchievementRarity.Silver,true);
            Match(AchievementGame.Snack,"noRoundWin13","おやつはどこ？","13局の試合で一度も局勝利しない",AchievementRarity.Platinum,true,true);
            Match(AchievementGame.Any,"recover5","七転び八起き","5試合連続で総合優勝を逃した後に優勝",AchievementRarity.Gold);
            Match(AchievementGame.Any,"recover10","諦めない心","10試合連続で総合優勝を逃した後に優勝",AchievementRarity.Platinum);
            Match(AchievementGame.Any,"revenge","リベンジ成功","同じゲームの前回試合で最下位だった後に優勝",AchievementRarity.Gold);
            Match(AchievementGame.Any,"bondTriple","仲良し同盟","同じ連携を同一試合中に3回発動",AchievementRarity.Gold);
            Rule(AchievementGame.Any,"multiBond","奇跡の連携","1局で異なる連携を2種類以上発動",AchievementRarity.Platinum);
            foreach(var game in Enum.GetValues(typeof(AchievementGame)).Cast<AchievementGame>().Where(g=>g!=AchievementGame.Any))
            {
                string name=AchievementCatalog.GameName(game);
                Match(game,"pureWin",name+"：素の実力","固有能力・連携OFFで総合優勝",AchievementRarity.Gold);
                if(game!=AchievementGame.Snack)Match(game,"allRules",name+"：縛りなし","該当ローカルルールをすべてONで設定局数を完走",AchievementRarity.Silver);
                Match(game,"lastPlaceComeback",name+"：ジャイアントキリング","最終局開始時に累積点単独最下位から総合単独優勝",AchievementRarity.Platinum,false,true);
                Match(game,"closeWin",name+"：大接戦","2位との最終累積点1点差で単独優勝",AchievementRarity.Silver);
                if(game==AchievementGame.Blackjack||game==AchievementGame.Daifugo||game==AchievementGame.Seven)
                    Match(game,"crownWithoutRound",name+"：無冠の王","局勝利なしで総合優勝（BJは収支プラスの局なし）",AchievementRarity.Legend,false,true);
                foreach(int n in new[]{3,5,10})
                {
                    Add("loss.round."+game+"."+n,name+"：不運の連鎖 "+n,"同一試合で連続"+n+"局敗北（BJは純収支マイナス）",AchievementEvent.RoundLossStreak,game,n,n>=10?AchievementRarity.Platinum:AchievementRarity.Silver,AchievementCategory.Defeat);
                    Add("loss.match."+game+"."+n,name+"：次こそ勝つ "+n,"総合優勝を"+n+"試合連続で逃す",AchievementEvent.MatchLossStreak,game,n,n>=10?AchievementRarity.Gold:AchievementRarity.Bronze,AchievementCategory.Defeat);
                }
                foreach(int n in new[]{1,10,50,100})
                    Add("watch."+game+"."+n,name+"の観客 "+n,"CPU同士の試合を最後まで"+n+"回観戦する",AchievementEvent.SpectatedMatch,game,n,n>=100?AchievementRarity.Gold:AchievementRarity.Bronze,AchievementCategory.Spectator);
                foreach(int n in new[]{1,10,50,100})
                {
                    Add("online.play."+game+"."+n,name+"のオンライン対戦 "+n,"オンラインで試合を完了する",AchievementEvent.OnlineMatch,game,n,n>=100?AchievementRarity.Gold:AchievementRarity.Bronze,AchievementCategory.Online);
                    Add("online.win."+game+"."+n,name+"のオンライン勝利 "+n,"オンラインで総合1位になる",AchievementEvent.OnlineWin,game,n,n>=100?AchievementRarity.Gold:AchievementRarity.Silver,AchievementCategory.Online);
                }
            }
            foreach(int n in new[]{1,10,50,100,250,500,1000})
                Add("watch.total."+n,n==1?"観戦デビュー":n==10?"鹿人店の観客":n==50?"特等席の常連":"神獣たちの研究者 "+n,"CPU同士の試合を最後まで"+n+"回観戦する",AchievementEvent.SpectatedMatch,AchievementGame.Any,n,n>=500?AchievementRarity.Platinum:n>=100?AchievementRarity.Gold:AchievementRarity.Bronze,AchievementCategory.Spectator);
            Add("watch.all","遊びの見届け人","6ゲームすべてのCPU試合を観戦",AchievementEvent.DistinctSpectatedGames,AchievementGame.Any,6,AchievementRarity.Gold,AchievementCategory.Spectator);
            void Watch(AchievementGame g,string key,string title,string desc,AchievementRarity rarity)
                =>Add("watch.feature."+g+"."+key,title,desc,AchievementEvent.SpectatedFeature,g,1,rarity,AchievementCategory.Spectator,key);
            Watch(AchievementGame.Poker,"royal","伝説の目撃者","CPUのロイヤルストレートフラッシュを観戦",AchievementRarity.Platinum);
            Watch(AchievementGame.Poker,"five","五枚の目撃者","CPUのファイブカードを観戦",AchievementRarity.Platinum);
            Watch(AchievementGame.Daifugo,"twoRevolutions","革命の目撃者","同じCPUが1局に革命系を2回以上発動",AchievementRarity.Gold);
            Watch(AchievementGame.Seven,"allOthersOut","最後の観客","CPU卓で4席以上が脱落",AchievementRarity.Gold);
            Watch(AchievementGame.Blackjack,"split21","双子の目撃者","CPUがスプリット全ハンド21点",AchievementRarity.Platinum);
            Watch(AchievementGame.Blackjack,"five21","奇跡の二十一","CPUが5枚以上で21点",AchievementRarity.Gold);
            Watch(AchievementGame.SevenBridge,"longRun6","大きな橋の目撃者","CPU卓で6枚以上のランが成立",AchievementRarity.Gold);
            Watch(AchievementGame.Snack,"megaPot","山盛りのおやつ","CPUが15点以上の配当を獲得",AchievementRarity.Gold);
            Watch(AchievementGame.Snack,"allCollision","全員が狙ったおやつ","CPU4席が同じ数字を選択し勝者なし",AchievementRarity.Platinum);
            Watch(AchievementGame.Any,"long","長い一日","13局以上のCPU試合を観戦",AchievementRarity.Silver);
            Watch(AchievementGame.Any,"close","名勝負","最終1位と2位の点差が1のCPU試合を観戦",AchievementRarity.Silver);
            foreach(int n in new[]{1,7,30,100,365})
                Add("calendar.days."+n,n==7?"七日通い":n==365?"鹿人店の歴史":"通った日数 "+n,"異なる暦日"+n+"日に通常試合を完了する",AchievementEvent.PlayDays,AchievementGame.Any,n,n>=365?AchievementRarity.Legend:n>=30?AchievementRarity.Gold:AchievementRarity.Bronze,AchievementCategory.Calendar);
            Add("calendar.hop","はしごの達人","同じ端末暦日に6ゲームすべての通常試合を完了",AchievementEvent.DailyGames,AchievementGame.Any,6,AchievementRarity.Gold,AchievementCategory.Calendar);
            Add("calendar.newyear","お正月の初勝負","1月1〜3日に通常試合完了",AchievementEvent.CalendarFeature,AchievementGame.Any,1,AchievementRarity.Silver,AchievementCategory.Calendar,"newyear",hidden:true);
            Add("calendar.night","夜更かし","設定した深夜時間帯（初期値0時〜5時未満）に通常試合を完了",AchievementEvent.CalendarFeature,AchievementGame.Any,1,AchievementRarity.Bronze,AchievementCategory.Calendar,"night",hidden:true);
            foreach(int n in new[]{10,50,100,250,500,1000})
                Add("hunter."+n,n==100?"実績ハンター":n==250?"上級実績ハンター":n==500?"実績マスター":n==1000?"実績の探究者":"実績コレクター "+n,
                    "実績を累計"+n+"件解除",AchievementEvent.UnlockedCount,AchievementGame.Any,n,n>=1000?AchievementRarity.Legend:n>=500?AchievementRarity.Platinum:n>=100?AchievementRarity.Gold:AchievementRarity.Silver,AchievementCategory.Hunter);
            foreach(int n in new[]{10,20})
                Add("hunter.secret."+n,"秘密を知る者 "+n,"隠し実績を"+n+"件解除",AchievementEvent.UnlockedSecretCount,AchievementGame.Any,n,AchievementRarity.Gold,AchievementCategory.Hunter);
            foreach(int n in new[]{10,50,100,250})
                Add("hunter.rare."+n,"黄金の収集家 "+n,"GOLD以上の実績を"+n+"件解除",AchievementEvent.UnlockedRareCount,AchievementGame.Any,n,AchievementRarity.Platinum,AchievementCategory.Hunter);
            foreach(int n in new[]{1,5,10,25})
                Add("owned.cards."+n,"絵柄コレクター "+n,"解放済みのカード表面・裏面を合計"+n+"種類集める",AchievementEvent.OwnedCardDesigns,AchievementGame.Any,n,AchievementRarity.Silver,AchievementCategory.Collection);
            foreach(int n in new[]{1,5,10})
                Add("owned.boards."+n,"模様替え "+n,"解放済みボードを"+n+"種類集める",AchievementEvent.OwnedBoards,AchievementGame.Any,n,AchievementRarity.Silver,AchievementCategory.Collection);
            foreach(int n in new[]{1,5,10})
                Add("owned.costumes."+n,"衣装持ち "+n,"衣装の所有権を"+n+"種類集める（衣装報酬の登録が必要）",AchievementEvent.OwnedCostumes,AchievementGame.Any,n,AchievementRarity.Silver,AchievementCategory.Collection);
            foreach(int n in new[]{100})
                Add("collection.allBonds."+n,"絆の収集家 "+n,"ゲーム別連携を"+n+"種類発動する",AchievementEvent.DistinctBonds,AchievementGame.Any,n,AchievementRarity.Gold,AchievementCategory.Bond);
            // 通信対戦は将来イベントを受け取るための定義のみ。通常対戦からは送信しない。
            foreach(int n in new[]{1,10,50,100,250,500,1000})
            {
                Add("online.total."+n,"オンラインの常連 "+n,"オンライン試合を"+n+"回完了する",AchievementEvent.OnlineMatch,AchievementGame.Any,n,n>=500?AchievementRarity.Platinum:AchievementRarity.Silver,AchievementCategory.Online);
                Add("online.totalwin."+n,"オンラインの勝負師 "+n,"オンライン総合1位を"+n+"回獲得",AchievementEvent.OnlineWin,AchievementGame.Any,n,n>=500?AchievementRarity.Platinum:AchievementRarity.Silver,AchievementCategory.Online);
            }
            foreach(int n in new[]{3,5,10})
                Add("online.streak."+n,"オンライン連勝 "+n,"オンライン総合1位を"+n+"試合連続で獲得",AchievementEvent.OnlineStreak,AchievementGame.Any,n,AchievementRarity.Gold,AchievementCategory.Online);
            Add("online.all","ネットの六戦士","全6ゲームでオンライン試合を完了",AchievementEvent.DistinctOnlineGames,AchievementGame.Any,6,AchievementRarity.Gold,AchievementCategory.Online);
            foreach(var pair in new[]{("ranked","ランク戦"),("rankedWin","ランク戦勝利"),("friend","フレンド対戦"),("rematch","再戦"),("fullHuman","全席人間対戦"),("comeback","逆転優勝"),("close","接戦優勝")})
                foreach(int n in new[]{1,10,50})
                    Add("online.feature."+pair.Item1+"."+n,pair.Item2+" "+n,"オンラインで"+pair.Item2+"を"+n+"回達成",AchievementEvent.OnlineFeature,AchievementGame.Any,n,AchievementRarity.Silver,AchievementCategory.Online,pair.Item1);

            var bonds=new List<(AchievementGame Game,string Id,string Name)>();
            foreach(var b in PokerBondPresets.Create())bonds.Add((AchievementGame.Poker,b.BondId,b.DisplayName));
            foreach(var b in DaifugoBondRule.Defaults())bonds.Add((AchievementGame.Daifugo,b.Id,b.DisplayName));
            foreach(var b in SevenBondRule.Defaults())bonds.Add((AchievementGame.Seven,b.Id,b.DisplayName));
            foreach(var b in BridgeBondRule.Defaults())bonds.Add((AchievementGame.SevenBridge,b.Id,b.Name));
            foreach(var b in SnackBondRule.Defaults())bonds.Add((AchievementGame.Snack,b.Id,b.Name));
            Master("bond.master","絆マスター","既定のゲーム別連携実績をすべて解除",bonds.Select(b=>"advanced.bond."+b.Game+"."+b.Id).Distinct().ToArray(),AchievementCategory.Bond);
            foreach(var group in bonds.GroupBy(b=>b.Id))
            {
                int count=group.Select(b=>b.Game).Distinct().Count();
                if(count>1)
                    Add("bond.all."+group.Key,group.First().Name+"：絆の旅人","対応する全"+count+"ゲームで同じ連携を発動",AchievementEvent.DistinctBondGames,AchievementGame.Any,count,AchievementRarity.Platinum,AchievementCategory.Bond,group.Key);
            }
            Master("master.defeat","敗北から学ぶ者","6ゲームそれぞれの指定敗北実績を解除する",new[]{
                "challenge.Poker.fullLoss.1","challenge.Daifugo.revolutionLast.1","challenge.Seven.noPlaceLoss.1",
                "challenge.Blackjack.bust22.1","challenge.SevenBridge.noPublicLoss.1","challenge.match.Snack.noRoundWins"},AchievementCategory.Hunter);
            if(characters!=null)
            {
                var chars=characters.GetOrderedCharacters();
                if(chars.Count>0)
                {
                    Add("owned.all."+chars.Count,"勢ぞろい","登録キャラ"+chars.Count+"体を初期解放・通常獲得で所有する",AchievementEvent.OwnedCharacters,AchievementGame.Any,chars.Count,AchievementRarity.Legend,AchievementCategory.Collection);
                    Add("played.all."+chars.Count,"神獣博覧会","異なる登録キャラ"+chars.Count+"体で試合を完了",AchievementEvent.DistinctCharactersPlayed,AchievementGame.Any,chars.Count,AchievementRarity.Platinum,AchievementCategory.Collection);
                }
                var df=DaifugoAbilityRule.Defaults();
                var seven=SevenAbilityRule.Defaults();
                var bj=BlackjackAbilityRule.Defaults();
                var br=BridgeAbilityRule.Defaults();
                var snack=SnackAbilityRule.Defaults();
                foreach(var ch in chars)
                {
                    string id=ch.CharacterId, name=ch.DisplayName;
                    Add("character.play."+id,name+"との初勝負",name+"で初めて試合を完了",AchievementEvent.MatchCompleted,AchievementGame.Any,1,AchievementRarity.Bronze,AchievementCategory.Character,character:id);
                    foreach(int target in new[]{10,50,500})
                        Add("character.ability."+id+"."+target,name+"の能力の道 "+target,name+"で固有能力を"+target+"回発動",AchievementEvent.AbilityUsed,AchievementGame.Any,target,target>=500?AchievementRarity.Platinum:AchievementRarity.Silver,AchievementCategory.Character,character:id);
                    foreach(int target in new[]{10,50,100})
                        Add("character.success."+id+"."+target,name+"の勝利に導く力 "+target,name+"の固有能力を発動した勝利局で累計"+target+"回発動",AchievementEvent.CharacterAbilitySuccess,AchievementGame.Any,target,AchievementRarity.Gold,AchievementCategory.Character,character:id);
                    Add("character.sixwins."+id,name+"：最高の相棒",name+"で6ゲームすべて総合優勝",AchievementEvent.CharacterGameWins,AchievementGame.Any,6,AchievementRarity.Platinum,AchievementCategory.Character,character:id);
                    Add("character.sixplays."+id,name+"：遊びの旅",name+"で6ゲームすべての試合を完了",AchievementEvent.DistinctGamesWithCharacter,AchievementGame.Any,6,AchievementRarity.Gold,AchievementCategory.Character,character:id);
                    Add("watch.character."+id,name+"の応援団",CpuWinDescription(name),AchievementEvent.SpectatedWinner,AchievementGame.Any,10,AchievementRarity.Silver,AchievementCategory.Spectator,character:id);
                    var games=new HashSet<AchievementGame>();
                    var abilityFirstIds=new List<string>();
                    void Ability(AchievementGame game,string key,string abilityName)
                    {
                        if(string.IsNullOrEmpty(key))return;
                        games.Add(game);
                        foreach(int target in new[]{1,25})
                        {
                            var d=Add("ability."+game+"."+id+"."+key+"."+target,name+"："+abilityName+" "+target,
                                AchievementCatalog.GameName(game)+"で「"+abilityName+"」を"+target+"回発動",AchievementEvent.CharacterAbilityEffect,game,target,
                                target==1?AchievementRarity.Silver:AchievementRarity.Gold,AchievementCategory.Character,key,id);
                            if(target==1)abilityFirstIds.Add(d.Id);
                        }
                    }
                    if(ch.PokerAbility!=null)
                        foreach(var rule in ch.PokerAbility.CreateSnapshot().Rules.Where(x=>x!=null&&(x.Action!=PokerAbilityAction.None||(x.Effects!=null&&x.Effects.Length>0))).GroupBy(x=>x.AbilityId).Select(x=>x.First()))
                            Ability(AchievementGame.Poker,rule.AbilityId,rule.DisplayName);
                    foreach(var rule in df.Where(x=>x.CharacterId==id).Take(1))Ability(AchievementGame.Daifugo,id,rule.DisplayName);
                    foreach(var rule in seven.Where(x=>x.CharacterId==id).Take(1))Ability(AchievementGame.Seven,id,rule.DisplayName);
                    foreach(var rule in bj.Where(x=>x.CharacterId==id&&x.Implemented).GroupBy(x=>x.Dealer).Select(x=>x.First()))
                        Ability(AchievementGame.Blackjack,id+(rule.Dealer?":dealer":":player"),rule.DisplayName+(rule.Dealer?"・親":"・子"));
                    foreach(var rule in br.Where(x=>x.CharacterId==id).Take(1))Ability(AchievementGame.SevenBridge,id,rule.Name);
                    foreach(var rule in snack.Where(x=>x.CharacterId==id).Take(1))Ability(AchievementGame.Snack,id,rule.Name);
                    if(games.Count>0)
                        Add("character.skillgames."+id,name+"の多彩な技","異なる"+games.Count+"ゲームで固有能力を発動",AchievementEvent.CharacterGameAbilities,AchievementGame.Any,games.Count,AchievementRarity.Platinum,AchievementCategory.Character,character:id);
                    var required=new List<string>{"challenge.character.play."+id,"character."+id+".10","character."+id+".50",
                        "advanced.character.win."+id+".10","challenge.character.sixwins."+id};
                    if(games.Count>0){required.Add("advanced.character.skill."+id+".100");required.AddRange(abilityFirstIds);}
                    Master("character.master."+id,name+"マスター",name+"の指定された使用・勝利・能力実績を全解除",required.Distinct().ToArray(),AchievementCategory.Character,id);
                    void Special(string key,string title,string desc,AchievementEvent ev,AchievementGame game,int target,string detail,AchievementRarity rare)
                        =>Add("character.special."+id+"."+key,title,desc,ev,game,target,rare,AchievementCategory.Character,detail,id);
                    switch(id)
                    {
                        case "tianlu":Special("wealth","招財の神獣","ポーカーで固有能力による自己加点累計100点",AchievementEvent.CharacterAbilityPoints,AchievementGame.Poker,100,"",AchievementRarity.Gold);break;
                        case "bixie":Special("damage","容赦なき一撃","ポーカーで固有能力による相手純減点累計100点",AchievementEvent.CharacterOpponentLoss,AchievementGame.Poker,100,"",AchievementRarity.Gold);break;
                        case "liuxing":
                            Special("stars","満天の星","対応ゲームで星の蓄積上限に到達",AchievementEvent.CharacterResourcePeak,AchievementGame.Any,1,"full",AchievementRarity.Gold);
                            Special("consume","流星群","星を消費した局で勝利",AchievementEvent.RuleFeature,AchievementGame.Any,1,"spentWin",AchievementRarity.Gold);break;
                        case "mu":Special("offer","神社の繁盛","対応ゲームでお供え・賽銭の蓄積上限に到達",AchievementEvent.CharacterResourcePeak,AchievementGame.Any,1,"full",AchievementRarity.Gold);break;
                        case "zhuangzhuang":
                            Special("shield","騎士の守護","大富豪で4止めを実行する",AchievementEvent.RuleFeature,AchievementGame.Daifugo,1,"fourStop",AchievementRarity.Gold);
                            Special("redraw","最後まで諦めない","ポーカーの追加交換で役を改善して勝利",AchievementEvent.RuleFeature,AchievementGame.Poker,1,"abilityImprovedWin",AchievementRarity.Gold);break;
                        case "maomaolei":
                            Special("rescue","起死回生","BJでバーストを引き直しで回避し、そのハンドで勝利",AchievementEvent.RuleFeature,AchievementGame.Blackjack,1,"bustRescueWin",AchievementRarity.Platinum);break;
                        case "kingin":
                            Special("gold","黄金の活躍","交代制のゲームで金角担当の能力発動100回",AchievementEvent.RuleFeature,AchievementGame.Any,100,"twinGold",AchievementRarity.Gold);
                            Special("silver","白銀の活躍","交代制のゲームで银角担当の能力発動100回",AchievementEvent.RuleFeature,AchievementGame.Any,100,"twinSilver",AchievementRarity.Gold);
                            Special("both","兄弟の活躍","交代制の同一試合で金角・银角の能力を両方発動",AchievementEvent.MatchFeature,AchievementGame.Any,1,"bothTwins",AchievementRarity.Gold);break;
                        case "panhu":Special("light","五色の輝き","BJで五色の能力を発動した勝利局を累計10回分",AchievementEvent.CharacterAbilitySuccess,AchievementGame.Blackjack,10,"",AchievementRarity.Gold);break;
                        case "qiongqi":Special("chaos","危険な大勝負","BJで固有能力を発動した勝利局の発動を10回達成",AchievementEvent.CharacterAbilitySuccess,AchievementGame.Blackjack,10,"",AchievementRarity.Gold);break;
                        case "sibuxiang-qilin":Special("mercy","瑞獣の慈愛","おやつ取り合いの慈愛能力50回発動",AchievementEvent.CharacterAbilityEffect,AchievementGame.Snack,50,id,AchievementRarity.Gold);break;
                    }
                }
            }
            return list.ToArray();
        }
        private static string CpuWinDescription(string name)=>"CPU観戦で"+name+"の総合優勝を10回見届ける";
    }
}
