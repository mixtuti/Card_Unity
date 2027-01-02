using System;
using Framework.Match;
using Game.Progression;

namespace Framework.Achievements
{
    /// <summary>通信や実セーブを使わず、友人戦の集計・重複防止を確認する。</summary>
    public static class OnlineFriendSelfTest
    {
        public static void Run()
        {
            var state=new CoinWallet.State { Balance=42 };
            var r=new AchievementOnlineResult {
                VerifiedMatchId=Guid.NewGuid().ToString("N"), Game=AchievementGame.Poker, CharacterId="test_character",
                Rank=1, SeatCount=4, FriendMatch=true, FullHumanTable=true, CloseWin=true,
                Rounds=8, RoundWins=3, AbilityUses=4, BondUses=2
            };
            Require(AchievementOnline.ApplyFriend(state,r,100),"初回保存");
            Require(state.Balance==142,"報酬付与");
            Require(!AchievementOnline.ApplyFriend(state,r,100)&&state.Balance==142,"同一試合再送で報酬重複なし");
            var online=PlayerProfileService.ForOnline(state.Progress,AchievementGame.Poker);
            Require(online.Matches==1&&online.Wins==1&&online.Rounds==8&&online.RoundWins==3&&
                online.Abilities==4&&online.Bonds==2&&online.BestStreak==1,"オンライン集計");
            var character=PlayerProfileService.ForOnline(state.Progress,character:"test_character");
            Require(character.Matches==1&&character.Wins==1&&character.Abilities==4,"キャラ別通信戦績");
            var solo=PlayerProfileService.ForGame(state.Progress,AchievementGame.Poker);
            Require(solo.Matches==0&&solo.Wins==0&&solo.Abilities==0,"ソロと通信の分離");
            Require(PlayerProfileService.Count(state.Progress,AchievementEvent.OnlineFeature,detail:"fullHuman")==1&&
                PlayerProfileService.Count(state.Progress,AchievementEvent.OnlineFeature,detail:"ranked")==0,"ランク戦に加算しない");
            r.VerifiedMatchId=Guid.NewGuid().ToString("N");r.Rank=2;r.RoundWins=1;r.Rematch=true;
            Require(AchievementOnline.ApplyFriend(state,r,50)&&state.Balance==192,"別試合の保存");
            online=PlayerProfileService.ForOnline(state.Progress);
            Require(online.Matches==2&&online.Wins==1&&online.CurrentStreak==0&&online.BestStreak==1,"通信連勝のリセット");
            Require(PlayerProfileService.Count(state.Progress,AchievementEvent.OnlineFeature,detail:"rematch")==1,"再戦");
            Require(PlayerProfileService.Count(state.Progress,AchievementEvent.CoinsEarned)==150,"報酬累計");

            var settings=UnityEngine.ScriptableObject.CreateInstance<AchievementCatalog>();
            try
            {
                settings.EnableOnlineAchievements=false;settings.EnableFriendOnlineAchievements=true;
                Require(AchievementService.IsAvailable(new AchievementDefinition{Game=AchievementGame.Poker,Event=AchievementEvent.OnlineMatch},settings),"ポーカー実績有効");
                Require(AchievementService.IsAvailable(new AchievementDefinition{Game=AchievementGame.Daifugo,Event=AchievementEvent.OnlineMatch},settings),"大富豪実績有効");
                Require(!AchievementService.IsAvailable(new AchievementDefinition{Game=AchievementGame.Any,Event=AchievementEvent.OnlineFeature,Detail="ranked"},settings),"ランク戦準備中");
                settings.EnableFriendOnlineAchievements=false;
                Require(!AchievementService.IsAvailable(new AchievementDefinition{Game=AchievementGame.Poker,Event=AchievementEvent.OnlineWin},settings),"通信実績OFF");
            }
            finally{UnityEngine.Object.DestroyImmediate(settings);}
        }

        private static void Require(bool ok,string label)
        {if(!ok)throw new InvalidOperationException("Online Friend Check: FAIL / "+label);}
    }
}
