#if UNITY_EDITOR
using System;
using Framework.Achievements;
using Framework.Match;
using Game.Characters;
using UnityEngine;

namespace Game.Progression
{
    /// <summary>本番セーブ・実績アセットに書き込まないテスト。</summary>
    public static class ProfileSelfTest
    {
        private static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        public static void Run()
        {
            var p=new PlayerProgress();var l=p.Achievements;
            AchievementService.AddEvent(l,"p1",AchievementGame.Poker,AchievementEvent.MatchCompleted,"test","");
            AchievementService.AddEvent(l,"p1win",AchievementGame.Poker,AchievementEvent.MatchWon,"test","");
            AchievementService.AddEvent(l,"p2",AchievementGame.Poker,AchievementEvent.MatchCompleted,"test","");
            AchievementService.AddEvent(l,"d1",AchievementGame.Daifugo,AchievementEvent.MatchCompleted,"test","");
            AchievementService.AddEvent(l,"d1win",AchievementGame.Daifugo,AchievementEvent.MatchWon,"test","");
            AchievementService.AddEvent(l,"spectate",AchievementGame.Poker,AchievementEvent.SpectatedMatch,"","");
            AchievementService.AddEvent(l,"online",AchievementGame.Poker,AchievementEvent.OnlineMatch,"test","");
            AchievementService.SetCounter(l,AchievementEvent.MatchStreak,AchievementGame.Any,"best",2);
            AchievementService.SetCounter(l,AchievementEvent.MatchStreak,AchievementGame.Poker,"best",1);
            var all=PlayerProfileService.ForGame(p,AchievementGame.Any);
            var poker=PlayerProfileService.ForGame(p,AchievementGame.Poker);
            Require(all.Matches==3&&all.Wins==2&&all.BestStreak==2&&all.Spectated==1&&all.OnlineMatches==1,"全体集計/区分");
            Require(poker.Matches==2&&poker.Wins==1&&poker.BestStreak==1,"ゲーム別集計");
            var titleCondition=new AchievementDefinition { Event=AchievementEvent.CharacterGameWins,CharacterId="test",Game=AchievementGame.Any,Target=6 };
            Require(AchievementService.Count(l,titleCondition)==2,"六冠条件はゲーム種類数");
            AchievementService.AddEvent(l,"p3win",AchievementGame.Poker,AchievementEvent.MatchWon,"test","");
            Require(AchievementService.Count(l,titleCondition)==2,"同ゲームの複数優勝は六冠で重複しない");
            p.CharacterStats.Add(new CharacterPlayStatistics{CharacterId="test",Matches=7,Wins=4,Rounds=20});
            var record=PlayerProfileService.ForCharacter(p,"test");
            Require(record.Matches==7&&record.Wins==4,"旧戦績との二重加算防止");
            Require(PlayerProfileData.TryName("  さくら  ",out var name)&&name=="さくら","表示名");
            Require(!PlayerProfileData.TryName("a\nb",out _)&&!PlayerProfileData.TryName("<b>",out _)&&!PlayerProfileData.TryName(" ",out _),"入力検証");
            var charCatalog=ScriptableObject.CreateInstance<CharacterCatalog>();var character=ScriptableObject.CreateInstance<CharacterData>();
            try
            {
                character.CharacterId="test";charCatalog.Characters=new[]{character};charCatalog.InitialCharacterIds=Array.Empty<string>();
                charCatalog.DebugUnlockAll=true;
                Require(!PlayerProfileService.CanFavorite(charCatalog,p,"test"),"デバッグ解放を所持扱いしない");
                p.CharacterIds.Add("test");
                Require(PlayerProfileService.CanFavorite(charCatalog,p,"test"),"所持キャラ選択");
            }
            finally{UnityEngine.Object.DestroyImmediate(character);UnityEngine.Object.DestroyImmediate(charCatalog);}
            p.Profile.DisplayName=name;p.Profile.FavoriteCharacterId="test";
            var restored=JsonUtility.FromJson<PlayerProgress>(JsonUtility.ToJson(p));restored.Normalize();
            Require(restored.Profile.DisplayName==name&&restored.Profile.FavoriteCharacterId=="test","JSON往復");
            var legacy=JsonUtility.FromJson<PlayerProgress>("{}");legacy.Normalize();
            Require(legacy.Profile!=null&&legacy.Profile.DisplayName==PlayerProfileData.DefaultName,"旧セーブ互換");
            Debug.Log("Profile Logic Check: PASS (No Save)");
        }
    }
}
#endif
