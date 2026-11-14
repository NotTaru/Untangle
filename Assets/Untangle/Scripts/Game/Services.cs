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
        /// Out of moves: retrying (Retry, X, tap outside, Back) after this many seconds in the level plays an ad first. 135 s = 2:15.
        public const float RetryAdAfterSeconds = 135f;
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

        public static bool Spend(bool diamonds, int amount)
        {
            if (diamonds ? Data.diamonds < amount : Data.coins < amount) return false;
            if (diamonds) Data.diamonds -= amount; else Data.coins -= amount;
            Commit();
            return true;
        }

        public static bool IsDone(int id) => Data.completed.Contains(id);
    }

    // Feedback (sound, music, haptics) and the Cue list live in Feedback.cs

    /// Interstitial ads. Placeholder for now: shows a fake full-screen ad with a short countdown.
    /// To plug in a real SDK (LevelPlay, AdMob...), replace the body of ShowInterstitial and call onDone when the ad closes or fails.
    public static class AdService
    {
        public static bool Showing { get; private set; }
        public const float PlaceholderSeconds = 3f;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Showing = false; SkipInterstitials = null; }

        /// Optional switch (Remove ads): when it returns true, interstitials are skipped and onDone runs at once.
        /// Not set = ads play as before.
        public static Func<bool> SkipInterstitials;

        public static void ShowInterstitial(string placement, Action onDone)
        {
            bool skip = false;
            try { skip = SkipInterstitials != null && SkipInterstitials(); }
            catch (Exception e) { Debug.LogException(e); }
            if (skip) { Debug.Log($"[Untangle] Ad skipped (no ads) · {placement}"); onDone?.Invoke(); return; }
            Show(placement, onDone);
        }

        /// Rewarded video the player chose to watch (e.g. free coins). Remove ads doesn't skip it.
        /// Placeholder: same fake ad as the interstitial; onDone runs when it closes.
        public static void ShowRewarded(string placement, Action onDone) => Show(placement, onDone);

        static void Show(string placement, Action onDone)
        {
            if (Showing || App.I == null) { onDone?.Invoke(); return; }
            Showing = true;
            Feedback.Duck(true, mute: true);
            Debug.Log($"[Untangle] Ad (placeholder) · {placement}");
            var ad = UnityEngine.Object.Instantiate(App.I.Prefabs.adOverlay, App.I.Overlay);
            ad.name = "Ad · " + placement;
            ad.transform.SetAsLastSibling();
            var root = ad.gameObject;
            var g = ad.group; g.alpha = 0;
            ad.close.gameObject.SetActive(false);
            ad.countdown.text = "";
            Tw.Fade(g, 1, 0.2f).SetUpdate(true);

            float left = PlaceholderSeconds;
            void Finish()
            {
                if (!Showing) return;
                Tw.Fade(g, 0, 0.2f).SetUpdate(true).OnComplete(() =>
                {
                    if (root) UnityEngine.Object.Destroy(root);
                    Showing = false;
                    Feedback.Duck(false);
                    onDone?.Invoke();
                });
            }
            void TickDown()
            {
                if (!root) { Showing = false; Feedback.Duck(false); return; }
                if (left > 0) { ad.countdown.text = $"Closes in {Mathf.CeilToInt(left)}"; left -= 1f; DG.Tweening.DOVirtual.DelayedCall(1f, TickDown, true); return; }
                ad.countdown.text = "";
                ad.close.gameObject.SetActive(true);
                UI.Bind(ad.close, Finish);
            }
            TickDown();
        }
    }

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
