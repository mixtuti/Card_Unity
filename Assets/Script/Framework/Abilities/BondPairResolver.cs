using System;
using System.Collections.Generic;

namespace Framework.Abilities
{
    /// <summary>参加者IDから向き付きの連携ペアを検索する。ゲーム固有ルールは持たない。</summary>
    public static class BondPairResolver
    {
        /// <summary>最初に一致する異なる2席を取得する。重複キャラクターは席順を優先する。</summary>
        public static bool TryResolve(IReadOnlyList<string> characterIds, string firstId, string secondId,
            out int firstSeat, out int secondSeat)
        {
            firstSeat = secondSeat = -1;
            if (characterIds == null || string.IsNullOrWhiteSpace(firstId) || string.IsNullOrWhiteSpace(secondId) ||
                string.Equals(firstId, secondId, StringComparison.Ordinal)) return false;
            for (int i = 0; i < characterIds.Count; i++)
            {
                if (firstSeat < 0 && string.Equals(characterIds[i], firstId, StringComparison.Ordinal)) firstSeat = i;
                if (secondSeat < 0 && string.Equals(characterIds[i], secondId, StringComparison.Ordinal)) secondSeat = i;
            }
            return firstSeat >= 0 && secondSeat >= 0 && firstSeat != secondSeat;
        }
    }
}
