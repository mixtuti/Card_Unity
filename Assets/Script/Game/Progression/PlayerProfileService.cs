using System;
using System.Linq;
using Framework.Achievements;
using Framework.Match;
using Game.Characters;

namespace Game.Progression
{
    /// <summary>保存済みデータだけから戦績を生成し、プロフィール編集を既存ウォレットに保存する。</summary>
    public static class PlayerProfileService
    {
        public sealed class Record
        {
            public long Matches, Wins, Rounds, RoundWins, Abilities, Bonds, Spectated, BestStreak, CurrentStreak, OnlineMatches, OnlineWins;
            public string WinRate => Matches<=0?"—":(100.0*Wins/Matches).ToString("0.0")+"%";
        }

        /// <summary>同じイベントを一度だけ集計。Anyは全ゲームの合算、連勝は記録済み集約カウンターを使用。</summary>
        public static long Count(PlayerProgress progress, AchievementEvent kind, AchievementGame game=AchievementGame.Any, string character="", string detail="")
            => progress.Achievements.Counters.Where(c=>c!=null&&c.Event==kind&&c.Count>0&&
                (game==AchievementGame.Any||c.Game==game)&&
                (string.IsNullOrEmpty(character)||c.CharacterId==character)&&
                (string.IsNullOrEmpty(detail)||c.Detail==detail)).Sum(c=>c.Count);

        /// <summary>全体の連勝とゲーム別連勝は混ぜない。</summary>
        private static long Streak(PlayerProgress progress, AchievementGame game, string detail)
            => progress.Achievements.Counters.Where(c=>c!=null&&c.Event==AchievementEvent.MatchStreak&&c.Game==game&&c.Detail==detail).Select(c=>c.Count).DefaultIfEmpty(0).Max();

        /// <summary>ソロの試合とCPU観戦・通信対戦を分離したサマリー。</summary>
        public static Record ForGame(PlayerProgress progress, AchievementGame game)
        {
            return new Record {
                Matches=Count(progress,AchievementEvent.MatchCompleted,game), Wins=Count(progress,AchievementEvent.MatchWon,game),
                Rounds=Count(progress,AchievementEvent.RoundPlayed,game), RoundWins=Count(progress,AchievementEvent.RoundWon,game),
                Abilities=Count(progress,AchievementEvent.AbilityUsed,game), Bonds=Count(progress,AchievementEvent.BondUsed,game),
                Spectated=Count(progress,AchievementEvent.SpectatedMatch,game), BestStreak=Streak(progress,game,"best"),CurrentStreak=Streak(progress,game,"current"),
                OnlineMatches=Count(progress,AchievementEvent.OnlineMatch,game),OnlineWins=Count(progress,AchievementEvent.OnlineWin,game)
            };
        }

        /// <summary>キャラ累積は古い試合統計も利用。新旧の重複を加算しない（大きい方を採用）。</summary>
        public static Record ForCharacter(PlayerProgress progress,string id)
        {
            var old=progress.CharacterStats.Where(c=>c!=null&&c.CharacterId==id).ToArray();
            return new Record {
                Matches=Math.Max(old.Sum(x=>x.Matches),Count(progress,AchievementEvent.MatchCompleted,character:id)),
                Wins=Math.Max(old.Sum(x=>x.Wins),Count(progress,AchievementEvent.MatchWon,character:id)),
                Rounds=Math.Max(old.Sum(x=>x.Rounds),Count(progress,AchievementEvent.RoundPlayed,character:id)),
                RoundWins=Count(progress,AchievementEvent.RoundWon,character:id),
                Abilities=Count(progress,AchievementEvent.AbilityUsed,character:id),
                Bonds=Count(progress,AchievementEvent.BondUsed,character:id),
                OnlineMatches=Count(progress,AchievementEvent.OnlineMatch,character:id),
                OnlineWins=Count(progress,AchievementEvent.OnlineWin,character:id)
            };
        }

        /// <summary>オンラインの試合・局・能力・連携を通常戦績から分離して表示する。</summary>
        public static Record ForOnline(PlayerProgress progress, AchievementGame game=AchievementGame.Any, string character="")
        {
            long streak(string detail)=>string.IsNullOrEmpty(character)?
                progress.Achievements.Counters.Where(c=>c!=null&&c.Event==AchievementEvent.OnlineStreak&&c.Game==game&&c.Detail==detail)
                    .Select(c=>c.Count).DefaultIfEmpty(0).Max():0;
            long feature(string detail)=>Count(progress,AchievementEvent.OnlineFeature,game,character,detail);
            return new Record {
                Matches=Count(progress,AchievementEvent.OnlineMatch,game,character),Wins=Count(progress,AchievementEvent.OnlineWin,game,character),
                Rounds=feature("rounds"),RoundWins=feature("roundWins"),Abilities=feature("abilities"),Bonds=feature("bonds"),
                BestStreak=streak("best"),CurrentStreak=streak("current")
            };
        }

        public static bool SetName(string input)
        {
            if(!PlayerProfileData.TryName(input,out var name)) return false;
            return CoinWallet.TryUpdate(state=>{
                if(state.Progress.Profile.DisplayName==name)return false;
                state.Progress.Profile.DisplayName=name;return true;
            });
        }

        /// <summary>本当に所持しているキャラのみ設定可能。デバッグ全解放は含めない。</summary>
        public static bool CanFavorite(CharacterCatalog catalog,PlayerProgress progress,string id)
            => string.IsNullOrEmpty(id)||catalog!=null&&catalog.GetOrderedCharacters().Exists(c=>c.CharacterId==id)&&GachaService.IsCharacterOwned(catalog,progress,id);

        public static bool SetFavorite(CharacterCatalog catalog,string id)
        {
            id=id??"";
            return CoinWallet.TryUpdate(state=>{
                if(!CanFavorite(catalog,state.Progress,id)||state.Progress.Profile.FavoriteCharacterId==id)return false;
                state.Progress.Profile.FavoriteCharacterId=id;return true;
            });
        }
    }
}
