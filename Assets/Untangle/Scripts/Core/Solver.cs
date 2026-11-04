using System.Collections.Generic;

namespace Untangle.Core
{
    public struct Move
    {
        public int yarn, slot;
        public Move(int yarn, int slot) { this.yarn = yarn; this.slot = slot; }
        public override string ToString() => $"{yarn}->{slot}";
    }

    public class SolveResult
    {
        public bool solved;
        public List<Move> path = new List<Move>();
        public int explored;
        public bool hitLimit;
    }

    /// Breadth-first search: the first solution found is the shortest.
    public static class Solver
    {
        /// Longest solution the tools look for. Hard levels need 9-10 moves; 14 leaves room.
        public const int MaxDepth = 14;

        public static SolveResult Solve(Board board, BoardState start, int maxDepth = MaxDepth, int maxNodes = 300000, int lockedYarn = -1)
        {
            var res = new SolveResult();
            if (board.Crossings(start) == 0) { res.solved = true; return res; }

            var seen = new HashSet<string> { start.Key() };
            var parents = new List<int>();
            var moves = new List<Move>();

            int idx = -1;
            var q = new Queue<(BoardState s, int node, int depth)>();
            q.Enqueue((start, -1, 0));
            while (q.Count > 0)
            {
                var (s, node, depth) = q.Dequeue();
                if (depth >= maxDepth) continue;
                for (int y = 0; y < board.YarnCount; y++)
                {
                    if (y == lockedYarn || !board.CanMove(s, y)) continue;
                    // twins: expand only from the lower index to avoid duplicate moves
                    int p = s.twin[y];
                    if (p >= 0 && p < y && board.Alive(s, p) && p != lockedYarn) continue;
                    for (int slot = 0; slot < board.SlotCount; slot++)
                    {
                        if (!board.SlotFree(s, slot)) continue;
                        var r = board.TryMove(s, y, slot);
                        if (!r.ok) continue;
                        string key = r.next.Key();
                        if (!seen.Add(key)) continue;
                        parents.Add(node); moves.Add(new Move(y, slot));
                        idx = parents.Count - 1;
                        res.explored++;
                        if (board.Crossings(r.next) == 0)
                        {
                            res.solved = true;
                            var path = new List<Move>();
                            for (int n = idx; n >= 0; n = parents[n]) path.Add(moves[n]);
                            path.Reverse();
                            res.path = path;
                            return res;
                        }
                        if (res.explored >= maxNodes) { res.hitLimit = true; return res; }
                        q.Enqueue((r.next, idx, depth + 1));
                    }
                }
            }
            return res;
        }
    }

    public static class Progression
    {
        public const int LevelCount = 50;

        public const string Normal = "normal", Difficult = "difficult", Paywall = "paywall";
        public static readonly string[] Tiers = { Normal, Difficult, Paywall };

        public static string TierOf(LevelData d) => d == null || string.IsNullOrEmpty(d.tier) ? Normal : d.tier;

        /// Spare moves on top of the optimal solution: Normal +3, Difficult +2, Paywall +1.
        public static int TierBuffer(string tier) => tier == Paywall ? 1 : tier == Difficult ? 2 : 3;

        /// Returns -1 for unlimited. Order: tutorial flag, hand-set moves, levels 1-5 unlimited, optimal + tier buffer.
        public static int MoveLimit(LevelData d, int optimal)
        {
            if (d.tutorial) return -1;
            if (d.moves > 0) return d.moves;
            if (d.id <= 5) return -1;
            return optimal + TierBuffer(TierOf(d));
        }
    }
}
