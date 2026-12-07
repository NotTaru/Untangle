using System;
using System.Collections.Generic;

namespace Untangle.Meta
{
    /// Everything the meta screens remember. Saved on its own key (untangle.meta.v1), apart from the game save,
    /// so the game save is never touched. New fields need a default value; never rename or remove one.
    [Serializable]
    public class MetaState
    {
        public int version = 1;
        public bool seeded;                                  // levels already cleared in the game save were copied in once

        // all-time progress
        public List<int> solvedLevels = new List<int>();     // levelsSolved (different levels)
        public List<int> mochiLevels = new List<int>();      // mochiLevelsSolved (different levels)
        public List<int> mochiCalmLevels = new List<int>();  // mochiLevelsCalm (different levels)
        public List<Counter> totals = new List<Counter>();   // the other stats, all time

        // achievements: id -> number of tiers claimed
        public List<Counter> achievementTiers = new List<Counter>();

        // daily quests
        public string questDay = "";                         // yyyy-MM-dd (local) the quests were picked for
        public List<string> questIds = new List<string>();
        public List<string> questsClaimed = new List<string>();
        public List<Counter> today = new List<Counter>();    // stats counted today
        public bool chestOpened;

        // 7-day login
        public int loginDay;                                 // last day claimed, 1..7 (0 = never)
        public string loginLastDate = "";                    // yyyy-MM-dd of the last claim
        public int loginStreak, loginBest;

        // shop
        public int ownedUndo, ownedHint, ownedEraser;
        public bool starterBought, noAds;
        public long starterStartUtcTicks;                    // 0 = Shop not opened yet, timer not started
        public long freeCoinsLastUtcTicks;                   // last free coins video claimed, 0 = never (cooldown starts here)
    }

    [Serializable]
    public class Counter
    {
        public string key;
        public int value;
    }

    public static class Counters
    {
        public static int Get(List<Counter> list, string key)
        {
            foreach (var c in list) if (c.key == key) return c.value;
            return 0;
        }

        public static void Set(List<Counter> list, string key, int value)
        {
            foreach (var c in list) if (c.key == key) { c.value = value; return; }
            list.Add(new Counter { key = key, value = value });
        }

        public static void Add(List<Counter> list, string key, int n) => Set(list, key, Get(list, key) + n);
    }
}
