using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Untangle.Meta.Tests
{
    public class MetaModelTests
    {
        class FakeWallet : IWallet
        {
            public int Coins { get; set; } = 1000;
            public int Diamonds { get; set; } = 50;
            public void Add(bool d, int n) { if (d) Diamonds += n; else Coins += n; }
            public bool TrySpend(bool d, int n)
            {
                if ((d ? Diamonds : Coins) < n) return false;
                if (d) Diamonds -= n; else Coins -= n;
                return true;
            }
        }

        DateTime now;
        FakeWallet wallet;

        static Catalog SampleCatalog()
        {
            var a = new AchievementTable { rows = new List<AchievementRow>
            {
                new AchievementRow { id = "first_knot", tier = 1, title = "First knot", desc = "Solve your first level", icon = "check", stat = Stat.LevelsSolved, target = 1, rewardType = "coins", rewardAmount = 20, points = 10 },
                new AchievementRow { id = "apprentice", tier = 1, title = "Yarn apprentice", desc = "Solve 2", icon = "paw", stat = Stat.LevelsSolved, target = 2, rewardType = "diamonds", rewardAmount = 5, points = 10 },
                new AchievementRow { id = "apprentice", tier = 2, title = "Yarn apprentice", desc = "Solve 3", icon = "paw", stat = Stat.LevelsSolved, target = 3, rewardType = "diamonds", rewardAmount = 10, points = 25 },
                new AchievementRow { id = "calm", tier = 1, title = "Shh", desc = "Calm", icon = "paw", stat = Stat.MochiLevelsCalm, target = 1, rewardType = "hint", rewardAmount = 2, points = 10 },
            } };
            var q = new QuestTable { rows = new List<QuestRow>
            {
                new QuestRow { id = "solve_2", title = "Solve 2 levels", icon = "paw", stat = Stat.LevelsSolved, target = 2, rewardType = "coins", rewardAmount = 60, weight = 3 },
                new QuestRow { id = "solve_5", title = "Solve 5 levels", icon = "paw", stat = Stat.LevelsSolved, target = 5, rewardType = "coins", rewardAmount = 90, weight = 1 },
                new QuestRow { id = "no_undo", title = "No undo", icon = "undo", stat = Stat.WinsWithoutUndo, target = 1, rewardType = "coins", rewardAmount = 40 },
                new QuestRow { id = "clear", title = "Clear 5", icon = "star", stat = Stat.CrossingsCleared, target = 5, rewardType = "diamonds", rewardAmount = 3 },
                new QuestRow { id = "mochi", title = "Mochi", icon = "paw", stat = Stat.MochiLevelsSolved, target = 1, rewardType = "coins", rewardAmount = 50, minLevel = 18 },
            } };
            var l = new LoginTable { rows = Enumerable.Range(1, 7).Select(d => new LoginRow { day = d, rewardType = "coins", rewardAmount = d * 10 }).ToList() };
            l.rows[6].rewardType2 = "eraser"; l.rows[6].rewardAmount2 = 1;
            var c = Catalog.Build(a, q, l);
            Assert.IsTrue(c.Ok, string.Join("\n", c.errors));
            return c;
        }

        MetaModel Model(MetaState s = null)
        {
            wallet = new FakeWallet();
            return new MetaModel(s ?? new MetaState(), SampleCatalog(), wallet, () => now);
        }

        static WinFacts Win(int level, int crossings = 3, bool undo = false, bool mochi = false, bool woke = false, int limit = 5, int left = 2) =>
            new WinFacts { level = level, startCrossings = crossings, usedUndo = undo, hasMochi = mochi, wokeMochi = woke, moveLimit = limit, movesLeft = left };

        [SetUp] public void SetUp() => now = new DateTime(2026, 11, 14, 10, 0, 0, DateTimeKind.Local);

        // ------------------------------------------------------------ catalog

        [Test]
        public void Validator_ReportsSheetRowsAndDropsBadRows()
        {
            var a = new AchievementTable { rows = new List<AchievementRow>
            {
                new AchievementRow { id = "ok", tier = 1, title = "Ok", desc = "d", icon = "paw", stat = Stat.LevelsSolved, target = 1, rewardType = "coins", rewardAmount = 1 },
                new AchievementRow { id = "Bad Id", tier = 1, title = "x", desc = "d", icon = "nope", stat = "made_up", target = 0, rewardType = "gold", rewardAmount = 0 },
                new AchievementRow { id = "tiers", tier = 1, title = "T", desc = "d", icon = "paw", stat = Stat.LevelsSolved, target = 5, rewardType = "coins", rewardAmount = 1 },
                new AchievementRow { id = "tiers", tier = 2, title = "T", desc = "d", icon = "paw", stat = Stat.LevelsSolved, target = 5, rewardType = "coins", rewardAmount = 1 },
            } };
            var c = Catalog.Build(a, SampleQuestTable(), SampleLoginTable());
            Assert.IsFalse(c.Ok);
            Assert.That(c.errors.Any(e => e.StartsWith("Achievements row 3 (Bad Id)")));
            Assert.That(c.errors.Any(e => e.Contains("'tiers': tier 2 target must be higher")));
            CollectionAssert.AreEqual(new[] { "ok" }, c.achievements.Select(d => d.id).ToArray());
        }

        [Test]
        public void Validator_RejectsCurlyQuotes()
        {
            Assert.IsTrue(CatalogValidator.TextOk("Shh, Mochi's asleep · ×3"));
            Assert.IsFalse(CatalogValidator.TextOk("Mochi’s"));
        }

        [Test]
        public void Validator_LoginNeedsSevenDays()
        {
            var l = SampleLoginTable(); l.rows.RemoveAt(3);
            var c = Catalog.Build(new AchievementTable(), SampleQuestTable(), l);
            Assert.That(c.errors.Contains("Login: day 4 is missing"));
        }

        static QuestTable SampleQuestTable() => new QuestTable { rows = new List<QuestRow>
        {
            new QuestRow { id = "a", title = "A", icon = "paw", stat = Stat.LevelsSolved, target = 1, rewardType = "coins", rewardAmount = 1 },
            new QuestRow { id = "b", title = "B", icon = "paw", stat = Stat.HintsUsed, target = 1, rewardType = "coins", rewardAmount = 1 },
            new QuestRow { id = "c", title = "C", icon = "paw", stat = Stat.CrossingsCleared, target = 1, rewardType = "coins", rewardAmount = 1 },
        } };

        static LoginTable SampleLoginTable() => new LoginTable { rows = Enumerable.Range(1, 7).Select(d => new LoginRow { day = d, rewardType = "coins", rewardAmount = 5 }).ToList() };

        // ------------------------------------------------------------ quests

        [Test]
        public void Quests_SameDaySamePick_UniqueStats_RespectMinLevel()
        {
            var m = Model();
            var a = m.PickQuests(now.Date, 1).Select(q => q.id).ToList();
            var b = m.PickQuests(now.Date, 1).Select(q => q.id).ToList();
            CollectionAssert.AreEqual(a, b);
            Assert.AreEqual(3, a.Count);
            var stats = m.PickQuests(now.Date, 1).Select(q => q.stat).ToList();
            Assert.AreEqual(stats.Count, stats.Distinct().Count());
            for (int d = 0; d < 30; d++) CollectionAssert.DoesNotContain(m.PickQuests(now.Date.AddDays(d), 5).Select(q => q.id).ToList(), "mochi");
        }

        [Test]
        public void Quests_ProgressCountsToday_ClaimPays_ChestAfterAll()
        {
            var m = Model();
            m.RefreshDay(1);
            m.RecordWin(Win(1), 2);
            m.RecordWin(Win(1), 2);   // replay counts for quests
            foreach (var q in m.Quests())
            {
                if (q.Status != GoalStatus.Claimable) continue;
                int coins = wallet.Coins, diamonds = wallet.Diamonds;
                Assert.IsTrue(m.ClaimQuest(q.row.id, out var r));
                Assert.AreEqual(q.row.rewardAmount, r.amount);
                Assert.AreEqual(coins + diamonds + r.amount, wallet.Coins + wallet.Diamonds);
                Assert.IsFalse(m.ClaimQuest(q.row.id, out _), "claim twice");
            }
            bool all = m.Quests().All(q => q.claimed);
            Assert.AreEqual(all, m.ChestClaimable);
        }

        [Test]
        public void Quests_ResetAtMidnight()
        {
            var m = Model();
            m.RefreshDay(1);
            m.RecordWin(Win(1), 2);
            Assert.AreEqual(1, m.TodayCount(Stat.LevelsSolved));
            now = now.Date.AddDays(1).AddMinutes(1);
            Assert.AreEqual(0, m.TodayCount(Stat.LevelsSolved));
            Assert.IsTrue(m.RefreshDay(1));
            Assert.AreEqual(1, m.Total(Stat.LevelsSolved), "all-time stays");
        }

        // ------------------------------------------------------------ login

        [Test]
        public void Login_ClaimOncePerDay_StreakAndRestart()
        {
            var m = Model();
            Assert.IsTrue(m.ClaimLogin(out var d1)); Assert.AreEqual(1, d1.day);
            Assert.IsFalse(m.ClaimLogin(out _), "second claim same day");
            Assert.AreEqual(DayStatus.Claimed, m.Login().days[0]);

            now = now.AddDays(1);
            Assert.AreEqual(2, m.Login().current);
            Assert.AreEqual(DayStatus.Today, m.Login().days[1]);
            Assert.IsTrue(m.ClaimLogin(out var d2)); Assert.AreEqual(2, d2.day);
            Assert.AreEqual(2, m.Total(Stat.LoginStreak));

            now = now.AddDays(2);   // missed a day
            Assert.AreEqual(1, m.Login().current);
            Assert.AreEqual(DayStatus.Upcoming, m.Login().days[1]);
            Assert.IsTrue(m.ClaimLogin(out _));
            Assert.AreEqual(1, m.State.loginStreak);
            Assert.AreEqual(2, m.Total(Stat.LoginStreak), "best streak kept");
        }

        [Test]
        public void Login_Day7GivesBothRewards_ThenLoops()
        {
            var m = Model();
            for (int i = 0; i < 6; i++) { Assert.IsTrue(m.ClaimLogin(out _)); now = now.AddDays(1); }
            Assert.IsTrue(m.ClaimLogin(out var d7));
            Assert.AreEqual(7, d7.day);
            Assert.AreEqual(1, m.Owned(RewardType.Eraser));
            now = now.AddDays(1);
            Assert.AreEqual(1, m.Login().current);
        }

        // ------------------------------------------------------------ achievements

        [Test]
        public void Achievements_TiersAdvanceAfterClaim_PointsAndOrder()
        {
            var m = Model();
            m.RecordWin(Win(1), 2);
            m.RecordWin(Win(2), 3);
            var list = m.Achievements();
            Assert.AreEqual(GoalStatus.Claimable, list[0].Status);
            Assert.IsTrue(m.ClaimAchievement("apprentice", out var r, out var next));
            Assert.AreEqual(5, r.amount);
            Assert.AreEqual(2, next.row.tier);
            Assert.AreEqual("Yarn apprentice II", next.Title);
            Assert.AreEqual(GoalStatus.InProgress, next.Status);
            Assert.AreEqual(10, m.Points);
            Assert.AreEqual(1, m.UnlockedCount);

            m.RecordWin(Win(2), 3);   // replay: levelsSolved counts different levels only
            Assert.AreEqual(2, m.Total(Stat.LevelsSolved));
            m.RecordWin(Win(3), 4);
            Assert.IsTrue(m.ClaimAchievement("apprentice", out _, out var done));
            Assert.IsTrue(done.AllClaimed);
            Assert.AreEqual(GoalStatus.Claimed, m.Achievements().Last().Status);
        }

        [Test]
        public void Achievements_MochiCalm_OnlyWhenNotWoken_AndToolRewardGoesToOwned()
        {
            var m = Model();
            m.RecordWin(Win(18, mochi: true, woke: true), 19);
            Assert.AreEqual(1, m.Total(Stat.MochiLevelsSolved));
            Assert.AreEqual(0, m.Total(Stat.MochiLevelsCalm));
            m.RecordWin(Win(18, mochi: true, woke: false), 19);
            Assert.AreEqual(1, m.Total(Stat.MochiLevelsCalm));
            Assert.IsTrue(m.ClaimAchievement("calm", out _, out _));
            Assert.AreEqual(2, m.Owned(RewardType.Hint));
            Assert.IsTrue(m.UseOwned(RewardType.Hint));
            Assert.AreEqual(1, m.Owned(RewardType.Hint));
            Assert.IsFalse(m.UseOwned(RewardType.Undo));
        }

        [Test]
        public void Seed_CopiesClearedLevelsOnce()
        {
            var m = Model();
            m.SeedSolvedLevels(new[] { 1, 2, 3 });
            m.SeedSolvedLevels(new[] { 4 });
            Assert.AreEqual(3, m.Total(Stat.LevelsSolved));
        }

        // ------------------------------------------------------------ shop

        [Test]
        public void Starter_TimerStartsOnFirstShopVisit_ExpiresAfter24h()
        {
            var m = Model();
            Assert.AreEqual(StarterStatus.NotStarted, m.Starter);
            Assert.AreEqual(2, m.ShopBadge);
            m.OnShopOpened();
            Assert.AreEqual(StarterStatus.Running, m.Starter);
            Assert.AreEqual(1, m.ShopBadge);
            now = now.AddHours(25);
            Assert.AreEqual(StarterStatus.Expired, m.Starter);
            Assert.IsFalse(m.BuyStarter(new Reward(RewardType.Coins, 1000)));
        }

        [Test]
        public void Starter_BuyGrantsAndRemovesAds()
        {
            var m = Model();
            m.OnShopOpened();
            Assert.IsTrue(m.BuyStarter(new Reward(RewardType.Coins, 1000), new Reward(RewardType.Hint, 3)));
            Assert.AreEqual(2000, wallet.Coins);
            Assert.AreEqual(3, m.Owned(RewardType.Hint));
            Assert.IsTrue(m.State.noAds);
            Assert.AreEqual(StarterStatus.Bought, m.Starter);
        }

        [Test]
        public void FreeCoins_CooldownBetweenVideos_NoDailyLimit()
        {
            var m = Model();
            Assert.IsTrue(m.FreeCoinsReady);
            Assert.IsTrue(m.ClaimFreeCoins());
            Assert.AreEqual(1050, wallet.Coins);
            Assert.IsFalse(m.ClaimFreeCoins());                       // straight away: cooling down
            Assert.AreEqual(TimeSpan.FromSeconds(MetaConfig.FreeCoinsCooldownSeconds), m.FreeCoinsWait);
            now = now.AddSeconds(MetaConfig.FreeCoinsCooldownSeconds - 1);
            Assert.AreEqual(TimeSpan.FromSeconds(1), m.FreeCoinsWait);
            Assert.IsFalse(m.ClaimFreeCoins());
            now = now.AddSeconds(1);
            Assert.IsTrue(m.FreeCoinsReady);
            for (int i = 0; i < 10; i++)                               // many in one day: only the cooldown limits it
            {
                Assert.IsTrue(m.ClaimFreeCoins());
                now = now.AddSeconds(MetaConfig.FreeCoinsCooldownSeconds);
            }
            Assert.AreEqual(1000 + 11 * MetaConfig.FreeCoinsAmount, wallet.Coins);   // 1 + 10 videos
        }

        [Test]
        public void FreeCoins_ClockMovedBack_NeverWaitsLongerThanOneCooldown()
        {
            var m = Model();
            Assert.IsTrue(m.ClaimFreeCoins());
            now = now.AddHours(-2);
            Assert.IsTrue(m.FreeCoinsWait <= TimeSpan.FromSeconds(MetaConfig.FreeCoinsCooldownSeconds));
            Assert.IsTrue(m.FreeCoinsReady);
        }

        [Test]
        public void FreeCoins_CooldownSurvivesSaveReload()
        {
            var m = Model();
            Assert.IsTrue(m.ClaimFreeCoins());
            var copy = UnityEngine.JsonUtility.FromJson<MetaState>(UnityEngine.JsonUtility.ToJson(m.State));
            var m2 = Model(copy);
            Assert.IsFalse(m2.FreeCoinsReady);
            now = now.AddSeconds(MetaConfig.FreeCoinsCooldownSeconds);
            Assert.IsTrue(m2.FreeCoinsReady);
        }

        [Test]
        public void Buy_FailsWithoutMoney_AndChangesNothing()
        {
            var m = Model();
            Assert.IsFalse(m.Buy(true, 999, new Reward(RewardType.Coins, 3000)));
            Assert.AreEqual(1000, wallet.Coins);
            Assert.IsTrue(m.Buy(true, 20, new Reward(RewardType.Coins, 500)));
            Assert.AreEqual(1500, wallet.Coins);
            Assert.AreEqual(30, wallet.Diamonds);
        }
    }
}
