using System;
using DG.Tweening;
using UnityEngine;

namespace Untangle.Game
{
    /// Placeholder store: sheets are real, purchases are not wired to IAP yet.
    public static class Shop
    {
        /// "Need more diamonds" when need > 0, otherwise the neutral "Get diamonds" sheet (Diamond Pill +).
        public static void OpenDiamonds(string what, int cost = 0)
        {
            var app = App.I;
            bool need = cost > 0;
            var s = app.OpenSheet(app.Prefabs.diamonds);
            DOTween.Sequence().SetDelay(0.3f).Append(s.gem.DOScale(1.2f, 0.15f)).Append(s.gem.DOScale(1f, 0.2f).SetEase(Ease.OutBack))
                .Append(s.gem.DOPunchRotation(new Vector3(0, 0, 10), 0.4f, 8));
            s.title.text = need ? "Need more diamonds" : "Get diamonds";
            s.line.text = need ? $"{what} costs {cost} · You have {Save.Data.diamonds}" : "Use diamonds for Eraser and seasonal themes";
            s.packTemplate.gameObject.SetActive(false);
            for (int i = 0; i < Economy.DiamondPacks.Length; i++)
            {
                var (amount, price, best) = Economy.DiamondPacks[i];
                var row = UnityEngine.Object.Instantiate(s.packTemplate, s.packTemplate.transform.parent);
                row.name = $"Pack · {amount}";
                row.gameObject.SetActive(true);
                row.amount.text = amount.ToString();
                row.price.text = price;
                row.bestTag.SetActive(best);
                row.priceBg.color = best ? Palette.Pink : Color.white;
                row.price.color = best ? Color.white : Palette.Text;
                if (best) row.priceBg.rectTransform.DOScale(1.06f, 0.6f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetDelay(1f);
                UI.Bind(row.buy, () => app.Toast("Store not connected yet (placeholder)"));
                // packs slide in from the right with 80ms stagger
                var to = new Vector2(0, -(s.firstPackY + i * s.packStep + row.rt.sizeDelta.y / 2f));
                row.rt.anchoredPosition = to + new Vector2(420, 0);
                Tw.Anchor(row.rt, to, 0.4f).SetDelay(0.15f + i * 0.08f).SetEase(Ease.OutCubic);
            }
        }

        public static void NeedCoins(string what, int cost)
        {
            var s = App.I.OpenSheet(App.I.Prefabs.needCoins);
            Tw.Pop(s.coin, 1.2f, 0.35f).SetDelay(0.3f);
            s.line.text = $"{what} costs {cost} · You have {Save.Data.coins}";
            s.tip.text = $"Clear a new level to earn +{Economy.FirstWinCoins} coins. Undo still works for {Economy.UndoCost}.";
        }
    }

    /// "New mechanic" popup shown on the first level of each chapter.
    public static class MechanicIntro
    {
        /// Not a mechanic: the drop rule, explained the first time a drop is refused (GameScreen.OnMoveRefused).
        public const string BlockedRule = "blocked";

        /// Keys of the illustrations baked into Mechanic Intro.prefab, in display order.
        public static readonly string[] Keys = { "sleepingMochi", "switch", "sleepy", "twins", "blocked", "thin" };

        public static (string title, string body, string leftLabel, string rightLabel) Copy(string key) => key switch
        {
            "sleepingMochi" => ("Sleepy Mochi", "Mochi naps on a cushion. Don't let any wire lie on it. Each wire on a cushion counts as a crossing.", "Around Mochi", "On Mochi = +1"),
            "switch" => ("Switch", "Put any yarn ball on the switch. It stays pressed, and the grey yarn its thread points to wakes up and can move.", "Press the switch", "The lock opens"),
            "sleepy" => ("Sleepy yarn", "The number shows how many moves this yarn has left. When it reaches 0, the yarn falls asleep and stays where it is.", "1 move left", "Then it naps for good"),
            "twins" => ("Twin yarn", "Twins are tied by a thin thread. Drag one and the other copies the move. If the partner's spot isn't free, neither moves.", "Drag one, both move", "Partner blocked = no move"),
            "blocked" => ("Keep wires clear", "Wires can't pass through a yarn ball, and a ball can't sit on a wire. Circles where that would happen show a red X.", "Around the ball", "Through a ball = no"),
            "thin" => ("Thin slot", "A yarn on a lace slot looks nervous: it can stay as long as it likes, but once it moves off, the lace tears and the slot is gone.", "Nervous, but safe", "Leave it, the lace tears"),
            _ => (null, null, null, null),
        };

        public static bool Has(string key) => !string.IsNullOrEmpty(key) && Copy(key).title != null;

        public static void Show(string key, Action onDone)
        {
            var (title, body, l, r) = Copy(key);
            if (title == null) { onDone?.Invoke(); return; }
            var s = App.I.OpenSheet(App.I.Prefabs.mechanicIntro);
            s.Fill(key, title, body, l, r);
            s.Sheet.onClosed = onDone;
        }
    }
}
