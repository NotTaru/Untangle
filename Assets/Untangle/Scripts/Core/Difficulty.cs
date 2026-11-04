using System;
using System.Collections.Generic;

namespace Untangle.Core
{
    /// The numbers used to tune a level: how long, how many ways, how much it misleads.
    public class DifficultyReport
    {
        public int startCrossings;
        public int optimal = -1;            // -1 = not solvable within the depth / node limits
        public int solutions;               // distinct optimal solutions (different board sequences; capped)
        public bool solutionsCapped;
        public int firstMoves;              // legal first moves
        public int firstMovesBetter;        // ... of which lower the crossing count
        public bool worseBeforeBetter;      // no solution that only ever lowers the crossing count
        public float greedyWin = -1;        // 0-1: chance to win by always picking a random move that lowers the crossing count (-1 = not computed)
        public bool greedyCapped;           // greedyWin is an estimate (too many states)
        public int moveLimit = -1;          // limit greedyWin was computed with (-1 = none)
        public int yarnsMoved, movableYarns;// yarns the optimal solution touches / yarns that aren't permanently locked
        public int spareSlots;
        public int explored;
        public bool hitLimit;
        public float score;                 // 1-10, see Difficulty.Score
        public string fits = Progression.Normal;
        public List<Move> path = new List<Move>();

        public bool Solved => optimal >= 0;
        public string SolutionsText => solutionsCapped ? Difficulty.SolutionCap + "+" : solutions.ToString();
    }

    public static class Difficulty
    {
        public const int SolutionCap = 9999;

        /// Full breadth-first sweep up to the optimal depth, counting every distinct shortest solution.
        public static DifficultyReport Analyze(Board board, BoardState start, int maxDepth = Solver.MaxDepth, int maxNodes = 400000, LevelData data = null, bool withGreedy = true)
        {
            var rep = new DifficultyReport();
            rep.startCrossings = board.Crossings(start);
            rep.spareSlots = board.SlotCount - board.YarnCount;
            for (int y = 0; y < board.YarnCount; y++) if (board.yarnLock[y] != LockType.Permanent) rep.movableYarns++;

            // first moves
            var firstKeys = new HashSet<string>();
            foreach (var r in Expand(board, start))
                if (firstKeys.Add(r.next.Key()))
                {
                    rep.firstMoves++;
                    if (board.Crossings(r.next) < rep.startCrossings) rep.firstMovesBetter++;
                }

            if (rep.startCrossings == 0) { rep.optimal = 0; rep.solutions = 1; Finish(rep); return rep; }

            // layered BFS with path counts
            var seen = new HashSet<string> { start.Key() };
            var layer = new List<Node> { new Node { state = start, ways = 1, parent = null } };
            for (int depth = 0; depth < maxDepth && layer.Count > 0; depth++)
            {
                var next = new Dictionary<string, Node>();
                var order = new List<Node>();
                foreach (var n in layer)
                {
                    var local = new HashSet<string>();
                    foreach (var r in Expand(board, n.state))
                    {
                        string key = r.next.Key();
                        if (!local.Add(key)) continue;                 // twins: two drags, same result
                        if (next.TryGetValue(key, out var existing)) { existing.ways = Math.Min(existing.ways + n.ways, long.MaxValue / 4); continue; }
                        if (seen.Contains(key)) continue;
                        var child = new Node { state = r.next, ways = n.ways, parent = n, move = new Move(r.yarn, r.slot) };
                        next[key] = child; order.Add(child);
                        rep.explored++;
                        if (rep.explored >= maxNodes) { rep.hitLimit = true; break; }
                    }
                    if (rep.hitLimit) break;
                }
                foreach (var k in next.Keys) seen.Add(k);

                long total = 0; Node first = null;
                foreach (var c in order)
                    if (board.Crossings(c.state) == 0) { total += c.ways; if (first == null) first = c; }
                if (first != null)
                {
                    rep.optimal = depth + 1;
                    rep.solutionsCapped = total > SolutionCap;
                    rep.solutions = (int)Math.Min(total, SolutionCap);
                    for (var n = first; n.parent != null; n = n.parent) rep.path.Add(n.move);
                    rep.path.Reverse();
                    break;
                }
                if (rep.hitLimit) break;
                // solved states are goals, never expanded; the rest form the next layer
                layer = order;
            }

            if (rep.Solved)
            {
                var moved = new HashSet<int>();
                var s = start;
                foreach (var m in rep.path)
                {
                    var r = board.TryMove(s, m.yarn, m.slot);
                    moved.Add(r.yarn); if (r.partner >= 0) moved.Add(r.partner);
                    s = r.next;
                }
                rep.yarnsMoved = moved.Count;
                rep.worseBeforeBetter = !MonotoneSolvable(board, start, rep.startCrossings, new HashSet<string>());
                if (withGreedy)
                {
                    rep.moveLimit = data != null ? Progression.MoveLimit(data, rep.optimal) : -1;
                    rep.greedyWin = GreedyWin(board, start, rep.moveLimit, out rep.greedyCapped);
                }
            }
            Finish(rep);
            return rep;
        }

        public static DifficultyReport Analyze(LevelData d, int maxDepth = Solver.MaxDepth, int maxNodes = 400000, bool withGreedy = true)
        {
            var b = new Board(d);
            return Analyze(b, b.InitialState(), maxDepth, maxNodes, d, withGreedy);
        }

        /// How well the crossing count guides a player: the chance of winning (within the move limit) for someone who,
        /// every turn, picks one of the moves that lower the crossing count at random. 1 = any "better" move works;
        /// 0 = lowering the count never gets you there (the level needs a step back, or every greedy line is a trap).
        public static float GreedyWin(Board board, BoardState start, int moveLimit, out bool capped, int maxStates = 60000)
        {
            var memo = new Dictionary<string, float>();
            bool cap = false;
            float P(BoardState s, int c, int rem)
            {
                if (c == 0) return 1f;
                if (rem == 0) return 0f;
                // each move lowers the count by at least 1, so the budget only matters while it is below the count
                int budget = rem < 0 || rem >= c ? -1 : rem;
                string key = s.Key() + "#" + budget;
                if (memo.TryGetValue(key, out float v)) return v;
                if (memo.Count >= maxStates) { cap = true; return 0.5f; }
                memo[key] = 0f;   // guards against cycles (impossible here, the count strictly drops)
                var local = new HashSet<string>();
                float sum = 0; int n = 0;
                foreach (var r in Expand(board, s))
                {
                    if (!local.Add(r.next.Key())) continue;
                    int nc = board.Crossings(r.next);
                    if (nc >= c) continue;
                    sum += P(r.next, nc, rem < 0 ? -1 : rem - 1); n++;
                }
                v = n == 0 ? 0f : sum / n;
                memo[key] = v;
                return v;
            }
            float result = P(start, board.Crossings(start), moveLimit);
            capped = cap;
            return (float)Math.Round(result, 3);
        }

        class Node { public BoardState state; public long ways; public Node parent; public Move move; }

        /// Every legal move from s (twins expanded from both sides; callers de-duplicate by key).
        public static IEnumerable<MoveResult> Expand(Board board, BoardState s)
        {
            for (int y = 0; y < board.YarnCount; y++)
            {
                if (!board.CanMove(s, y)) continue;
                for (int slot = 0; slot < board.SlotCount; slot++)
                {
                    if (!board.SlotFree(s, slot)) continue;
                    var r = board.TryMove(s, y, slot);
                    if (r.ok) yield return r;
                }
            }
        }

        /// Can the level be solved using only moves that lower the crossing count? (Greedy players can win.)
        static bool MonotoneSolvable(Board board, BoardState s, int crossings, HashSet<string> dead)
        {
            if (crossings == 0) return true;
            foreach (var r in Expand(board, s))
            {
                int c = board.Crossings(r.next);
                if (c >= crossings) continue;
                string key = r.next.Key();
                if (dead.Contains(key)) continue;
                if (MonotoneSolvable(board, r.next, c, dead)) return true;
                dead.Add(key);
            }
            return false;
        }

        /// 1-10. Mostly length; uniqueness, a needed step back, few spare slots and a misleading crossing count add on top.
        public static float Score(DifficultyReport r)
        {
            if (!r.Solved) return 0;
            float raw = r.optimal * 0.8f;
            if (r.worseBeforeBetter) raw += 1.5f;
            raw += r.solutions == 1 ? 1.5f : r.solutions <= 3 ? 1f : r.solutions <= 10 ? 0.5f : 0f;
            raw += r.spareSlots <= 1 ? 1f : r.spareSlots == 2 ? 0.5f : 0f;
            if (r.greedyWin >= 0) raw += (1f - r.greedyWin) * 1.5f;   // crossings mislead: harder to plan
            return (float)Math.Round(Math.Max(1f, Math.Min(10f, raw)), 1);
        }

        /// Which tier the numbers fit: Paywall = one solution and long; Difficult = long with few spare slots.
        public static string Fits(DifficultyReport r)
        {
            if (!r.Solved) return Progression.Normal;
            if (r.solutions == 1 && r.optimal >= 6 && r.spareSlots <= 2) return Progression.Paywall;
            if (r.optimal >= 5 && r.spareSlots <= 2 && r.solutions <= 12) return Progression.Difficult;
            return Progression.Normal;
        }

        static void Finish(DifficultyReport r) { r.score = Score(r); r.fits = Fits(r); }

        /// Tier rules as validator warnings.
        public static void CheckTier(LevelData d, DifficultyReport r, List<string> warnings)
        {
            if (!r.Solved) return;
            string tier = Progression.TierOf(d);
            if (tier == Progression.Paywall)
            {
                if (r.solutions != 1) warnings.Add($"Paywall tier needs exactly 1 optimal solution (has {r.SolutionsText})");
                if (r.spareSlots > 2) warnings.Add($"Paywall tier expects 2 spare slots (has {r.spareSlots})");
                if (r.optimal < 6) warnings.Add($"Paywall tier is short: optimal {r.optimal} (aim for 6-7)");
                if (r.optimal > 7) warnings.Add($"Paywall tier is long: optimal {r.optimal} (aim for 6-7)");
            }
            else if (tier == Progression.Difficult)
            {
                if (r.spareSlots > 2) warnings.Add($"Difficult tier expects 2 spare slots (has {r.spareSlots})");
                if (r.optimal < 5) warnings.Add($"Difficult tier is short: optimal {r.optimal} (aim for 5-6)");
                if (r.optimal > 6) warnings.Add($"Difficult tier is long: optimal {r.optimal} (aim for 5-6)");
            }
            else if (r.optimal > 5) warnings.Add($"Normal tier is long: optimal {r.optimal} (Normal levels stay at 5 or fewer)");
            // Nov 4: the crossing count is the player's only progress signal, so it has to be honest
            if (r.worseBeforeBetter && (tier == Progression.Normal || d.id <= 20))
                warnings.Add("Needs a move that adds crossings first: the count won't guide the player (only Difficult/Paywall after level 20)");
            if (r.greedyWin >= 0 && r.greedyWin < 0.15f && tier == Progression.Normal && !r.worseBeforeBetter)
                warnings.Add($"Most crossing-lowering moves are traps (greedy win {r.greedyWin:P0})");
        }
    }
}
