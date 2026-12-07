using System;
using DG.Tweening;
using TMPro;
using Untangle.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Meta
{
    /// Figma colours used by the meta screens that the game palette doesn't have yet (Block / Meta components).
    public static class MetaColors
    {
        public static readonly Color MintTile = Palette.Hex("E3F6F0");        // Day Tile · Claimed fill
        public static readonly Color MintTileLine = Palette.Hex("B7E8D9");    // Day Tile · Claimed border
        public static readonly Color MintCardShadow = Palette.Hex("BFEBDD");  // Goal Card · Claimable drop
        public static readonly Color GoldShadow = Palette.Hex("F2C46B");      // medal disc drop
        public static readonly Color Gold = Palette.Coin;                     // FFC94A
        public static readonly Color Red = Palette.WireRed;                   // count dot FF5A6E
        public static readonly Color WhiteGlass = new Color(1, 1, 1, 0.28f);  // tags on the Starter Pack
    }

    /// Sprites and text for rewards.
    public static class MetaArt
    {
        public static Sprite RewardIcon(string type) => Art.Get(type switch
        {
            RewardType.Coins => "icon_coin",
            RewardType.Diamonds => "icon_diamond",
            RewardType.Undo => "icon_undo",
            RewardType.Hint => "icon_hint",
            RewardType.Eraser => "icon_eraser",
            _ => "icon_gift",
        });

        public static Sprite Icon(string key) => Art.Get(MetaIcon.Sprite(key));

        /// "1,000" for currency, "×3" for tools.
        public static string Amount(Reward r) => RewardType.IsTool(r.type) ? "×" + r.amount : r.amount.ToString("#,0");

        public static bool IsCurrency(string type) => type == RewardType.Coins || type == RewardType.Diamonds;
    }

    /// Motion helpers for the A29-A34 specs. Spring curves are Figma's own samples (get_motion_context), so the
    /// overshoot matches the prototype instead of an approximation.
    public static class MetaMotion
    {
        /// Figma spring "bounce 0.25" (rail slide-in, pulses, tier slide).
        public static readonly AnimationCurve Spring = Sampled(new[]
        {
            0f, 0.0188f, 0.0679f, 0.1374f, 0.2195f, 0.308f, 0.3978f, 0.4856f, 0.5686f, 0.6452f, 0.7142f, 0.7753f, 0.8283f, 0.8735f,
            0.9113f, 0.9423f, 0.9671f, 0.9866f, 1.0014f, 1.0123f, 1.0198f, 1.0247f, 1.0274f, 1.0283f, 1.0281f, 1.0268f, 1.025f,
            1.0227f, 1.0202f, 1.0177f, 1.0152f, 1.0128f, 1.0106f, 1.0085f, 1.0068f, 1.0052f, 1.0039f, 1.0028f, 1.0018f, 1.0011f,
            1.0005f, 1f, 0.9997f, 0.9995f, 0.9993f, 0.9992f, 0.9992f, 0.9992f, 0.9992f, 0.9993f, 1f,
        });

        /// Figma "bouncy" (red dots pop, -70% badge, day tile settle).
        public static readonly AnimationCurve Bouncy = Sampled(new[]
        {
            0f, 0.0985f, 0.342f, 0.6483f, 0.9442f, 1.1767f, 1.3179f, 1.364f, 1.3302f, 1.2427f, 1.1314f, 1.0233f, 0.9377f, 0.8853f,
            0.8675f, 0.8791f, 0.9105f, 0.9509f, 0.9904f, 1.0219f, 1.0414f, 1.0482f, 1.0443f, 1.033f, 1.0183f, 1.0039f, 0.9923f,
            0.9851f, 0.9825f, 0.9838f, 0.9878f, 0.9932f, 0.9984f, 1.0027f, 1.0054f, 1.0064f, 1.0059f, 1.0045f, 1.0025f, 1.0006f,
            0.9991f, 0.9981f, 0.9977f, 0.9978f, 0.9983f, 0.9991f, 0.9998f, 1.0003f, 1.0007f, 1.0008f, 1f,
        });

        static AnimationCurve Sampled(float[] v)
        {
            var keys = new Keyframe[v.Length];
            for (int i = 0; i < v.Length; i++) keys[i] = new Keyframe(i / (float)(v.Length - 1), v[i]);
            var c = new AnimationCurve(keys);
            for (int i = 0; i < keys.Length; i++) c.SmoothTangents(i, 0);
            return c;
        }

        /// Rows rise 14px and fade in, one after another (shared rule). Each row animates its "Body" child, so the
        /// layout group that positions the row is never fought.
        public static void RiseIn(RectTransform content, object owner, float start, float step = 0.06f, float rise = 14f, float duration = 0.3f)
        {
            int k = 0;
            foreach (RectTransform row in content)
            {
                if (!row.gameObject.activeSelf) continue;
                var body = Body(row);
                var g = UI.Group(body.gameObject);
                body.DOKill(); DOTween.Kill(g);
                g.alpha = 0;
                body.anchoredPosition = new Vector2(0, -rise);
                float d = start + k++ * step;
                Tw.Anchor(body, Vector2.zero, duration).SetDelay(d).SetEase(Ease.OutCubic).SetTarget(owner);
                Tw.Fade(g, 1, duration * 0.85f).SetDelay(d).SetEase(Ease.OutCubic).SetTarget(owner);
            }
        }

        public static RectTransform Body(RectTransform row) => row.Find("Body") is RectTransform b ? b : row;

        /// Shows a row at rest (no animation), e.g. after a tween was killed.
        public static void Settle(RectTransform content)
        {
            foreach (RectTransform row in content)
            {
                var body = Body(row);
                body.DOKill();
                body.anchoredPosition = Vector2.zero;
                UI.Group(body.gameObject).alpha = 1;
            }
        }
    }

    /// Reward flights (shared rule): 5-6 icons (24px) fly from the source to the matching pill, 60ms apart, 550ms each:
    /// a 30px hop, then ease-in to the pill. The pill bumps to 1.14 on arrival and swaps its number.
    public static class RewardFlight
    {
        public static void Fly(RectTransform from, CurrencyPill pill, bool diamonds, int count = 5, Action arrived = null)
        {
            if (from == null || pill == null || App.I == null) { arrived?.Invoke(); return; }
            var overlay = App.I.Overlay;
            float scale = App.I.ScaleFactor;
            Vector3 start = from.position, end = pill.IconPos;
            for (int i = 0; i < count; i++)
            {
                var icon = UI.Icon(overlay, "Reward", diamonds ? "icon_diamond" : "icon_coin", 24);
                var rt = icon.rectTransform;
                rt.position = start + new Vector3(UnityEngine.Random.Range(-14f, 14f), UnityEngine.Random.Range(-8f, 8f), 0) * scale;
                Vector3 a = rt.position, hop = a + Vector3.up * 30f * scale;
                bool last = i == count - 1;
                icon.color = new Color(1, 1, 1, 0);
                DOTween.Sequence()
                    .AppendInterval(i * 0.06f)
                    .Append(Tw.Fade(icon, 1, 0.08f))
                    .Join(DOTween.To(() => 0f, t => rt.position = Vector3.Lerp(a, hop, t), 1f, 0.16f).SetEase(Ease.OutQuad))
                    .Append(DOTween.To(() => 0f, t => rt.position = Vector3.LerpUnclamped(hop, end, t), 1f, 0.39f).SetEase(Ease.InQuad))
                    .OnComplete(() =>
                    {
                        if (rt) UnityEngine.Object.Destroy(rt.gameObject);
                        Feedback.Play(Cue.Coin, 0.5f);
                        if (last) arrived?.Invoke();
                    });
            }
        }

        /// Holds the pill's number, runs grant() (which changes the save), flies the icons, then shows the new number.
        public static void Grant(RectTransform from, CurrencyPill pill, bool diamonds, Action grant, int count = 5)
        {
            if (pill != null) pill.Hold();
            try { grant(); }
            finally { Fly(from, pill, diamonds, count, () => { if (pill != null) pill.Release(); }); }
        }
    }

    /// A31 spending from a pill: the pill dips to 0.9 and swaps its number, a blue "-N" floats under it.
    public static class SpendFlash
    {
        public static void Play(CurrencyPill pill, int amount, bool diamonds)
        {
            if (pill == null || App.I == null) return;
            Feedback.Play(Cue.Spend);
            pill.transform.DOKill();
            DOTween.Sequence().SetTarget(pill.transform)
                .Append(pill.transform.DOScale(0.9f, 0.1f).SetEase(Ease.OutCubic))
                .Append(pill.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack));
            float s = App.I.ScaleFactor;
            var t = UI.Txt(App.I.Overlay, "-" + amount, 15, diamonds ? Palette.Hex("4FA8E8") : Palette.WireRed, Fonts.Title);
            var rt = t.rectTransform;
            rt.position = pill.transform.position + new Vector3(0, -26f * s, 0);
            DOTween.Sequence().Append(rt.DOMoveY(rt.position.y - 18 * s, 0.8f).SetEase(Ease.OutCubic))
                .Join(Tw.Fade(t, 0, 0.8f).SetEase(Ease.InQuad))
                .OnComplete(() => { if (rt) UnityEngine.Object.Destroy(rt.gameObject); });
        }
    }

    /// Free coins video button, shared by 31 · Shop and 17b · Need coins: green with the ad icon when a video can be
    /// claimed, grey with the clock and "2:41" during the cooldown (icon + "+50" fade to 45%). Call often (4x a second).
    public static class FreeCoinsButton
    {
        public const float Tick = 0.25f;

        /// state: -1 unknown, 0 waiting, 1 ready. The pill pops when the wait ends while it's on screen.
        public static void Show(PricePill pill, CanvasGroup content, ref int state)
        {
            var m = MetaService.Model;
            if (m == null) { pill.Set(PricePill.Kind.Locked); state = -1; return; }
            var wait = m.FreeCoinsWait;
            bool ready = wait == TimeSpan.Zero;
            if (ready)
            {
                if (state != 1) { pill.Set(PricePill.Kind.Free); pill.IconOnly("icon_ad"); }
                if (state == 0) Tw.Pop(pill.transform, 1.15f, 0.3f);
            }
            else pill.Set(PricePill.Kind.Wait, MetaText.Countdown(wait));
            if (content != null) content.alpha = ready ? 1f : 0.45f;
            state = ready ? 1 : 0;
        }
    }

    /// Small text helpers shared by the meta screens.
    public static class MetaText
    {
        public static string Clock(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
        }

        /// "2:41" for short waits (free video cooldown). Rounds up, so it reads 0:01 until the moment it ends.
        public static string Countdown(TimeSpan t)
        {
            int s = t <= TimeSpan.Zero ? 0 : (int)Math.Ceiling(t.TotalSeconds);
            return $"{s / 60}:{s % 60:00}";
        }

        /// "7h 42m", or "42m" in the last hour.
        public static string Short(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes}m" : $"{Math.Max(1, t.Minutes)}m";
        }

        public static void Fit(TMP_Text t)
        {
            if (t == null) return;
            var rt = t.rectTransform;
            rt.sizeDelta = new Vector2(t.GetPreferredValues(t.text).x, rt.sizeDelta.y);
        }
    }
}
