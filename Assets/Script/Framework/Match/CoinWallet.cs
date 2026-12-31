using System;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Match
{
    /// <summary>コイン残高・受領履歴・解放を同じES3キーで管理する。</summary>
    public static class CoinWallet
    {
        private const string FilePath = "player-progress.es3";
        private const string Key = "coin-wallet-v1";

        [Serializable]
        internal sealed class State
        {
            public long Balance;
            public List<string> Claims = new List<string>();
            public PlayerProgress Progress = new PlayerProgress();
        }

        /// <summary>保存済み残高を取得する。読み込み失敗時は上書きしない。</summary>
        public static long Balance => Load().Balance;

        /// <summary>進行データの独立したスナップショットを取得する。</summary>
        public static PlayerProgress ReadProgress() => Load().Progress;

        /// <summary>旧版のコイン残高を維持し、新しい進行情報だけ補完する。</summary>
        internal static State Load()
        {
            if (!ES3.KeyExists(Key, FilePath)) return new State();
            var state = JsonUtility.FromJson<State>(ES3.Load<string>(Key, FilePath));
            if (state == null || state.Balance < 0 || state.Claims == null)
                throw new InvalidOperationException("コインデータが不正です。");
            if (state.Progress == null) state.Progress = new PlayerProgress();
            state.Progress.Normalize();
            return state;
        }

        /// <summary>変更成功時だけ残高と進行情報を一度のES3保存で確定する。メインスレッド専用。</summary>
        internal static bool TryUpdate(Func<State, bool> update)
        {
            State state = Load();
            if (!update(state)) return false;
            if (state.Balance < 0) throw new InvalidOperationException("コイン残高が不正です。");
            state.Progress.Normalize();
            ES3.Save(Key, JsonUtility.ToJson(state), FilePath);
            return true;
        }

        /// <summary>試合ID単位で一度だけ報酬を付与する。</summary>
        public static long Claim(string matchId, int amount) => Claim(matchId, amount, null, 0, 0, 0);

        /// <summary>報酬と操作キャラクターの試合記録を同じ保存で確定する。</summary>
        public static long Claim(string matchId, int amount, string characterId, int rank, int rounds, int points)
        {
            if (string.IsNullOrEmpty(matchId) || amount < 0) throw new ArgumentException("報酬が不正です。");
            long balance = 0;
            TryUpdate(state =>
            {
                balance = state.Balance;
                if (state.Claims.Contains(matchId)) return false;
                balance = state.Balance = checked(state.Balance + amount);
                state.Claims.Add(matchId);
                if (!string.IsNullOrEmpty(characterId) && rank > 0 && rounds > 0)
                {
                    var stat = state.Progress.CharacterStats.Find(item => item != null && item.CharacterId == characterId);
                    if (stat == null)
                    {
                        stat = new CharacterPlayStatistics { CharacterId = characterId };
                        state.Progress.CharacterStats.Add(stat);
                    }
                    checked { stat.Matches++; if (rank == 1) stat.Wins++; stat.Rounds += rounds; stat.Points += points; }
                }
                return true;
            });
            return balance;
        }

        /// <summary>残高が足りるときだけコインを消費する。</summary>
        public static bool TrySpend(int amount) => amount > 0 && TryUpdate(state =>
        {
            if (state.Balance < amount) return false;
            state.Balance -= amount;
            return true;
        });
    }
}
