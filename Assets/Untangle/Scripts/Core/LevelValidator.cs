using System.Collections.Generic;

namespace Untangle.Core
{
    public class ValidationReport
    {
        public int startCrossings;
        public int optimal = -1;            // -1 = not solvable within the search limit
        public int moveLimit;
        public List<Move> solution = new List<Move>();
        public readonly List<string> errors = new List<string>();
        public readonly List<string> warnings = new List<string>();
        public bool Ok => errors.Count == 0;
    }

    /// Checks a level the way the GDD asks: solvable, no 3 wires through one point, clearance, spare slots,
    /// and that each side mechanic is actually needed.
    public static class LevelValidator
    {
        public static ValidationReport Validate(LevelData d, int maxDepth = 8)
        {
            var rep = new ValidationReport();
            var ids = new HashSet<string>();
            foreach (var s in d.slots) if (!ids.Add("s:" + s.id)) rep.errors.Add($"Duplicate slot id {s.id}");
            foreach (var y in d.yarns)
            {
                if (!ids.Add("y:" + y.id)) rep.errors.Add($"Duplicate yarn id {y.id}");
                if (System.Array.FindIndex(d.slots, s => s.id == y.slot) < 0) rep.errors.Add($"Yarn {y.id} sits on missing slot {y.slot}");
            }
            if (rep.errors.Count > 0) return rep;

            var board = new Board(d);
            var start = board.InitialState();
            var seenSlots = new HashSet<int>();
            for (int i = 0; i < board.YarnCount; i++)
                if (!seenSlots.Add(start.yarnSlot[i])) rep.errors.Add($"Two yarns share slot {d.yarns[i].slot}");
            if (board.wires.Length != d.wires.Length) rep.errors.Add("Some wires reference unknown yarns (format: \"A-B\")");

            var ev = board.Evaluate(start);
            rep.startCrossings = ev.crossings;
            if (ev.crossings == 0) rep.errors.Add("Level starts already solved (0 crossings)");

            // layout: wires through yarns / overlapping at start
            var all = new List<int>(); for (int i = 0; i < board.YarnCount; i++) all.Add(i);
            var lay = board.CheckLayout(start, all);
            if (lay != MoveFail.None) rep.errors.Add("Start layout has " + (lay == MoveFail.WireOverlap ? "overlapping wires" : "a wire passing through a yarn"));

            // GDD guidelines
            CheckDesign(board, start, rep, "start");

            int free = board.SlotCount - board.YarnCount;
            if (free < 2) rep.warnings.Add($"Only {free} spare slot(s); GDD asks for 2-3");

            foreach (var o in board.obstacles)
                for (int s = 0; s < board.SlotCount; s++)
                    if (Vec2.Dist(o.c, board.slotPos[s]) < o.r + 24f)
                        rep.errors.Add($"Slot {d.slots[s].id} is inside or too close to a Mochi cushion (needs {o.r + 24} from centre)");

            var sol = Solver.Solve(board, start, maxDepth);
            if (sol.solved)
            {
                rep.optimal = sol.path.Count;
                rep.solution = sol.path;
                var end = start;
                foreach (var m in sol.path) end = board.TryMove(end, m.yarn, m.slot).next;
                CheckDesign(board, end, rep, "solved");
            }
            else rep.errors.Add(sol.hitLimit ? "Solver hit its node limit - level too big to verify" : $"No solution within {maxDepth} moves");
            rep.moveLimit = Progression.MoveLimit(d, System.Math.Max(rep.optimal, 0));

            if (sol.solved) CheckMechanicsNeeded(board, start, rep, maxDepth);
            return rep;
        }

        static void CheckDesign(Board board, BoardState s, ValidationReport rep, string when)
        {
            var ev = board.Evaluate(s);
            // three wires through one point / markers too close
            for (int i = 0; i < ev.crossPairs.Count; i++)
                for (int j = i + 1; j < ev.crossPairs.Count; j++)
                    if (Vec2.Dist(ev.crossPairs[i].p, ev.crossPairs[j].p) < Board.MarkerSpacing)
                    {
                        rep.warnings.Add($"[{when}] Crossing dots closer than {Board.MarkerSpacing}px");
                        i = ev.crossPairs.Count; break;
                    }
            for (int w = 0; w < board.wires.Length; w++)
            {
                if (!board.WireAlive(s, w)) continue;
                var a = board.YarnPos(s, board.wires[w].a); var b = board.YarnPos(s, board.wires[w].b);
                for (int y = 0; y < board.YarnCount; y++)
                {
                    if (!board.Alive(s, y) || y == board.wires[w].a || y == board.wires[w].b) continue;
                    float dist = Geo.DistPointSegment(board.YarnPos(s, y), a, b);
                    if (dist < Board.DesignClearance && dist >= Board.YarnRadius)
                        rep.warnings.Add($"[{when}] Wire {board.yarnId[board.wires[w].a]}-{board.yarnId[board.wires[w].b]} passes {dist:0}px from yarn {board.yarnId[y]} (guideline {Board.DesignClearance})");
                }
            }
        }

        static void CheckMechanicsNeeded(Board board, BoardState start, ValidationReport rep, int maxDepth)
        {
            // Switch: solvable while switch-locked yarns never unlock?
            for (int y = 0; y < board.YarnCount; y++)
            {
                if (board.yarnLock[y] == LockType.Switch)
                {
                    if (Solver.Solve(board, start, maxDepth, 200000, y).solved)
                        rep.warnings.Add($"Switch is optional: level solvable without unlocking {board.yarnId[y]}");
                }
                if (board.IsSleepyYarn(y))
                {
                    if (Solver.Solve(board, start, maxDepth, 200000, y).solved)
                        rep.warnings.Add($"Sleepy yarn {board.yarnId[y]} is never needed");
                }
            }
        }
    }
}
