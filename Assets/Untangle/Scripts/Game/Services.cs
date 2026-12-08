using System;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using Untangle.Core;
using UnityEngine;

namespace Untangle.Game
{
    [Serializable]
    public class SaveData
    {
        public int coins = 1250;          // mockup balance
        public int diamonds = 45;
        public List<int> completed = new List<int>();
        public List<int> rewarded = new List<int>();
        public List<string> introsSeen = new List<string>();
        public bool sound = true, music = true, vibration = true;
        public bool unlockAll;
    }

    /// Economy values are placeholders from GDD section 6 (to rebalance after playtests).
    public static class Economy
    {
        public const int UndoCost = 20, HintCost = 50, EraserCost = 15, FirstWinCoins = 30;
        /// Seconds of gameplay (all levels, kept across Home and app restarts) since the last full-screen ad before the
        /// next break (win > Next/Replay, Retry, Restart, Pause > Home) plays an interstitial. See AdService.InterstitialBreak.
        public const float InterstitialEverySeconds = 90f;
        /// Levels 1..this never show an interstitial.
        public const int NoInterstitialUpToLevel = 5;
        public static readonly (int amount, string price, bool best)[] DiamondPacks = { (50, "$0.99", false), (300, "$4.99", true), (700, "$9.99", false) };
    }

    public static class Save
    {
        const string Key = "untangle.save.v1";
        static SaveData data;
        public static event Action Changed;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { data = null; Changed = null; }

        public static SaveData Data
        {
            get
            {
                if (data != null) return data;
                var json = PlayerPrefs.GetString(Key, "");
                try { data = string.IsNullOrEmpty(json) ? new SaveData() : JsonUtility.FromJson<SaveData>(json); }
                catch { data = new SaveData(); }
                return data ??= new SaveData();
            }
        }

        public static void Commit()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void Reset() { data = new SaveData(); Commit(); }

        /// item names what the money paid for (reported to analytics).
        public static bool Spend(bool diamonds, int amount, string item)
        {
            if (diamonds ? Data.diamonds < amount : Data.coins < amount) return false;
            if (diamonds) Data.diamonds -= amount; else Data.coins -= amount;
            Commit();
            GameSignals.RaiseCurrencySpent(diamonds, amount, item);
            return true;
        }

        /// Adds coins or diamonds. source names where they came from (reported to analytics).
        public static void Earn(bool diamonds, int amount, string source)
        {
            if (amount <= 0) return;
            if (diamonds) Data.diamonds += amount; else Data.coins += amount;
            Commit();
            GameSignals.RaiseCurrencyEarned(diamonds, amount, source);
        }

        public static bool IsDone(int id) => Data.completed.Contains(id);
    }

    // Feedback (sound, music, haptics) and the Cue list live in Feedback.cs; ads in Ads/AdService.cs

    public static class Levels
    {
        static List<LevelData> all;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => all = null;

        public static List<LevelData> All
        {
            get
            {
                if (all != null) return all;
                all = new List<LevelData>();
                foreach (var ta in Resources.LoadAll<TextAsset>("Levels"))
                {
                    try { var d = JsonUtility.FromJson<LevelData>(ta.text); if (d != null && d.id > 0) all.Add(d); }
                    catch (Exception e) { Debug.LogError($"[Untangle] Bad level file {ta.name}: {e.Message}"); }
                }
                all = all.OrderBy(l => l.id).ToList();
                return all;
            }
        }

        public static void Reload() => all = null;
        public static LevelData Get(int id) => All.FirstOrDefault(l => l.id == id);
        public static bool Exists(int id) => All.Any(l => l.id == id);

        /// The next level the player should play (first available level not completed).
        public static int Current
        {
            get
            {
                foreach (var l in All) if (!Save.IsDone(l.id)) return l.id;
                return All.Count > 0 ? All[All.Count - 1].id : 1;
            }
        }

        public static bool IsUnlocked(int id)
        {
            if (!Exists(id)) return false;
            if (Save.Data.unlockAll || Save.IsDone(id)) return true;
            return id == Current;
        }

        public static int NextAfter(int id)
        {
            foreach (var l in All) if (l.id > id) return l.id;
            return -1;
        }
    }
}
