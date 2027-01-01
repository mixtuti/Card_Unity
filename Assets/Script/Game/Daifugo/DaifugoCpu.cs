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
            if (match == null || match.Phase != DaifugoPhase.Playing || seat != match.Turn) return new List<int[]>();
            return Candidates(match, seat).Where(ids => match.CanPlay(seat, ids)).ToList();
        }

        /// <summary>所有する組を列挙する。能力による例外手もこの候補から判定する。</summary>
        internal static List<int[]> Candidates(DaifugoMatch match, int seat)
        {
            var moves = new List<int[]>();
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
                    moves.Add(ids.ToArray());
                    if (joker >= 0 && ids.Count < 4)
                    {
                        ids.Add(joker);
                        moves.Add(ids.ToArray());
                    }
                }
            if (joker >= 0) moves.Add(new[] { joker });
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
                                if (seen.Add(key)) moves.Add(candidate.ToArray());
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

        /// <summary>能力候補を通常提出と比較する。相手の伏せ札の内容を評価値に使わない。</summary>
        public static bool TryChooseAbility(DaifugoMatch match, int seat, out int[] ids, out DaifugoAbilityOption option)
        {
            ids = System.Array.Empty<int>(); option = default(DaifugoAbilityOption);
            var rule = match.AbilityRule(seat);
            if (rule == null || match.Turn != seat || match.Phase != DaifugoPhase.Playing) return false;
            var ordinary = Choose(match, seat);
            int hand = match.Seats[seat].CardCount;
            if (ordinary.Length == hand) return false;
            var candidates = Candidates(match, seat);
            candidates.Insert(0, System.Array.Empty<int>());
            if (rule.Effect == DaifugoAbilityEffect.TributeGuard)
            {
                var own = match.Seats[seat].CopyHand();
                for (int i = 0; i < own.Length; i++) for (int j = i + 1; j < own.Length; j++)
                    candidates.Add(new[] { own[i].Id, own[j].Id });
            }
            int best = 0;
            foreach (var candidate in candidates)
                foreach (var candidateOption in match.GetAbilityOptions(seat, candidate))
                {
                    int score;
                    if (candidateOption.Command == DaifugoAbilityCommand.RuleToggle)
                    {
                        // 自分の手札に恩恵がある場合だけ局内ルールを変更する。
                        var own = match.Seats[seat].CopyHand();
                        score = candidateOption.Target == 0 && !match.SandBarrierActive && !match.EightCutEnabled && own.Any(c => c.Rank == CardRank.Eight) ? 12 :
                            candidateOption.Target == 2 && !match.SandBarrierActive && !match.TenDiscardEnabled && own.Any(c => c.Rank == CardRank.Ten) ? 9 : 0;
                    }
                    else if (candidateOption.Command == DaifugoAbilityCommand.GemClear)
                        score = ordinary.Length == 0 ? 70 : 12;
                    else if (candidateOption.Command == DaifugoAbilityCommand.GemSwap ||
                        rule.Effect == DaifugoAbilityEffect.Swap || rule.Effect == DaifugoAbilityEffect.Trick ||
                        rule.Effect == DaifugoAbilityEffect.SwapTarget || rule.Effect == DaifugoAbilityEffect.TributeGuard ||
                        rule.Effect == DaifugoAbilityEffect.Recycle)
                        score = (ordinary.Length == 0 || hand <= 6 ? 28 : 10) -
                            candidate.Sum(id => DaifugoCardEvaluator.Strength(CardData.FromId(id).Rank, match.EffectiveReversed(seat)));
                    else if (candidate.Length == 0)
                    {
                        if (rule.Effect == DaifugoAbilityEffect.Peek || rule.Effect == DaifugoAbilityEffect.PeekCards)
                            score = match.Seats[candidateOption.Target].CardCount <= 3 ? 18 : 2;
                        else score = ordinary.Length == 0 ? 35 : hand <= 5 ? 8 : 0;
                    }
                    else
                    {
                        score = 22 + 8 * candidate.Length - (candidate.Max(id =>
                            DaifugoCardEvaluator.Strength(CardData.FromId(id).Rank, match.EffectiveReversed(seat)))) +
                            (ordinary.Length == 0 ? 40 : 0);
                        if (candidate.Length == hand && rule.Effect != DaifugoAbilityEffect.TributeGuard) score += 100;
                        if (rule.Effect == DaifugoAbilityEffect.Bomb)
                            score += match.Seats[seat].CopyHand().Count(c => (int)c.Rank == candidateOption.Target && !candidate.Contains(c.Id)) * 4;
                    }
                    if (score > best) { best = score; ids = candidate; option = candidateOption; }
                }
            return best > 0;
        }

        /// <summary>4止めをするかは公開情報と自分の手札で判断する。</summary>
        public static int[] ChooseReaction(DaifugoMatch match, int seat)
        {
            var hint = match.ReactionHint(seat);
            if (hint.Length == 0) return hint;
            return match.Seats[seat].CardCount <= 7 || hint.Length == match.Seats[seat].CardCount ||
                match.ReactionLeader >= 0 && match.Seats[match.ReactionLeader].CardCount <= 4 ? hint : System.Array.Empty<int>();
        }

        /// <summary>7渡し・10捨てで弱い札を優先する。人間の候補選択にも使用。</summary>
        public static int[] ChooseExtra(DaifugoMatch match, int seat)
        {
            if (match.Phase != DaifugoPhase.Choosing || seat != match.Turn) return System.Array.Empty<int>();
            return match.Seats[seat].CopyHand().Where(c => match.CanChooseCard(seat, c.Id)).OrderBy(c => DaifugoCardEvaluator.Strength(c.Rank, match.EffectiveReversed(seat)))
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
                int value = move.Length * match.CpuGroupPreference - DaifugoCardEvaluator.Strength(group.Rank, match.EffectiveReversed(seat)) -
                    (group.UsesJoker ? match.CpuJokerPenalty : 0);
                if (value > score) { score = value; best = move; }
            }
            return best;
        }
    }
}
