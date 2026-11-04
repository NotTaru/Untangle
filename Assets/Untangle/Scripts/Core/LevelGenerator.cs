using System;
using System.Collections.Generic;
using System.Linq;

namespace Untangle.Core
{
    public static class Mech
    {
        public const string Lock = "lock", Thin = "thin", Sleepy = "sleepy", Switch = "switch", Twins = "twins", Mochi = "mochi";
        public static readonly string[] All = { Lock, Mochi, Switch, Sleepy, Twins, Thin };
    }

    public static class StartStyle
    {
        public const string Any = "any", Quiet = "quiet", Busy = "busy";
        public static readonly string[] All = { Any, Quiet, Busy };
        // quiet = few crossings at the start but many moves; busy = many crossings
        public const int QuietMax = 3, BusyMin = 6, BusyMax = 12;
    }

    [Serializable]
    public class GenSettings
    {
        public int id = 1;
        public string tier = Progression.Normal;
        public int yarns = 6;
        public int spare = 3;
        public float wireRatio = 1.5f;      // wires ≈ ratio × yarns (hard levels 1.8-2)
        public int minOptimal = 3, maxOptimal = 6;
        public string style = StartStyle.Any;
        public string[] mechanics = new string[0];
        public int attempts = 250;
        public int keep = 8;
        public int seed;                    // 0 = random
        public int maxNodes = 150000;
        public bool gentle;                 // breather levels: short end of the range, crossings guide well
        public bool allowWbb;               // may need a move that adds crossings first (Difficult/Paywall after level 20 only)
        public float greedyTarget = 0.5f;   // wanted chance that picking any crossing-lowering move wins (1 = forgiving)

        public bool Has(string m) => mechanics != null && Array.IndexOf(mechanics, m) >= 0;
        public GenSettings Copy() { var c = (GenSettings)MemberwiseClone(); c.mechanics = (string[])(mechanics ?? new string[0]).Clone(); return c; }
    }

    public class GenCandidate
    {
        public LevelData level;
        public DifficultyReport report;
        public int warnings;
        public float fitness;
        public bool meetsTarget;
        public float minClearance;   // closest a wire comes to another yarn's centre, at the start and after every solution move
        public string Summary =>
            $"{(meetsTarget ? "✓" : "~")} opt {report.optimal} · sol {report.SolutionsText} · start {report.startCrossings}" +
            $"{(report.worseBeforeBetter ? " · WBB" : "")} · greedy {report.greedyWin:P0} · diff {report.score:0.0}{(warnings > 0 ? $" · {warnings} warn" : "")}";
    }

    /// Builds levels the way a designer would: lay out a solved board, scramble it with legal moves,
    /// solve it again, add mechanics that change the solution, and keep the candidates closest to the target.
    public static class LevelGenerator
    {
        public static readonly float[] GridX = { 40, 105, 171, 237, 302 };
        public static readonly float[] GridY = { 46, 126, 206, 286, 366 };
        static readonly string[] Colors = { "Pink", "Mint", "Lavender", "Butter" };

        /// progress(t) is called with 0..1; return false to cancel (results so far are kept).
        public static List<GenCandidate> Generate(GenSettings s, Func<float, bool> progress = null)
        {
            var rng = new Random(s.seed != 0 ? s.seed : Environment.TickCount);
            var found = new List<GenCandidate>();
            var seen = new HashSet<string>();
            for (int a = 0; a < s.attempts; a++)
            {
                if (progress != null && !progress((float)a / s.attempts)) break;
                GenCandidate c;
                try { c = TryOne(s, rng); }
                catch (Exception) { c = null; }
                if (c == null) continue;
                if (!seen.Add(LayoutKey(c.level))) continue;
                found.Add(c);
                // stop early once there are plenty of good ones
                if (found.Count(x => x.meetsTarget) >= s.keep * 2) break;
            }
            return found.OrderByDescending(c => c.meetsTarget).ThenByDescending(c => c.fitness).Take(s.keep).ToList();
        }

        static string LayoutKey(LevelData d) =>
            string.Join(";", d.yarns.Select(y => { var sl = d.slots.First(x => x.id == y.slot); return $"{sl.x},{sl.y}"; }).OrderBy(x => x)) + "|" + d.wires.Length;

        // ------------------------------------------------------------------ one attempt

        static GenCandidate TryOne(GenSettings s, Random rng)
        {
            var d = new LevelData { id = s.id, tier = s.tier, name = "" };

            // 1. grid points, minus the ones a Mochi cushion covers
            var pts = new List<Vec2>();
            foreach (var y in GridY) foreach (var x in GridX) pts.Add(new Vec2(x, y));
            var obstacles = new List<ObstacleData>();
            if (s.Has(Mech.Mochi))
            {
                var spots = new List<Vec2>();
                foreach (var y in new[] { 126f, 206f, 286f }) foreach (var x in new[] { 105f, 171f, 237f }) spots.Add(new Vec2(x, y));
                foreach (var y in new[] { 166f, 246f }) foreach (var x in new[] { 138f, 204f }) spots.Add(new Vec2(x, y));
                var c = spots[rng.Next(spots.Count)];
                obstacles.Add(new ObstacleData { type = "sleepingMochi", size = "Large", x = c.x, y = c.y });
                if (rng.NextDouble() < 0.3)
                {
                    var cells = new List<Vec2>();
                    foreach (var y in new[] { 86f, 166f, 246f, 326f }) foreach (var x in new[] { 72f, 138f, 204f, 270f }) cells.Add(new Vec2(x, y));
                    var c2 = cells[rng.Next(cells.Count)];
                    if (Vec2.Dist(c2, c) > 110) obstacles.Add(new ObstacleData { type = "sleepingMochi", size = "Small", x = c2.x, y = c2.y });
                }
                pts.RemoveAll(p => obstacles.Any(o => Vec2.Dist(p, new Vec2(o.x, o.y)) < o.Radius + 24f + 1f));
            }
            int n = s.yarns + s.spare;
            if (pts.Count < n) return null;

            // 2. slots and the solved yarn positions
            Shuffle(pts, rng);
            var slotPts = pts.Take(n).ToList();
            int lockIndex = -1;
            if (s.Has(Mech.Lock))
            {
                var centre = new Vec2(171, 206);
                var mid = pts.Where(p => Vec2.Dist(p, centre) < 90).ToList();
                if (mid.Count == 0) return null;
                var m = mid[rng.Next(mid.Count)];
                slotPts.Remove(m); slotPts.Insert(0, m);
                if (slotPts.Count > n) slotPts.RemoveAt(slotPts.Count - 1);
                lockIndex = 0;
            }
            // yarn i sits on slotPts[i] in the solved layout; the rest are spare
            var yarnPos = slotPts.Take(s.yarns).ToList();

            // 3. planar wires
            int wireTarget = Math.Max(s.yarns, (int)Math.Round(s.yarns * s.wireRatio));
            var wires = PlanarWires(yarnPos, wireTarget, obstacles, rng);
            if (wires == null || wires.Count < wireTarget - 1) return null;
            var deg = new int[s.yarns];
            foreach (var (a, b) in wires) { deg[a]++; deg[b]++; }
            if (deg.Any(x => x == 0)) return null;
            if (lockIndex >= 0 && deg[lockIndex] < 2) return null;

            // 4. level data: slots in reading order, yarn ids A, B, C…
            var order = Enumerable.Range(0, n).OrderBy(i => slotPts[i].y).ThenBy(i => slotPts[i].x).ToList();
            var slotId = new string[n];
            d.slots = new SlotData[n];
            for (int k = 0; k < n; k++) { int i = order[k]; slotId[i] = "s" + k; d.slots[k] = new SlotData { id = "s" + k, x = slotPts[i].x, y = slotPts[i].y, type = "normal" }; }
            d.yarns = new YarnData[s.yarns];
            for (int i = 0; i < s.yarns; i++) d.yarns[i] = new YarnData { id = ((char)('A' + i)).ToString(), slot = slotId[i], color = "Pink" };
            d.wires = wires.Select(w => d.yarns[w.a].id + "-" + d.yarns[w.b].id).ToArray();
            d.obstacles = obstacles.ToArray();
            if (lockIndex >= 0) d.yarns[lockIndex].@lock = "permanent";
            if (s.Has(Mech.Twins))
            {
                var pair = PickTwins(d, yarnPos, lockIndex, rng);
                if (pair.a < 0) return null;
                d.yarns[pair.a].twin = d.yarns[pair.b].id; d.yarns[pair.b].twin = d.yarns[pair.a].id;
            }
            ColorYarns(d, wires, rng);

            // the solved layout must really be solved and legal
            var solvedBoard = new Board(d);
            var solved = solvedBoard.InitialState();
            if (solvedBoard.Crossings(solved) != 0) return null;

            // 5. scramble with legal moves (reversible, so the solved layout stays reachable)
            var start = Scramble(solvedBoard, solved, s, rng);
            if (start == null) return null;
            for (int i = 0; i < s.yarns; i++) d.yarns[i].slot = d.slots.First(x => x.id == SlotIdAt(solvedBoard, d, start.yarnSlot[i])).id;

            // 6. solve, then add the mechanics that depend on the solution
            var rep = Difficulty.Analyze(d, Solver.MaxDepth, s.maxNodes, false);
            if (!rep.Solved || rep.optimal < 1) return null;
            if (rep.optimal > s.maxOptimal + 1) return null;
            // mechanics can only make a level longer, so a step-back level without them stays one: drop it early
            if (rep.worseBeforeBetter && !s.allowWbb && !s.Has(Mech.Thin) && !s.Has(Mech.Sleepy) && !s.Has(Mech.Switch)) return null;
            bool bites = true;

            if (s.Has(Mech.Lock)) bites &= MechanicBites(d, rep, x => x.yarns[lockIndex].@lock = "none", s);
            if (s.Has(Mech.Mochi)) bites &= MechanicBites(d, rep, x => x.obstacles = new ObstacleData[0], s);
            if (s.Has(Mech.Twins))
            {
                // the twin pair has to move in the solution
                var b = new Board(d); var st = b.InitialState(); bool moved = false;
                foreach (var m in rep.path) { var r = b.TryMove(st, m.yarn, m.slot); moved |= r.partner >= 0; st = r.next; }
                bites &= moved;
            }
            if (!bites) return null;
            if (s.Has(Mech.Switch)) { rep = AddSwitch(d, rep, s, rng); if (rep == null) return null; }
            if (s.Has(Mech.Thin)) { rep = AddThin(d, rep, s, rng); if (rep == null) return null; }
            if (s.Has(Mech.Sleepy)) { rep = AddSleepy(d, rep, s, rng); if (rep == null) return null; }

            // 7. score
            var val = LevelValidator.Validate(d, Solver.MaxDepth, false);
            if (!val.Ok) return null;
            rep = val.difficulty;
            d.solution = rep.path.Select(m => new MoveData { yarn = d.yarns[m.yarn].id, slot = d.slots[m.slot].id }).ToArray();
            d.meta = new MetaData
            {
                optimal = rep.optimal, startCrossings = rep.startCrossings, difficulty = rep.score,
                solutions = rep.solutions, firstMoves = rep.firstMoves, worseBeforeBetter = rep.worseBeforeBetter, greedyWin = rep.greedyWin,
            };
            var cand = new GenCandidate { level = d, report = rep, warnings = val.warnings.Count, minClearance = PathClearance(d, rep) };
            Score(cand, s);
            return cand;
        }

        static string SlotIdAt(Board b, LevelData d, int slotIndex) => d.slots[slotIndex].id;

        /// Smallest distance from a wire to a yarn it doesn't end at, over the start and every state of the solution.
        public static float PathClearance(LevelData d, DifficultyReport rep)
        {
            var b = new Board(d); var st = b.InitialState();
            float min = Clearance(b, st);
            foreach (var m in rep.path) { var r = b.TryMove(st, m.yarn, m.slot); if (!r.ok) return 0; st = r.next; min = Math.Min(min, Clearance(b, st)); }
            return min;
        }

        static float Clearance(Board b, BoardState s)
        {
            float min = float.MaxValue;
            for (int w = 0; w < b.wires.Length; w++)
            {
                if (!b.WireAlive(s, w)) continue;
                Vec2 p = b.YarnPos(s, b.wires[w].a), q = b.YarnPos(s, b.wires[w].b);
                for (int y = 0; y < b.YarnCount; y++)
                    if (b.Alive(s, y) && y != b.wires[w].a && y != b.wires[w].b) min = Math.Min(min, Geo.DistPointSegment(b.YarnPos(s, y), p, q));
            }
            return min;
        }

        // ------------------------------------------------------------------ layout helpers

        static List<(int a, int b)> PlanarWires(List<Vec2> pos, int target, List<ObstacleData> obstacles, Random rng)
        {
            var pairs = new List<(int a, int b, double w)>();
            for (int i = 0; i < pos.Count; i++)
                for (int j = i + 1; j < pos.Count; j++)
                    pairs.Add((i, j, Vec2.Dist(pos[i], pos[j]) * (0.6 + rng.NextDouble() * 0.9)));
            pairs.Sort((x, y) => x.w.CompareTo(y.w));
            var wires = new List<(int a, int b)>();
            var deg = new int[pos.Count];
            // first pass gives every yarn a wire, second pass fills up to the target
            for (int pass = 0; pass < 2 && wires.Count < target; pass++)
                foreach (var (a, b, _) in pairs)
                {
                    if (wires.Count >= target) break;
                    if (pass == 0 && deg[a] > 0 && deg[b] > 0) continue;
                    if (wires.Contains((a, b))) continue;
                    if (!WireFits(pos, wires, a, b, obstacles)) continue;
                    wires.Add((a, b)); deg[a]++; deg[b]++;
                }
            return wires;
        }

        static bool WireFits(List<Vec2> pos, List<(int a, int b)> wires, int a, int b, List<ObstacleData> obstacles)
        {
            Vec2 p = pos[a], q = pos[b];
            for (int y = 0; y < pos.Count; y++)
                if (y != a && y != b && Geo.DistPointSegment(pos[y], p, q) < Board.DesignClearance) return false;
            foreach (var (c, e) in wires)
            {
                if (Geo.CollinearOverlap(p, q, pos[c], pos[e])) return false;
                if (c == a || c == b || e == a || e == b) continue;
                if (Geo.SegmentsCross(p, q, pos[c], pos[e])) return false;
            }
            foreach (var o in obstacles)
                if (Geo.DistPointSegment(new Vec2(o.x, o.y), p, q) < o.Radius + 2f) return false;
            return true;
        }

        static (int a, int b) PickTwins(LevelData d, List<Vec2> pos, int lockIndex, Random rng)
        {
            // prefer pairs in the same column (rows are evenly spaced, so they can always move up/down together)
            var pairs = new List<(int, int)>();
            for (int i = 0; i < pos.Count; i++)
                for (int j = i + 1; j < pos.Count; j++)
                {
                    if (i == lockIndex || j == lockIndex) continue;
                    bool sameCol = Math.Abs(pos[i].x - pos[j].x) < 1f, sameRow = Math.Abs(pos[i].y - pos[j].y) < 1f;
                    if (sameCol || (sameRow && rng.NextDouble() < 0.5)) pairs.Add((i, j));
                }
            if (pairs.Count == 0) return (-1, -1);
            return pairs[rng.Next(pairs.Count)];
        }

        static void ColorYarns(LevelData d, List<(int a, int b)> wires, Random rng)
        {
            var palette = Colors.OrderBy(_ => rng.Next()).ToArray();
            var col = new int[d.yarns.Length];
            for (int i = 0; i < col.Length; i++) col[i] = -1;
            for (int i = 0; i < d.yarns.Length; i++)
            {
                if (col[i] >= 0) continue;
                var used = new HashSet<int>();
                foreach (var (a, b) in wires) { if (a == i && col[b] >= 0) used.Add(col[b]); if (b == i && col[a] >= 0) used.Add(col[a]); }
                int pick = Enumerable.Range(0, 4).Where(c => !used.Contains(c)).DefaultIfEmpty(i % 4).OrderBy(c => (c + i) % 4).First();
                col[i] = pick;
                int t = Array.FindIndex(d.yarns, y => y.id == d.yarns[i].twin);
                if (t >= 0) col[t] = pick;
            }
            for (int i = 0; i < d.yarns.Length; i++) d.yarns[i].color = palette[col[i]];
        }

        static BoardState Scramble(Board b, BoardState solved, GenSettings s, Random rng)
        {
            int steps = rng.Next(s.minOptimal + 1, s.maxOptimal * 2 + 4);
            var visited = new HashSet<string> { solved.Key() };
            var st = solved;
            BoardState pick = null;
            for (int i = 0; i < steps; i++)
            {
                var opts = Difficulty.Expand(b, st).Where(r => !visited.Contains(r.next.Key())).ToList();
                if (opts.Count == 0) break;
                var r = opts[rng.Next(opts.Count)];
                st = r.next; visited.Add(st.Key());
                if (i + 1 < s.minOptimal) continue;
                int c = b.Crossings(st);
                if (c == 0) continue;
                if (s.style == StartStyle.Quiet && c > StartStyle.QuietMax) continue;
                if (s.style == StartStyle.Busy && c < StartStyle.BusyMin) continue;
                pick = st;
            }
            return pick;
        }

        // ------------------------------------------------------------------ mechanics

        /// True when removing the mechanic makes the level shorter, solvable from 0, or gives more solutions.
        static bool MechanicBites(LevelData d, DifficultyReport with, Action<LevelData> remove, GenSettings s)
        {
            var copy = LevelValidator.Clone(d);
            remove(copy);
            var without = Difficulty.Analyze(copy, Solver.MaxDepth, s.maxNodes, false);
            if (!without.Solved) return false;
            return without.optimal < with.optimal || without.solutions > with.solutions;
        }

        static List<int> MovesPerYarn(LevelData d, DifficultyReport rep)
        {
            var count = new List<int>(new int[d.yarns.Length]);
            var b = new Board(d); var st = b.InitialState();
            foreach (var m in rep.path) { var r = b.TryMove(st, m.yarn, m.slot); count[r.yarn]++; if (r.partner >= 0) count[r.partner]++; st = r.next; }
            return count;
        }

        /// Switch as a detour: a yarn the solution needs is locked until someone visits the switch slot.
        static DifficultyReport AddSwitch(LevelData d, DifficultyReport rep, GenSettings s, Random rng)
        {
            var moves = MovesPerYarn(d, rep);
            var yarns = Enumerable.Range(0, d.yarns.Length).Where(i => moves[i] > 0 && d.yarns[i].@lock == "none" && d.yarns[i].twin == "" && d.yarns[i].sleepy == 0).OrderBy(_ => rng.Next()).Take(4).ToList();
            var occupied = new HashSet<string>(d.yarns.Select(y => y.slot));
            var empties = d.slots.Where(x => !occupied.Contains(x.id) && x.type == "normal").Select(x => x.id).OrderBy(_ => rng.Next()).Take(4).ToList();
            LevelData best = null; DifficultyReport bestRep = null; float bestFit = float.MinValue;
            var board0 = new Board(d); var start0 = board0.InitialState();
            foreach (int y in yarns)
            {
                // the locked yarn has to be needed, or the switch is optional
                if (Solver.Solve(board0, start0, rep.optimal + 3, s.maxNodes, y).solved) continue;
                foreach (var sid in empties)
                {
                    var c = LevelValidator.Clone(d);
                    c.yarns[y].@lock = "switch";
                    var slot = c.slots.First(x => x.id == sid); slot.type = "switch"; slot.unlocks = new[] { c.yarns[y].id };
                    var r = Difficulty.Analyze(c, Solver.MaxDepth, s.maxNodes, false);
                    if (!r.Solved) continue;
                    var b = new Board(c); var st = b.InitialState();
                    if (Solver.Solve(b, st, r.optimal + 3, s.maxNodes, y).solved) continue;   // still needed within the move limit
                    // detour bonus: nobody ends on the switch
                    foreach (var m in r.path) st = b.TryMove(st, m.yarn, m.slot).next;
                    bool detour = b.YarnAtSlot(st, b.SlotIndex(sid)) < 0;
                    float f = MechFit(r, s) + (detour ? 1f : 0f);
                    if (f > bestFit) { bestFit = f; best = c; bestRep = r; }
                }
            }
            if (best == null) return null;
            Copy(best, d);
            return bestRep;
        }

        /// Thin slot as a one-way door: a yarn may leave it only once, so the order of moves matters.
        static DifficultyReport AddThin(LevelData d, DifficultyReport rep, GenSettings s, Random rng)
        {
            var moves = MovesPerYarn(d, rep);
            var occupied = d.yarns.Where((y, i) => moves[i] > 0 && y.@lock == "none").Select(y => y.slot);
            var empties = d.slots.Select(x => x.id).Where(id => d.yarns.All(y => y.slot != id));
            var cands = occupied.OrderBy(_ => rng.Next()).Take(3).Concat(empties.OrderBy(_ => rng.Next()).Take(2))
                .Where(id => d.slots.First(x => x.id == id).type == "normal").ToList();
            LevelData best = null; DifficultyReport bestRep = null; float bestFit = float.MinValue;
            foreach (var sid in cands)
            {
                var c = LevelValidator.Clone(d);
                c.slots.First(x => x.id == sid).type = "thin";
                var r = Difficulty.Analyze(c, Solver.MaxDepth, s.maxNodes, false);
                if (!r.Solved) continue;
                if (!(rep.optimal < r.optimal || rep.solutions > r.solutions)) continue;   // must bite
                float f = MechFit(r, s);
                if (f > bestFit) { bestFit = f; best = c; bestRep = r; }
            }
            if (best == null) return null;
            Copy(best, d);
            return bestRep;
        }

        /// Sleepy yarn as a budget: the yarn that moves most may move exactly that many times.
        static DifficultyReport AddSleepy(LevelData d, DifficultyReport rep, GenSettings s, Random rng)
        {
            var moves = MovesPerYarn(d, rep);
            var cands = Enumerable.Range(0, d.yarns.Length)
                .Where(i => moves[i] > 0 && moves[i] <= 3 && d.yarns[i].@lock == "none" && d.yarns[i].twin == "")
                .OrderByDescending(i => moves[i]).ThenBy(_ => rng.Next()).Take(3).ToList();
            var board0 = new Board(d); var start0 = board0.InitialState();
            foreach (int y in cands)
            {
                if (Solver.Solve(board0, start0, rep.optimal + 3, s.maxNodes, y).solved) continue;   // yarn must be needed within the move limit
                var c = LevelValidator.Clone(d);
                c.yarns[y].sleepy = moves[y];
                var r = Difficulty.Analyze(c, Solver.MaxDepth, s.maxNodes, false);
                if (!r.Solved) continue;
                if (!(rep.optimal < r.optimal || rep.solutions > r.solutions)) continue;   // must bite
                var bc = new Board(c);
                if (Solver.Solve(bc, bc.InitialState(), r.optimal + 3, s.maxNodes, y).solved) continue;
                Copy(c, d);
                return r;
            }
            return null;
        }

        static float MechFit(DifficultyReport r, GenSettings s)
        {
            float f = -Math.Abs(r.optimal - s.maxOptimal);
            if (r.optimal > s.maxOptimal) f -= 2f * (r.optimal - s.maxOptimal);
            if (s.tier == Progression.Paywall) f += r.solutions == 1 ? 3f : 0f;
            else f += r.solutions <= 3 ? 0.5f : 0f;
            return f;
        }

        static void Copy(LevelData from, LevelData to)
        {
            to.slots = from.slots; to.yarns = from.yarns; to.obstacles = from.obstacles; to.wires = from.wires;
        }

        // ------------------------------------------------------------------ scoring

        static void Score(GenCandidate c, GenSettings s)
        {
            var r = c.report;
            bool inRange = r.optimal >= s.minOptimal && r.optimal <= s.maxOptimal;
            bool styleOk = s.style == StartStyle.Any || (s.style == StartStyle.Quiet ? r.startCrossings <= StartStyle.QuietMax : r.startCrossings >= StartStyle.BusyMin);
            bool tierOk = s.tier == Progression.Paywall ? r.solutions == 1 : s.tier == Progression.Difficult ? r.solutions <= 12 : true;
            // Nov 4: crossings are the only progress signal, so outside the hard levels after 20 every level must be
            // solvable by only ever lowering the count, and a fair share of "better" moves must actually lead home
            bool honest = s.allowWbb || !r.worseBeforeBetter;
            // hard levels up to 20 still let a careful greedy player through now and then
            bool readable = r.greedyWin < 0 || r.greedyWin >= (s.gentle ? 0.5f : s.tier == Progression.Normal ? 0.2f : s.id <= 20 ? 0.1f : 0f);
            // a wall of red for a short level reads as noise: each move should clear a handful at most
            bool calm = r.startCrossings <= 2 * r.optimal + (s.tier != Progression.Normal ? 2 : 3);
            // a single legal first move is "place whatever you can": give the player at least three to choose from
            bool choice = r.firstMoves >= 3;
            // along the solution no wire may graze a yarn ball (legal from 22px, but it looks like touching below 24)
            bool clear = c.minClearance >= Board.DesignClearance;
            c.meetsTarget = inRange && styleOk && tierOk && honest && readable && calm && choice && clear;

            float f = 0;
            // gentle levels aim for the short end of the range, the rest for the long end
            float fromTarget = s.gentle ? r.optimal - s.minOptimal : s.maxOptimal - r.optimal;
            f -= inRange ? fromTarget * 0.6f : 3f + Math.Abs(r.optimal - Clamp(r.optimal, s.minOptimal, s.maxOptimal)) * 2f;
            if (s.gentle) f -= 0.3f * r.score;
            bool hard = s.tier != Progression.Normal;
            if (r.worseBeforeBetter) f += s.allowWbb ? 2f : -8f;
            f += r.solutions == 1 ? (hard ? 2f : 0.3f) : r.solutions <= 3 ? (hard ? 1f : 0.6f) : r.solutions <= 10 ? 0.4f : 0f;
            if (r.greedyWin >= 0) f -= 4f * Math.Abs(r.greedyWin - s.greedyTarget);
            if (!readable) f -= 4f;
            if (r.movableYarns > 0) f += (s.tier == Progression.Paywall ? 2f : 0.8f) * r.yarnsMoved / r.movableYarns;
            if (s.style == StartStyle.Quiet) f += 0.25f * (r.optimal - r.startCrossings);
            if (s.style == StartStyle.Busy) f += 0.15f * Math.Min(r.startCrossings, StartStyle.BusyMax) - 0.4f * Math.Max(0, r.startCrossings - StartStyle.BusyMax);
            // many crossings for few moves reads as noise; a count close to the solution length reads as a countdown
            if (!calm) f -= 3f;
            if (!choice) f -= 3f;
            if (!clear) f -= 2f;
            if (!s.allowWbb && r.startCrossings > 2 * r.optimal + 2) f -= 0.3f * (r.startCrossings - 2 * r.optimal - 2);
            f -= 1f * c.warnings;
            if (r.firstMovesBetter == 0) f -= 3f;   // no first move looks right: the player can only guess
            if (r.firstMoves > 0 && r.firstMovesBetter == r.firstMoves) f -= 0.5f;   // every first move "looks" right: dull
            c.fitness = f;
        }

        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;

        static void Shuffle<T>(IList<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (list[i], list[j]) = (list[j], list[i]); }
        }
    }
}
