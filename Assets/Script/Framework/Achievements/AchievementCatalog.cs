using System;
using System.Collections.Generic;
using Game.Characters;
using TMPro;
using UnityEngine;
using Framework.UI;

namespace Framework.Achievements
{
    /// <summary>実績1件の条件と報酬。固定IDはリリース後に変更しない。</summary>
    [Serializable]
    public sealed class AchievementDefinition
    {
        public string Id;
        public string Title;
        [TextArea] public string Description;
        public AchievementEvent Event;
        public AchievementGame Game;
        [Tooltip("空欄は全キャラクター。CharacterData.CharacterIdを指定。")]
        public string CharacterId;
        [Tooltip("空欄は全詳細。役の指定はPokerHandRankの英語名を使用。")]
        public string Detail;
        [Min(1)] public int Target = 1;
        [Min(0)] public int Coins = 100;
        public AchievementRewardKind RewardKind;
        [Tooltip("CharacterId、DesignId、または衣装の固定ID。所有権を付与します。")]
        public string RewardId;
        [Tooltip("衣装などの表示名（任意）。")]
        public string RewardLabel;
        public Sprite Icon;
        [Tooltip("この実績専用の通知SE。空欄なら共通設定を使用。")] public AudioClip SoundClip;
        public string SoundId;
        public AchievementRarity Rarity;
        public bool HiddenUntilUnlocked;
        public AchievementCategory Category;
        [Tooltip("指定された実績を全て解除する条件用（RequiredAchievements）。")]
        public string[] RequiredIds = Array.Empty<string>();
        [Tooltip("統合前の実績ID。旧セーブ移行用。手動で削除しないでください。")]
        public string[] LegacyIds = Array.Empty<string>();
        [Tooltip("同じ条件に別の称号が登録されていた場合だけ保持する追加の称号ID。")]
        public string[] AdditionalTitleRewardIds = Array.Empty<string>();

        /// <summary>この実績で取得できるすべての称号ID。重複は除く。</summary>
        public IEnumerable<string> TitleRewardIds()
        {
            if (RewardKind != AchievementRewardKind.Title) yield break;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (!string.IsNullOrWhiteSpace(RewardId) && ids.Add(RewardId)) yield return RewardId;
            foreach (var id in AdditionalTitleRewardIds ?? Array.Empty<string>())
                if (!string.IsNullOrWhiteSpace(id) && ids.Add(id)) yield return id;
        }
    }

    /// <summary>Resourcesから全シーンで共用する実績・通知設定。</summary>
    [CreateAssetMenu(menuName = "Card Games/Achievements/Catalog", fileName = "CardGameAchievements")]
    public sealed class AchievementCatalog : ScriptableObject
    {
        public const string ResourceName = "CardGameAchievements";
        public CharacterCatalog Characters;
        public UIThemeSettings Theme;
        public TMP_FontAsset Font;
        [Header("通知設定")]
        public bool ShowToast = true;
        [Tooltip("称号報酬のある実績ではコインを付与しない。解除済み報酬は変更しない。")]
        public bool PreferTitleReward = true;
        public string ToastSoundId = "";
        public AudioClip NormalToastClip;
        public string RareToastSoundId = "";
        public AudioClip RareToastClip;
        [Min(0)] public float RarityHoldBonus = .35f;
        public static string RarityName(AchievementRarity rarity) => rarity.ToString().ToUpperInvariant();
        [Min(.05f)] public float EnterSeconds = .32f;
        [Min(.1f)] public float HoldSeconds = 3f;
        [Min(.05f)] public float ExitSeconds = .23f;
        [Header("追加実績設定")]
        [Tooltip("通信対戦の正式実装後に有効化する。ローカル対戦ではオンライン実績を送信しない。")]
        public bool EnableOnlineAchievements;
        [Tooltip("友人対戦のポーカー実績を有効化する。ランク戦や未実装ゲームは対象外。")]
        public bool EnableFriendOnlineAchievements = true;
        [Range(0,23)] public int NightStartHour = 0;
        [Range(0,23)] public int NightEndHour = 5;
        [Min(0)] public int SevenFewPassLimit = 1;
        [Range(1,100)] public int ComebackLowPointsPercent = 10;
        [Header("実績一覧")]
        public AchievementDefinition[] Definitions = Array.Empty<AchievementDefinition>();

        /// <summary>重複ID・無効な数値を除外して利用可能な定義を返す。</summary>
        public IEnumerable<AchievementDefinition> ValidDefinitions()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var d in Definitions ?? Array.Empty<AchievementDefinition>())
                if (d != null && !string.IsNullOrWhiteSpace(d.Id) && d.Target > 0 && d.Coins >= 0 && ids.Add(d.Id))
                    yield return d;
        }

        /// <summary>画面表示用ゲーム名。</summary>
        public static string GameName(AchievementGame game)
        {
            switch (game)
            {
                case AchievementGame.Poker: return "ポーカー";
                case AchievementGame.Daifugo: return "大富豪";
                case AchievementGame.Seven: return "7並べ";
                case AchievementGame.Blackjack: return "ブラックジャック";
                case AchievementGame.SevenBridge: return "セブンブリッジ";
                case AchievementGame.Snack: return "おやつ取り合い";
                default: return "共通";
            }
        }

        /// <summary>初回生成時の調整可能なサンプル実績。既存の設定を上書きしない。</summary>
        public static AchievementDefinition[] BuildDefaults(CharacterCatalog characters)
        {
            var list = new List<AchievementDefinition>();
            void Add(string id, string title, string description, AchievementEvent ev, AchievementGame game,
                int target, int coins, string detail = "", string character = "")
            {
                list.Add(new AchievementDefinition { Id = id, Title = title, Description = description,
                    Event = ev, Game = game, Target = target, Coins = coins, Detail = detail, CharacterId = character });
            }

            foreach (AchievementGame game in Enum.GetValues(typeof(AchievementGame)))
            {
                if (game == AchievementGame.Any) continue;
                string name = GameName(game);
                foreach (int n in new[] { 1, 10, 50 })
                    Add("play." + game + "." + n, name + (n == 1 ? "デビュー" : n == 10 ? "の常連" : "の達人"),
                        name + "の試合を" + n + "回完了する", AchievementEvent.MatchCompleted, game, n,
                        n == 1 ? 80 : n == 10 ? 300 : 1000);
            }
            foreach (int n in new[] { 10, 50, 100 })
                Add("play.all." + n, "鹿人店の常連 " + n, "全ゲーム合計で" + n + "試合完了する",
                    AchievementEvent.MatchCompleted, AchievementGame.Any, n, n * 15);
            Add("win.first", "初めての優勝", "いずれかのゲームで総合1位になる", AchievementEvent.MatchWon, AchievementGame.Any, 1, 150);
            Add("win.ten", "勝負師", "総合1位を10回獲得する", AchievementEvent.MatchWon, AchievementGame.Any, 10, 800);

            void Hand(string rank, string name, int coins) =>
                Add("poker.hand." + rank, name + "成立", "ポーカーの公開決着で" + name + "を成立させる",
                    AchievementEvent.PokerHand, AchievementGame.Poker, 1, coins, rank);
            Hand("OnePair", "ワンペア", 50);
            Hand("TwoPair", "ツーペア", 80);
            Hand("ThreeOfAKind", "スリーカード", 150);
            Hand("Straight", "ストレート", 250);
            Hand("Flush", "フラッシュ", 300);
            Hand("FullHouse", "フルハウス", 450);
            Hand("FourOfAKind", "フォーカード", 800);
            Hand("StraightFlush", "ストレートフラッシュ", 1500);
            Hand("RoyalFlush", "ロイヤルストレートフラッシュ", 3000);
            Hand("FiveOfAKind", "ファイブカード", 3500);
            Add("daifugo.fall", "大富豪の座を奪う", "自分の1位上がりで前局の大富豪を都落ちさせる",
                AchievementEvent.OpponentEliminated, AchievementGame.Daifugo, 1, 250, "fall");
            Add("daifugo.fall.ten", "王座の交代劇", "自分の1位上がりで10回都落ちを起こす",
                AchievementEvent.OpponentEliminated, AchievementGame.Daifugo, 10, 1000, "fall");
            Add("seven.drop", "厳しいカード勝負", "自分がまだ参加している7並べで他の席がパス超過で脱落する",
                AchievementEvent.OpponentDropped, AchievementGame.Seven, 1, 120, "pass");
            Add("bj.natural", "BLACK JACK!", "自分の手札でナチュラルブラックジャックを成立させる",
                AchievementEvent.BlackjackNatural, AchievementGame.Blackjack, 1, 250);
            if (characters != null)
                foreach (var ch in characters.GetOrderedCharacters())
                    foreach (int n in new[] { 10, 50 })
                        Add("character." + ch.CharacterId + "." + n, ch.DisplayName + (n == 10 ? "とのひととき" : "との絆"),
                            ch.DisplayName + "で" + n + "試合完了する", AchievementEvent.MatchCompleted,
                            AchievementGame.Any, n, n == 10 ? 300 : 1200, character: ch.CharacterId);
            void Extra(string id, string title, string desc, AchievementEvent ev, int target, int coins, AchievementRarity rarity, string character = "", AchievementGame game = AchievementGame.Any)
            {
                Add(id, title, desc, ev, game, target, coins, character: character);
                list[list.Count - 1].Rarity = rarity;
            }
            foreach (int n in new[] { 1, 10, 50, 100, 500, 1000 })
                Extra("gacha.draw." + n, "巡り合い " + n, "ガチャを累計" + n + "回引く", AchievementEvent.GachaDraw, n, n >= 500 ? 500 : 50, n >= 1000 ? AchievementRarity.Platinum : n >= 500 ? AchievementRarity.Gold : n >= 50 ? AchievementRarity.Silver : AchievementRarity.Bronze);
            foreach (int n in new[] { 1000, 10000, 100000, 1000000 })
                Extra("coins.earned." + n, "おやつ長者 " + n, "通常報酬で累計" + n + "コイン獲得", AchievementEvent.CoinsEarned, n, n / 100, n >= 1000000 ? AchievementRarity.Platinum : n >= 100000 ? AchievementRarity.Gold : n >= 10000 ? AchievementRarity.Silver : AchievementRarity.Bronze);
            Extra("gacha.ticket", "選ばれし出会い", "選択券を使用する", AchievementEvent.TicketUsed, 1, 100, AchievementRarity.Silver);
            Extra("gacha.triple", "嬉しい出会い", "10連で新規キャラを3体以上獲得", AchievementEvent.GachaTriple, 1, 500, AchievementRarity.Gold);
            if (characters != null)
                foreach (var ch in characters.GetOrderedCharacters())
                    Extra("encounter." + ch.CharacterId, ch.DisplayName + "との出会い", characters.IsInitiallyUnlocked(ch.CharacterId) ? "初めてこのキャラで試合を完了" : "ガチャまたは選択券で初解放", characters.IsInitiallyUnlocked(ch.CharacterId) ? AchievementEvent.MatchCompleted : AchievementEvent.Encounter, 1, 50, AchievementRarity.Bronze, ch.CharacterId);
            foreach (AchievementGame game in Enum.GetValues(typeof(AchievementGame)))
                foreach (int n in new[] { 3, 5, 10 })
                    Extra("streak." + game + "." + n, GameName(game) + "連勝 " + n, "総合1位を" + n + "試合連続で獲得", AchievementEvent.MatchStreak, n, n * 100, n == 10 ? AchievementRarity.Platinum : AchievementRarity.Gold, game: game);
            foreach (var d in list)
                if (d.Event == AchievementEvent.PokerHand) d.Rarity = d.Coins >= 3000 ? AchievementRarity.Platinum : d.Coins >= 800 ? AchievementRarity.Gold : d.Coins >= 250 ? AchievementRarity.Silver : AchievementRarity.Bronze;
            list.AddRange(AchievementAdvancedDefaults.Build(characters));
            list.AddRange(AchievementChallengeDefaults.Build(characters));
            // 追加素材の収集・変更の条件はカテゴリごとに設定する。
            foreach(var category in new[]{"Face","Back","Board","Costume","Bgm","Title","Stamp"})
            {
                string name=category=="Face"?"カード表面":category=="Back"?"カード裏面":category=="Board"?"卓上":
                    category=="Costume"?"衣装":category=="Bgm"?"BGM":category=="Title"?"称号":"スタンプ";
                foreach(int n in new[]{5,10,25})
                {
                    Add("customization.owned."+category+"."+n,name+"コレクター "+n,name+"を"+n+"種類所持する",AchievementEvent.CustomizationOwned,AchievementGame.Any,n,n*25,category);
                    list[list.Count-1].Category=AchievementCategory.Collection;
                    list[list.Count-1].Rarity=n>=25?AchievementRarity.Gold:AchievementRarity.Silver;
                }
                foreach(int n in new[]{1,5,10})
                {
                    Add("customization.equipped."+category+"."+n,name+"を楽しもう "+n,name+"を"+n+"種類装備する",AchievementEvent.CustomizationDistinctEquipped,AchievementGame.Any,n,n*20,category);
                    list[list.Count-1].Category=AchievementCategory.Collection;
                    list[list.Count-1].Rarity=n>=10?AchievementRarity.Gold:n>=5?AchievementRarity.Silver:AchievementRarity.Bronze;
                }
            }
            foreach(int n in new[]{1,10,50,100})
            {
                Add("stamp.used."+n,"スタンプで交流 "+n,"対戦でスタンプを"+n+"回使用する",AchievementEvent.StampUsed,AchievementGame.Any,n,Mathf.Min(300,n*5));
                list[list.Count-1].Category=AchievementCategory.Collection;
                list[list.Count-1].Rarity=n>=100?AchievementRarity.Gold:n>=50?AchievementRarity.Silver:AchievementRarity.Bronze;
            }
            foreach(int n in new[]{3,8,20})
            {
                Add("stamp.distinct."+n,"表現豊かな仲間 "+n,"異なるスタンプを"+n+"種類使用する",AchievementEvent.DistinctStampsUsed,AchievementGame.Any,n,n*15);
                list[list.Count-1].Category=AchievementCategory.Collection;
                list[list.Count-1].Rarity=n>=20?AchievementRarity.Gold:AchievementRarity.Silver;
            }
            list.AddRange(global::Game.Progression.GachaCollectionAchievements.BuildDefaults());
            return list.ToArray();
        }
    }
}
