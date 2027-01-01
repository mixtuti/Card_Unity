using System;
using System.Collections.Generic;
using Game.Characters;
using Game.Poker.Abilities;
using Game.Daifugo;
using Game.Seven;
using Game.SevenBridge;
using Game.Snack;

namespace Framework.Achievements
{
    /// <summary>拡張実績の初期設定。既存の固定IDと解除済みデータは変更しない。</summary>
    public static class AchievementAdvancedDefaults
    {
        public static AchievementDefinition[] Build(CharacterCatalog characters)
        {
            var list = new List<AchievementDefinition>();
            void Add(string id, string title, string desc, AchievementEvent ev, AchievementGame game,
                int target, AchievementRarity rarity, string detail = "", string character = "")
            {
                // 報酬額は初期値。生成後は実績カタログのInspectorから個別調整する。
                int coins = rarity == AchievementRarity.Legend ? 5000 : rarity == AchievementRarity.Platinum ? 2000 :
                    rarity == AchievementRarity.Gold ? 750 : rarity == AchievementRarity.Silver ? 250 : 80;
                list.Add(new AchievementDefinition { Id = "advanced." + id, Title = title, Description = desc,
                    Event = ev, Game = game, Target = target, Coins = coins, Detail = detail,
                    CharacterId = character, Rarity = rarity });
            }
            void Feature(AchievementGame game, string id, string title, string desc, AchievementRarity rarity, params int[] levels)
            {
                Add(game+"."+id+".1", title, desc, AchievementEvent.RuleFeature, game, 1, rarity, id);
                foreach (int n in levels)
                    Add(game+"."+id+"."+n, title+" "+n, desc+"（累計"+n+"回）", AchievementEvent.RuleFeature,
                        game,n,n>=50?AchievementRarity.Gold:AchievementRarity.Silver,id);
            }
            foreach(AchievementGame game in Enum.GetValues(typeof(AchievementGame)))
            {
                string name=AchievementCatalog.GameName(game);
                foreach(int n in new[]{10,50,100,500})
                    Add("round.play."+game+"."+n, name+"の修行 "+n, name+"で"+n+"局を完了する", AchievementEvent.RoundPlayed,game,n,n>=500?AchievementRarity.Gold:AchievementRarity.Bronze);
                foreach(int n in new[]{1,10,50,100})
                    Add("round.win."+game+"."+n,name+"の局勝利 "+n,name+"で"+n+"局勝つ（BJは局純収支プラス）",AchievementEvent.RoundWon,game,n,n>=100?AchievementRarity.Gold:AchievementRarity.Silver);
                foreach(int n in new[]{2,3,5,7})
                    Add("round.streak."+game+"."+n,name+"連続局勝利 "+n,"同じ試合で"+n+"局連続で勝つ（BJは局純収支プラス）",AchievementEvent.RoundStreak,game,n,n>=7?AchievementRarity.Platinum:n>=5?AchievementRarity.Gold:AchievementRarity.Silver);
                if(game==AchievementGame.Any)continue;
                Feature(game,"perfect",name+"完全勝利","設定4局以上の試合を最終局まで全局勝利する（BJは局純収支プラス）",AchievementRarity.Platinum);
                Feature(game,"abilityWin",name+"の切り札","自分の固有能力を発動した局で勝つ（BJは純収支プラス）",AchievementRarity.Silver,10,50);
                Feature(game,"spentWin",name+"の解放","能力リソースを消費した局で勝つ（BJは純収支プラス）",AchievementRarity.Gold);
                if(game!=AchievementGame.Blackjack)
                {
                    Feature(game,"bondWin",name+"の絆の勝利","自分の連携が発動した局で勝つ",AchievementRarity.Gold,10);
                    Feature(game,"combinedWin",name+"の二重奏","固有能力と連携を両方発動した局で勝つ",AchievementRarity.Platinum);
                }
                foreach(int n in new[]{1,10,50})
                    Add("match.win."+game+"."+n,name+"の優勝 "+n,name+"で総合1位を"+n+"回獲得",AchievementEvent.MatchWon,game,n,n>=50?AchievementRarity.Gold:AchievementRarity.Silver);
            }
            foreach (var ev in new[]{AchievementEvent.AbilityUsed,AchievementEvent.BondUsed,AchievementEvent.ResourceGained,AchievementEvent.ResourceSpent,AchievementEvent.AbilityRecovered})
            {
                string label=ev==AchievementEvent.AbilityUsed?"固有能力の発動":ev==AchievementEvent.BondUsed?"連携能力の発動":
                    ev==AchievementEvent.ResourceGained?"能力リソースの獲得":ev==AchievementEvent.ResourceSpent?"能力リソースの消費":"能力回数の回復";
                foreach(AchievementGame game in Enum.GetValues(typeof(AchievementGame)))
                {
                    if(game==AchievementGame.Blackjack&&(ev==AchievementEvent.BondUsed||ev==AchievementEvent.AbilityRecovered))continue;
                    foreach(int n in game==AchievementGame.Any?new[]{1,10,50,100,500,1000}:new[]{1,10,50,100})
                        Add("skill."+ev+"."+game+"."+n,AchievementCatalog.GameName(game)+" / "+label+" "+n,label+"を累計"+n+"回・個達成（既存能力統計基準）",
                            ev,game,n,n>=500?AchievementRarity.Platinum:n>=100?AchievementRarity.Gold:n>=10?AchievementRarity.Silver:AchievementRarity.Bronze);
                }
            }
            foreach(int n in new[]{1000,10000,100000,1000000})
                Add("coins.spent."+n,"おやつの使い道 "+n,"ガチャで累計"+n+"コインを消費する",AchievementEvent.CoinsSpent,AchievementGame.Any,n,n>=100000?AchievementRarity.Gold:AchievementRarity.Silver);
            if(characters!=null)
                foreach(var ch in characters.GetOrderedCharacters())
                {
                    if(ch==null||string.IsNullOrEmpty(ch.CharacterId))continue;
                    foreach(int n in new[]{1,10,50})
                        Add("character.win."+ch.CharacterId+"."+n,ch.DisplayName+"の優勝 "+n,ch.DisplayName+"で総合1位を"+n+"回獲得",AchievementEvent.MatchWon,AchievementGame.Any,n,n>=50?AchievementRarity.Gold:AchievementRarity.Silver,character:ch.CharacterId);
                    foreach(int n in new[]{1,25,100})
                        Add("character.skill."+ch.CharacterId+"."+n,ch.DisplayName+"の能力 "+n,ch.DisplayName+"で固有能力を"+n+"回発動",AchievementEvent.AbilityUsed,AchievementGame.Any,n,n>=100?AchievementRarity.Gold:AchievementRarity.Silver,character:ch.CharacterId);
                    Add("character.round."+ch.CharacterId+".10",ch.DisplayName+"の局勝利","局勝利を10回獲得（BJは純収支プラス）",AchievementEvent.RoundWon,AchievementGame.Any,10,AchievementRarity.Silver,character:ch.CharacterId);
                }
            foreach(int n in new[]{3,6})
            {
                Add("collection.games."+n,"遊びの探求者 "+n,"異なる"+n+"種類のゲームで試合を完了する",AchievementEvent.DistinctGamesPlayed,AchievementGame.Any,n,AchievementRarity.Silver);
                Add("collection.gamewins."+n,"万能の勝負師 "+n,"異なる"+n+"種類のゲームで総合1位になる",AchievementEvent.DistinctGamesWon,AchievementGame.Any,n,AchievementRarity.Gold);
            }
            int characterCount=characters==null?0:characters.GetOrderedCharacters().Count;
            foreach(int n in new[]{5,10,20,30,40,50})
                if(n<=characterCount)
                {
                    Add("collection.characters."+n,"仲間との旅 "+n,"異なる"+n+"体のキャラで試合を完了する",AchievementEvent.DistinctCharactersPlayed,AchievementGame.Any,n,AchievementRarity.Gold);
                    Add("collection.characterwins."+n,"仲間の勝利 "+n,"異なる"+n+"体のキャラで総合1位を獲得する",AchievementEvent.DistinctCharactersWon,AchievementGame.Any,n,AchievementRarity.Gold);
                }
            foreach(int n in new[]{5,8,10,11})
                Add("collection.hands."+n,"役の図鑑 "+n,"ポーカーの公開勝負で異なる"+n+"種類の役を成立させる",AchievementEvent.DistinctPokerHands,AchievementGame.Poker,n,n>=10?AchievementRarity.Legend:AchievementRarity.Gold);
            foreach(int n in new[]{5,20,50})
                Add("collection.bonds."+n,"絆の図鑑 "+n,"異なる"+n+"種類の連携を発動する（ゲームごとに別種）",AchievementEvent.DistinctBonds,AchievementGame.Any,n,n>=50?AchievementRarity.Platinum:AchievementRarity.Gold);
            // ゲーム固有の成立イベントと難しい複合条件。
            // Poker
            Feature(AchievementGame.Poker, "highWin", "弱き札の逆襲", "ハイカードで公開勝負に勝つ", AchievementRarity.Gold);
            Feature(AchievementGame.Poker, "foldWin", "勝負は始まる前に", "全員を降ろして局に勝つ", AchievementRarity.Silver);
            Feature(AchievementGame.Poker, "noDrawWin", "そのまま勝負！", "通常交換0枚で公開勝負に勝つ", AchievementRarity.Silver);
            Feature(AchievementGame.Poker, "noDrawFullHouse", "天からの贈り物", "通常交換0枚でフルハウス以上を公開成立", AchievementRarity.Gold);
            Feature(AchievementGame.Poker, "fiveDraw", "一か八か", "通常交換・自分の交換系能力で合計5枚以上交換する", AchievementRarity.Silver);
            Feature(AchievementGame.Poker, "onePointWin", "背水の陣", "局開始時1点から勝つ", AchievementRarity.Gold);
            Feature(AchievementGame.Poker, "reverseNumberWin", "逆転の世界", "数字反転中に局勝利", AchievementRarity.Gold);
            Feature(AchievementGame.Poker, "reverseRoleWin", "弱さこそ強さ", "役反転中に局勝利", AchievementRarity.Gold);
            Feature(AchievementGame.Poker, "doubleReverseWin", "逆さまの逆さま", "数字と役が両方反転中に局勝利", AchievementRarity.Platinum);
            Feature(AchievementGame.Poker, "tieWin", "分かち合う勝利", "同着の局勝利を獲得する", AchievementRarity.Silver);
            Feature(AchievementGame.Poker, "royalNoJoker", "純粋なる王道", "ジョーカー無しのロイヤルストレートフラッシュを成立", AchievementRarity.Legend);
            Feature(AchievementGame.Poker, "winFlush", "色を揃えて", "フラッシュで局勝利", AchievementRarity.Silver);
            Feature(AchievementGame.Poker, "winWithJoker", "切り札の使い手", "手札にジョーカーを含んで公開勝利", AchievementRarity.Silver);
            // Daifugo
            Feature(AchievementGame.Daifugo, "run", "階段を駆け上がれ", "階段出しを成立させる", AchievementRarity.Bronze, 10, 50);
            Feature(AchievementGame.Daifugo, "revolution", "革命の鐘", "革命または革命返しを発動する", AchievementRarity.Silver, 10, 50);
            Feature(AchievementGame.Daifugo, "eleven", "逆風に乗って", "11バックを発動する", AchievementRarity.Bronze, 10, 50);
            Feature(AchievementGame.Daifugo, "suitLock", "紋章の鎖", "マーク縛りを成立させる", AchievementRarity.Bronze, 10, 50);
            Feature(AchievementGame.Daifugo, "rankLock", "数字の鎖", "数字縛りを成立させる", AchievementRarity.Silver, 10, 50);
            Feature(AchievementGame.Daifugo, "eight", "一掃の八", "8切りを発動する（4止めによる阻止を含む）", AchievementRarity.Bronze, 10, 50);
            Feature(AchievementGame.Daifugo, "spadeThree", "最小の切り札", "スペ3返しを成立させる", AchievementRarity.Gold, 10);
            Feature(AchievementGame.Daifugo, "seven", "お裾分け", "7渡しを実行する", AchievementRarity.Bronze, 10, 50);
            Feature(AchievementGame.Daifugo, "ten", "手放す勇気", "10捨てを実行する", AchievementRarity.Bronze, 10, 50);
            Feature(AchievementGame.Daifugo, "revolutionReturn", "王政復古", "革命返しを起こす", AchievementRarity.Gold, 10);
            Feature(AchievementGame.Daifugo, "runRevolution", "革命の階段", "階段による革命を成立させる", AchievementRarity.Gold);
            Feature(AchievementGame.Daifugo, "fourCards", "四枚の一撃", "4枚以上の組を出す", AchievementRarity.Silver);
            Feature(AchievementGame.Daifugo, "longRun", "果てなき階段", "5枚以上の階段を出す", AchievementRarity.Gold);
            Feature(AchievementGame.Daifugo, "doubleReverse", "二重の反転", "同じ出札で革命と11バックを発動する", AchievementRarity.Platinum);
            Feature(AchievementGame.Daifugo, "fourStop", "四の防壁", "4止めで8切りを阻止する", AchievementRarity.Gold);
            Feature(AchievementGame.Daifugo, "twoRevolutions", "世界を二度変える", "同じ局で自分が革命系を2回以上発動する", AchievementRarity.Platinum);
            Feature(AchievementGame.Daifugo, "threeEights", "八八八", "同じ局で自分が8切りを3回以上発動する", AchievementRarity.Platinum);
            Feature(AchievementGame.Daifugo, "fromBottom", "大貧民からの戴冠", "前局最下位から局1位になる", AchievementRarity.Gold);
            Feature(AchievementGame.Daifugo, "defendCrown", "揺るがぬ王座", "前局1位から再び局1位になる", AchievementRarity.Silver, 10);
            Feature(AchievementGame.Daifugo, "winReversed", "革命の勝者", "革命状態のまま局1位になる", AchievementRarity.Gold);
            Feature(AchievementGame.Daifugo, "fallen", "盛者必衰", "自分が都落ちする", AchievementRarity.Silver);
            // Seven
            Feature(AchievementGame.Seven, "jokerPlace", "穴を埋める道化師", "ジョーカーを場に出す", AchievementRarity.Silver, 10, 50);
            Feature(AchievementGame.Seven, "jokerReplace", "本物を取り戻す", "場のジョーカーを実物札に置き換える", AchievementRarity.Silver, 10, 50);
            Feature(AchievementGame.Seven, "tunnel", "輪をつなぐ", "トンネルを利用して札を置く", AchievementRarity.Silver, 10);
            Feature(AchievementGame.Seven, "noPassWin", "止まらぬ行進", "パス操作なしで局1位になる", AchievementRarity.Gold);
            Feature(AchievementGame.Seven, "lastPassWin", "最後の猶予", "パス上限まで使って局1位になる", AchievementRarity.Gold);
            Feature(AchievementGame.Seven, "jokerReplaceWin", "道化師との約束", "ジョーカーを置き換えた局で1位になる", AchievementRarity.Gold);
            Feature(AchievementGame.Seven, "tunnelWin", "輪の向こう側", "トンネルを利用した局で1位になる", AchievementRarity.Gold);
            Feature(AchievementGame.Seven, "threeOut", "孤高の勝者", "他の席が3席以上脱落した局で1位になる", AchievementRarity.Platinum);
            Feature(AchievementGame.Seven, "selfOut", "行き止まり", "自分がパス超過で脱落する", AchievementRarity.Bronze);
            // Blackjack
            Feature(AchievementGame.Blackjack, "naturalWin", "黒いジャックの祝福", "ナチュラルBJのある局で純収支がプラス", AchievementRarity.Silver, 10, 50);
            Feature(AchievementGame.Blackjack, "exact21", "二十一への道", "ナチュラル以外で21点を成立させる", AchievementRarity.Silver, 10, 50);
            Feature(AchievementGame.Blackjack, "five21", "五枚で二十一", "5枚以上の手札で21点を成立させる", AchievementRarity.Platinum);
            Feature(AchievementGame.Blackjack, "fiveSafe", "細い綱渡り", "5枚以上の手札で21点以下を維持する", AchievementRarity.Gold);
            Feature(AchievementGame.Blackjack, "doubleWin", "倍の勇気", "ダブルダウンしたハンドで勝つ", AchievementRarity.Gold, 10);
            Feature(AchievementGame.Blackjack, "split", "二つの道", "スプリットを実行する", AchievementRarity.Silver, 10);
            Feature(AchievementGame.Blackjack, "splitBoth", "二つの勝利", "スプリットした全ハンドで勝つ", AchievementRarity.Gold);
            Feature(AchievementGame.Blackjack, "split21", "双子の二十一", "スプリットした全ハンドを21点にする", AchievementRarity.Legend);
            Feature(AchievementGame.Blackjack, "insuranceWin", "備えあれば", "インシュランスの収支をプラスにする", AchievementRarity.Gold);
            Feature(AchievementGame.Blackjack, "surrender", "勇敢な撤退", "サレンダーを実行する", AchievementRarity.Bronze);
            Feature(AchievementGame.Blackjack, "dealerNatural", "親の切り札", "ディーラーとしてナチュラルBJを成立", AchievementRarity.Gold);
            Feature(AchievementGame.Blackjack, "dealerWin", "親の威厳", "ディーラーとして局収支をプラスにする", AchievementRarity.Silver, 10, 50);
            Feature(AchievementGame.Blackjack, "dealerSweep", "親の総取り", "ディーラーとして全参加者の局収支をマイナスにする", AchievementRarity.Platinum);
            Feature(AchievementGame.Blackjack, "lowWin", "少ないほど強い", "12点以下のハンドで勝つ", AchievementRarity.Gold);
            Feature(AchievementGame.Blackjack, "push21", "譲れない二十一", "21点のハンドで引き分ける", AchievementRarity.Gold);
            Feature(AchievementGame.Blackjack, "bust", "欲張りの代償", "自分のハンドがバーストする", AchievementRarity.Bronze, 10);
            // SevenBridge
            Feature(AchievementGame.SevenBridge, "set", "同じ数字の仲間", "セットを公開する", AchievementRarity.Bronze, 10, 50);
            Feature(AchievementGame.SevenBridge, "run", "連なる数字", "ランを公開する", AchievementRarity.Bronze, 10, 50);
            Feature(AchievementGame.SevenBridge, "seven", "幸運の七", "7単体メルドを公開する", AchievementRarity.Silver, 10, 50);
            Feature(AchievementGame.SevenBridge, "attach", "つながる一枚", "付け札を行う", AchievementRarity.Bronze, 10, 50);
            Feature(AchievementGame.SevenBridge, "otherAttach", "他者との橋", "相手のメルドへの付け札を行う", AchievementRarity.Silver, 10, 50);
            Feature(AchievementGame.SevenBridge, "jokerMeld", "道化師の橋", "ジョーカーを含むメルドを公開する", AchievementRarity.Silver, 10);
            Feature(AchievementGame.SevenBridge, "longRun", "長い橋", "5枚以上のランを公開する", AchievementRarity.Gold);
            Feature(AchievementGame.SevenBridge, "specialMeld", "常識の外側", "能力による特殊メルドを公開する", AchievementRarity.Gold, 10);
            Feature(AchievementGame.SevenBridge, "noDropWin", "無駄のない手札", "通常の捨て札操作なしで上がる", AchievementRarity.Gold);
            Feature(AchievementGame.SevenBridge, "bothKindsWin", "二種類の橋", "セットとランを公開した局で上がる", AchievementRarity.Gold);
            Feature(AchievementGame.SevenBridge, "threeSevens", "七の祝宴", "同じ局で7単体メルドを3回以上公開する", AchievementRarity.Platinum);
            Feature(AchievementGame.SevenBridge, "fourSevens", "四つの幸運", "同じ局で7単体メルドを4回以上公開する", AchievementRarity.Legend);
            Feature(AchievementGame.SevenBridge, "attachWin", "橋を渡りきる", "相手のメルドに3回以上付けて上がる", AchievementRarity.Gold);
            Feature(AchievementGame.SevenBridge, "firstTurnWin", "瞬く間の決着", "全席の通常捨て札回数0のまま上がる", AchievementRarity.Legend);
            Feature(AchievementGame.SevenBridge, "drawRound", "長い膠着", "勝者無しの局を経験する", AchievementRarity.Bronze);
            // Snack
            Feature(AchievementGame.Snack, "exactRank", "ぴったりのおやつ", "目標と同じ数字で局勝利", AchievementRarity.Silver, 10, 50);
            Feature(AchievementGame.Snack, "exactCard", "完全一致", "目標と同じ札で局勝利", AchievementRarity.Gold);
            Feature(AchievementGame.Snack, "nearWin", "あと一歩", "目標との距離1で局勝利", AchievementRarity.Silver, 10);
            Feature(AchievementGame.Snack, "farWin", "遠くても届く", "目標との距離4以上で局勝利", AchievementRarity.Gold);
            Feature(AchievementGame.Snack, "sameSuitWin", "色を合わせて", "目標と同じマークで局勝利", AchievementRarity.Silver, 10);
            Feature(AchievementGame.Snack, "collision", "おやつ争奪戦", "取り合いに参加する", AchievementRarity.Bronze, 10, 50);
            Feature(AchievementGame.Snack, "collisionWin", "争奪戦の勝者", "能力で取り合いから救済されて局に勝つ", AchievementRarity.Platinum);
            Feature(AchievementGame.Snack, "noWinner", "お預け", "勝者無しの局を経験する", AchievementRarity.Bronze, 10);
            Feature(AchievementGame.Snack, "threeNoWinner", "長いお預け", "勝者無しが3局連続する", AchievementRarity.Gold);
            Feature(AchievementGame.Snack, "carryWin", "貯まったおやつ", "持ち越しがある局で勝つ", AchievementRarity.Silver, 10);
            Feature(AchievementGame.Snack, "bigPot", "大きなご褒美", "1局で10点以上の配当を獲得", AchievementRarity.Gold);
            Feature(AchievementGame.Snack, "megaPot", "おやつの山", "1局で15点以上の配当を獲得", AchievementRarity.Platinum);
            Feature(AchievementGame.Snack, "carryThreeWin", "三度のお預けの先に", "勝者無しが3局以上続いた直後に勝つ", AchievementRarity.Platinum);
            Feature(AchievementGame.Snack, "clean13", "平和主義者", "13局の試合を自分が一度も取り合いにならずに完了する", AchievementRarity.Gold);
            // 実装済み連携の固定IDごとに解除条件を設ける。変更したカタログでも同じIDを利用可能。
            void Bond(AchievementGame game,string id,string name)
            {
                if(string.IsNullOrEmpty(id))return;
                Add("bond."+game+"."+id, name+"（"+AchievementCatalog.GameName(game)+"）",
                    "自分が参加する「"+name+"」を発動する",AchievementEvent.BondUsed,game,1,AchievementRarity.Gold,id);
            }
            foreach(var r in PokerBondPresets.Create()) Bond(AchievementGame.Poker,r.BondId,r.DisplayName);
            foreach(var r in DaifugoBondRule.Defaults()) Bond(AchievementGame.Daifugo,r.Id,r.DisplayName);
            foreach(var r in SevenBondRule.Defaults()) Bond(AchievementGame.Seven,r.Id,r.DisplayName);
            foreach(var r in BridgeBondRule.Defaults()) Bond(AchievementGame.SevenBridge,r.Id,r.Name);
            foreach(var r in SnackBondRule.Defaults()) Bond(AchievementGame.Snack,r.Id,r.Name);
            return list.ToArray();
        }
    }
}
