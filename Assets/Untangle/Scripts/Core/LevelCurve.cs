using System.Collections.Generic;

namespace Untangle.Core
{
    /// The 50-level plan the generator follows (Nov 4: much gentler than Nov 3).
    /// Lengths: 1-3 moves up to level 9, Normal at most 5, Difficult 5-6, Paywall 6-7.
    /// The crossing count is the player's progress signal, so every level must be solvable by only ever lowering it,
    /// except the Difficult and Paywall levels after 20, which may need one step back. No "quiet" starts before 20.
    /// Paywall every 10th level, Difficult on 15/25/35/45, a breather right after each and after each mechanic intro.
    /// Chapters follow the mechanic intros already built: lock 12, Mochi 18, switch 26, sleepy 29, twins 33, thin 41, mixes 46-50.
    public static class LevelCurve
    {
        struct Row
        {
            public string tier, style; public int yarns, spare, minOpt, maxOpt; public float ratio; public string[] mech;
        }

        static Row R(string tier, int yarns, int spare, float ratio, int minOpt, int maxOpt, string style, params string[] mech) =>
            new Row { tier = tier, yarns = yarns, spare = spare, ratio = ratio, minOpt = minOpt, maxOpt = maxOpt, style = style, mech = mech };

        const string N = Progression.Normal, D = Progression.Difficult, P = Progression.Paywall;
        const string Any = StartStyle.Any, Q = StartStyle.Quiet, B = StartStyle.Busy;

        static readonly Dictionary<int, Row> Plan = new Dictionary<int, Row>
        {
            // chapter 1: just yarn (1, 2 hand-made; 1-5 have no move limit)
            [3] = R(N, 5, 3, 1.4f, 2, 2, Any),
            [4] = R(N, 5, 3, 1.4f, 2, 2, Any),
            [5] = R(N, 6, 3, 1.5f, 2, 3, Any),
            [6] = R(N, 6, 3, 1.5f, 2, 3, Any),
            [7] = R(N, 6, 3, 1.5f, 3, 3, Any),
            [8] = R(N, 6, 3, 1.5f, 3, 3, B),
            [9] = R(N, 6, 3, 1.6f, 3, 3, Any),
            [10] = R(P, 7, 2, 1.7f, 6, 6, B),
            [11] = R(N, 6, 3, 1.5f, 2, 3, Any),
            // chapter 2: lock (12 hand-made)
            [13] = R(N, 6, 3, 1.5f, 3, 3, Any, Mech.Lock),
            [14] = R(N, 7, 3, 1.6f, 3, 4, Any, Mech.Lock),
            [15] = R(D, 7, 2, 1.7f, 5, 5, Any, Mech.Lock),
            [16] = R(N, 6, 3, 1.5f, 3, 3, Any, Mech.Lock),
            [17] = R(N, 7, 3, 1.6f, 4, 4, B, Mech.Lock),
            // chapter 3: Mochi (18 hand-made)
            [19] = R(N, 6, 3, 1.5f, 3, 3, Any, Mech.Mochi),
            [20] = R(P, 7, 2, 1.7f, 6, 6, Any, Mech.Mochi),
            [21] = R(N, 6, 3, 1.5f, 3, 3, Any, Mech.Mochi),
            [22] = R(N, 7, 3, 1.6f, 4, 4, Any, Mech.Mochi, Mech.Lock),
            [23] = R(N, 7, 3, 1.6f, 4, 5, Any, Mech.Mochi),
            [24] = R(N, 7, 3, 1.6f, 4, 5, B, Mech.Mochi),
            [25] = R(D, 7, 2, 1.7f, 5, 6, Any, Mech.Mochi),
            // chapter 4: switch (26 hand-made)
            [27] = R(N, 6, 3, 1.5f, 3, 3, Any, Mech.Switch),
            [28] = R(N, 7, 3, 1.6f, 4, 4, Any, Mech.Switch),
            // chapter 5: sleepy (29 hand-made)
            [30] = R(P, 7, 2, 1.8f, 6, 7, Any, Mech.Sleepy),
            [31] = R(N, 6, 3, 1.5f, 3, 3, Any, Mech.Sleepy),
            [32] = R(N, 7, 3, 1.6f, 4, 5, Any, Mech.Sleepy, Mech.Switch),
            // chapter 6: twins (33 hand-made)
            [34] = R(N, 6, 3, 1.5f, 3, 3, Any, Mech.Twins),
            [35] = R(D, 7, 2, 1.7f, 5, 6, Q, Mech.Twins),
            [36] = R(N, 6, 3, 1.5f, 3, 3, Any, Mech.Twins),
            [37] = R(N, 7, 3, 1.6f, 3, 4, Any, Mech.Twins),   // twins move two at once: one move shorter
            [38] = R(N, 7, 3, 1.6f, 3, 4, Any, Mech.Twins, Mech.Lock),
            [39] = R(N, 7, 3, 1.6f, 4, 5, B, Mech.Twins, Mech.Mochi),
            [40] = R(P, 8, 2, 1.8f, 6, 7, Any, Mech.Twins),
            // chapter 7: thin slot (41 hand-made)
            [42] = R(N, 6, 3, 1.5f, 3, 3, Any, Mech.Thin),
            [43] = R(N, 7, 3, 1.6f, 4, 4, Any, Mech.Thin),
            [44] = R(N, 7, 3, 1.6f, 4, 5, Any, Mech.Thin, Mech.Sleepy),
            [45] = R(D, 7, 2, 1.7f, 5, 6, Q, Mech.Thin),
            // finale: two or three mechanics
            [46] = R(N, 7, 3, 1.6f, 4, 5, Any, Mech.Lock, Mech.Thin),
            [47] = R(N, 7, 3, 1.6f, 4, 5, Any, Mech.Switch, Mech.Mochi),
            [48] = R(N, 7, 3, 1.6f, 4, 5, Any, Mech.Twins, Mech.Thin),
            [49] = R(N, 8, 3, 1.7f, 5, 5, B, Mech.Sleepy, Mech.Lock, Mech.Mochi),
            [50] = R(P, 8, 2, 1.8f, 6, 7, Any, Mech.Thin, Mech.Switch, Mech.Lock),
        };

        /// Generator settings for a level id, or null for the hand-made levels (1, 2, 12, 18, 26, 29, 33, 41).
        public static GenSettings For(int id)
        {
            if (!Plan.TryGetValue(id, out var r)) return null;
            bool hard = r.tier != N;
            bool gentle = id <= 9 || Gentle.Contains(id);
            return new GenSettings
            {
                id = id, tier = r.tier, yarns = r.yarns, spare = r.spare, wireRatio = r.ratio,
                minOptimal = r.minOpt, maxOptimal = r.maxOpt, style = r.style, mechanics = (string[])r.mech.Clone(),
                gentle = gentle,
                allowWbb = hard && id > 20,
                // how forgiving the crossing count is: breathers almost any "better" move works, hard levels need planning
                greedyTarget = gentle ? 0.8f : r.tier == P ? 0.15f : r.tier == D ? 0.25f : id <= 20 ? 0.55f : 0.4f,
                attempts = r.tier == P ? 3000 : r.tier == D ? 1500 : 700,
            };
        }

        public static IEnumerable<int> Ids => Plan.Keys;

        // the first level after each Paywall / Difficult and after each mechanic intro: a short breather
        static readonly HashSet<int> Gentle = new HashSet<int> { 11, 13, 16, 19, 21, 27, 31, 34, 36, 42 };
    }
}
