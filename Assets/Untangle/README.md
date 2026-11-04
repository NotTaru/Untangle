# Untangle — Unity project notes

Unity 6000.5.10f1 · URP 2D template · uGUI · DOTween (free) · new Input System.

## Run it
1. Open the project. Wait for import + compile.
2. Open `Assets/Untangle/Scenes/Main.unity` (or menu **Untangle ▸ Open Main Scene**) and press Play.
   The game builds itself at runtime (`App.cs`), so the scene only needs its camera.
3. Game view: pick a portrait resolution such as 1170 x 2532 (Simulator works too).

## Folders
| Path | What |
| --- | --- |
| `Scripts/Core` | Pure C# rules: geometry, crossings, moves, mechanics, BFS solver, validator. No UnityEngine, so it is unit-testable and shared by the editor tool. |
| `Scripts/Game` | `App` (root, navigation, sheets, toasts), `UIKit` (palette, sprites, fonts, uGUI factory, tween helpers), `Services` (save, economy, levels, sound/haptic hooks). |
| `Scripts/Game/Board` | `BoardView` (render + drag / tap-to-move + hint/eraser overlays), `YarnView`, `WireView`, `SlotView`, `ObstacleView`, `BoardFx`. |
| `Scripts/Game/Screens` | Home, Level Select, How to play, Gameplay (HUD, toolbar, undo/hint/eraser, win/lose/pause), popups (top-up, coins, settings, mechanic intro). |
| `Editor` | **Untangle ▸ Level Editor** (Ctrl/Cmd+Shift+L), validation menu, debug menu, sprite import rules. |
| `Resources/Levels` | One JSON per level (`level_026.json`). |
| `Resources/Sprites` | Art exported from the Figma file (Puzzle 2 page) at 3x. |
| `Resources/Fonts` | Fredoka Bold, Nunito Bold / ExtraBold (SIL OFL, see FONTS-LICENSE-OFL.txt). |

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
- Sound: drop clips named `tap, boop, pop, bonk, mrrp, tear, unlock, click, yawn, rewind, chime, poof, win, lose, coin` into `Resources/Audio`.
- Haptics: `Feedback.Haptic()` uses `Handheld.Vibrate` for errors/success only; swap in Nice Vibrations later.
- Sprites are uncompressed singles; move them into an ASTC Sprite Atlas before release.

## Debug menu
Untangle ▸ Debug: Unlock All Levels · Add 500 Coins + 100 Diamonds · Reset Save Data.
