using System.Collections.Generic;
using System.Linq;
using Game.Cards;

namespace Game.Daifugo
{
    /// <summary>基本CPU。自分の手札と公開ルールのみから合法手を列挙する。</summary>
    public static class DaifugoCpu
    {
        /// <summary>自然札の部分集合とジョーカー代用を列挙する。</summary>
        public static List<int[]> LegalMoves(DaifugoMatch match, int seat)
        {
            var moves = new List<int[]>();
            if (match == null || match.Phase != DaifugoPhase.Playing || seat != match.Turn) return moves;
            var byRank = new Dictionary<CardRank, List<int>>();
            int joker = -1;
            foreach (CardData card in match.Seats[seat].CopyHand())
            {
                if (card.IsJoker) { joker = card.Id; continue; }
                if (!byRank.TryGetValue(card.Rank, out List<int> group)) byRank[card.Rank] = group = new List<int>();
                group.Add(card.Id);
            }
            foreach (List<int> group in byRank.Values)
                for (int mask = 1; mask < (1 << group.Count); mask++)
                {
                    var ids = new List<int>();
                    for (int j = 0; j < group.Count; j++) if ((mask & (1 << j)) != 0) ids.Add(group[j]);
                    if (match.CanPlay(seat, ids)) moves.Add(ids.ToArray());
                    if (joker >= 0 && ids.Count < 4)
                    {
                        ids.Add(joker);
                        if (match.CanPlay(seat, ids)) moves.Add(ids.ToArray());
                    }
                }
            if (joker >= 0 && match.CanPlay(seat, new[] { joker })) moves.Add(new[] { joker });
            if (match.RunEnabled)
            {
                var hand = match.Seats[seat].CopyHand();
                var seen = new HashSet<string>();
                for (int suit = 1; suit <= 4; suit++)
                    for (int start = 3; start <= 13; start++)
                        for (int end = start + 2; end <= 15; end++)
                        {
                            var ids = new List<int>();
                            int gaps = 0;
                            for (int rank = start; rank <= end; rank++)
                            {
                                var card = hand.FirstOrDefault(c => !c.IsJoker && (int)c.Suit == suit &&
                                    DaifugoCardEvaluator.NormalStrength(c.Rank) == rank);
                                if (card.IsValid) ids.Add(card.Id); else gaps++;
                            }
                            void Add(List<int> candidate)
                            {
                                string key = string.Join(",", candidate.OrderBy(x => x));
                                if (seen.Add(key) && match.CanPlay(seat, candidate)) moves.Add(candidate.ToArray());
                            }
                            if (gaps == 0)
                            {
                                Add(ids);
                                if (joker >= 0)
                                    for (int i = 0; i < ids.Count; i++)
                                    {
                                        var wild = new List<int>(ids); wild[i] = joker; Add(wild);
                                    }
                            }
                            else if (gaps == 1 && joker >= 0) { ids.Add(joker); Add(ids); }
                        }
            }
            return moves;
        }

        /// <summary>7渡し・10捨てで弱い札を優先する。人間の候補選択にも使用。</summary>
        public static int[] ChooseExtra(DaifugoMatch match, int seat)
        {
            if (match.Phase != DaifugoPhase.Choosing || seat != match.Turn) return System.Array.Empty<int>();
            return match.Seats[seat].CopyHand().OrderBy(c => DaifugoCardEvaluator.Strength(c.Rank, match.Reversed))
                .Take(match.ExtraCount).Select(c => c.Id).ToArray();
        }

        /// <summary>上がれる手を最優先し、組をまとめて弱い札から出す。出せなければ空配列。</summary>
        public static int[] Choose(DaifugoMatch match, int seat)
        {
            int[] best = System.Array.Empty<int>();
            int score = int.MinValue;
            foreach (int[] move in LegalMoves(match, seat))
            {
                if (move.Length == match.Seats[seat].CardCount) return move;
                var cards = System.Array.ConvertAll(move, CardData.FromId);
                DaifugoCardEvaluator.TryGroup(cards, out DaifugoGroup group, match.RunEnabled);
                // ジョーカーを温存する。組枚数と弱札の処理を優先。
                int value = move.Length * match.CpuGroupPreference - DaifugoCardEvaluator.Strength(group.Rank, match.Reversed) -
                    (group.UsesJoker ? match.CpuJokerPenalty : 0);
                if (value > score) { score = value; best = move; }
            }
            return best;
        }
    }
}
