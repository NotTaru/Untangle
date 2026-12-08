# Untangle — Unity project notes

Unity 6000.5.10f1 · URP 2D template · uGUI + TextMeshPro · DOTween (free) · new Input System.

## Run it
1. Open the project. Wait for import + compile.
2. Open `Assets/Untangle/Scenes/Main.unity` (or menu **Untangle ▸ Open Main Scene**) and press Play.
   The scene holds the camera, EventSystem and `Untangle App` (canvas, safe area, the four screens).
3. Game view: pick a portrait resolution such as 1170 x 2532 (Simulator works too).

## Folders
| Path | What |
| --- | --- |
| `Scripts/Core` | Pure C# rules: geometry, crossings, moves, mechanics, BFS solver, validator. No UnityEngine, so it is unit-testable and shared by the editor tool. |
| `Scripts/Core` asmdef | `Untangle.Core.asmdef` has No Engine References ticked: the compiler rejects any UnityEngine use in Core. |
| `Scripts/Game` | `App` (scene root: navigation, sheet stack, toasts, spend effect), `ScreenBase`, `UIPrefabs` (what gets instantiated), `UIKit` (Figma palette tokens, sprite/font loading, small uGUI factory for runtime effects, DOTween helpers), `Services` (save, economy, levels, sound/haptic hooks, placeholder ads). |
| `Scripts/Game/UI` | Widget components on the prefabs: `PillButton`, `CurrencyPill`, `StatChip`, `ToolButton`, `LevelTile`, `SettingsToggle`, `ToastView`, `AdOverlay`, plus `PressScale` / `PressSink` (button press), `UIGradient`, `DashedOutline`. |
| `Scripts/Game/Sheets` | `SheetView` (the shared frame: scrim, panel, A7 enter motion), one `SheetContent` per sheet, `Shop` and `MechanicIntro` entry points. |
| `Scripts/Game/Board` | `BoardView` (render + drag / tap-to-move + hint/eraser overlays), `YarnView`, `WireView`, `SlotView`, `ObstacleView`, `BoardFx`. |
| `Scripts/Game/Screens` | `HomeScreen`, `LevelSelectScreen`, `HowToPlayScreen` (+ `MiniBoard`), `GameScreen` (HUD, toolbar, undo/hint/eraser, win/lose/pause). |
| `Prefabs` | The hand-built UI (see below). |
| `Editor` | **Untangle ▸ Level Editor** (Ctrl/Cmd+Shift+L), **Untangle ▸ Validate UI Prefabs**, validation menu, debug menu, sprite import rules. |
| `Resources/Levels` | One JSON per level (`level_026.json`). |
| `Resources/Sprites` | Art exported from the Figma file (Puzzle 2 page) at 3x. |
| `Resources/Fonts` | Fredoka Bold, Nunito Bold / ExtraBold (SIL OFL, see FONTS-LICENSE-OFL.txt) and their TMP SDF assets. Fallbacks: Fredoka → Nunito ExtraBold → LiberationSans (∞ → ●). The logo uses its own `Fredoka-Bold Logo SDF` (20px padding for the thick outline). |

## UI: hand-built prefabs
Everything on screen is a prefab under `Assets/Untangle/Prefabs`, laid out at the Figma 390 x 844 frame size (Figma "Puzzle 2" page).
Edit them in Prefab Mode; scripts only hold references (`[SerializeField]`) and wire buttons in `Init` / `OnOpen`.

| Folder | Prefabs |
| --- | --- |
| `Widgets` | Button Primary (+ Secondary, Mint variants), Icon Button, Coin Pill, Diamond Pill, Stat Chip (+ Progress variant), Tool Button, Settings Toggle, Level Tile, Toast, Ad Overlay |
| `Sheets` | Sheet Frame (bottom) and Sheet Frame Center; Pause, Settings, Out of Moves, Need Coins, Get Diamonds, Win, Mechanic Intro are variants of them |
| `Screens` | Home, Level Select, How To Play, Gameplay (placed under `Canvas/SafeArea/Column` in Main.unity) |
| `Board` | Yarn, Slot Normal / Switch / Thin, Wire, Sleeping Mochi (instantiated per level by `BoardView`) |

- Change a widget once and every screen picks it up (nested prefabs). Styles are variants, so recolour Button Primary's variants rather than copying it.
- New sheet: make a variant of `Sheet Frame`, add a `SheetContent` subclass on its root, add it to `UIPrefabs.asset`, open it with `app.OpenSheet(app.Prefabs.x)`.
  List the rows that should rise in on `SheetView › Reveal` (A7 timings are fields on `SheetView`).
- Built at runtime on purpose: the board pieces (counts differ per level), the level grid (`Level Tile` x 50), diamond pack rows (from `Economy.DiamondPacks`), and effects (markers, confetti, coins, sparkles).
- Run **Untangle ▸ Validate UI Prefabs** after editing: it lists any reference left empty (a broken hookup otherwise only shows up in Play mode).
- Prefab YAML is hard to review in diffs: keep UI commits small and test a playthrough after each.

## Level JSON
Coordinates are slot centres on the 342 x 412 board (origin top-left, y down) — the Figma numbers.
```json
{
  "id": 26, "intro": "switch", "moves": 0,
  "slots":  [{ "id": "s7", "x": 40, "y": 366, "type": "switch", "unlocks": ["F"] }],
  "yarns":  [{ "id": "F", "slot": "s5", "color": "Pink", "lock": "switch", "sleepy": 0, "twin": "" }],
  "wires":  ["B-E", "A-D"],
  "obstacles": [{ "type": "sleepingMochi", "size": "Large", "x": 171, "y": 206 }],
  "solution": [{ "yarn": "E", "slot": "s7" }],
  "meta": { "optimal": 2, "startCrossings": 2 }
}
```
- `type`: normal | switch | thin. `lock`: none | permanent | switch. `sleepy`: moves before it naps (0 = normal). `twin`: partner id (set on both).
- `moves`: 0 = automatic (optimal + tier buffer: Normal +3, Difficult +2, Paywall +1); any number > 0 overrides it. `tutorial: true` = no limit.
- `solution` and `meta` are written by the Level Editor on save.

## Level Editor
Tools: Select/Move, + Slot, + Yarn, Wire (click two yarn; hold Shift to chain), + Mochi, Delete. "Figma grid" snaps to the
40/105/171/237/302 × 46/126/206/286/366 grid. The panel shows start crossings, optimal solution (step slider previews it), the
move limit, and errors/warnings: unsolvable, wire through a yarn (closer than 22px to its centre), overlapping wires, dots closer than 34px, wire closer than
25px to a yarn, fewer than 2 spare slots, slot too close to a cushion, and side mechanics that are not actually needed.
**Play test** saves and starts Play mode directly in that level.

## Drop rule and readability (Nov 4)
- Yarn balls are drawn 40px and slots 40px. A drop is refused when a wire would come within 22px of another yarn's centre,
  i.e. when it would visibly touch the ball (`Board.YarnRadius`).
- Picking up a yarn marks every free slot green (allowed) or red X (blocked). Hovering a blocked slot rings the yarn in the way
  and says why; the first refused drop shows a one-time "Keep wires clear" popup (`MechanicIntro.BlockedRule`).
- Hovering an allowed slot snaps the dashed wires there and shows the crossing dots the drop would make.
- The Crossings chip has a progress bar (start count → 0) and shows -N / +N after each move.
- Levels: every Normal level, and every level up to 20, can be solved by only ever lowering the crossing count.
  `meta.greedyWin` = chance of winning by always picking any count-lowering move (Level Editor: "Greedy win").

## Placeholders in this milestone
- Shop packs show a toast — no IAP. Ads, daily rewards, themes: not built.
- Sound: every cue in `Cue` has a first-pass clip in `Resources/Audio` (music in `Resources/Audio/Music`).
  Sources and licenses: [AUDIO_CREDITS.md](AUDIO_CREDITS.md). To swap a sound, replace the file, keeping the cue name.
- Haptics: `Feedback.Haptic()` uses `Handheld.Vibrate` for errors/success only; swap in Nice Vibrations later.
- Sprites are uncompressed singles; move them into an ASTC Sprite Atlas before release.

## Debug menu
Untangle ▸ Debug: Unlock All Levels · Add 500 Coins + 100 Diamonds · Reset Save Data.
