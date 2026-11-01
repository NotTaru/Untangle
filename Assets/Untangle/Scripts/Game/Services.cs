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
        public bool sound = true, music = false, vibration = true;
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

    /// Sound and vibration hooks. Drop AudioClips named after each cue into Resources/Audio and they play automatically.
    /// Haptics are logged only; plug in a vibration plugin (e.g. Nice Vibrations) inside Haptic().
    public static class Feedback
    {
        static AudioSource source;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { source = null; clips.Clear(); }

        public static void Init(GameObject host) { source = host.AddComponent<AudioSource>(); source.playOnAwake = false; }

        public static void Play(string cue, float volume = 1f)
        {
            if (!Save.Data.sound || source == null) return;
            if (!clips.TryGetValue(cue, out var clip)) clips[cue] = clip = Resources.Load<AudioClip>("Audio/" + cue);
            if (clip != null) source.PlayOneShot(clip, volume);
        }

        public static void Haptic(string kind)
        {
            if (!Save.Data.vibration) return;
#if UNITY_ANDROID || UNITY_IOS
            if (kind == "error" || kind == "success") Handheld.Vibrate();
#endif
        }

        public static void Tap() => Play("tap", 0.6f);
    }

    /// Interstitial ads. Placeholder for now: shows a fake full-screen ad with a short countdown.
    /// To plug in a real SDK (LevelPlay, AdMob...), replace the body of ShowInterstitial and call onDone when the ad closes or fails.
    public static class AdService
    {
        public static bool Showing { get; private set; }
        public const float PlaceholderSeconds = 3f;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Showing = false;

        public static void ShowInterstitial(string placement, Action onDone)
        {
            if (Showing || App.I == null) { onDone?.Invoke(); return; }
            Showing = true;
            Debug.Log($"[Untangle] Ad (placeholder) · {placement}");
            var app = App.I;
            var root = UI.Stretch(UI.Rect(app.Overlay, "Ad · " + placement));
            root.SetAsLastSibling();
            var bg = UI.Img(root, "Backdrop", Art.Get("ui_round"), new Color(0.1f, 0.08f, 0.08f, 0.96f), 0, 0, true);
            bg.type = UnityEngine.UI.Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 100;
            UI.Stretch(bg.rectTransform, -400, -400, -400, -400);
            var tag = UI.Txt(root, "AD", 14, Palette.Coin, Fonts.Heavy);
            UI.Center(tag.rectTransform, 0, 60, 200, 20);
            var title = UI.Txt(root, "Placeholder ad", 28, Color.white, Fonts.Title);
            UI.Center(title.rectTransform, 0, 22, 300, 40);
            var count = UI.Txt(root, "", 15, new Color(1, 1, 1, 0.7f), Fonts.Body);
            UI.Center(count.rectTransform, 0, -20, 300, 24);
            var g = UI.Group(root.gameObject); g.alpha = 0;
            Tw.Fade(g, 1, 0.2f).SetUpdate(true);

            float left = PlaceholderSeconds;
            void Finish()
            {
                if (!Showing) return;
                Tw.Fade(g, 0, 0.2f).SetUpdate(true).OnComplete(() =>
                {
                    if (root) UnityEngine.Object.Destroy(root.gameObject);
                    Showing = false;
                    onDone?.Invoke();
                });
            }
            void TickDown()
            {
                if (!root) { Showing = false; return; }
                if (left > 0) { count.text = $"Closes in {Mathf.CeilToInt(left)}"; left -= 1f; DG.Tweening.DOVirtual.DelayedCall(1f, TickDown, true); return; }
                count.text = "";
                var close = UI.IconButton(root, "icon_close", Finish, 44, "Close ad");
                var rt = (RectTransform)close.transform; rt.anchorMin = rt.anchorMax = new Vector2(1, 1); rt.anchoredPosition = new Vector2(-46, -60);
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
