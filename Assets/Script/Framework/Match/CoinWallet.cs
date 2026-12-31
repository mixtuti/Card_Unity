using System;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Match
{
    /// <summary>ゲーム共通のコイン残高と報酬受領履歴をES3に保存する。</summary>
    public static class CoinWallet
    {
        private const string FilePath = "player-progress.es3";
        private const string Key = "coin-wallet-v1";

        [Serializable]
        private sealed class State
        {
            public long Balance;
            public List<string> Claims = new List<string>();
        }

        /// <summary>保存済み残高を取得する。読み込み失敗は呼び出し元へ通知する。</summary>
        public static long Balance => Load().Balance;

        private static State Load()
        {
            if (!ES3.KeyExists(Key, FilePath)) return new State();
            var state = JsonUtility.FromJson<State>(ES3.Load<string>(Key, FilePath));
            if (state == null || state.Balance < 0 || state.Claims == null)
                throw new InvalidOperationException("コインデータが不正です。");
            return state;
        }

        /// <summary>試合ID単位で一度だけ報酬を付与する。</summary>
        public static long Claim(string matchId, int amount)
        {
            if (string.IsNullOrEmpty(matchId) || amount < 0) throw new ArgumentException("報酬が不正です。");
            State state = Load();
            if (state.Claims.Contains(matchId)) return state.Balance;
            state.Balance = checked(state.Balance + amount);
            state.Claims.Add(matchId);
            ES3.Save(Key, JsonUtility.ToJson(state), FilePath);
            return state.Balance;
        }

        /// <summary>残高が足りる場合だけコインを消費する。</summary>
        public static bool TrySpend(int amount)
        {
            if (amount <= 0) return false;
            State state = Load();
            if (state.Balance < amount) return false;
            state.Balance -= amount;
            ES3.Save(Key, JsonUtility.ToJson(state), FilePath);
            return true;
        }
    }
}
