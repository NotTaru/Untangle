using System;
using Untangle.Game;
using UnityEngine;

namespace Untangle.Meta
{
    /// The meta save: MetaState as JSON on its own PlayerPrefs key (MetaFiles.SaveKey). A broken save starts fresh
    /// instead of throwing. The game save (untangle.save.v1) is only touched through GameWallet (coins / diamonds).
    public static class MetaSave
    {
        public static MetaState Load()
        {
            string json = PlayerPrefs.GetString(MetaFiles.SaveKey, "");
            if (string.IsNullOrEmpty(json)) return new MetaState();
            try { return JsonUtility.FromJson<MetaState>(json) ?? new MetaState(); }
            catch (Exception e) { Debug.LogWarning("[Untangle] Meta save unreadable, starting fresh: " + e.Message); return new MetaState(); }
        }

        public static void Store(MetaState s)
        {
            PlayerPrefs.SetString(MetaFiles.SaveKey, JsonUtility.ToJson(s));
            PlayerPrefs.Save();
        }
    }

    /// The three sheet tabs from Resources/Meta (written by Untangle > Meta > Pull From Google Sheet).
    /// Rows that fail the checks are skipped and listed once as a warning; the rest still load.
    public static class MetaData
    {
        public static Catalog Load()
        {
            var c = Catalog.Build(Read<AchievementTable>(MetaFiles.Achievements), Read<QuestTable>(MetaFiles.Quests), Read<LoginTable>(MetaFiles.Login));
            if (!c.Ok) Debug.LogWarning("[Untangle] Meta data: some rows were skipped\n" + string.Join("\n", c.errors));
            return c;
        }

        static T Read<T>(string resource) where T : new()
        {
            var ta = Resources.Load<TextAsset>(resource);
            if (ta == null) { Debug.LogWarning("[Untangle] Missing meta data Resources/" + resource + ".json"); return new T(); }
            try { return JsonUtility.FromJson<T>(ta.text) ?? new T(); }
            catch (Exception e) { Debug.LogWarning($"[Untangle] Resources/{resource}.json: {e.Message}"); return new T(); }
        }
    }

    /// Coins and diamonds live in the game save. Meta adds rewards and spends shop prices through here.
    public sealed class GameWallet : IWallet
    {
        public int Coins => Save.Data.coins;
        public int Diamonds => Save.Data.diamonds;

        // Meta rewards (quests, awards, daily, free coins, shop packs) and shop prices; the wallet isn't told which.
        public void Add(bool diamonds, int amount) => Save.Earn(diamonds, amount, "meta");

        public bool TrySpend(bool diamonds, int amount) => Save.Spend(diamonds, amount, "meta_shop");
    }
}
