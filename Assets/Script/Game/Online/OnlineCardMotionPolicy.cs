using System;
using System.Linq;
using Framework.Network.Integrations.Mirror;

namespace Game.Online
{
    /// <summary>受信した局面の更新と実際の配札を区別する。終局・公開では再配札しない。</summary>
    public static class OnlineCardMotionPolicy
    {
        public static bool CanAnimate(OnlinePokerPhase phase) => phase < OnlinePokerPhase.Result;

        /// <summary>おやつ取り合いは最初の一度だけ全手札を配る。</summary>
        public static bool IsNewDeal(LobbyGameKind game, bool hadPrevious, int previousRound, int round, OnlinePokerPhase phase)
            => CanAnimate(phase) && (!hadPrevious || (game != LobbyGameKind.Snack && previousRound != round));

        /// <summary>既存カードの並び替え、伏せ札公開を新規取得として扱わない。</summary>
        public static bool IsArrival(int[] previous, int id, int index, bool newDeal, bool ignoreReveal)
        {
            if(newDeal)return true;
            previous=previous??Array.Empty<int>();
            if(id<0)return index>=previous.Length;
            if(previous.Contains(id))return false;
            return !(ignoreReveal&&index<previous.Length&&previous[index]<0);
        }
    }
}
