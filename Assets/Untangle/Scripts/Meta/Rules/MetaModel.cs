using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Untangle.Meta
{
    /// Where coins and diamonds live. The game implements it over its own save (Meta/Runtime/GameWallet.cs);
    /// tests use a fake. Tools (undo/hint/eraser) are kept in MetaState, not in the wallet.
    public interface IWallet
    {
        int Coins { get; }
        int Diamonds { get; }
        void Add(bool diamonds, int amount);
        bool TrySpend(bool diamonds, int amount);
    }

    /// What the game reports when a level is won. Built by Meta/Runtime from GameSignals.
    public struct WinFacts
    {
        public int level;
        public int startCrossings;     // crossings when the level started (what "clear N crossings" counts)
        public int moveLimit;          // -1 = no limit
        public int movesLeft;
        public bool hasMochi;          // the level has a Mochi cushion
        public bool usedUndo, usedHint;
        public bool wokeMochi;         // a move covered a cushion that was clear before it (rule A)
    }

    public enum GoalStatus { InProgress, Claimable, Claimed }
    public enum DayStatus { Claimed, Today, Upcoming }
    public enum StarterStatus { NotStarted, Running, Expired, Bought }

    public struct QuestView
    {
        public QuestRow row;
        public int progress;           // today's count, capped at target
        public bool claimed;
        public GoalStatus Status => claimed ? GoalStatus.Claimed : progress >= row.target ? GoalStatus.Claimable : GoalStatus.InProgress;
    }

    public struct AchievementView
    {
        public AchievementDef def;
        public int claimedTiers;       // 0..tiers
        public AchievementRow row;     // the tier shown: the next one to earn, or the last one when all are claimed
        public int progress;           // capped at row.target
        public bool AllClaimed => claimedTiers >= def.tiers.Count;
        public GoalStatus Status => AllClaimed ? GoalStatus.Claimed : progress >= row.target ? GoalStatus.Claimable : GoalStatus.InProgress;
        public float Fraction => row.target <= 0 ? 1f : Math.Min(1f, progress / (float)row.target);
        /// Card title: tier 2 and 3 get " II" / " III".
        public string Title => def.Title + (row.tier == 2 ? " II" : row.tier == 3 ? " III" : "");
    }

    public struct LoginView
    {
        public int current;            // the day tile marked Today (or claimed today)
        public bool canClaim;
        public DayStatus[] days;       // 7 entries
    }

    /// All meta rules in one place, with no Unity code, so they can be tested and changed without touching the game.
    /// Time comes from the clock you pass in (local time), money goes through IWallet.
    public sealed class MetaModel
    {
        public MetaState State { get; }
        public Catalog Catalog { get; private set; }
        readonly IWallet wallet;
        readonly Func<DateTime> clock;

        /// Raised after any change that should be saved and redrawn.
        public event Action Changed;

        public MetaModel(MetaState state, Catalog catalog, IWallet wallet, Func<DateTime> clock)
        {
            State = state ?? new MetaState();
            Catalog = catalog;
            this.wallet = wallet;
            this.clock = clock;
        }

        public void SetCatalog(Catalog c) { Catalog = c; Changed?.Invoke(); }

        DateTime Now => clock();
        static string Day(DateTime t) => t.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string Today => Day(Now);
        string Yesterday => Day(Now.AddDays(-1));
        void Notify() => Changed?.Invoke();

        // ================================================================= stats

        /// Copies levels already cleared in the game save, once, so players who started before the meta update keep credit.
        public void SeedSolvedLevels(IEnumerable<int> cleared)
        {
            if (State.seeded) return;
            foreach (int id in cleared) if (!State.solvedLevels.Contains(id)) State.solvedLevels.Add(id);
            State.seeded = true;
            Notify();
        }

        public int Total(string stat) => stat switch
        {
            Stat.LevelsSolved => State.solvedLevels.Count,
            Stat.MochiLevelsSolved => State.mochiLevels.Count,
            Stat.MochiLevelsCalm => State.mochiCalmLevels.Count,
            Stat.LoginStreak => State.loginBest,
            _ => Counters.Get(State.totals, stat),
        };

        public int TodayCount(string stat) => State.questDay == Today ? Counters.Get(State.today, stat) : 0;

        void Count(string stat, int n = 1)
        {
            Counters.Add(State.totals, stat, n);
            if (State.questDay == Today) Counters.Add(State.today, stat, n);
        }

        void CountDistinct(List<int> list, string stat, int level)
        {
            if (!list.Contains(level)) list.Add(level);
            if (State.questDay == Today) Counters.Add(State.today, stat, 1);   // quests: every win today, replays included
        }

        public void RecordWin(WinFacts f, int currentLevel)
        {
            RefreshDay(currentLevel);
            CountDistinct(State.solvedLevels, Stat.LevelsSolved, f.level);
            Count(Stat.CrossingsCleared, Math.Max(0, f.startCrossings));
            if (!f.usedUndo) Count(Stat.WinsWithoutUndo);
            if (!f.usedHint) Count(Stat.WinsWithoutHint);
            if (f.moveLimit >= 0 && f.movesLeft >= MetaConfig.MovesLeftForBonus) Count(Stat.WinsWithMovesLeft);
            if (f.hasMochi)
            {
                CountDistinct(State.mochiLevels, Stat.MochiLevelsSolved, f.level);
                if (!f.wokeMochi) CountDistinct(State.mochiCalmLevels, Stat.MochiLevelsCalm, f.level);
            }
            Notify();
        }

        public void RecordHint(int currentLevel)
        {
            RefreshDay(currentLevel);
            Count(Stat.HintsUsed);
            Notify();
        }

        // ================================================================= daily quests

        /// Picks today's quests when the date changed. Safe to call often. currentLevel = the player's next level (for minLevel).
        public bool RefreshDay(int currentLevel)
        {
            if (State.questDay == Today) return false;
            State.questDay = Today;
            State.today.Clear();
            State.questsClaimed.Clear();
            State.chestOpened = false;
            State.questIds = PickQuests(Now.Date, currentLevel).Select(r => r.id).ToList();
            Notify();
            return true;
        }

        /// Same date = same pick (seeded by the date). No two quests share a stat. Weighted by the weight column.
        public List<QuestRow> PickQuests(DateTime date, int currentLevel)
        {
            var pool = Catalog.quests.Where(r => r.minLevel <= Math.Max(1, currentLevel)).ToList();
            var rng = new Random(date.Year * 10000 + date.Month * 100 + date.Day);
            var picked = new List<QuestRow>();
            while (picked.Count < MetaConfig.QuestsPerDay)
            {
                var options = pool.Where(r => picked.All(p => p.stat != r.stat)).ToList();
                if (options.Count == 0) break;
                int total = options.Sum(r => Math.Max(1, r.weight));
                int roll = rng.Next(total);
                foreach (var r in options)
                {
                    roll -= Math.Max(1, r.weight);
                    if (roll < 0) { picked.Add(r); break; }
                }
            }
            return picked;
        }

        public List<QuestView> Quests()
        {
            var list = new List<QuestView>();
            foreach (var id in State.questIds)
            {
                var row = Catalog.Quest(id);
                if (row == null) continue;   // removed from the sheet since it was picked
                list.Add(new QuestView { row = row, progress = Math.Min(row.target, TodayCount(row.stat)), claimed = State.questsClaimed.Contains(id) });
            }
            return list;
        }

        public bool ClaimQuest(string id, out Reward reward)
        {
            reward = default;
            var q = Quests().FirstOrDefault(v => v.row.id == id);
            if (q.row == null || q.Status != GoalStatus.Claimable) return false;
            State.questsClaimed.Add(id);
            Counters.Add(State.totals, Stat.QuestsCompleted, 1);
            reward = q.row.Reward;
            Grant(reward);
            Notify();
            return true;
        }

        public int QuestsClaimedCount => Quests().Count(q => q.claimed);
        public int QuestsCount => Quests().Count;
        public bool ChestClaimable => !State.chestOpened && QuestsCount > 0 && QuestsClaimedCount == QuestsCount;

        public bool OpenChest(out Reward[] rewards)
        {
            rewards = null;
            if (!ChestClaimable) return false;
            State.chestOpened = true;
            Counters.Add(State.totals, Stat.ChestsOpened, 1);
            rewards = new[] { new Reward(RewardType.Coins, MetaConfig.ChestCoins), new Reward(RewardType.Diamonds, MetaConfig.ChestDiamonds) };
            foreach (var r in rewards) Grant(r);
            Notify();
            return true;
        }

        /// Time left until the quests reset at local midnight.
        public TimeSpan UntilReset => Now.Date.AddDays(1) - Now;

        // ================================================================= 7-day login

        public LoginView Login()
        {
            var v = new LoginView { days = new DayStatus[MetaConfig.LoginDays] };
            bool claimedToday = State.loginLastDate == Today;
            bool continuing = State.loginLastDate == Yesterday;
            v.canClaim = !claimedToday;
            v.current = claimedToday ? State.loginDay : continuing ? State.loginDay % MetaConfig.LoginDays + 1 : 1;
            for (int d = 1; d <= MetaConfig.LoginDays; d++)
            {
                if (claimedToday) v.days[d - 1] = d <= v.current ? DayStatus.Claimed : DayStatus.Upcoming;
                else v.days[d - 1] = d == v.current ? DayStatus.Today : d < v.current ? DayStatus.Claimed : DayStatus.Upcoming;
            }
            return v;
        }

        /// One claim per calendar day. Missing a day restarts at day 1; after day 7 it loops.
        public bool ClaimLogin(out LoginRow row)
        {
            row = null;
            var v = Login();
            if (!v.canClaim) return false;
            row = Catalog.login[v.current - 1];
            if (row == null) return false;
            State.loginStreak = State.loginLastDate == Yesterday ? State.loginStreak + 1 : 1;
            State.loginBest = Math.Max(State.loginBest, State.loginStreak);
            State.loginDay = v.current;
            State.loginLastDate = Today;
            foreach (var r in row.Rewards) Grant(r);
            Notify();
            return true;
        }

        // ================================================================= achievements

        public int ClaimedTiers(string id) => Counters.Get(State.achievementTiers, id);

        public AchievementView View(AchievementDef def)
        {
            int claimed = Math.Min(ClaimedTiers(def.id), def.tiers.Count);
            var row = def.tiers[Math.Min(claimed, def.tiers.Count - 1)];
            return new AchievementView { def = def, claimedTiers = claimed, row = row, progress = Math.Min(row.target, Total(row.stat)) };
        }

        /// Ready to claim first, then in progress (closest to done first), then done. Ties keep the sheet order.
        public List<AchievementView> Achievements()
        {
            return Catalog.achievements.Select((d, i) => (v: View(d), i))
                .OrderBy(x => x.v.Status == GoalStatus.Claimable ? 0 : x.v.Status == GoalStatus.InProgress ? 1 : 2)
                .ThenByDescending(x => x.v.Status == GoalStatus.InProgress ? x.v.Fraction : 0f)
                .ThenBy(x => x.i)
                .Select(x => x.v).ToList();
        }

        public bool ClaimAchievement(string id, out Reward reward, out AchievementView next)
        {
            reward = default; next = default;
            var def = Catalog.Achievement(id);
            if (def == null) return false;
            var v = View(def);
            if (v.Status != GoalStatus.Claimable) return false;
            Counters.Set(State.achievementTiers, id, v.claimedTiers + 1);
            reward = v.row.Reward;
            Grant(reward);
            next = View(def);
            Notify();
            return true;
        }

        /// Header "7 of 24 unlocked": achievements with at least one tier claimed.
        public int UnlockedCount => Catalog.achievements.Count(d => ClaimedTiers(d.id) > 0);
        public int AchievementCount => Catalog.achievements.Count;

        /// Header points: the points of every claimed tier.
        public int Points => Catalog.achievements.Sum(d => d.tiers.Take(Math.Min(ClaimedTiers(d.id), d.tiers.Count)).Sum(t => t.points));

        // ================================================================= badges (red dots on the Home rail)

        public int QuestsBadge => Quests().Count(q => q.Status == GoalStatus.Claimable) + (Login().canClaim ? 1 : 0) + (ChestClaimable ? 1 : 0);
        public int AwardsBadge => Catalog.achievements.Count(d => View(d).Status == GoalStatus.Claimable);
        /// Shop dot: the Starter Pack is live and the Shop hasn't been opened since, plus one while a free coins video is ready.
        public int ShopBadge => (Starter == StarterStatus.NotStarted ? 1 : 0) + (FreeCoinsReady ? 1 : 0);

        // ================================================================= shop

        public StarterStatus Starter
        {
            get
            {
                if (State.starterBought) return StarterStatus.Bought;
                if (State.starterStartUtcTicks == 0) return StarterStatus.NotStarted;
                return StarterRemaining > TimeSpan.Zero ? StarterStatus.Running : StarterStatus.Expired;
            }
        }

        public TimeSpan StarterRemaining =>
            State.starterStartUtcTicks == 0 ? TimeSpan.FromHours(MetaConfig.StarterOfferHours)
            : new DateTime(State.starterStartUtcTicks, DateTimeKind.Utc).AddHours(MetaConfig.StarterOfferHours) - Now.ToUniversalTime();

        /// First Shop visit starts the Starter Pack timer.
        public void OnShopOpened()
        {
            if (State.starterStartUtcTicks != 0 || State.starterBought) return;
            State.starterStartUtcTicks = Now.ToUniversalTime().Ticks;
            Notify();
        }

        /// Free coins video: no daily limit, MetaConfig.FreeCoinsCooldownSeconds between claims (Shop and Need coins share it).
        /// Zero = a video can be claimed now. A clock moved back counts as ready, so the wait is never longer than one cooldown.
        public TimeSpan FreeCoinsWait
        {
            get
            {
                if (State.freeCoinsLastUtcTicks == 0) return TimeSpan.Zero;
                var since = Now.ToUniversalTime() - new DateTime(State.freeCoinsLastUtcTicks, DateTimeKind.Utc);
                var wait = TimeSpan.FromSeconds(MetaConfig.FreeCoinsCooldownSeconds) - since;
                return since < TimeSpan.Zero || wait < TimeSpan.Zero ? TimeSpan.Zero : wait;
            }
        }

        public bool FreeCoinsReady => FreeCoinsWait == TimeSpan.Zero;

        /// Call after the rewarded video finished. Starts the cooldown.
        public bool ClaimFreeCoins()
        {
            if (!FreeCoinsReady) return false;
            State.freeCoinsLastUtcTicks = Now.ToUniversalTime().Ticks;
            Grant(new Reward(RewardType.Coins, MetaConfig.FreeCoinsAmount));
            Notify();
            return true;
        }

        /// Shop item paid with coins or diamonds. False (nothing changes) when the player can't afford it.
        public bool Buy(bool payDiamonds, int price, params Reward[] gives)
        {
            if (!wallet.TrySpend(payDiamonds, price)) return false;
            foreach (var r in gives) Grant(r);
            Notify();
            return true;
        }

        /// Real-money item (placeholder until IAP): grants at once.
        public void GrantPurchase(bool removesAds, params Reward[] gives)
        {
            foreach (var r in gives) Grant(r);
            if (removesAds) State.noAds = true;
            Notify();
        }

        public bool BuyStarter(params Reward[] gives)
        {
            var s = Starter;
            if (s == StarterStatus.Bought || s == StarterStatus.Expired) return false;
            State.starterBought = true;
            GrantPurchase(true, gives);
            return true;
        }

        // ================================================================= owned tools

        public int Owned(string tool) => tool switch
        {
            RewardType.Undo => State.ownedUndo,
            RewardType.Hint => State.ownedHint,
            RewardType.Eraser => State.ownedEraser,
            _ => 0,
        };

        /// Uses one owned tool. False when none are owned (the game then charges coins/diamonds as before).
        public bool UseOwned(string tool)
        {
            switch (tool)
            {
                case RewardType.Undo when State.ownedUndo > 0: State.ownedUndo--; break;
                case RewardType.Hint when State.ownedHint > 0: State.ownedHint--; break;
                case RewardType.Eraser when State.ownedEraser > 0: State.ownedEraser--; break;
                default: return false;
            }
            Notify();
            return true;
        }

        // ================================================================= rewards

        void Grant(Reward r)
        {
            switch (r.type)
            {
                case RewardType.Coins: wallet.Add(false, r.amount); break;
                case RewardType.Diamonds: wallet.Add(true, r.amount); break;
                case RewardType.Undo: State.ownedUndo += r.amount; break;
                case RewardType.Hint: State.ownedHint += r.amount; break;
                case RewardType.Eraser: State.ownedEraser += r.amount; break;
            }
        }
    }

    /// Per-attempt facts for WinFacts: reset when a level is loaded or restarted.
    public sealed class AttemptTracker
    {
        public int level = -1;
        public bool usedUndo, usedHint, wokeMochi;

        public void Start(int levelId) { level = levelId; usedUndo = usedHint = wokeMochi = false; }
    }
}
