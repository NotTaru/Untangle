using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using Untangle.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Untangle.EditorTools
{
    /// One-time migration: rebuilds the UI that App/UIKit used to build at runtime, but as prefabs and a hand-editable Main.unity.
    /// Every layout number below is the one the runtime code used (Figma 390 x 844 frames).
    /// Running it again OVERWRITES the prefabs (and any hand edits made to them since).
    public static class UIBaker
    {
        const string Root = "Assets/Untangle/Prefabs";
        const string Widgets = Root + "/Widgets", Board = Root + "/Board", Sheets = Root + "/Sheets", Screens = Root + "/Screens";

        [MenuItem("Untangle/Migration/Bake UI Prefabs + Main Scene")]
        public static void BakeMenu()
        {
            if (!EditorUtility.DisplayDialog("Bake UI", "Rebuild every UI prefab under Assets/Untangle/Prefabs and the UI in Main.unity?\nHand edits to those prefabs will be lost.", "Bake", "Cancel")) return;
            Bake();
        }

        public static string Bake()
        {
            var log = new System.Text.StringBuilder();
            foreach (var d in new[] { Root, Widgets, Board, Sheets, Screens }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene("Assets/Untangle/Scenes/Main.unity");

            var p = new Prefabs();
            BakeWidgets(p);
            BakeBoard(p);
            BakeSheets(p);
            BakeScreens(p);

            var ui = AssetDatabase.LoadAssetAtPath<UIPrefabs>(Root + "/UIPrefabs.asset");
            if (ui == null) { ui = ScriptableObject.CreateInstance<UIPrefabs>(); AssetDatabase.CreateAsset(ui, Root + "/UIPrefabs.asset"); }
            ui.pause = p.pause; ui.settings = p.settings; ui.outOfMoves = p.outOfMoves; ui.win = p.win;
            ui.needCoins = p.needCoins; ui.diamonds = p.diamonds; ui.mechanicIntro = p.intro;
            ui.toast = p.toast; ui.adOverlay = p.ad;
            ui.yarn = p.yarn; ui.slotNormal = p.slotNormal; ui.slotSwitch = p.slotSwitch; ui.slotThin = p.slotThin; ui.wire = p.wire; ui.obstacle = p.obstacle;
            EditorUtility.SetDirty(ui);

            BakeScene(p, ui);
            AssetDatabase.SaveAssets();
            log.AppendLine("Baked UI prefabs and Main.unity");
            return log.ToString();
        }

        class Prefabs
        {
            public PillButton primary, secondary, mint;
            public GameObject iconButton;
            public CurrencyPill coinPill, diamondPill;
            public StatChip statChip, statChipProgress;
            public ToolButton tool;
            public SettingsToggle toggle;
            public LevelTile tile;
            public ToastView toast;
            public AdOverlay ad;
            public WireView wire;
            public YarnView yarn;
            public SlotView slotNormal, slotSwitch, slotThin;
            public ObstacleView obstacle;
            public SheetView frameBottom, frameCenter;
            public PauseSheet pause; public SettingsSheet settings; public OutOfMovesSheet outOfMoves; public WinSheet win;
            public NeedCoinsSheet needCoins; public DiamondsSheet diamonds; public MechanicIntroSheet intro;
            public HomeScreen home; public LevelSelectScreen levelSelect; public HowToPlayScreen howTo; public GameScreen game;
            public Material logo;
        }

        // =========================================================================== helpers

        static RectTransform NewRoot(string name)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            return (RectTransform)go.transform;
        }

        static T Save<T>(RectTransform temp, string path) where T : Component
        {
            var asset = PrefabUtility.SaveAsPrefabAsset(temp.gameObject, path, out bool ok);
            Object.DestroyImmediate(temp.gameObject);
            if (!ok || asset == null) throw new Exception("Could not save " + path);
            var c = asset.GetComponent<T>();
            if (c == null) throw new Exception(path + " has no " + typeof(T).Name);
            return c;
        }

        static GameObject SaveGo(RectTransform temp, string path)
        {
            var asset = PrefabUtility.SaveAsPrefabAsset(temp.gameObject, path, out bool ok);
            Object.DestroyImmediate(temp.gameObject);
            if (!ok) throw new Exception("Could not save " + path);
            return asset;
        }

        static T Inst<T>(T prefab, Transform parent) where T : Component
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, parent);
            return go.GetComponent<T>();
        }

        static RectTransform InstGo(GameObject prefab, Transform parent) => (RectTransform)((GameObject)PrefabUtility.InstantiatePrefab(prefab, parent)).transform;

        /// Sets [SerializeField] private fields by name; throws on a typo so a bad bake never goes unnoticed.
        static void Set(Object target, params object[] pairs)
        {
            var so = new SerializedObject(target);
            for (int i = 0; i < pairs.Length; i += 2)
            {
                string name = (string)pairs[i];
                var prop = so.FindProperty(name) ?? throw new Exception($"{target.GetType().Name} has no field '{name}'");
                switch (pairs[i + 1])
                {
                    case Object o: prop.objectReferenceValue = o; break;
                    case null: prop.objectReferenceValue = null; break;
                    case bool b: prop.boolValue = b; break;
                    case int n: if (prop.propertyType == SerializedPropertyType.Enum) prop.enumValueIndex = n; else prop.intValue = n; break;
                    case float f: prop.floatValue = f; break;
                    case string s: prop.stringValue = s; break;
                    case Vector2 v: prop.vector2Value = v; break;
                    default: throw new Exception("Unsupported value for " + name);
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static RectTransform At(RectTransform rt, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h); rt.anchoredPosition = new Vector2(0, -(y + h / 2f));
            return rt;
        }

        static RectTransform TopLeft(RectTransform rt, Vector2 p) { rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.anchoredPosition = new Vector2(p.x, -p.y); return rt; }

        /// Figma card: optional solid drop shadow (offset down), optional 2px border, fill. Children: Shadow, Border, Fill.
        struct CardParts { public RectTransform root; public Image shadow, border, fill; }
        static CardParts Card(Transform parent, string name, Vector2 size, float radius, Color fill, Color? border = null, float borderW = 2f, Color? shadow = null, float shadowY = 0f, bool raycast = false)
        {
            var root = parent != null ? UI.Rect(parent, name) : NewRoot(name);
            root.sizeDelta = size;
            var c = new CardParts { root = root };
            if (shadow.HasValue) { c.shadow = UI.Round(root, "Shadow", shadow.Value, radius); UI.Stretch(c.shadow.rectTransform, 0, shadowY, 0, -shadowY); }
            if (border.HasValue)
            {
                c.border = UI.Round(root, "Border", border.Value, radius); UI.Stretch(c.border.rectTransform);
                c.fill = UI.Round(root, "Fill", fill, Mathf.Max(1f, radius - borderW)); UI.Stretch(c.fill.rectTransform, borderW, borderW, borderW, borderW);
            }
            else { c.fill = UI.Round(root, "Fill", fill, radius); UI.Stretch(c.fill.rectTransform); }
            c.fill.raycastTarget = raycast;
            return c;
        }

        static TMP_Text Spaced(TMP_Text t, float em100) { t.characterSpacing = em100; return t; }

        static PillButton Pill(Prefabs p, Transform parent, string label, UI.Style style, float fontSize = 20, string name = null)
        {
            var src = style == UI.Style.Primary ? p.primary : style == UI.Style.Mint ? p.mint : p.secondary;
            var b = Inst(src, parent);
            b.name = name ?? label;
            b.Label.text = label;
            b.Label.fontSize = fontSize;
            return b;
        }

        static Button IconBtn(Prefabs p, Transform parent, string icon, float size, string name)
        {
            var rt = InstGo(p.iconButton, parent);
            rt.name = name;
            rt.sizeDelta = new Vector2(size, size);
            var ic = rt.Find("Icon").GetComponent<Image>();
            ic.sprite = Art.Get(icon);
            ic.rectTransform.sizeDelta = new Vector2(size * 0.5f, size * 0.5f);
            return rt.GetComponent<Button>();
        }

        static Image Scrim(RectTransform parent, out Button button)
        {
            var s = UI.Img(parent, "Scrim", Art.Get("ui_round"), Palette.Scrim, 0, 0, true);
            s.type = Image.Type.Sliced; s.pixelsPerUnitMultiplier = 100;
            UI.Stretch(s.rectTransform, -400, -400, -400, -400);
            button = s.gameObject.AddComponent<Button>(); button.transition = Selectable.Transition.None;
            return s;
        }

        // not "??": GetComponent returns a fake-null Unity object in the editor
        static CanvasGroup Group(GameObject go) { var g = go.GetComponent<CanvasGroup>(); return g != null ? g : go.AddComponent<CanvasGroup>(); }

        // =========================================================================== widgets

        static void BakeWidgets(Prefabs p)
        {
            // ---- Figma "Button": 58 tall pill, 5px solid bottom shadow, label Fredoka 20. Primary is the base; Secondary, Mint are variants.
            {
                var c = Card(null, "Button", new Vector2(342, 58), 29, Palette.Pink, Palette.Pink, 2, Palette.PinkShadow, 5, true);
                var label = UI.Txt(c.fill.transform, "Button", 20, Color.white, Fonts.Title, TextAnchor.MiddleCenter, "Label");
                UI.Stretch(label.rectTransform);
                var b = c.root.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.targetGraphic = c.fill;
                var sink = c.root.gameObject.AddComponent<PressSink>(); sink.faces = new[] { c.border.rectTransform, c.fill.rectTransform };
                var pb = c.root.gameObject.AddComponent<PillButton>();
                Set(pb, "button", b, "face", c.fill.rectTransform, "label", label);
                p.primary = Save<PillButton>(c.root, Widgets + "/Button Primary.prefab");
            }
            PillButton Variant(string name, Color fill, Color border, Color shadow, Color text)
            {
                var b = (PillButton)PrefabUtility.InstantiatePrefab(p.primary);
                b.transform.Find("Shadow").GetComponent<Image>().color = shadow;
                b.transform.Find("Border").GetComponent<Image>().color = border;
                b.Face.GetComponent<Image>().color = fill;
                b.Label.color = text;
                return Save<PillButton>((RectTransform)b.transform, Widgets + $"/Button {name}.prefab");
            }
            p.secondary = Variant("Secondary", Color.white, Palette.Border, Palette.Shadow, Palette.Text);
            p.mint = Variant("Mint", Palette.Mint, Palette.Mint, Palette.MintShadow, Color.white);

            // ---- Figma "Icon Button": 48 rounded square (r16), 2px border, 4px shadow, 24px icon
            {
                var c = Card(null, "Icon Button", new Vector2(48, 48), 16, Color.white, Palette.Border, 2, Palette.Shadow, 4, true);
                UI.Icon(c.root, "Icon", "icon_pause", 24);
                var b = c.root.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.targetGraphic = c.fill;
                c.root.gameObject.AddComponent<PressScale>().pressed = 0.88f;   // A7: header button presses to 0.88
                p.iconButton = SaveGo(c.root, Widgets + "/Icon Button.prefab");
            }

            // ---- Figma "Coin Pill" / "Diamond Pill": white, 2px border, r20, icon 26, Fredoka 17, round add button 26
            CurrencyPill PillAsset(bool diamond)
            {
                float w = diamond ? 98 : 86;
                var c = Card(null, diamond ? "Diamond Pill" : "Coin Pill", new Vector2(w, 40), 20, Color.white, Palette.Border, 2, null, 0, true);
                var icon = UI.Icon(c.root, "Icon", diamond ? "icon_diamond" : "icon_coin", 26);
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0, 0.5f);
                icon.rectTransform.anchoredPosition = new Vector2(21, 0);
                var label = UI.Txt(c.root, "1,250", 17, Palette.Text, Fonts.Title, TextAnchor.MiddleLeft, "Value");
                label.rectTransform.anchorMin = new Vector2(0, 0); label.rectTransform.anchorMax = new Vector2(1, 1);
                label.rectTransform.offsetMin = new Vector2(40, 0); label.rectTransform.offsetMax = new Vector2(diamond ? -36 : -6, 0);
                Button plus = null;
                if (diamond)
                {
                    var pl = UI.Circle(c.root, "Add", Palette.Diamond, 26, true);
                    pl.rectTransform.anchorMin = pl.rectTransform.anchorMax = new Vector2(1, 0.5f);
                    pl.rectTransform.anchoredPosition = new Vector2(-21, 0);
                    var pi = UI.Icon(pl.transform, "Icon", "icon_plus", 16); pi.color = Color.white;
                    plus = UI.Button(pl, null);
                }
                var cp = c.root.gameObject.AddComponent<CurrencyPill>();
                cp.diamond = diamond;
                Set(cp, "label", label, "icon", icon.rectTransform, "plus", plus);
                return Save<CurrencyPill>(c.root, Widgets + (diamond ? "/Diamond Pill.prefab" : "/Coin Pill.prefab"));
            }
            p.coinPill = PillAsset(false);
            p.diamondPill = PillAsset(true);

            // ---- Figma "Stat Chip": 165 x 73, r18, 2px border, label 11 (tracking 0.08em) over a Fredoka 28 value, left-aligned
            {
                var c = Card(null, "Stat Chip", new Vector2(165, 73), 18, Color.white, Palette.Border, 2);
                var label = Spaced(UI.Txt(c.root, "LABEL", 11, Palette.TextSoft, Fonts.Heavy, TextAnchor.UpperLeft, "Label"), 8);
                var lrt = label.rectTransform; lrt.anchorMin = lrt.anchorMax = lrt.pivot = new Vector2(0, 1); lrt.anchoredPosition = new Vector2(18, -12); lrt.sizeDelta = new Vector2(130, 15);
                var value = UI.Txt(c.root, "0", 28, Palette.Text, Fonts.Title, TextAnchor.UpperLeft, "Value");
                var vrt = value.rectTransform; vrt.anchorMin = vrt.anchorMax = vrt.pivot = new Vector2(0, 1); vrt.anchoredPosition = new Vector2(18, -27); vrt.sizeDelta = new Vector2(100, 34);
                var chip = c.root.gameObject.AddComponent<StatChip>();
                Set(chip, "bg", c.fill, "border", c.border, "label", label, "value", value);
                p.statChip = Save<StatChip>(c.root, Widgets + "/Stat Chip.prefab");

                // Nov 4 progress bar (not in Figma): short bar on the right, beside the value
                var v = (StatChip)PrefabUtility.InstantiatePrefab(p.statChip);
                var root = (RectTransform)v.transform;
                var track = UI.Round(root, "Progress", Palette.Hex("F6E8E1"), 3);
                var trt = track.rectTransform; trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(1, 0);
                trt.sizeDelta = new Vector2(64, 6); trt.anchoredPosition = new Vector2(-16, 18);
                var fill = UI.Round(track.transform, "Fill", Palette.WireSolved, 3);
                var frt = fill.rectTransform; frt.anchorMin = frt.anchorMax = frt.pivot = new Vector2(0, 0.5f);
                frt.anchoredPosition = Vector2.zero; frt.sizeDelta = new Vector2(0, 6);
                Set(v, "barTrack", trt, "barFill", fill);
                p.statChipProgress = Save<StatChip>(root, Widgets + "/Stat Chip Progress.prefab");
            }

            // ---- Figma "Tool Button": 64 rounded square (r22), 5px shadow, 28px icon, cost badge on the top-right corner, label 14 below
            {
                var rt = NewRoot("Tool");
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0.5f, 1);
                rt.sizeDelta = new Vector2(64, 91);
                var sq = Card(rt, "Square", new Vector2(64, 64), 22, Color.white, Palette.Border, 2, Palette.Shadow, 5, true);
                sq.root.anchorMin = sq.root.anchorMax = sq.root.pivot = new Vector2(0.5f, 1); sq.root.anchoredPosition = Vector2.zero;
                var icon = UI.Icon(sq.root, "Icon", "icon_undo", 28);
                var badge = Card(sq.root, "Price", new Vector2(50, 24), 12, Palette.Coin, Color.white, 2);
                badge.root.anchorMin = badge.root.anchorMax = badge.root.pivot = new Vector2(0, 1); badge.root.anchoredPosition = new Vector2(34, 12);
                var badgeIcon = UI.Icon(badge.root, "Icon", "icon_coin", 16);
                badgeIcon.rectTransform.anchorMin = badgeIcon.rectTransform.anchorMax = new Vector2(0, 0.5f); badgeIcon.rectTransform.anchoredPosition = new Vector2(14, 0);
                var price = UI.Txt(badge.root, "20", 13, Palette.Text, Fonts.Heavy, TextAnchor.MiddleLeft, "Value");
                price.rectTransform.anchorMin = price.rectTransform.anchorMax = price.rectTransform.pivot = new Vector2(0, 0.5f);
                price.rectTransform.anchoredPosition = new Vector2(25, 0); price.rectTransform.sizeDelta = new Vector2(24, 18);
                var label = UI.Txt(rt, "Undo", 14, Palette.Text, Fonts.Heavy, TextAnchor.MiddleCenter, "Label");
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = new Vector2(0.5f, 1);
                label.rectTransform.anchoredPosition = new Vector2(0, -72); label.rectTransform.sizeDelta = new Vector2(80, 19);
                var button = sq.root.gameObject.AddComponent<Button>(); button.transition = Selectable.Transition.None; button.targetGraphic = sq.fill;
                sq.root.gameObject.AddComponent<PressScale>().pressed = 0.9f;   // A10: tool presses to 0.9
                var c = rt.gameObject.AddComponent<ToolButton>();
                Set(c, "button", button, "square", sq.fill, "squareBorder", sq.border, "squareShadow", sq.shadow, "icon", icon, "badge", badge.fill, "badgeBorder", badge.border,
                    "badgeIcon", badgeIcon, "price", price, "label", label, "group", Group(rt.gameObject));
                p.tool = Save<ToolButton>(rt, Widgets + "/Tool Button.prefab");
            }

            // ---- settings toggle (Figma 08 · Pause): white, 2px border, r20
            {
                var c = Card(null, "Toggle", new Vector2(106, 40), 20, Color.white, Palette.Border, 2, null, 0, true);
                var rt = c.root;
                var label = UI.Txt(rt, "Sound", 14, Palette.Text, Fonts.Heavy, TextAnchor.MiddleLeft, "Label");
                label.rectTransform.anchorMin = new Vector2(0, 0); label.rectTransform.anchorMax = new Vector2(1, 1); label.rectTransform.offsetMin = new Vector2(14, 0); label.rectTransform.offsetMax = Vector2.zero;
                var track = UI.Round(rt, "Track", Palette.Locked, 10);
                var trt = track.rectTransform; trt.anchorMin = trt.anchorMax = new Vector2(1, 0.5f); trt.sizeDelta = new Vector2(34, 20); trt.anchoredPosition = new Vector2(-27, 0);
                var knob = UI.Circle(trt, "Knob", Color.white, 16);
                knob.rectTransform.anchoredPosition = new Vector2(-7, 0);
                var button = rt.gameObject.AddComponent<Button>(); button.transition = Selectable.Transition.None; button.targetGraphic = c.fill;
                rt.gameObject.AddComponent<PressScale>();
                var t = rt.gameObject.AddComponent<SettingsToggle>();
                Set(t, "button", button, "label", label, "track", track, "knob", knob.rectTransform);
                p.toggle = Save<SettingsToggle>(rt, Widgets + "/Settings Toggle.prefab");
            }

            // ---- Figma "Level Tile": 54 rounded square (r18), 4px shadow; Current adds a 3px white border and a paw badge
            {
                var c = Card(null, "Level Tile", new Vector2(54, 54), 18, Palette.Mint, Palette.Mint, 3, Palette.MintShadow, 4, true);
                var rt = c.root; rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                var num = UI.Txt(rt, "01", 20, Color.white, Fonts.Title, TextAnchor.MiddleCenter, "Number"); UI.Stretch(num.rectTransform);
                var icon = UI.Icon(rt, "Lock", "icon_lock", 20); icon.color = new Color(1, 1, 1, 0.55f);
                var paw = Card(rt, "Paw badge", new Vector2(22, 22), 11, Palette.Coin, Color.white, 2);
                paw.root.anchorMin = paw.root.anchorMax = paw.root.pivot = new Vector2(0, 1); paw.root.anchoredPosition = new Vector2(37, 9);
                UI.Icon(paw.root, "Icon", "icon_paw", 14);
                var button = rt.gameObject.AddComponent<Button>(); button.transition = Selectable.Transition.None; button.targetGraphic = c.fill;
                rt.gameObject.AddComponent<PressScale>();
                var t = rt.gameObject.AddComponent<LevelTile>();
                t.shadow = c.shadow; t.border = c.border; t.bg = c.fill; t.num = num; t.icon = icon; t.paw = paw.root.gameObject; t.button = button;
                p.tile = Save<LevelTile>(rt, Widgets + "/Level Tile.prefab");
            }

            // ---- toast
            {
                var t = NewRoot("tmp");
                var bg = UI.Round(t, "Toast", Palette.Text, 17);
                var rt = bg.rectTransform; rt.SetParent(null, false); Object.DestroyImmediate(t.gameObject);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0); rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(160, 34); rt.anchoredPosition = new Vector2(0, 190);
                var text = UI.Txt(rt, "Toast", 14, Color.white, Fonts.Heavy, TextAnchor.MiddleCenter, "Text");
                text.rectTransform.sizeDelta = new Vector2(130, 30);
                var icon = UI.Icon(rt, "Icon", "icon_diamond", 18);
                icon.gameObject.SetActive(false);
                var c = rt.gameObject.AddComponent<ToastView>();
                Set(c, "text", text, "icon", icon, "group", Group(rt.gameObject));
                p.toast = Save<ToastView>(rt, Widgets + "/Toast.prefab");
            }

            // ---- placeholder ad
            {
                var rt = UI.Stretch(NewRoot("Ad Overlay"));
                var bg = UI.Img(rt, "Backdrop", Art.Get("ui_round"), new Color(0.1f, 0.08f, 0.08f, 0.96f), 0, 0, true);
                bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 100;
                UI.Stretch(bg.rectTransform, -400, -400, -400, -400);
                var tag = UI.Txt(rt, "AD", 14, Palette.Coin, Fonts.Heavy, TextAnchor.MiddleCenter, "Tag"); UI.Center(tag.rectTransform, 0, 60, 200, 20);
                var title = UI.Txt(rt, "Placeholder ad", 28, Color.white, Fonts.Title, TextAnchor.MiddleCenter, "Title"); UI.Center(title.rectTransform, 0, 22, 300, 40);
                var count = UI.Txt(rt, "Closes in 3", 15, new Color(1, 1, 1, 0.7f), Fonts.Body, TextAnchor.MiddleCenter, "Countdown"); UI.Center(count.rectTransform, 0, -20, 300, 24);
                var close = IconBtn(p, rt, "icon_close", 44, "Close ad");
                var crt = (RectTransform)close.transform; crt.anchorMin = crt.anchorMax = new Vector2(1, 1); crt.anchoredPosition = new Vector2(-46, -60);
                close.gameObject.SetActive(false);
                var c = rt.gameObject.AddComponent<AdOverlay>();
                c.group = Group(rt.gameObject); c.countdown = count; c.close = close;
                p.ad = Save<AdOverlay>(rt, Widgets + "/Ad Overlay.prefab");
            }
        }

        // =========================================================================== board pieces

        static void BakeBoard(Prefabs p)
        {
            // ---- wire: glow, body, dashed preview, dashed white core
            {
                var rt = NewRoot("Wire");
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 0.5f);
                rt.sizeDelta = new Vector2(100, 14);
                Image Bar(string name, float h)
                {
                    var img = UI.Img(rt, name, Art.Get("ui_wire"), Color.white);
                    var r = img.rectTransform; r.anchorMin = new Vector2(0, 0.5f); r.anchorMax = new Vector2(1, 0.5f);
                    r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(0, h); r.anchoredPosition = Vector2.zero;
                    return img;
                }
                var glow = Bar("Glow", 13f); var body = Bar("Body", 5f); var dash = Bar("Dash", 5f);
                dash.sprite = Art.Get("ui_wire_dash"); dash.type = Image.Type.Tiled; dash.pixelsPerUnitMultiplier = 6f;
                var core = Bar("Core", 1.6f);
                core.sprite = Art.Get("ui_wire_dash"); core.type = Image.Type.Tiled; core.pixelsPerUnitMultiplier = 7f;
                var w = rt.gameObject.AddComponent<WireView>();
                Set(w, "glow", glow, "body", body, "dash", dash, "core", core);
                w.SetStyle(WireStyle.Normal, false);
                p.wire = Save<WireView>(rt, Board + "/Wire.prefab");
            }

            // ---- yarn ball: 52px hit area, 40px visual
            {
                var rt = NewRoot("Yarn");
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.sizeDelta = new Vector2(52, 52);
                var hit = rt.gameObject.AddComponent<Image>();
                hit.sprite = Art.Get("ui_circle"); hit.color = new Color(1, 1, 1, 0f); hit.raycastTarget = true;
                float d = YarnView.Size;
                var visual = UI.Rect(rt, "Visual"); visual.sizeDelta = new Vector2(d, d);
                var shadow = UI.Img(visual, "Shadow", Art.Get("ui_circle"), new Color(0.89f, 0.35f, 0.5f, 0.0f), d + 2, d + 2);
                shadow.rectTransform.anchoredPosition = new Vector2(0, -5);
                var ring = UI.Img(visual, "Ring", Art.Get("ui_ring"), new Color(1, 1, 1, 0), d + 6, d + 6);
                var body = UI.Img(visual, "Body", Art.Get("yarn_Default_Pink"), Color.white, d, d);
                var eraserRing = UI.Icon(rt, "EraserRing", "eraser_target", d + 14); eraserRing.enabled = false;
                var warnRing = UI.Img(rt, "BlockRing", Art.Get("ui_ring"), new Color(Palette.WireRed.r, Palette.WireRed.g, Palette.WireRed.b, 0), d + 12, d + 12);
                var badge = UI.Round(rt, "SleepyBadge", Palette.WireNormal, 10);
                badge.rectTransform.sizeDelta = new Vector2(32, 21); badge.rectTransform.anchoredPosition = new Vector2(0, 27);
                var fill = UI.Round(badge.transform, "Fill", Color.white, 9); UI.Stretch(fill.rectTransform, 2, 2, 2, 2);
                var sleepyText = UI.Txt(badge.transform, "z2", 12, Palette.Text, Fonts.Title, TextAnchor.MiddleCenter, "Value"); UI.Stretch(sleepyText.rectTransform);
                badge.gameObject.SetActive(false);
                var twin = UI.Icon(rt, "TwinBadge", "twin_badge", 20); twin.rectTransform.anchoredPosition = new Vector2(15, -15);
                twin.gameObject.SetActive(false);
                var y = rt.gameObject.AddComponent<YarnView>();
                y.color = "Pink";
                Set(y, "visual", visual, "body", body, "ring", ring, "shadow", shadow, "eraserRing", eraserRing, "warnRing", warnRing,
                    "sleepyBadge", badge.rectTransform, "sleepyText", sleepyText, "twinBadge", twin, "sleepyHome", new Vector2(0, 27));
                p.yarn = Save<YarnView>(rt, Board + "/Yarn.prefab");
            }

            // ---- slots (one prefab per type)
            SlotView Slot(string name, Core.SlotType type, string sprite, float size, Color tint)
            {
                var t = NewRoot("tmp");
                var img = UI.Icon(t, name, sprite, size);
                var rt = img.rectTransform; rt.SetParent(null, false); Object.DestroyImmediate(t.gameObject);
                img.raycastTarget = true; img.color = tint;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                var overlay = UI.Icon(rt, "Highlight", "slot_target", SlotView.Size); overlay.enabled = false;
                var v = rt.gameObject.AddComponent<SlotView>();
                v.type = type;
                Set(v, "img", img, "overlay", overlay);
                return Save<SlotView>(rt, Board + "/" + name + ".prefab");
            }
            p.slotNormal = Slot("Slot Normal", Core.SlotType.Normal, "slot_empty", SlotView.Size, new Color(0.86f, 0.8f, 0.78f, 1f));
            p.slotSwitch = Slot("Slot Switch", Core.SlotType.Switch, "switch_off", SlotView.Size, Color.white);
            p.slotThin = Slot("Slot Thin", Core.SlotType.Thin, "thin_intact", SlotView.ThinSize, Color.white);

            // ---- sleeping Mochi cushion (Large r 50; Small is resized per level)
            {
                var t = NewRoot("tmp");
                var img = UI.Icon(t, "Sleeping Mochi", "obs_asleep", 100);
                var rt = img.rectTransform; rt.SetParent(null, false); Object.DestroyImmediate(t.gameObject);
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                var v = rt.gameObject.AddComponent<ObstacleView>();
                Set(v, "img", img);
                p.obstacle = Save<ObstacleView>(rt, Board + "/Sleeping Mochi.prefab");
            }
        }

        // =========================================================================== sheets

        static RectTransform Panel(Component c) => c.GetComponent<SheetView>().Panel;

        static TMP_Text Title(RectTransform panel, string text, float y, float size = 32)
        {
            var t = UI.Txt(panel, text, size, Palette.Text, Fonts.Title, TextAnchor.MiddleCenter, "Title");
            At(t.rectTransform, y, 340, 41);
            return t;
        }

        static TMP_Text Line(RectTransform panel, string text, float y, float size = 15, Color? c = null, string name = "Line")
        {
            var t = UI.Txt(panel, text, size, c ?? Palette.TextSoft, Fonts.Body, TextAnchor.MiddleCenter, name);
            At(t.rectTransform, y, 330, 22);
            UI.Wrap(t, 330);
            return t;
        }

        /// Rounded info pill that hugs its text (Figma 07 "Remaining", 08 level info).
        static TMP_Text InfoPill(RectTransform panel, string name, string text, float y, Color bg, Color fg, float size, bool dot)
        {
            var pill = UI.Round(panel, name, bg, 12);
            var rt = At(pill.rectTransform, y, 200, 28);
            var hl = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(12, 12, 4, 4); hl.spacing = 6; hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = true; hl.childControlHeight = false; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            pill.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            if (dot)
            {
                var d = UI.Circle(rt, "Dot", fg, 10);
                var le = d.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = 10; le.preferredHeight = 10;
            }
            var t = UI.Txt(rt, text, size, fg, Fonts.Heavy, TextAnchor.MiddleCenter, "Text");
            t.rectTransform.sizeDelta = new Vector2(100, 20);
            return t;
        }

        static PillButton SheetButton(Prefabs p, RectTransform panel, string label, UI.Style style, float y, float w = 342, float h = 58)
        {
            var b = Pill(p, panel, label, style);
            At((RectTransform)b.transform, y, w, h);
            return b;
        }

        static RectTransform Mochi(RectTransform panel, string mood, float w = 132, float h = 121)
        {
            var m = UI.Icon(panel, "Mochi", "mochi_" + mood, w, h);
            m.rectTransform.anchorMin = m.rectTransform.anchorMax = new Vector2(0.5f, 1);
            m.rectTransform.anchoredPosition = Vector2.zero;
            return m.rectTransform;
        }

        static void SettingsRow(Prefabs p, RectTransform panel, float y)
        {
            var row = UI.Rect(panel, "Settings toggles");
            At(row, y, 349, 40);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8; hl.childControlWidth = false; hl.childControlHeight = false; hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            void T(string label, SettingsToggle.Setting s, float w)
            {
                var t = Inst(p.toggle, row);
                t.name = "Toggle · " + label;
                t.setting = s;
                ((RectTransform)t.transform).sizeDelta = new Vector2(w, 40);
                t.transform.Find("Label").GetComponent<TMP_Text>().text = label;
            }
            T("Sound", SettingsToggle.Setting.Sound, 106);
            T("Music", SettingsToggle.Setting.Music, 102);
            T("Vibration", SettingsToggle.Setting.Vibration, 125);
        }

        static SheetView Frame(Prefabs p, bool bottom)
        {
            var root = UI.Stretch(NewRoot(bottom ? "Sheet Frame" : "Sheet Frame Center"));
            var scrim = Scrim(root, out var scrimButton);
            scrim.color = new Color(Palette.Scrim.r, Palette.Scrim.g, Palette.Scrim.b, 0.4f);   // A7: scrim fades to 40%
            var holder = UI.Stretch(UI.Rect(root, "SafeHolder"));
            var panelImg = UI.Round(holder, "Panel", Color.white, bottom ? 40 : 32, true);
            var panel = panelImg.rectTransform;
            Button close = null;
            if (bottom)
            {
                panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0); panel.pivot = new Vector2(0.5f, 0);
                panel.sizeDelta = new Vector2(394, 300 + 60);
                panel.anchoredPosition = new Vector2(0, -60);
                close = IconBtn(p, panel, "icon_close", 48, "Close");
                var crt = (RectTransform)close.transform;
                crt.anchorMin = crt.anchorMax = new Vector2(1, 1);
                crt.anchoredPosition = new Vector2(-(24 + 24), -(20 + 24));
            }
            else
            {
                panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
                panel.sizeDelta = new Vector2(342, 400);
            }
            var v = root.gameObject.AddComponent<SheetView>();
            Set(v, "scrim", scrim, "scrimButton", scrimButton, "safeHolder", holder, "panel", panel, "closeButton", close, "bottom", bottom, "closeOnScrim", bottom);
            return Save<SheetView>(root, Sheets + (bottom ? "/Sheet Frame.prefab" : "/Sheet Frame Center.prefab"));
        }

        /// A sheet variant: instance of the frame with its height set and content added under Panel.
        static T SheetVariant<T>(Prefabs p, bool bottom, string name, float height, Action<T, RectTransform> build) where T : SheetContent
        {
            var frame = (SheetView)PrefabUtility.InstantiatePrefab(bottom ? p.frameBottom : p.frameCenter);
            frame.name = name;
            var panel = frame.Panel;
            if (bottom) panel.sizeDelta = new Vector2(394, height + 60);
            else panel.sizeDelta = new Vector2(342, height);
            var c = frame.gameObject.AddComponent<T>();
            build(c, panel);
            if (bottom)
            {
                var rows = new List<RectTransform>();
                foreach (RectTransform child in panel)
                    if (child.name != "Close" && !child.name.StartsWith("Mochi") && child.name != "Pack template") rows.Add(child);
                var so = new SerializedObject(frame);
                var arr = so.FindProperty("reveal");
                arr.arraySize = rows.Count;
                for (int i = 0; i < rows.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = rows[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            return Save<T>((RectTransform)frame.transform, Sheets + "/" + name + ".prefab");
        }

        static void BakeSheets(Prefabs p)
        {
            p.frameBottom = Frame(p, true);
            p.frameCenter = Frame(p, false);

            p.pause = SheetVariant<PauseSheet>(p, true, "Pause", 483, (s, panel) =>
            {
                s.mochi = Mochi(panel, "neutral");
                Title(panel, "Paused", 80, 34);
                s.line = InfoPill(panel, "Level info", "Level 12 · 5 moves left", 133, Palette.Cream, Palette.TextSoft, 14, false);
                SettingsRow(p, panel, 189);
                s.resume = SheetButton(p, panel, "Resume", UI.Style.Primary, 241);
                s.restart = SheetButton(p, panel, "Restart level", UI.Style.Secondary, 311);
                s.levelSelect = SheetButton(p, panel, "Level select", UI.Style.Secondary, 381);
            });

            p.settings = SheetVariant<SettingsSheet>(p, true, "Settings", 300, (s, panel) =>
            {
                Mochi(panel, "neutral");
                Title(panel, "Settings", 80, 30);
                SettingsRow(p, panel, 140);
                s.done = SheetButton(p, panel, "Done", UI.Style.Primary, 200);
            });

            // 07 / A4 · Out of Moves: 361 tall (80 top, 44 bottom, 12 gap)
            p.outOfMoves = SheetVariant<OutOfMovesSheet>(p, true, "Out of Moves", 361, (s, panel) =>
            {
                s.mochi = Mochi(panel, "sad");
                Title(panel, "Out of moves!", 80, 34);
                s.line = InfoPill(panel, "Remaining", "2 crossings still tangled", 133, Palette.DangerBg, Palette.WireRed, 15, true);
                s.undo = SheetButton(p, panel, "Undo last move", UI.Style.Mint, 189);
                s.undoCost = CostChip(s.undo, 20);
                s.retry = SheetButton(p, panel, "Retry level", UI.Style.Primary, 259);
            });

            p.needCoins = SheetVariant<NeedCoinsSheet>(p, true, "Need Coins", 326, (s, panel) =>
            {
                var coin = UI.Icon(panel, "Coin", "icon_coin", 58);
                s.coin = At(coin.rectTransform, 32, 58, 58);
                Title(panel, "Need more coins", 98, 26);
                s.line = Line(panel, "Hint costs 50 · You have 30", 144);
                s.tip = Line(panel, "Clear a new level to earn +30 coins. Undo still works for 20.", 176, 14, Palette.Text, "Tip");
                s.gotIt = SheetButton(p, panel, "Got it", UI.Style.Primary, 228);
            });

            p.diamonds = SheetVariant<DiamondsSheet>(p, true, "Get Diamonds", 423, (s, panel) =>
            {
                var gem = UI.Icon(panel, "Gem", "icon_diamond", 58);
                s.gem = At(gem.rectTransform, 32, 58, 58);
                s.title = Title(panel, "Get diamonds", 98, 26);
                s.line = Line(panel, "Use diamonds for Eraser and seasonal themes", 144);
                var card = UI.Round(panel, "Pack template", Palette.Cream, 18, true);
                At(card.rectTransform, 176, 342, 62);
                var ic = UI.Icon(card.transform, "Icon", "icon_diamond", 29);
                ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = new Vector2(0, 0.5f); ic.rectTransform.anchoredPosition = new Vector2(30, 0);
                var amount = UI.Txt(card.transform, "300", 22, Palette.Text, Fonts.Title, TextAnchor.MiddleLeft, "Amount");
                amount.rectTransform.anchorMin = amount.rectTransform.anchorMax = new Vector2(0, 0.5f); amount.rectTransform.pivot = new Vector2(0, 0.5f);
                amount.rectTransform.anchoredPosition = new Vector2(55, 0); amount.rectTransform.sizeDelta = new Vector2(60, 30);
                var tag = UI.Round(card.transform, "Best value", Palette.Pink, 9);
                tag.rectTransform.anchorMin = tag.rectTransform.anchorMax = new Vector2(0, 0.5f); tag.rectTransform.sizeDelta = new Vector2(78, 18);
                tag.rectTransform.anchoredPosition = new Vector2(142, 0);
                var tt = UI.Txt(tag.transform, "BEST VALUE", 10, Color.white, Fonts.Heavy, TextAnchor.MiddleCenter, "Text"); UI.Stretch(tt.rectTransform);
                var priceBg = UI.Round(card.transform, "Price", Color.white, 14, true);
                priceBg.rectTransform.anchorMin = priceBg.rectTransform.anchorMax = new Vector2(1, 0.5f);
                priceBg.rectTransform.sizeDelta = new Vector2(72, 38); priceBg.rectTransform.anchoredPosition = new Vector2(-48, 0);
                var pt = UI.Txt(priceBg.transform, "$4.99", 15, Palette.Text, Fonts.Title, TextAnchor.MiddleCenter, "Value"); UI.Stretch(pt.rectTransform);
                var buy = UI.Button(priceBg, null);
                var row = card.gameObject.AddComponent<DiamondPackRow>();
                row.amount = amount; row.price = pt; row.bestTag = tag.gameObject; row.priceBg = priceBg; row.buy = buy;
                s.packTemplate = row;
            });

            p.win = SheetVariant<WinSheet>(p, false, "Win", 443, (s, panel) =>
            {
                panel.anchoredPosition = new Vector2(0, -60);
                var mochi = UI.Icon(panel, "Mochi · Happy", "mochi_happy", 144, 132);
                mochi.rectTransform.anchorMin = mochi.rectTransform.anchorMax = new Vector2(0.5f, 1); mochi.rectTransform.anchoredPosition = Vector2.zero;
                s.mochi = mochi.rectTransform;
                At(UI.Txt(panel, "Untangled!", 38, Palette.Pink, Fonts.Title, TextAnchor.MiddleCenter, "Title").rectTransform, 64, 300, 46);
                s.subtitle = UI.Txt(panel, "Level 12 complete · Mochi is purring", 14, Palette.TextSoft, Fonts.Body, TextAnchor.MiddleCenter, "Subtitle");
                At(s.subtitle.rectTransform, 122, 300, 20);
                var rewardCard = Card(panel, "Reward", new Vector2(175, 58), 18, Palette.Hex("FFF6DE"), Palette.Coin, 2);
                var row = rewardCard.root;
                At(row, 154, 175, 58);
                var ci = UI.Icon(row.transform, "Icon/Coin", "icon_coin", 32); ci.rectTransform.anchoredPosition = new Vector2(-53, 0);
                var amt = UI.Txt(row.transform, "+30", 28, Palette.Text, Fonts.Title, TextAnchor.MiddleCenter, "Amount"); amt.rectTransform.anchoredPosition = new Vector2(-3, 0);
                var lab = UI.Txt(row.transform, "coins", 14, Palette.TextSoft, Fonts.Heavy, TextAnchor.MiddleCenter, "Label"); lab.rectTransform.anchoredPosition = new Vector2(50, 0);
                s.reward = row.gameObject; s.rewardCoin = ci.rectTransform; s.rewardAmount = amt;
                TMP_Text Stat(string label, string value, float x)
                {
                    var box = UI.Round(panel, "Stat · " + label, Palette.Cream, 14);
                    var rt = box.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1); rt.sizeDelta = new Vector2(104, 51); rt.anchoredPosition = new Vector2(x, -(224 + 25));
                    var l = UI.Txt(rt, label, 10, Palette.TextSoft, Fonts.Heavy, TextAnchor.MiddleLeft, "Label"); l.rectTransform.anchoredPosition = new Vector2(0, 10); l.rectTransform.sizeDelta = new Vector2(80, 14);
                    var v = UI.Txt(rt, value, 16, Palette.Text, Fonts.Title, TextAnchor.MiddleLeft, "Value"); v.rectTransform.anchoredPosition = new Vector2(0, -8); v.rectTransform.sizeDelta = new Vector2(80, 20);
                    return v;
                }
                s.movesValue = Stat("MOVES USED", "4 / 7", -55);
                s.hintsValue = Stat("HINTS USED", "0", 55);
                s.next = SheetButton(p, panel, "Next level  →", UI.Style.Primary, 287, 294);
                s.replay = SheetButton(p, panel, "Replay", UI.Style.Secondary, 357, 294);
                s.confettiRoot = (RectTransform)s.transform;
            });

            p.intro = SheetVariant<MechanicIntroSheet>(p, false, "Mechanic Intro", 418, (s, panel) =>
            {
                var tag = UI.Round(panel, "Tag · New", Palette.Pink, 10);
                At(tag.rectTransform, 28, 48, 21);
                s.tagLabel = UI.Txt(tag.transform, "NEW", 11, Color.white, Fonts.Heavy, TextAnchor.MiddleCenter, "Text"); UI.Stretch(s.tagLabel.rectTransform);
                s.title = Title(panel, "Switch", 60, 28);
                var b = Line(panel, "Put any yarn ball on the switch. It stays pressed, and the grey yarn its thread points to wakes up and can move.", 108, 14, Palette.Text, "Body");
                b.rectTransform.sizeDelta = new Vector2(294, 60); UI.Wrap(b, 294);
                // top-aligned under the title so a three-line body grows down, not up into the title
                b.alignment = TextAlignmentOptions.Top; b.rectTransform.anchoredPosition = new Vector2(0, -(108 + 30));
                s.body = b;
                s.leftPane = IntroPane(panel, true, -71, out s.leftLabel);
                s.rightPane = IntroPane(panel, false, 71, out s.rightLabel);
                s.gotIt = SheetButton(p, panel, "Got it", UI.Style.Primary, 336, 294);
            });
        }

        static TMP_Text CostChip(PillButton button, int cost, bool diamond = false, float labelX = -33, float chipX = 75)
        {
            var label = (RectTransform)button.Label.transform;
            label.offsetMin = new Vector2(labelX, label.offsetMin.y);
            label.offsetMax = new Vector2(labelX, label.offsetMax.y);
            var chip = UI.Round(button.Face, "Cost", new Color(1, 1, 1, 0.3f), 13);
            var rt = UI.Center(chip.rectTransform, chipX, 0, 56, 26);
            var icon = UI.Icon(rt, "Icon", diamond ? "icon_diamond" : "icon_coin", 18);
            icon.rectTransform.anchoredPosition = new Vector2(-13, 0);
            var t = UI.Txt(rt, cost.ToString(), 15, Color.white, Fonts.Title, TextAnchor.MiddleCenter, "Cost value");
            UI.Center(t.rectTransform, 9, 0, 24, 20);
            return t;
        }

        /// One pane of the mechanic intro: cream card + one illustration group per mechanic key (only the matching one is shown).
        static RectTransform IntroPane(RectTransform panel, bool left, float x, out TMP_Text label)
        {
            var pane = UI.Round(panel, left ? "Pane · Left" : "Pane · Right", Palette.Cream, 16);
            var rt = pane.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1); rt.sizeDelta = new Vector2(135, 104);
            rt.anchoredPosition = new Vector2(x, -(185 + 52));

            // label row; the left one leads with a check (the fonts have no ✓ glyph)
            var row = UI.Rect(panel, left ? "Label · Left" : "Label · Right");
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1); row.sizeDelta = new Vector2(135, 20); row.anchoredPosition = new Vector2(x, -305);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleCenter; hl.spacing = 4; hl.childControlWidth = true; hl.childControlHeight = false;
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            var color = left ? Palette.MintDark : Palette.WireRed;
            if (left)
            {
                var check = UI.Icon(row, "Check", "icon_check", 12); check.color = color;
                var le = check.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = 12; le.preferredHeight = 12;
            }
            label = UI.Txt(row, left ? "Press the switch" : "The lock opens", 13, color, Fonts.Heavy, TextAnchor.MiddleCenter, "Text");
            label.rectTransform.sizeDelta = new Vector2(120, 20);
            // long labels ("Partner blocked = no move") shrink to their pane instead of running into the other one
            label.enableAutoSizing = true; label.fontSizeMin = 9; label.fontSizeMax = 13;

            foreach (var key in MechanicIntro.Keys)
            {
                var g = UI.Stretch(UI.Rect(rt, key));
                g.gameObject.SetActive(key == "switch");
                IntroArt(g, key, left);
            }
            return rt;
        }

        static void IntroArt(RectTransform rt, string key, bool left)
        {
            Image Put(string sprite, float size, Vector2 p) { var i = UI.Icon(rt, sprite, sprite, size); i.rectTransform.anchoredPosition = p; return i; }
            void Bar(Vector2 a, Vector2 b, Color c)
            {
                var img = UI.Img(rt, "Wire", Art.Get("ui_wire"), c);
                var r = img.rectTransform; r.pivot = new Vector2(0, 0.5f);
                var d = b - a; r.anchoredPosition = a; r.sizeDelta = new Vector2(d.magnitude, 5);
                r.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
            switch (key)
            {
                case "sleepingMochi":
                    Put("obs_asleep", 56, new Vector2(0, 8));
                    if (left) { Bar(new Vector2(-46, -34), new Vector2(46, -34), Palette.WireNormal); Put("yarn_Default_Pink", 34, new Vector2(-46, -34)); Put("yarn_Default_Mint", 34, new Vector2(46, -34)); }
                    else { Bar(new Vector2(-46, 30), new Vector2(46, -30), Palette.WireRed); Put("yarn_Grumpy_Pink", 34, new Vector2(-46, 30)); Put("yarn_Grumpy_Mint", 34, new Vector2(46, -30)); Put("blocked_marker", 20, Vector2.zero); }
                    break;
                case "switch":
                    if (left) { Put("switch_off", 48, new Vector2(-18, -8)); Put("yarn_Default_Mint", 38, new Vector2(30, 18)); }
                    else { Put("yarn_Locked_Grey", 38, new Vector2(-34, 0)); Put("yarn_Default_Pink", 38, new Vector2(34, 0)); }
                    break;
                case "sleepy":
                    if (left)
                    {
                        Put("yarn_Default_Mint", 48, Vector2.zero);
                        var b = UI.Round(rt, "Badge", Palette.WireNormal, 10); b.rectTransform.sizeDelta = new Vector2(30, 21); b.rectTransform.anchoredPosition = new Vector2(0, 28);
                        var bt = UI.Txt(b.transform, "z1", 12, Palette.Text, Fonts.Title, TextAnchor.MiddleCenter, "Value"); UI.Stretch(bt.rectTransform);
                    }
                    else Put("yarn_Asleep_Mint", 48, Vector2.zero);
                    break;
                case "twins":
                    if (left) { Bar(new Vector2(-32, -8), new Vector2(32, -8), Palette.WireNormal); Put("yarn_Default_Lavender", 38, new Vector2(-32, -8)); Put("yarn_Default_Lavender", 38, new Vector2(32, -8)); Put("twin_badge", 18, new Vector2(-18, -22)); Put("twin_badge", 18, new Vector2(46, -22)); }
                    else { Put("slot_invalid", 38, new Vector2(-32, 26)); Put("yarn_Default_Pink", 38, new Vector2(32, 26)); Put("yarn_Default_Lavender", 38, new Vector2(-32, -20)); Put("yarn_Default_Lavender", 38, new Vector2(32, -20)); }
                    break;
                case "blocked":
                    if (left)
                    {
                        Bar(new Vector2(-46, -22), new Vector2(46, -22), Palette.WireNormal);
                        Put("yarn_Default_Pink", 30, new Vector2(-46, -22)); Put("yarn_Default_Mint", 30, new Vector2(46, -22));
                        Put("yarn_Default_Butter", 30, new Vector2(0, 22));
                    }
                    else
                    {
                        Bar(new Vector2(-46, 0), new Vector2(46, 0), Palette.WireRed);
                        Put("yarn_Grumpy_Pink", 30, new Vector2(-46, 0)); Put("yarn_Grumpy_Mint", 30, new Vector2(46, 0));
                        Put("yarn_Default_Butter", 30, Vector2.zero);
                        var ring = UI.Img(rt, "Ring", Art.Get("ui_ring"), Palette.WireRed, 42, 42); ring.rectTransform.anchoredPosition = Vector2.zero;
                        Put("slot_invalid", 26, new Vector2(0, 34));
                    }
                    break;
                case "thin":
                    if (left) { Put("thin_intact", 60, Vector2.zero); Put("yarn_Nervous_Mint", 41, Vector2.zero); }
                    else { Put("thin_intact", 52, new Vector2(-32, 0)); Put("thin_broken", 52, new Vector2(32, 0)); }
                    break;
            }
        }

        // =========================================================================== screens

        static RectTransform ScreenRoot(string name)
        {
            var rt = UI.Stretch(NewRoot(name));
            rt.gameObject.AddComponent<CanvasGroup>();
            void D(float x, float y, float size, Color c, float a) { var d = UI.Circle(rt, "Deco", new Color(c.r, c.g, c.b, a), size); UI.Top(d.rectTransform, x, y, size, size); }
            D(300, 90, 80, Color.white, 0.55f); D(4, 274, 52, Color.white, 0.6f);
            D(342, 602, 36, Palette.WireNormal, 0.25f); D(-10, 730, 60, Palette.Mint, 0.2f);
            return rt;
        }

        static CurrencyPill Pills(Prefabs p, RectTransform root, bool diamond, float x, float y)
        {
            var c = Inst(diamond ? p.diamondPill : p.coinPill, root);
            UI.Top((RectTransform)c.transform, x, y, diamond ? 98 : 86, 40);
            return c;
        }

        /// The logo gets its own static font asset (only "Untangle", 20px SDF padding) so its thick outline never samples
        /// neighbouring glyphs in the shared Fredoka atlas.
        static TMP_FontAsset LogoFont()
        {
            const string path = "Assets/Untangle/Resources/Fonts/Fredoka-Bold Logo SDF.asset";
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (fa != null) return fa;
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Untangle/Resources/Fonts/Fredoka-Bold.ttf");
            fa = TMP_FontAsset.CreateFontAsset(font, 90, 20, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, true);
            fa.name = "Fredoka-Bold Logo SDF";
            fa.TryAddCharacters("Untangle", out _);
            fa.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(fa, path);
            fa.atlasTextures[0].name = "Fredoka-Bold Logo SDF Atlas"; AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            fa.material.name = "Fredoka-Bold Logo SDF Material"; AssetDatabase.AddObjectToAsset(fa.material, fa);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            return fa;
        }

        static Material OutlineMaterial(string name, Color outline, float width)
        {
            string path = "Assets/Untangle/Resources/Fonts/Fredoka-Bold SDF - " + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var baseMat = LogoFont().material;
            if (mat == null) { mat = new Material(baseMat); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = baseMat.shader;
            mat.CopyPropertiesFromMaterial(baseMat);
            mat.name = "Fredoka-Bold SDF - " + name;
            mat.EnableKeyword("OUTLINE_ON");
            mat.SetColor("_OutlineColor", outline); mat.SetFloat("_OutlineWidth", width);
            mat.DisableKeyword("UNDERLAY_ON");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void Logo(RectTransform root)
        {
            var logoFont = LogoFont();
            var shadowMat = OutlineMaterial("Logo Shadow", Palette.PinkShadow, 0.22f);
            var faceMat = OutlineMaterial("Logo", Color.white, 0.22f);
            var shadow = UI.Txt(root, "Untangle", 68, new Color(Palette.PinkShadow.r, Palette.PinkShadow.g, Palette.PinkShadow.b, 0.9f), Fonts.Title, TextAnchor.MiddleCenter, "Logo shadow");
            UI.Top(shadow.rectTransform, 13, 133, 364, 82);
            shadow.font = logoFont; shadow.fontSharedMaterial = shadowMat; shadow.extraPadding = true;
            var face = UI.Txt(root, "Untangle", 68, Palette.Pink, Fonts.Title, TextAnchor.MiddleCenter, "Logo");
            UI.Top(face.rectTransform, 13, 128, 364, 82);
            face.font = logoFont; face.fontSharedMaterial = faceMat; face.extraPadding = true;
        }

        static RectTransform BoardCard(Transform parent, string name, Vector2 size, bool raycast)
        {
            var c = Card(parent, name, size, 32, Palette.Board, Palette.Border, 2, Palette.BoardShadow, 6, raycast);
            var stitchGo = new GameObject("Stitch", typeof(RectTransform), typeof(CanvasRenderer)) { layer = 5 };
            var srt = (RectTransform)stitchGo.transform; srt.SetParent(c.root, false);
            UI.Stretch(srt, 10, 10, 10, 10);
            var dash = stitchGo.AddComponent<DashedOutline>();
            dash.color = Palette.StitchDash; dash.radius = 24; dash.thickness = 2; dash.dash = 6; dash.gap = 5; dash.raycastTarget = false;
            return c.root;
        }

        static MiniBoard MiniBoardCard(Transform parent, float w, float h)
        {
            var root = BoardCard(parent, "Board", new Vector2(w, h), false);
            return root.gameObject.AddComponent<MiniBoard>();
        }

        static Image MiniSlot(MiniBoard m, Vector2 pos, string sprite = "slot_empty") { var s = UI.Icon(m.root, "Slot", sprite, 40); TopLeft(s.rectTransform, pos); return s; }

        static void MiniYarn(MiniBoard m, string id, string state, string color, Vector2 pos, float size = 40)
        {
            var y = UI.Img(m.root, "Yarn " + id, Art.Yarn(state, color), Color.white, size, size);
            TopLeft(y.rectTransform, pos);
            var list = new List<MiniBoard.Ball>(m.yarns) { new MiniBoard.Ball { id = id, color = color, rt = y.rectTransform } };
            m.yarns = list.ToArray();
        }

        static void MiniWire(Prefabs p, MiniBoard m, string a, string b, WireStyle style)
        {
            var w = Inst(p.wire, m.root);
            w.name = "Wire " + a + b;
            w.transform.SetSiblingIndex(m.root.Find("Stitch").GetSiblingIndex() + 1);   // wires sit under slots and yarn
            w.SetStyle(style, false);
            var list = new List<MiniBoard.Link>(m.wires) { new MiniBoard.Link { view = w, a = a, b = b } };
            m.wires = list.ToArray();
            m.Sync();
        }

        static Image MiniMarker(MiniBoard m, Vector2 pos) { var k = UI.Icon(m.root, "Crossing marker", "crossing_marker", 16); TopLeft(k.rectTransform, pos); return k; }

        static void BakeScreens(Prefabs p)
        {

            // ---------------- 01 · Home
            {
                var root = ScreenRoot("Home");
                var settings = IconBtn(p, root, "icon_settings", 48, "Settings");
                UI.Top((RectTransform)settings.transform, 24, 16, 48, 48);
                Pills(p, root, false, 174, 22); Pills(p, root, true, 268, 22);
                var tag = UI.Round(root, "Tag", Palette.Mint, 16);
                UI.Top(tag.rectTransform, 129, 98, 133, 30);
                var tagT = Spaced(UI.Txt(tag.transform, "YARN PUZZLE", 13, Color.white, Fonts.Heavy, TextAnchor.MiddleCenter, "Text"), 12); UI.Stretch(tagT.rectTransform);
                Logo(root);
                var sub = UI.Txt(root, "Gently untangle the yarn.\nMake Mochi purr!", 17, Palette.TextSoft, Fonts.Body, TextAnchor.MiddleCenter, "Subtitle");
                UI.Top(sub.rectTransform, 44, 222, 302, 46);
                sub.lineSpacing = -2;

                // hero board (Figma 01 · Hero board)
                var hero = MiniBoardCard(root, 300, 250);
                hero.name = "Hero board";
                UI.Top(hero.root, 45, 290, 300, 250);
                MiniSlot(hero, new Vector2(150, 125));
                MiniYarn(hero, "A", "Default", "Pink", new Vector2(56, 56));
                MiniYarn(hero, "B", "Default", "Lavender", new Vector2(244, 64));
                MiniYarn(hero, "C", "Default", "Butter", new Vector2(60, 196));
                MiniYarn(hero, "D", "Default", "Mint", new Vector2(236, 200));
                MiniWire(p, hero, "A", "D", WireStyle.Crossing); MiniWire(p, hero, "B", "C", WireStyle.Crossing);
                MiniWire(p, hero, "A", "B", WireStyle.Normal); MiniWire(p, hero, "C", "D", WireStyle.Normal);
                MiniMarker(hero, new Vector2(150, 131));

                var m = UI.Icon(root, "Mochi", "mochi_happy", 162, 148.5f);
                UI.Top(m.rectTransform, 114, 421, 162, 148.5f);
                var play = Pill(p, root, "Play  ·  Level 1", UI.Style.Primary, 20, "Play");
                UI.Bottom((RectTransform)play.transform, 24, 640, 342, 64, 810);
                var how = Pill(p, root, "How to play", UI.Style.Secondary, 20);
                UI.Bottom((RectTransform)how.transform, 24, 718, 167, 58, 810);
                var lv = Pill(p, root, "Levels", UI.Style.Secondary, 20);
                UI.Bottom((RectTransform)lv.transform, 199, 718, 167, 58, 810);
                var foot = UI.Txt(root, "50 levels · No timer · Just relax", 13, Palette.TextSoft, Fonts.Body, TextAnchor.MiddleCenter, "Footer");
                UI.Bottom(foot.rectTransform, 24, 786, 342, 18, 810);

                var s = root.gameObject.AddComponent<HomeScreen>();
                Set(s, "settings", settings, "play", play, "howTo", how, "levels", lv, "mochi", m.rectTransform);
                p.home = Save<HomeScreen>(root, Screens + "/Home.prefab");
            }

            // ---------------- 02 · How to play
            {
                var root = ScreenRoot("How To Play");
                var back = IconBtn(p, root, "icon_back", 48, "Back");
                UI.Top((RectTransform)back.transform, 24, 16, 48, 48);
                var title = UI.Txt(root, "How to play", 22, Palette.Text, Fonts.Title, TextAnchor.MiddleLeft, "Title");
                UI.Top(title.rectTransform, 84, 26, 160, 27);
                for (int i = 0; i < 3; i++) { var d = UI.Round(root, "Step", i == 0 ? Palette.Pink : Palette.Border, 4); UI.Top(d.rectTransform, 24 + (i == 0 ? 0 : 30 + (i - 1) * 14), 82, i == 0 ? 24 : 8, 8); }
                var head = UI.Txt(root, "Drag a yarn ball to an empty spot", 26, Palette.Text, Fonts.Title, TextAnchor.UpperLeft, "Heading");
                UI.Top(head.rectTransform, 24, 102, 300, 64); UI.Wrap(head, 300);
                var sub = UI.Txt(root, "Wires follow the ball. Clear every red crossing to win!", 15, Palette.TextSoft, Fonts.Body, TextAnchor.UpperLeft, "Subtitle");
                UI.Top(sub.rectTransform, 24, 176, 330, 40); UI.Wrap(sub, 330);

                var demo = MiniBoardCard(root, 342, 264);
                demo.name = "Demo board";
                UI.Top(demo.root, 24, 228, 342, 264);
                var target = MiniSlot(demo, new Vector2(171, 72), "slot_target");
                MiniSlot(demo, new Vector2(171, 202));
                MiniYarn(demo, "A", "Grumpy", "Pink", new Vector2(80, 72));
                MiniYarn(demo, "B", "Grumpy", "Mint", new Vector2(262, 202));
                MiniYarn(demo, "C", "Grumpy", "Lavender", new Vector2(262, 72));
                MiniYarn(demo, "D", "Grumpy", "Butter", new Vector2(80, 202));
                MiniWire(p, demo, "A", "B", WireStyle.Crossing); MiniWire(p, demo, "B", "C", WireStyle.Normal);
                MiniWire(p, demo, "C", "D", WireStyle.Crossing); MiniWire(p, demo, "D", "A", WireStyle.Normal);
                var marker = MiniMarker(demo, new Vector2(171, 137));
                var finger = UI.Icon(demo.root, "Finger", "icon_touch", 36);
                finger.rectTransform.anchorMin = finger.rectTransform.anchorMax = new Vector2(0, 1);
                finger.rectTransform.anchoredPosition = new Vector2(280, -224);
                finger.color = new Color(1, 1, 1, 0);

                void Rule(float y, string icon, string text)
                {
                    var row = Card(root, "Rule", new Vector2(342, 54), 16, Color.white, Palette.Border, 2).root;
                    UI.Top(row, 24, y, 342, 54);
                    var i = UI.Icon(row.transform, "Icon", icon, 34); i.rectTransform.anchorMin = i.rectTransform.anchorMax = new Vector2(0, 0.5f); i.rectTransform.anchoredPosition = new Vector2(31, 0);
                    var t = UI.Txt(row.transform, text, 15, Palette.Text, Fonts.Heavy, TextAnchor.MiddleLeft, "Text");
                    t.rectTransform.anchorMin = new Vector2(0, 0); t.rectTransform.anchorMax = new Vector2(1, 1); t.rectTransform.offsetMin = new Vector2(60, 0); t.rectTransform.offsetMax = new Vector2(-10, 0);
                }
                float y0 = 508;
                Rule(y0, "crossing_marker", "Red wire = crossing. Fix them all!");
                Rule(y0 + 62, "yarn_Locked_Grey", "Locked yarn can't move.");
                Rule(y0 + 124, "slot_invalid", "Wires can't pass through a yarn ball.");

                var go = Pill(p, root, "Got it! Let's play", UI.Style.Primary, 20, "Play");
                UI.Bottom((RectTransform)go.transform, 24, 754, 342, 60, 810);

                var s = root.gameObject.AddComponent<HowToPlayScreen>();
                Set(s, "back", back, "go", go, "demo", demo, "marker1", marker, "target", target, "finger", finger);
                p.howTo = Save<HowToPlayScreen>(root, Screens + "/How To Play.prefab");
            }

            // ---------------- 03 · Level select
            {
                var root = ScreenRoot("Level Select");
                var back = IconBtn(p, root, "icon_back", 48, "Back");
                UI.Top((RectTransform)back.transform, 24, 16, 48, 48);
                var title = UI.Txt(root, "Levels", 22, Palette.Text, Fonts.Title, TextAnchor.MiddleLeft, "Title");
                UI.Top(title.rectTransform, 84, 26, 80, 27);
                Pills(p, root, false, 174, 22); Pills(p, root, true, 268, 22);
                var h = UI.Txt(root, "Pick a ball of yarn", 28, Palette.Text, Fonts.Title, TextAnchor.MiddleLeft, "Heading");
                UI.Top(h.rectTransform, 24, 78, 300, 34);
                var count = UI.Txt(root, "0 / 50 untangled", 14, Palette.TextSoft, Fonts.Heavy, TextAnchor.MiddleLeft, "Count");
                UI.Top(count.rectTransform, 24, 120, 160, 19);
                var note = UI.Round(root, "Tutorial note", Palette.NoteYellow, 10);
                UI.Top(note.rectTransform, 190, 116, 176, 24);
                var nt = UI.Txt(note.transform, "1–5 Tutorial · no move limit", 12, Palette.Text, Fonts.Heavy, TextAnchor.MiddleCenter, "Text"); UI.Stretch(nt.rectTransform);
                var track = UI.Round(root, "Progress track", Palette.Locked, 6);
                UI.Top(track.rectTransform, 24, 146, 342, 12);
                var val = UI.Round(track.transform, "Progress value", Palette.Mint, 6);
                var pv = val.rectTransform; pv.anchorMin = new Vector2(0, 0); pv.anchorMax = new Vector2(0, 1); pv.pivot = new Vector2(0, 0.5f);
                pv.sizeDelta = new Vector2(20, 0); pv.anchoredPosition = Vector2.zero;
                var py = UI.Icon(track.transform, "Progress yarn", "yarn_Solved_Mint", 28.8f);
                py.rectTransform.anchorMin = py.rectTransform.anchorMax = new Vector2(0, 0.5f);
                py.rectTransform.anchoredPosition = new Vector2(20, 0);
                void Legend(float x, float y, Color c, string label)
                {
                    var dot = UI.Circle(root, "Legend " + label, c, 12); UI.Top(dot.rectTransform, x, y + 3, 12, 12);
                    var t = UI.Txt(root, label, 13, Palette.TextSoft, Fonts.Body, TextAnchor.MiddleLeft, "Legend " + label + " text"); UI.Top(t.rectTransform, x + 18, y, 60, 18);
                }
                Legend(24, 174, Palette.Mint, "Solved"); Legend(98, 174, Palette.Pink, "Current"); Legend(176, 174, Palette.Locked, "Locked");

                var area = UI.Rect(root, "Scroll area");
                area.anchorMin = new Vector2(0, 0); area.anchorMax = new Vector2(1, 1); area.offsetMin = new Vector2(0, 0); area.offsetMax = new Vector2(0, -206);
                area.gameObject.AddComponent<RectMask2D>();
                var hit = area.gameObject.AddComponent<Image>(); hit.color = Color.clear;
                var scroll = area.gameObject.AddComponent<ScrollRect>();
                scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Elastic; scroll.scrollSensitivity = 30;
                var grid = UI.Rect(area, "Level grid");
                grid.anchorMin = new Vector2(0.5f, 1); grid.anchorMax = new Vector2(0.5f, 1); grid.pivot = new Vector2(0.5f, 1);
                grid.sizeDelta = new Vector2(342, 72 * 10 + 80); grid.anchoredPosition = new Vector2(0, -12);
                scroll.content = grid; scroll.viewport = area;
                // Figma: 110px fade, transparent -> cream at 70%
                var fade = UI.Img(root, "Bottom fade", null, Color.white);
                fade.rectTransform.anchorMin = new Vector2(0, 0); fade.rectTransform.anchorMax = new Vector2(1, 0); fade.rectTransform.sizeDelta = new Vector2(0, 110); fade.rectTransform.pivot = new Vector2(0.5f, 0);
                fade.rectTransform.anchoredPosition = new Vector2(0, -34);
                var fg = fade.gameObject.AddComponent<UIGradient>();
                fg.top = new Color(Palette.Cream.r, Palette.Cream.g, Palette.Cream.b, 0); fg.middle = Palette.Cream; fg.middleAt = 0.7f; fg.bottom = Palette.Cream;

                var s = root.gameObject.AddComponent<LevelSelectScreen>();
                Set(s, "back", back, "countText", count, "progressValue", pv, "progressYarn", py.rectTransform, "scroll", scroll, "grid", grid, "tilePrefab", p.tile, "tileStep", 72f);
                p.levelSelect = Save<LevelSelectScreen>(root, Screens + "/Level Select.prefab");
            }

            // ---------------- 04 · Gameplay
            {
                var root = ScreenRoot("Gameplay");
                var pause = IconBtn(p, root, "icon_pause", 48, "Pause");
                UI.Top((RectTransform)pause.transform, 24, 16, 48, 48);
                var title = UI.Rect(root, "Level title");
                UI.Top(title, 84, 12, 41, 46);
                var lt = Spaced(UI.Txt(title, "LEVEL", 11, Palette.TextSoft, Fonts.Heavy, TextAnchor.MiddleCenter, "Label"), 14);
                lt.rectTransform.anchorMin = new Vector2(0, 1); lt.rectTransform.anchorMax = new Vector2(1, 1); lt.rectTransform.pivot = new Vector2(0.5f, 1);
                lt.rectTransform.sizeDelta = new Vector2(20, 15); lt.rectTransform.anchoredPosition = Vector2.zero;
                var levelNumber = UI.Txt(title, "12", 26, Palette.Text, Fonts.Title, TextAnchor.MiddleCenter, "Number");
                levelNumber.rectTransform.anchorMin = new Vector2(0, 1); levelNumber.rectTransform.anchorMax = new Vector2(1, 1); levelNumber.rectTransform.pivot = new Vector2(0.5f, 1);
                levelNumber.rectTransform.sizeDelta = new Vector2(20, 31); levelNumber.rectTransform.anchoredPosition = new Vector2(0, -15);
                var coin = Pills(p, root, false, 174, 22);
                var diamond = Pills(p, root, true, 268, 22);

                StatChip Chip(StatChip src, string label, float x)
                {
                    var c = Inst(src, root);
                    c.name = label;
                    UI.Top((RectTransform)c.transform, x, 80, 165, 73);
                    c.transform.Find("Label").GetComponent<TMP_Text>().text = label.ToUpperInvariant();
                    return c;
                }
                var cross = Chip(p.statChipProgress, "Crossings", 24);
                var moves = Chip(p.statChip, "Moves left", 201);

                var holder = UI.Rect(root, "BoardHolder");
                holder.anchorMin = new Vector2(0, 0); holder.anchorMax = new Vector2(1, 1);
                holder.offsetMin = new Vector2(0, 210); holder.offsetMax = new Vector2(0, -158);
                holder.gameObject.AddComponent<SizeWatcher>();
                var board = BoardFrame(holder);

                var hint = UI.Txt(root, "Hold a yarn ball: green circles show where it can go.", 14, Palette.TextSoft, Fonts.Body, TextAnchor.MiddleCenter, "Hint");
                UI.Bottom(hint.rectTransform, 24, 622, 342, 19, 810);
                UI.Wrap(hint, 342);

                var toolbar = UI.Rect(root, "Toolbar");
                UI.Bottom(toolbar, 55, 680, 280, 91, 810);
                ToolButton Tool(string name, string icon, bool dia, int cost, float x)
                {
                    var t = Inst(p.tool, toolbar);
                    t.name = "Tool · " + name;
                    t.diamond = dia;
                    var rt = (RectTransform)t.transform; rt.anchoredPosition = new Vector2(x + 32, 0);
                    t.transform.Find("Square/Icon").GetComponent<Image>().sprite = Art.Get(icon);
                    t.transform.Find("Label").GetComponent<TMP_Text>().text = name;
                    t.transform.Find("Square/Price/Value").GetComponent<TMP_Text>().text = cost.ToString();
                    t.transform.Find("Square/Price/Fill").GetComponent<Image>().color = dia ? Palette.DiamondLight : Palette.Coin;
                    t.transform.Find("Square/Price/Border").GetComponent<Image>().color = dia ? Palette.Diamond : Color.white;
                    t.transform.Find("Square/Price/Icon").GetComponent<Image>().sprite = Art.Get(dia ? "icon_diamond" : "icon_coin");
                    return t;
                }
                var undo = Tool("Undo", "icon_undo", false, Economy.UndoCost, 0);
                var hintB = Tool("Hint", "icon_hint", false, Economy.HintCost, 108);
                var eraser = Tool("Eraser", "icon_eraser", true, Economy.EraserCost, 216);

                // eraser banner: "Tap a yarn ball to erase it"  [Cancel]
                var banner = UI.Round(root, "Eraser banner", Palette.Hex("FFF0F2"), 18, true);
                var bannerRt = UI.Bottom(banner.rectTransform, 24, 612, 342, 54, 810);
                var bi = UI.Icon(bannerRt, "Icon", "icon_eraser", 24); bi.rectTransform.anchorMin = bi.rectTransform.anchorMax = new Vector2(0, 0.5f); bi.rectTransform.anchoredPosition = new Vector2(26, 0);
                var bt = UI.Txt(bannerRt, "Tap a yarn ball to erase it", 15, Palette.Text, Fonts.Heavy, TextAnchor.MiddleLeft, "Text");
                bt.rectTransform.anchorMin = bt.rectTransform.anchorMax = new Vector2(0, 0.5f); bt.rectTransform.pivot = new Vector2(0, 0.5f); bt.rectTransform.anchoredPosition = new Vector2(48, 0); bt.rectTransform.sizeDelta = new Vector2(210, 30);
                var bannerCancel = SmallButton(bannerRt, "Cancel", false, -49, 70, out _);
                Group(banner.gameObject);

                var confirm = UI.Round(root, "Eraser confirm bar", Color.white, 18, true);
                var confirmRt = UI.Bottom(confirm.rectTransform, 24, 612, 342, 55, 810);
                var c1 = UI.Txt(confirmRt, "Erase this yarn?", 15, Palette.Text, Fonts.Heavy, TextAnchor.UpperLeft, "Title");
                c1.rectTransform.anchorMin = c1.rectTransform.anchorMax = new Vector2(0, 0.5f); c1.rectTransform.pivot = new Vector2(0, 0.5f); c1.rectTransform.anchoredPosition = new Vector2(14, 8); c1.rectTransform.sizeDelta = new Vector2(130, 20);
                var sub = UI.Txt(confirmRt, "2 wires go too", 12, Palette.TextSoft, Fonts.Body, TextAnchor.UpperLeft, "Subtitle");
                sub.rectTransform.anchorMin = sub.rectTransform.anchorMax = new Vector2(0, 0.5f); sub.rectTransform.pivot = new Vector2(0, 0.5f); sub.rectTransform.anchoredPosition = new Vector2(14, -10); sub.rectTransform.sizeDelta = new Vector2(130, 18);
                var confirmCancel = SmallButton(confirmRt, "Cancel", false, -150, 70, out _);
                var erase = SmallButton(confirmRt, "Erase", true, -66, 111, out var eraseLabel);
                eraseLabel.alignment = TextAlignmentOptions.Left; eraseLabel.rectTransform.offsetMin = new Vector2(14, 0);
                var gem = UI.Icon(erase.transform, "Gem", "icon_diamond", 16); gem.rectTransform.anchorMin = gem.rectTransform.anchorMax = new Vector2(1, 0.5f); gem.rectTransform.anchoredPosition = new Vector2(-38, 0);
                var cost = UI.Txt(erase.transform, Economy.EraserCost.ToString(), 13, Color.white, Fonts.Title, TextAnchor.MiddleCenter, "Cost"); cost.rectTransform.anchorMin = cost.rectTransform.anchorMax = new Vector2(1, 0.5f); cost.rectTransform.anchoredPosition = new Vector2(-20, 0);
                cost.rectTransform.sizeDelta = new Vector2(30, 20);
                Group(confirm.gameObject);
                banner.gameObject.SetActive(false); confirm.gameObject.SetActive(false);

                var s = root.gameObject.AddComponent<GameScreen>();
                Set(s, "pause", pause, "levelNumber", levelNumber, "hintText", hint, "coinPill", coin, "diamondPill", diamond,
                    "crossChip", cross, "movesChip", moves, "boardHolder", holder, "board", board,
                    "undoBtn", undo, "hintBtn", hintB, "eraserBtn", eraser, "eraserBanner", bannerRt, "eraserConfirm", confirmRt,
                    "bannerCancel", bannerCancel, "confirmCancel", confirmCancel, "confirmErase", erase, "confirmSub", sub, "confirmCost", cost);
                p.game = Save<GameScreen>(root, Screens + "/Gameplay.prefab");
            }
        }

        static Button SmallButton(RectTransform parent, string label, bool primary, float x, float w, out TMP_Text text)
        {
            var b = UI.Round(parent, "Button · " + label, primary ? Palette.WireRed : Palette.Cream, 17, true);
            var rt = b.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(1, 0.5f); rt.sizeDelta = new Vector2(w, 34); rt.anchoredPosition = new Vector2(x, 0);
            text = UI.Txt(rt, label, 14, primary ? Color.white : Palette.Text, Fonts.Heavy, TextAnchor.MiddleCenter, "Label"); UI.Stretch(text.rectTransform);
            return UI.Button(b, null);
        }

        /// The 342 x 412 board card with its stitched edge and the draw layers BoardView fills per level.
        static BoardView BoardFrame(RectTransform holder)
        {
            var rt = BoardCard(holder, "Board", new Vector2(BoardView.W, BoardView.H), true);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1); rt.pivot = new Vector2(0.5f, 1); rt.anchoredPosition = Vector2.zero;
            var content = UI.Rect(rt, "Content");
            content.anchorMin = content.anchorMax = new Vector2(0, 1); content.pivot = new Vector2(0, 1);
            content.sizeDelta = new Vector2(BoardView.W, BoardView.H); content.anchoredPosition = Vector2.zero;
            RectTransform Layer(string name)
            {
                var l = UI.Rect(content, name);
                l.anchorMin = l.anchorMax = new Vector2(0, 1); l.pivot = new Vector2(0, 1);
                l.sizeDelta = new Vector2(BoardView.W, BoardView.H); l.anchoredPosition = Vector2.zero;
                return l;
            }
            var slots = Layer("Slots"); var obstacles = Layer("Obstacles"); var threads = Layer("Threads"); var wires = Layer("Wires");
            var markers = Layer("Markers"); var yarn = Layer("Yarn"); var overlay = Layer("Overlay"); var fxLayer = Layer("Fx");
            var fx = fxLayer.gameObject.AddComponent<BoardFx>();
            var v = rt.gameObject.AddComponent<BoardView>();
            Set(v, "content", content, "fx", fx, "slotLayer", slots, "obstacleLayer", obstacles, "threadLayer", threads, "wireLayer", wires,
                "markerLayer", markers, "yarnLayer", yarn, "overlayLayer", overlay);
            return v;
        }

        // =========================================================================== Main.unity

        static void BakeScene(Prefabs p, UIPrefabs ui)
        {
            var scene = EditorSceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "Untangle App" || go.name == "EventSystem") Object.DestroyImmediate(go);

            var cam = Camera.main;
            if (cam == null) { cam = new GameObject("Main Camera").AddComponent<Camera>(); cam.tag = "MainCamera"; cam.orthographic = true; }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Cream;

            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

            var appGo = new GameObject("Untangle App");
            var app = appGo.AddComponent<App>();

            var cgo = new GameObject("Canvas", typeof(RectTransform)) { layer = 5 };
            cgo.transform.SetParent(appGo.transform, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(390, 844);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            cgo.AddComponent<GraphicRaycaster>();

            var bg = UI.Img(cgo.transform, "Background", null, Color.white);   // Figma: FFE3EA -> FFF6EC at 55%
            UI.Stretch(bg.rectTransform);
            bg.gameObject.AddComponent<UIGradient>();

            var safe = UI.Stretch(UI.Rect(cgo.transform, "SafeArea"));
            var column = UI.Rect(safe, "Column");
            column.anchorMin = new Vector2(0.5f, 0); column.anchorMax = new Vector2(0.5f, 1);
            column.sizeDelta = new Vector2(390, 0);

            T Screen<T>(T prefab, bool active) where T : ScreenBase
            {
                var s = Inst(prefab, column);
                s.gameObject.SetActive(active);
                return s;
            }
            var home = Screen(p.home, true);
            var level = Screen(p.levelSelect, false);
            var how = Screen(p.howTo, false);
            var game = Screen(p.game, false);

            var overlay = UI.Stretch(UI.Rect(cgo.transform, "Overlay"));
            var toasts = UI.Stretch(UI.Rect(safe, "Toasts"));
            toasts.SetAsLastSibling();

            Set(app, "canvas", canvas, "scaler", scaler, "safe", safe, "column", column, "overlay", overlay, "toasts", toasts,
                "home", home, "levelSelect", level, "howTo", how, "game", game, "prefabs", ui);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
