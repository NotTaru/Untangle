using System.Collections.Generic;
using System.IO;
using System.Linq;
using Untangle.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Untangle.EditorTools
{
    /// Untangle ▸ Level Editor. Draw slots, yarn, wires and Mochi cushions on the 342 x 412 board;
    /// the solver runs live and the panel lists every GDD rule the layout breaks.
    public class LevelEditorWindow : EditorWindow
    {
        public const string LevelFolder = "Assets/Untangle/Resources/Levels";
        enum Tool { Select, Slot, Yarn, Wire, Mochi, Delete }
        static readonly string[] ToolNames = { "Select / Move", "+ Slot", "+ Yarn", "Wire", "+ Mochi", "Delete" };
        static readonly string[] Colors = { "Pink", "Mint", "Lavender", "Butter" };
        static readonly string[] SlotTypes = { "normal", "switch", "thin" };
        static readonly string[] Locks = { "none", "permanent", "switch" };
        static readonly string[] Intros = { "", "sleepingMochi", "switch", "sleepy", "twins", "thin" };
        static readonly string[] TierNames = { "Normal (+3)", "Difficult (+2)", "Paywall (+1)" };

        LevelData level;
        string path;
        Tool tool;
        bool snap = true;
        int snapStep = 1;
        bool grid = true;
        // selection: 's' slot, 'y' yarn, 'o' obstacle
        char selKind; int selIndex = -1;
        int wireFrom = -1;
        bool dragging; Vector2 dragOffset;
        ValidationReport report;
        bool dirty, reportDirty = true;
        int previewStep;
        Vector2 sideScroll;
        string[] files = new string[0];
        int fileIndex = -1;
        Rect boardRect; float scale = 1.3f;
        // generator
        bool genOpen;
        GenSettings gen = new GenSettings();
        List<GenCandidate> candidates = new List<GenCandidate>();
        int candidateIndex = -1;

        static readonly float[] GridX = { 40, 105, 171, 237, 302 };
        static readonly float[] GridY = { 46, 126, 206, 286, 366 };

        [MenuItem("Untangle/Level Editor %#l", priority = 0)]
        public static void Open() => GetWindow<LevelEditorWindow>("Untangle Levels").minSize = new Vector2(860, 620);

        void OnEnable() { RefreshFiles(); if (level == null) { if (files.Length > 0) Load(0); else NewLevel(); } }

        void RefreshFiles()
        {
            Directory.CreateDirectory(LevelFolder);
            files = Directory.GetFiles(LevelFolder, "*.json").Select(f => f.Replace('\\', '/')).OrderBy(f => f).ToArray();
            fileIndex = System.Array.IndexOf(files, path);
        }

        void Load(int i)
        {
            if (i < 0 || i >= files.Length) return;
            fileIndex = i; path = files[i];
            level = JsonUtility.FromJson<LevelData>(File.ReadAllText(path));
            Normalize(); ClearSel(); dirty = false; reportDirty = true; previewStep = 0;
        }

        void NewLevel()
        {
            int id = 1;
            foreach (var f in files) { var d = JsonUtility.FromJson<LevelData>(File.ReadAllText(f)); if (d != null) id = Mathf.Max(id, d.id + 1); }
            level = new LevelData { id = id };
            path = null; Normalize(); ClearSel(); dirty = true; reportDirty = true;
        }

        void Normalize()
        {
            level.slots ??= new SlotData[0]; level.yarns ??= new YarnData[0]; level.wires ??= new string[0];
            level.obstacles ??= new ObstacleData[0]; level.solution ??= new MoveData[0]; level.meta ??= new MetaData();
            foreach (var s in level.slots) s.unlocks ??= new string[0];
        }

        void ClearSel() { selKind = '\0'; selIndex = -1; wireFrom = -1; }

        void Changed() { dirty = true; reportDirty = true; previewStep = 0; Repaint(); }

        // ------------------------------------------------------------------ GUI

        void OnGUI()
        {
            if (level == null) NewLevel();
            if (reportDirty) { report = LevelValidator.Validate(level); reportDirty = false; }
            DrawToolbar();
            var area = new Rect(0, 24, position.width - 300, position.height - 24);
            scale = Mathf.Min((area.width - 40) / Board.BoardW, (area.height - 40) / Board.BoardH);
            boardRect = new Rect(area.x + (area.width - Board.BoardW * scale) / 2, area.y + 20, Board.BoardW * scale, Board.BoardH * scale);
            DrawBoard();
            HandleInput();
            GUILayout.BeginArea(new Rect(position.width - 300, 24, 300, position.height - 24), EditorStyles.helpBox);
            sideScroll = GUILayout.BeginScrollView(sideScroll);
            DrawLevelPanel();
            DrawSelectionPanel();
            DrawDifficulty();
            DrawReport();
            DrawGenerator();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawToolbar()
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            var names = files.Select(Path.GetFileNameWithoutExtension).ToArray();
            int ni = EditorGUILayout.Popup(fileIndex, names, EditorStyles.toolbarPopup, GUILayout.Width(130));
            if (ni != fileIndex && (!dirty || EditorUtility.DisplayDialog("Unsaved changes", "Discard changes to this level?", "Discard", "Cancel"))) Load(ni);
            if (GUILayout.Button("New", EditorStyles.toolbarButton, GUILayout.Width(40))) NewLevel();
            if (GUILayout.Button("Duplicate", EditorStyles.toolbarButton, GUILayout.Width(64))) { level = JsonUtility.FromJson<LevelData>(JsonUtility.ToJson(level)); level.id += 1; path = null; Changed(); }
            if (GUILayout.Button(dirty ? "Save *" : "Save", EditorStyles.toolbarButton, GUILayout.Width(50))) SaveLevel();
            if (GUILayout.Button("▶ Play test", EditorStyles.toolbarButton, GUILayout.Width(76))) PlayTest();
            GUILayout.Space(12);
            tool = (Tool)GUILayout.Toolbar((int)tool, ToolNames, EditorStyles.toolbarButton, GUILayout.Width(440));
            GUILayout.Space(8);
            grid = GUILayout.Toggle(grid, "Figma grid", EditorStyles.toolbarButton, GUILayout.Width(70));
            snap = GUILayout.Toggle(snap, "Snap", EditorStyles.toolbarButton, GUILayout.Width(44));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        Vector2 ToGui(float x, float y) => new Vector2(boardRect.x + x * scale, boardRect.y + y * scale);
        Vector2 ToGui(Vec2 p) => ToGui(p.x, p.y);
        Vector2 ToBoard(Vector2 g) => new Vector2((g.x - boardRect.x) / scale, (g.y - boardRect.y) / scale);

        Vector2 Snap(Vector2 p)
        {
            if (grid)
            {
                float bx = GridX.OrderBy(v => Mathf.Abs(v - p.x)).First(), by = GridY.OrderBy(v => Mathf.Abs(v - p.y)).First();
                if (Mathf.Abs(bx - p.x) < 14) p.x = bx;
                if (Mathf.Abs(by - p.y) < 14) p.y = by;
            }
            if (snap) { p.x = Mathf.Round(p.x / snapStep) * snapStep; p.y = Mathf.Round(p.y / snapStep) * snapStep; }
            p.x = Mathf.Clamp(p.x, 24, Board.BoardW - 24); p.y = Mathf.Clamp(p.y, 24, Board.BoardH - 24);
            return p;
        }

        // ------------------------------------------------------------------ drawing

        void DrawBoard()
        {
            EditorGUI.DrawRect(new Rect(boardRect.x - 4, boardRect.y - 4, boardRect.width + 8, boardRect.height + 8), new Color(0.91f, 0.81f, 0.76f));
            EditorGUI.DrawRect(boardRect, new Color(1f, 0.98f, 0.96f));
            if (grid)
            {
                Handles.color = new Color(0.9f, 0.8f, 0.75f, 0.5f);
                foreach (var x in GridX) Handles.DrawLine(ToGui(x, 0), ToGui(x, Board.BoardH));
                foreach (var y in GridY) Handles.DrawLine(ToGui(0, y), ToGui(Board.BoardW, y));
            }
            if (Event.current.type != EventType.Repaint) return;

            Board board; BoardState st;
            try { board = new Board(level); st = board.InitialState(); }
            catch { return; }
            // preview the solution step by step
            if (report != null && report.solution.Count > 0 && previewStep > 0)
                for (int i = 0; i < Mathf.Min(previewStep, report.solution.Count); i++) { var r = board.TryMove(st, report.solution[i].yarn, report.solution[i].slot); if (r.ok) st = r.next; }
            var ev = board.Evaluate(st);

            foreach (var o in board.obstacles)
            {
                Handles.color = new Color(1f, 0.79f, 0.84f, 0.5f);
                Handles.DrawSolidDisc(ToGui(o.c), Vector3.forward, o.r * scale);
                Handles.color = new Color(1f, 0.35f, 0.43f, 0.6f);
                Handles.DrawWireDisc(ToGui(o.c), Vector3.forward, (o.r + 24) * scale);
                Tex("obs_asleep", ToGui(o.c), o.r * 2 * scale);
            }
            for (int s = 0; s < board.SlotCount; s++)
            {
                string sp = board.slotType[s] == SlotType.Switch ? (st.switchOn[s] ? "switch_on" : "switch_off") : board.slotType[s] == SlotType.Thin ? (st.slotBroken[s] ? "thin_broken" : "thin_intact") : "slot_empty";
                Tex(sp, ToGui(board.slotPos[s]), (board.slotType[s] == SlotType.Thin ? 60 : 48) * scale);
                if (selKind == 's' && selIndex == s) Ring(ToGui(board.slotPos[s]), 30 * scale, Color.cyan);
                foreach (int u in board.switchUnlocks[s]) if (board.Alive(st, u)) { Handles.color = new Color(1f, 0.48f, 0.64f); Handles.DrawDottedLine(ToGui(board.slotPos[s]), ToGui(board.YarnPos(st, u)), 4); }
            }
            for (int w = 0; w < board.wires.Length; w++)
            {
                if (!board.WireAlive(st, w)) continue;
                var a = ToGui(board.YarnPos(st, board.wires[w].a)); var b = ToGui(board.YarnPos(st, board.wires[w].b));
                Handles.color = ev.wireRed[w] ? new Color(1f, 0.35f, 0.43f) : new Color(0.7f, 0.62f, 0.86f);
                Handles.DrawAAPolyLine(5f * scale, a, b);
            }
            for (int y = 0; y < board.YarnCount; y++)
            {
                int p = st.twin[y];
                if (p > y && board.Alive(st, p)) { Handles.color = new Color(0.7f, 0.62f, 0.86f, 0.7f); Handles.DrawDottedLine(ToGui(board.YarnPos(st, y)), ToGui(board.YarnPos(st, p)), 3); }
            }
            foreach (var c in ev.crossPairs) Tex("crossing_marker", ToGui(c.p), 16 * scale);
            for (int y = 0; y < board.YarnCount; y++)
            {
                if (!board.Alive(st, y)) continue;
                var g = ToGui(board.YarnPos(st, y));
                string face = board.IsLocked(st, y) ? "Locked" : board.IsAsleep(st, y) ? "Asleep" : ev.crossings == 0 ? "Solved" : board.slotType[st.yarnSlot[y]] == SlotType.Thin ? "Nervous" : ev.yarnTangled[y] ? "Grumpy" : "Default";
                Tex(face == "Locked" ? "yarn_Locked_Grey" : $"yarn_{face}_{board.yarnColor[y]}", g, 48 * scale);
                var label = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.35f, 0.24f, 0.21f) } };
                string extra = (level.yarns[y].sleepy > 0 ? $" z{st.sleepyLeft[y]}" : "") + (board.yarnLock[y] == LockType.Switch ? " ⚿" : "");
                GUI.Label(new Rect(g.x - 30, g.y - 34 * scale, 60, 16), board.yarnId[y] + extra, label);
                if (selKind == 'y' && selIndex == y) Ring(g, 28 * scale, Color.cyan);
                if (wireFrom == y) Ring(g, 30 * scale, new Color(1f, 0.6f, 0.2f));
            }
            if (wireFrom >= 0 && wireFrom < level.yarns.Length)
            {
                var from = SlotPos(level.yarns[wireFrom].slot);
                Handles.color = new Color(1f, 0.6f, 0.2f); Handles.DrawDottedLine(ToGui(from.x, from.y), Event.current.mousePosition, 4);
            }
            var info = new GUIStyle(EditorStyles.miniBoldLabel) { normal = { textColor = new Color(0.35f, 0.24f, 0.21f) } };
            GUI.Label(new Rect(boardRect.x, boardRect.yMax + 4, boardRect.width, 18),
                $"Crossings {ev.crossings}   ·   step {previewStep}/{(report != null ? report.solution.Count : 0)}   ·   {tool}: " + Help(), info);
        }

        string Help() => tool switch
        {
            Tool.Select => "drag slots / yarn / Mochi; click to edit on the right",
            Tool.Slot => "click empty space to add a slot",
            Tool.Yarn => "click an empty slot to put a yarn ball on it",
            Tool.Wire => "click two yarn balls to add / remove the wire between them",
            Tool.Mochi => "click to place a Large cushion (switch size on the right)",
            _ => "click a slot, yarn or cushion to delete it",
        };

        void Tex(string name, Vector2 center, float size)
        {
            var t = Resources.Load<Texture2D>("Sprites/" + name);
            if (t == null) return;
            float w = size, h = size * t.height / Mathf.Max(1, t.width);
            GUI.DrawTexture(new Rect(center.x - w / 2, center.y - h / 2, w, h), t, ScaleMode.ScaleToFit, true);
        }

        void Ring(Vector2 c, float r, Color col) { Handles.color = col; Handles.DrawWireDisc(c, Vector3.forward, r); Handles.DrawWireDisc(c, Vector3.forward, r + 1); }

        Vector2 SlotPos(string id) { var s = level.slots.FirstOrDefault(x => x.id == id); return s == null ? Vector2.zero : new Vector2(s.x, s.y); }

        // ------------------------------------------------------------------ input

        int HitSlot(Vector2 b) { for (int i = 0; i < level.slots.Length; i++) if (Vector2.Distance(b, new Vector2(level.slots[i].x, level.slots[i].y)) < 26) return i; return -1; }
        int HitYarn(Vector2 b) { for (int i = 0; i < level.yarns.Length; i++) if (Vector2.Distance(b, SlotPos(level.yarns[i].slot)) < 24) return i; return -1; }
        int HitObstacle(Vector2 b) { for (int i = 0; i < level.obstacles.Length; i++) if (Vector2.Distance(b, new Vector2(level.obstacles[i].x, level.obstacles[i].y)) < level.obstacles[i].Radius) return i; return -1; }

        void HandleInput()
        {
            var e = Event.current;
            if (!boardRect.Contains(e.mousePosition) && !dragging) return;
            var b = ToBoard(e.mousePosition);
            if (e.type == EventType.MouseMove && wireFrom >= 0) Repaint();
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                int y = HitYarn(b), s = HitSlot(b), o = HitObstacle(b);
                switch (tool)
                {
                    case Tool.Select:
                        if (y >= 0) { Select('y', y); var sp = SlotPos(level.yarns[y].slot); dragOffset = sp - b; dragging = true; }
                        else if (s >= 0) { Select('s', s); dragOffset = new Vector2(level.slots[s].x, level.slots[s].y) - b; dragging = true; }
                        else if (o >= 0) { Select('o', o); dragOffset = new Vector2(level.obstacles[o].x, level.obstacles[o].y) - b; dragging = true; }
                        else ClearSel();
                        break;
                    case Tool.Slot:
                        if (s < 0) { var p = Snap(b); Undo(); AddSlot(p); Select('s', level.slots.Length - 1); Changed(); }
                        break;
                    case Tool.Yarn:
                        if (s >= 0 && level.yarns.All(x => x.slot != level.slots[s].id)) { Undo(); AddYarn(level.slots[s].id); Select('y', level.yarns.Length - 1); Changed(); }
                        else if (s < 0) { var p = Snap(b); Undo(); AddSlot(p); AddYarn(level.slots[level.slots.Length - 1].id); Select('y', level.yarns.Length - 1); Changed(); }
                        break;
                    case Tool.Wire:
                        if (y < 0) { wireFrom = -1; break; }
                        if (wireFrom < 0) wireFrom = y;
                        else if (wireFrom != y) { Undo(); ToggleWire(level.yarns[wireFrom].id, level.yarns[y].id); wireFrom = e.shift ? y : -1; Changed(); }
                        break;
                    case Tool.Mochi:
                        { Undo(); var p = Snap(b); level.obstacles = level.obstacles.Append(new ObstacleData { x = p.x, y = p.y, size = "Large" }).ToArray(); Select('o', level.obstacles.Length - 1); Changed(); }
                        break;
                    case Tool.Delete:
                        Undo();
                        if (y >= 0) DeleteYarn(y); else if (o >= 0) level.obstacles = level.obstacles.Where((_, i) => i != o).ToArray(); else if (s >= 0) DeleteSlot(s);
                        ClearSel(); Changed();
                        break;
                }
                e.Use(); Repaint();
            }
            else if (e.type == EventType.MouseDrag && dragging && tool == Tool.Select)
            {
                var p = Snap(b + dragOffset);
                if (selKind == 'y') { var s = level.slots.First(x => x.id == level.yarns[selIndex].slot); s.x = p.x; s.y = p.y; }
                else if (selKind == 's') { level.slots[selIndex].x = p.x; level.slots[selIndex].y = p.y; }
                else if (selKind == 'o') { level.obstacles[selIndex].x = p.x; level.obstacles[selIndex].y = p.y; }
                dirty = true; previewStep = 0; e.Use(); Repaint();
            }
            else if (e.type == EventType.MouseUp && dragging) { dragging = false; reportDirty = true; Repaint(); }
            else if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace) && selIndex >= 0)
            {
                Undo();
                if (selKind == 'y') DeleteYarn(selIndex); else if (selKind == 's') DeleteSlot(selIndex); else if (selKind == 'o') level.obstacles = level.obstacles.Where((_, i) => i != selIndex).ToArray();
                ClearSel(); Changed(); e.Use();
            }
        }

        void Select(char kind, int i) { selKind = kind; selIndex = i; GUI.FocusControl(null); }

        // simple undo: snapshot JSON before each edit (Ctrl+Z via the panel button)
        readonly Stack<string> undo = new Stack<string>();
        void Undo() { undo.Push(JsonUtility.ToJson(level)); if (undo.Count > 50) { var arr = undo.ToArray().Take(50).Reverse().ToArray(); undo.Clear(); foreach (var a in arr) undo.Push(a); } }
        void DoUndo() { if (undo.Count == 0) return; level = JsonUtility.FromJson<LevelData>(undo.Pop()); Normalize(); ClearSel(); Changed(); }

        string NextSlotId() { int i = 0; while (level.slots.Any(s => s.id == "s" + i)) i++; return "s" + i; }
        string NextYarnId() { for (char c = 'A'; c <= 'Z'; c++) if (level.yarns.All(y => y.id != c.ToString())) return c.ToString(); return "Y" + level.yarns.Length; }

        void AddSlot(Vector2 p) => level.slots = level.slots.Append(new SlotData { id = NextSlotId(), x = p.x, y = p.y, type = "normal" }).ToArray();
        void AddYarn(string slot) => level.yarns = level.yarns.Append(new YarnData { id = NextYarnId(), slot = slot, color = Colors[level.yarns.Length % Colors.Length] }).ToArray();

        void ToggleWire(string a, string b)
        {
            string k1 = a + "-" + b, k2 = b + "-" + a;
            if (level.wires.Contains(k1) || level.wires.Contains(k2)) level.wires = level.wires.Where(w => w != k1 && w != k2).ToArray();
            else level.wires = level.wires.Append(k1).ToArray();
        }

        void DeleteYarn(int i)
        {
            string id = level.yarns[i].id;
            level.wires = level.wires.Where(w => !w.Split('-').Contains(id)).ToArray();
            foreach (var y in level.yarns) if (y.twin == id) y.twin = "";
            foreach (var s in level.slots) s.unlocks = s.unlocks.Where(u => u != id).ToArray();
            level.yarns = level.yarns.Where((_, k) => k != i).ToArray();
        }

        void DeleteSlot(int i)
        {
            string id = level.slots[i].id;
            int y = System.Array.FindIndex(level.yarns, x => x.slot == id);
            if (y >= 0) DeleteYarn(y);
            level.slots = level.slots.Where((_, k) => k != i).ToArray();
        }

        // ------------------------------------------------------------------ side panel

        void DrawLevelPanel()
        {
            EditorGUILayout.LabelField("Level", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            level.id = EditorGUILayout.IntField("Id", level.id);
            level.name = EditorGUILayout.TextField("Name", level.name);
            level.tutorial = EditorGUILayout.Toggle("Tutorial (no limit)", level.tutorial);
            int ti = Mathf.Max(0, System.Array.IndexOf(Progression.Tiers, Progression.TierOf(level)));
            level.tier = Progression.Tiers[EditorGUILayout.Popup(new GUIContent("Tier", "Normal +3 spare moves · Difficult +2 · Paywall +1 (one solution)"), ti, TierNames)];
            int ii = Mathf.Max(0, System.Array.IndexOf(Intros, level.intro ?? ""));
            level.intro = Intros[EditorGUILayout.Popup("Intro popup", ii, Intros.Select(s => s == "" ? "(none)" : s).ToArray())];
            level.moves = EditorGUILayout.IntField(new GUIContent("Moves (0 = auto)", "Hand-set value overrides optimal + tier buffer"), level.moves);
            if (EditorGUI.EndChangeCheck()) Changed();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Undo edit")) DoUndo();
                if (GUILayout.Button("Clear wires")) { Undo(); level.wires = new string[0]; Changed(); }
            }
            EditorGUILayout.Space();
        }

        void DrawSelectionPanel()
        {
            if (selIndex < 0) return;
            EditorGUILayout.LabelField("Selection", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            if (selKind == 's' && selIndex < level.slots.Length)
            {
                var s = level.slots[selIndex];
                EditorGUILayout.LabelField("Slot", s.id);
                s.x = EditorGUILayout.FloatField("X", s.x); s.y = EditorGUILayout.FloatField("Y", s.y);
                s.type = SlotTypes[EditorGUILayout.Popup("Type", Mathf.Max(0, System.Array.IndexOf(SlotTypes, s.type)), SlotTypes)];
                if (s.type == "switch")
                {
                    EditorGUILayout.LabelField("Unlocks (set those yarn to lock = switch)", EditorStyles.miniLabel);
                    foreach (var y in level.yarns)
                    {
                        bool on = s.unlocks.Contains(y.id);
                        bool nv = EditorGUILayout.ToggleLeft(y.id + " (" + y.color + ")", on);
                        if (nv != on) { s.unlocks = nv ? s.unlocks.Append(y.id).ToArray() : s.unlocks.Where(u => u != y.id).ToArray(); if (nv) y.@lock = "switch"; }
                    }
                }
            }
            else if (selKind == 'y' && selIndex < level.yarns.Length)
            {
                var y = level.yarns[selIndex];
                EditorGUILayout.LabelField("Yarn", y.id + " on " + y.slot);
                y.color = Colors[EditorGUILayout.Popup("Color", Mathf.Max(0, System.Array.IndexOf(Colors, y.color)), Colors)];
                y.@lock = Locks[EditorGUILayout.Popup("Lock", Mathf.Max(0, System.Array.IndexOf(Locks, y.@lock)), Locks)];
                y.sleepy = EditorGUILayout.IntSlider(new GUIContent("Sleepy moves", "0 = normal yarn"), y.sleepy, 0, 3);
                var others = new[] { "(none)" }.Concat(level.yarns.Where(o => o != y).Select(o => o.id)).ToArray();
                int ti = Mathf.Max(0, System.Array.IndexOf(others, y.twin));
                int nt = EditorGUILayout.Popup("Twin", ti, others);
                string newTwin = nt == 0 ? "" : others[nt];
                if (newTwin != y.twin)
                {
                    foreach (var o in level.yarns) if (o.id == y.twin || o.twin == y.id) o.twin = "";
                    y.twin = newTwin;
                    var p = level.yarns.FirstOrDefault(o => o.id == newTwin); if (p != null) { p.twin = y.id; p.color = y.color; }
                }
                EditorGUILayout.LabelField("Wires: " + string.Join(", ", level.wires.Where(w => w.Split('-').Contains(y.id))), EditorStyles.wordWrappedMiniLabel);
            }
            else if (selKind == 'o' && selIndex < level.obstacles.Length)
            {
                var o = level.obstacles[selIndex];
                EditorGUILayout.LabelField("Sleeping Mochi");
                o.size = EditorGUILayout.Popup("Size", o.size == "Small" ? 1 : 0, new[] { "Large (r 50)", "Small (r 28)" }) == 1 ? "Small" : "Large";
                o.x = EditorGUILayout.FloatField("X", o.x); o.y = EditorGUILayout.FloatField("Y", o.y);
            }
            if (EditorGUI.EndChangeCheck()) Changed();
            EditorGUILayout.Space();
        }

        void DrawDifficulty()
        {
            var r = report?.difficulty;
            if (r == null) return;
            EditorGUILayout.LabelField("Difficulty", EditorStyles.boldLabel);
            if (!r.Solved) { EditorGUILayout.LabelField(r.hitLimit ? "Too big to measure (node limit)" : "Not solvable"); EditorGUILayout.Space(); return; }
            var big = new GUIStyle(EditorStyles.boldLabel) { fontSize = 20 };
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label($"{r.score:0.0}", big, GUILayout.Width(52));
                string tier = Progression.TierOf(level);
                string fit = r.fits == tier ? $"fits {Cap(tier)}" : $"numbers fit {Cap(r.fits)}, tier is {Cap(tier)}";
                GUILayout.Label($"/ 10\n{fit}", EditorStyles.miniLabel);
            }
            Row("Optimal", $"{r.optimal} moves", "Shortest solution");
            Row("Solutions", r.solutions == 1 ? "1 (unique)" : r.SolutionsText, "Distinct optimal move sequences. Paywall needs exactly 1");
            Row("First moves", $"{r.firstMoves} legal · {r.firstMovesBetter} lower the count", "Fewer legal first moves = easier to think through; if every first move lowers the count the level reads as obvious");
            Row("Worse before better", r.worseBeforeBetter ? "yes" : "no", "Yes = no solution exists that only ever lowers the crossing count, so greedy play gets stuck. Only Difficult/Paywall after level 20");
            Row("Greedy win", r.greedyWin < 0 ? "-" : $"{r.greedyWin:P0}{(r.greedyCapped ? " (estimate)" : "")}", "Chance to win (within the move limit) by always picking any move that lowers the crossing count. High = the count guides the player; low = many 'better' moves are traps. Breathers 50%+, Normal 20%+");
            Row("Yarns moved", $"{r.yarnsMoved} / {r.movableYarns}", "Yarns the optimal solution moves (Paywall: aim for nearly all)");
            Row("Spare slots", r.spareSlots.ToString(), "Normal 3-4 · Difficult and Paywall 2");
            Row("States searched", r.explored.ToString("N0"), "Breadth-first states up to the optimal depth");
            EditorGUILayout.Space();
        }

        void Row(string label, string value, string tip) => EditorGUILayout.LabelField(new GUIContent(label, tip), new GUIContent(value, tip));
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        void DrawGenerator()
        {
            EditorGUILayout.Space();
            genOpen = EditorGUILayout.Foldout(genOpen, "Generator", true, EditorStyles.foldoutHeader);
            if (!genOpen) return;
            EditorGUILayout.HelpBox("Lays out a solved board on the Figma grid, scrambles it with legal moves, solves it, adds the mechanics so they change the solution, and keeps the best candidates. Pick one to load it here, then polish and Save.", MessageType.None);
            if (GUILayout.Button($"Use the 50-level plan for level {level.id}"))
            {
                var c = LevelCurve.For(level.id);
                if (c != null) gen = c; else ShowNotification(new GUIContent($"Level {level.id} is hand-made in the plan"));
            }
            gen.id = level.id;
            int ti = Mathf.Max(0, System.Array.IndexOf(Progression.Tiers, gen.tier));
            gen.tier = Progression.Tiers[EditorGUILayout.Popup("Tier", ti, TierNames)];
            gen.yarns = EditorGUILayout.IntSlider("Yarn", gen.yarns, 4, 8);
            gen.spare = EditorGUILayout.IntSlider(new GUIContent("Spare slots", "Normal 3-4 · Difficult / Paywall 2"), gen.spare, 1, 5);
            gen.wireRatio = EditorGUILayout.Slider(new GUIContent("Wires per yarn", "Hard levels 1.8-2"), gen.wireRatio, 1f, 2.2f);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Optimal moves");
                gen.minOptimal = EditorGUILayout.IntField(gen.minOptimal, GUILayout.Width(40));
                GUILayout.Label("to", GUILayout.Width(18));
                gen.maxOptimal = EditorGUILayout.IntField(gen.maxOptimal, GUILayout.Width(40));
                gen.minOptimal = Mathf.Clamp(gen.minOptimal, 1, 12); gen.maxOptimal = Mathf.Clamp(gen.maxOptimal, gen.minOptimal, 12);
            }
            int si = Mathf.Max(0, System.Array.IndexOf(StartStyle.All, gen.style));
            gen.style = StartStyle.All[EditorGUILayout.Popup(new GUIContent("Start", "Quiet: few crossings (≤3) but many moves · Busy: many crossings (6+)"), si, new[] { "Any", "Quiet (few crossings, many moves)", "Busy (many crossings)" })];
            EditorGUILayout.LabelField("Mechanics", EditorStyles.miniBoldLabel);
            var mech = new List<string>(gen.mechanics ?? new string[0]);
            using (new EditorGUILayout.HorizontalScope())
                for (int i = 0; i < Mech.All.Length; i++)
                {
                    bool on = mech.Contains(Mech.All[i]);
                    bool nv = GUILayout.Toggle(on, Mech.All[i], EditorStyles.miniButton);
                    if (nv && !on) mech.Add(Mech.All[i]); else if (!nv && on) mech.Remove(Mech.All[i]);
                }
            gen.mechanics = mech.ToArray();
            gen.gentle = EditorGUILayout.Toggle(new GUIContent("Gentle", "Breather: short end of the range, crossings guide well (greedy win 50%+)"), gen.gentle);
            gen.allowWbb = EditorGUILayout.Toggle(new GUIContent("Allow step back", "May need a move that adds crossings first. Plan: Difficult/Paywall after level 20 only"), gen.allowWbb);
            gen.greedyTarget = EditorGUILayout.Slider(new GUIContent("Greedy win target", "Wanted chance that picking any crossing-lowering move wins. 1 = forgiving, 0 = full of traps"), gen.greedyTarget, 0f, 1f);
            gen.attempts = EditorGUILayout.IntSlider("Attempts", gen.attempts, 50, 2000);
            gen.seed = EditorGUILayout.IntField(new GUIContent("Seed (0 = random)"), gen.seed);
            if (GUILayout.Button("Generate", GUILayout.Height(24))) RunGenerator();
            for (int i = 0; i < candidates.Count; i++)
            {
                var style = new GUIStyle(EditorStyles.miniButton) { alignment = TextAnchor.MiddleLeft, fontStyle = i == candidateIndex ? FontStyle.Bold : FontStyle.Normal };
                if (GUILayout.Button((i == candidateIndex ? "▶ " : "") + candidates[i].Summary, style)) LoadCandidate(i);
            }
            if (candidates.Count > 0) EditorGUILayout.LabelField("✓ = meets the target · WBB = worse before better", EditorStyles.miniLabel);
        }

        void RunGenerator()
        {
            if (dirty && path != null && !EditorUtility.DisplayDialog("Unsaved changes", "Generated candidates replace the level on the board. Discard your changes?", "Generate", "Cancel")) return;
            var s = gen.Copy(); s.id = level.id;
            try
            {
                candidates = LevelGenerator.Generate(s, t => !EditorUtility.DisplayCancelableProgressBar("Untangle generator", $"Level {s.id} · {s.tier} · attempt {(int)(t * s.attempts)} / {s.attempts}", t));
            }
            finally { EditorUtility.ClearProgressBar(); }
            candidateIndex = -1;
            if (candidates.Count > 0) LoadCandidate(0);
            else ShowNotification(new GUIContent("No candidates: loosen the target"));
        }

        void LoadCandidate(int i)
        {
            candidateIndex = i;
            var d = LevelValidator.Clone(candidates[i].level);
            d.solution = candidates[i].level.solution; d.meta = candidates[i].level.meta;
            d.id = level.id; d.name = level.name; d.intro = level.intro;
            Undo();
            level = d; Normalize(); ClearSel();
            string target = $"{LevelFolder}/level_{level.id:000}.json";
            path = File.Exists(target) ? target : null;
            Changed();
        }

        void DrawReport()
        {
            if (report == null) return;
            EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Start crossings: {report.startCrossings}");
            EditorGUILayout.LabelField(report.optimal >= 0 ? $"Optimal: {report.optimal} moves   ·   Move limit: {(report.moveLimit < 0 ? "∞" : report.moveLimit.ToString())}" : "Optimal: not solvable");
            if (report.solution.Count > 0)
            {
                var b = new Board(level);
                EditorGUILayout.LabelField("Solution: " + string.Join("  ", report.solution.Select(m => $"{b.yarnId[m.yarn]}→{level.slots[m.slot].id}")), EditorStyles.wordWrappedLabel);
                previewStep = EditorGUILayout.IntSlider("Preview step", previewStep, 0, report.solution.Count);
            }
            foreach (var e in report.errors) EditorGUILayout.HelpBox(e, MessageType.Error);
            foreach (var w in report.warnings) EditorGUILayout.HelpBox(w, MessageType.Warning);
            if (report.Ok && report.warnings.Count == 0) EditorGUILayout.HelpBox("Looks good.", MessageType.Info);
            int free = level.slots.Length - level.yarns.Length;
            EditorGUILayout.LabelField($"{level.yarns.Length} yarn · {level.slots.Length} slots ({free} spare) · {level.wires.Length} wires · {level.obstacles.Length} Mochi", EditorStyles.miniLabel);
        }

        // ------------------------------------------------------------------ save / play

        void SaveLevel()
        {
            var rep = LevelValidator.Validate(level);
            level.meta.startCrossings = rep.startCrossings;
            level.meta.optimal = Mathf.Max(0, rep.optimal);
            if (rep.difficulty != null)
            {
                level.meta.difficulty = rep.difficulty.score;
                level.meta.solutions = rep.difficulty.solutions;
                level.meta.firstMoves = rep.difficulty.firstMoves;
                level.meta.worseBeforeBetter = rep.difficulty.worseBeforeBetter;
                level.meta.greedyWin = rep.difficulty.greedyWin;
            }
            level.solution = rep.solution.Select(m => new MoveData { yarn = level.yarns[m.yarn].id, slot = level.slots[m.slot].id }).ToArray();
            if (!rep.Ok && !EditorUtility.DisplayDialog("Level has errors", string.Join("\n", rep.errors), "Save anyway", "Cancel")) return;
            string target = $"{LevelFolder}/level_{level.id:000}.json";
            if (path != target && File.Exists(target) && !EditorUtility.DisplayDialog("Level exists", $"{Path.GetFileName(target)} already exists. Overwrite it?", "Overwrite", "Cancel")) return;
            if (path != null && path != target && File.Exists(path) && EditorUtility.DisplayDialog("Id changed", $"Rename {Path.GetFileName(path)} to {Path.GetFileName(target)}?", "Rename", "Keep both"))
                AssetDatabase.DeleteAsset(path);
            File.WriteAllText(target, JsonUtility.ToJson(level, true));
            AssetDatabase.ImportAsset(target);
            path = target; dirty = false;
            RefreshFiles();
            ShowNotification(new GUIContent("Saved " + Path.GetFileName(target)));
        }

        void PlayTest()
        {
            if (dirty) SaveLevel();
            PlayerPrefs.SetInt("untangle.testLevel", level.id); PlayerPrefs.Save();
            if (EditorApplication.isPlaying) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(UntangleMenu.MainScene);
            EditorApplication.EnterPlaymode();
        }
    }
}
