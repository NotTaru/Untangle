using System;
using System.Collections.Generic;
using System.Text;

namespace Untangle.Core
{
    public enum SlotType { Normal, Switch, Thin }
    public enum LockType { None, Permanent, Switch }

    /// Everything that changes during play. Cheap to clone (used by Undo and the solver).
    public class BoardState
    {
        public int[] yarnSlot;      // slot index per yarn, -1 = erased
        public bool[] slotBroken;   // thin slots that tore
        public bool[] switchOn;     // per slot
        public bool[] unlocked;     // per yarn (switch-locked yarns)
        public int[] sleepyLeft;    // per yarn, -1 = not sleepy
        public int[] twin;          // current partner index, -1 = none

        public BoardState Clone() => new BoardState
        {
            yarnSlot = (int[])yarnSlot.Clone(),
            slotBroken = (bool[])slotBroken.Clone(),
            switchOn = (bool[])switchOn.Clone(),
            unlocked = (bool[])unlocked.Clone(),
            sleepyLeft = (int[])sleepyLeft.Clone(),
            twin = (int[])twin.Clone(),
        };

        public string Key()
        {
            var sb = new StringBuilder(64);
            foreach (var s in yarnSlot) sb.Append(s).Append(',');
            sb.Append('|');
            for (int i = 0; i < slotBroken.Length; i++) sb.Append(slotBroken[i] ? '1' : '0').Append(switchOn[i] ? '1' : '0');
            sb.Append('|');
            for (int i = 0; i < unlocked.Length; i++) sb.Append(unlocked[i] ? '1' : '0').Append(sleepyLeft[i]).Append(',');
            return sb.ToString();
        }
    }

    public struct Wire { public int a, b; public Wire(int a, int b) { this.a = a; this.b = b; } }
    public struct Obstacle { public Vec2 c; public float r; public bool small; }

    public class Evaluation
    {
        public int crossings;                       // what the HUD shows (crossings + blocked)
        public readonly List<(int w1, int w2, Vec2 p)> crossPairs = new List<(int, int, Vec2)>();
        public readonly List<(int wire, int obstacle)> blocked = new List<(int, int)>();
        public bool[] wireRed;
        public bool[] yarnTangled;
        public bool[] obstacleDisturbed;
    }

    public enum MoveFail { None, NotMovable, SlotTaken, SlotBroken, SameSlot, PartnerBlocked, WireOverlap, WireThroughYarn }

    public class MoveResult
    {
        public bool ok;
        public MoveFail fail;
        public BoardState next;
        public int yarn, slot;
        public int partner = -1, partnerSlot = -1;
        public readonly List<int> brokenSlots = new List<int>();
        public readonly List<int> unlockedYarns = new List<int>();
        public int pressedSwitch = -1;
        public readonly List<int> fellAsleep = new List<int>();
        // why a move was refused, so the board can point at it
        public int blockWire = -1;      // WireThroughYarn / WireOverlap: the wire that breaks the rule
        public int blockYarn = -1;      // WireThroughYarn: the yarn ball it would cut through
        public int blockWire2 = -1;     // WireOverlap: the wire it would lie on

        /// WireThroughYarn where the ball being moved would land on a wire (rather than its wire crossing another ball).
        public bool BallOnWire => fail == MoveFail.WireThroughYarn && (blockYarn == yarn || (blockYarn >= 0 && blockYarn == partner));

        /// One short sentence for the player.
        public string Reason()
        {
            switch (fail)
            {
                case MoveFail.WireThroughYarn: return BallOnWire ? "A yarn ball can't sit on a wire" : "A wire can't pass through a yarn ball";
                case MoveFail.WireOverlap: return "Two wires can't lie on top of each other";
                case MoveFail.PartnerBlocked: return "Its twin has no free spot to copy the move";
                case MoveFail.SlotTaken: return "That spot is taken";
                case MoveFail.SlotBroken: return "That lace slot is torn";
                case MoveFail.NotMovable: return "This yarn can't move";
                default: return null;
            }
        }
    }

    /// Static description of a level plus the rules. Pure C# so it can be unit-tested and used by the editor tool.
    public class Board
    {
        // Nov 4: yarn balls are drawn 40px (r 20) and wires 5px wide, so a wire closer than 22px to a yarn's centre
        // visibly touches the ball. The rule now matches what the player sees (was 24 with 48px balls).
        public const float YarnVisualRadius = 20f;
        public const float YarnRadius = 22f;        // pass-through rule: a wire may not touch another yarn ball
        public const float DesignClearance = 24f;   // level-design guideline: leave a visible gap of 1.5px+ (editor warning only)
        public const float MarkerSpacing = 34f;     // GDD: crossing dots at least 34px apart (editor warning only)
        public const float BoardW = 342f, BoardH = 412f;

        public readonly LevelData data;
        public readonly Vec2[] slotPos;
        public readonly SlotType[] slotType;
        public readonly List<int>[] switchUnlocks;
        public readonly string[] yarnId;
        public readonly string[] yarnColor;
        public readonly LockType[] yarnLock;
        public readonly Wire[] wires;
        public readonly Obstacle[] obstacles;
        readonly Dictionary<string, int> slotIndex = new Dictionary<string, int>();
        readonly Dictionary<string, int> yarnIndex = new Dictionary<string, int>();

        public int SlotCount => slotPos.Length;
        public int YarnCount => yarnId.Length;

        public Board(LevelData d)
        {
            data = d;
            int n = d.slots.Length;
            slotPos = new Vec2[n]; slotType = new SlotType[n]; switchUnlocks = new List<int>[n];
            for (int i = 0; i < n; i++)
            {
                var s = d.slots[i];
                slotPos[i] = new Vec2(s.x, s.y);
                slotType[i] = s.type == "switch" ? SlotType.Switch : s.type == "thin" ? SlotType.Thin : SlotType.Normal;
                slotIndex[s.id] = i;
                switchUnlocks[i] = new List<int>();
            }
            int m = d.yarns.Length;
            yarnId = new string[m]; yarnColor = new string[m]; yarnLock = new LockType[m];
            for (int i = 0; i < m; i++)
            {
                var y = d.yarns[i];
                yarnId[i] = y.id; yarnColor[i] = string.IsNullOrEmpty(y.color) ? "Pink" : y.color;
                yarnLock[i] = y.@lock == "permanent" ? LockType.Permanent : y.@lock == "switch" ? LockType.Switch : LockType.None;
                yarnIndex[y.id] = i;
            }
            for (int i = 0; i < n; i++)
                if (d.slots[i].unlocks != null)
                    foreach (var id in d.slots[i].unlocks)
                        if (yarnIndex.TryGetValue(id, out int yi)) switchUnlocks[i].Add(yi);

            var wl = new List<Wire>();
            foreach (var w in d.wires)
            {
                var parts = w.Split('-');
                if (parts.Length != 2) continue;
                if (yarnIndex.TryGetValue(parts[0].Trim(), out int a) && yarnIndex.TryGetValue(parts[1].Trim(), out int b) && a != b)
                    wl.Add(new Wire(a, b));
            }
            wires = wl.ToArray();
            obstacles = new Obstacle[d.obstacles.Length];
            for (int i = 0; i < obstacles.Length; i++)
                obstacles[i] = new Obstacle { c = new Vec2(d.obstacles[i].x, d.obstacles[i].y), r = d.obstacles[i].Radius, small = d.obstacles[i].size == "Small" };
        }

        public int SlotIndex(string id) => id != null && slotIndex.TryGetValue(id, out int i) ? i : -1;
        public int YarnIndex(string id) => id != null && yarnIndex.TryGetValue(id, out int i) ? i : -1;
        public bool IsSleepyYarn(int y) => data.yarns[y].sleepy > 0;

        public BoardState InitialState()
        {
            int n = SlotCount, m = YarnCount;
            var s = new BoardState
            {
                yarnSlot = new int[m], slotBroken = new bool[n], switchOn = new bool[n],
                unlocked = new bool[m], sleepyLeft = new int[m], twin = new int[m],
            };
            for (int i = 0; i < m; i++)
            {
                s.yarnSlot[i] = SlotIndex(data.yarns[i].slot);
                s.sleepyLeft[i] = data.yarns[i].sleepy > 0 ? data.yarns[i].sleepy : -1;
                s.twin[i] = YarnIndex(data.yarns[i].twin);
                s.unlocked[i] = yarnLock[i] != LockType.Switch;
            }
            return s;
        }

        public Vec2 YarnPos(BoardState s, int y) => s.yarnSlot[y] >= 0 ? slotPos[s.yarnSlot[y]] : new Vec2(-999, -999);
        public bool Alive(BoardState s, int y) => s.yarnSlot[y] >= 0;
        public bool WireAlive(BoardState s, int w) => Alive(s, wires[w].a) && Alive(s, wires[w].b);

        public int YarnAtSlot(BoardState s, int slot)
        {
            for (int i = 0; i < s.yarnSlot.Length; i++) if (s.yarnSlot[i] == slot) return i;
            return -1;
        }

        public bool IsLocked(BoardState s, int y) => yarnLock[y] == LockType.Permanent || (yarnLock[y] == LockType.Switch && !s.unlocked[y]);
        public bool IsAsleep(BoardState s, int y) => s.sleepyLeft[y] == 0;

        public bool CanMove(BoardState s, int y)
        {
            if (y < 0 || !Alive(s, y) || IsLocked(s, y) || IsAsleep(s, y)) return false;
            int p = s.twin[y];
            if (p >= 0 && Alive(s, p) && (IsLocked(s, p) || IsAsleep(s, p))) return false;
            return true;
        }

        public bool CanErase(BoardState s, int y) => y >= 0 && Alive(s, y) && !IsLocked(s, y);

        public bool SlotFree(BoardState s, int slot) => slot >= 0 && !s.slotBroken[slot] && YarnAtSlot(s, slot) < 0;

        /// Slot whose centre is at pos (within 1 unit), or -1.
        public int SlotAt(Vec2 pos)
        {
            for (int i = 0; i < slotPos.Length; i++) if (Vec2.Dist(slotPos[i], pos) < 1f) return i;
            return -1;
        }

        public Evaluation Evaluate(BoardState s)
        {
            var e = new Evaluation
            {
                wireRed = new bool[wires.Length],
                yarnTangled = new bool[YarnCount],
                obstacleDisturbed = new bool[obstacles.Length],
            };
            for (int i = 0; i < wires.Length; i++)
            {
                if (!WireAlive(s, i)) continue;
                Vec2 a = YarnPos(s, wires[i].a), b = YarnPos(s, wires[i].b);
                for (int j = i + 1; j < wires.Length; j++)
                {
                    if (!WireAlive(s, j)) continue;
                    var wj = wires[j];
                    if (wj.a == wires[i].a || wj.a == wires[i].b || wj.b == wires[i].a || wj.b == wires[i].b) continue;
                    Vec2 c = YarnPos(s, wj.a), d = YarnPos(s, wj.b);
                    if (Geo.SegmentsCross(a, b, c, d))
                    {
                        Geo.TryIntersection(a, b, c, d, out var p);
                        e.crossPairs.Add((i, j, p));
                        e.wireRed[i] = e.wireRed[j] = true;
                    }
                }
                for (int o = 0; o < obstacles.Length; o++)
                {
                    if (Geo.DistPointSegment(obstacles[o].c, a, b) < obstacles[o].r)
                    {
                        e.blocked.Add((i, o));
                        e.wireRed[i] = true;
                        e.obstacleDisturbed[o] = true;
                    }
                }
            }
            e.crossings = e.crossPairs.Count + e.blocked.Count;
            for (int i = 0; i < wires.Length; i++)
                if (e.wireRed[i]) { e.yarnTangled[wires[i].a] = true; e.yarnTangled[wires[i].b] = true; }
            return e;
        }

        public int Crossings(BoardState s) => Evaluate(s).crossings;

        /// Checks the "no overlapping wires / no wire through a yarn" rule for wires touching the moved yarns.
        public MoveFail CheckLayout(BoardState s, IList<int> moved) => CheckLayout(s, moved, out _, out _, out _);

        /// Same check, and reports the offending wire plus the yarn it cuts through (or the wire it overlaps).
        public MoveFail CheckLayout(BoardState s, IList<int> moved, out int badWire, out int badYarn, out int badWire2)
        {
            badWire = badYarn = badWire2 = -1;
            for (int w = 0; w < wires.Length; w++)
            {
                if (!WireAlive(s, w)) continue;
                var wi = wires[w];
                bool touches = Contains(moved, wi.a) || Contains(moved, wi.b);
                Vec2 a = YarnPos(s, wi.a), b = YarnPos(s, wi.b);
                if (touches)
                {
                    for (int v = 0; v < wires.Length; v++)
                    {
                        if (v == w || !WireAlive(s, v)) continue;
                        if (Geo.CollinearOverlap(a, b, YarnPos(s, wires[v].a), YarnPos(s, wires[v].b))) { badWire = w; badWire2 = v; return MoveFail.WireOverlap; }
                    }
                }
                for (int y = 0; y < YarnCount; y++)
                {
                    if (!Alive(s, y) || y == wi.a || y == wi.b) continue;
                    if (!touches && !Contains(moved, y)) continue;
                    if (Geo.DistPointSegment(YarnPos(s, y), a, b) < YarnRadius) { badWire = w; badYarn = y; return MoveFail.WireThroughYarn; }
                }
            }
            return MoveFail.None;
        }

        static bool Contains(IList<int> list, int v) { for (int i = 0; i < list.Count; i++) if (list[i] == v) return true; return false; }

        public MoveResult TryMove(BoardState s, int y, int slot)
        {
            var r = new MoveResult { yarn = y, slot = slot };
            if (!CanMove(s, y)) { r.fail = MoveFail.NotMovable; return r; }
            int from = s.yarnSlot[y];
            if (slot == from) { r.fail = MoveFail.SameSlot; return r; }
            if (slot < 0 || s.slotBroken[slot]) { r.fail = MoveFail.SlotBroken; return r; }
            if (YarnAtSlot(s, slot) >= 0) { r.fail = MoveFail.SlotTaken; return r; }

            var moved = new List<int> { y };
            var next = s.Clone();
            next.yarnSlot[y] = slot;

            int p = s.twin[y];
            if (p >= 0 && Alive(s, p))
            {
                Vec2 delta = slotPos[slot] - slotPos[from];
                int ps = SlotAt(YarnPos(s, p) + delta);
                int occupant = ps >= 0 ? YarnAtSlot(s, ps) : -1;
                if (ps < 0 || ps == slot || s.slotBroken[ps] || (occupant >= 0 && occupant != y))
                { r.fail = MoveFail.PartnerBlocked; r.partner = p; r.partnerSlot = ps; return r; }
                next.yarnSlot[p] = ps;
                moved.Add(p);
                r.partner = p; r.partnerSlot = ps;
            }

            var layout = CheckLayout(next, moved, out r.blockWire, out r.blockYarn, out r.blockWire2);
            if (layout != MoveFail.None) { r.fail = layout; r.next = next; return r; }

            foreach (int m in moved)
            {
                int old = s.yarnSlot[m];
                if (slotType[old] == SlotType.Thin && YarnAtSlot(next, old) < 0) { next.slotBroken[old] = true; r.brokenSlots.Add(old); }
                int ns = next.yarnSlot[m];
                if (slotType[ns] == SlotType.Switch && !next.switchOn[ns])
                {
                    next.switchOn[ns] = true; r.pressedSwitch = ns;
                    foreach (int u in switchUnlocks[ns]) if (!next.unlocked[u]) { next.unlocked[u] = true; r.unlockedYarns.Add(u); }
                }
                if (next.sleepyLeft[m] > 0)
                {
                    next.sleepyLeft[m]--;
                    if (next.sleepyLeft[m] == 0) r.fellAsleep.Add(m);
                }
            }
            r.ok = true; r.next = next;
            return r;
        }

        /// Eraser: removes the yarn and its wires. Returns null when not allowed.
        public BoardState Erase(BoardState s, int y, List<int> brokenSlots = null)
        {
            if (!CanErase(s, y)) return null;
            var next = s.Clone();
            int slot = next.yarnSlot[y];
            if (slotType[slot] == SlotType.Thin) { next.slotBroken[slot] = true; brokenSlots?.Add(slot); }
            next.yarnSlot[y] = -1;
            int p = next.twin[y];
            if (p >= 0) next.twin[p] = -1;
            next.twin[y] = -1;
            return next;
        }

        public IEnumerable<int> IncidentWires(int y)
        {
            for (int i = 0; i < wires.Length; i++) if (wires[i].a == y || wires[i].b == y) yield return i;
        }
    }
}
