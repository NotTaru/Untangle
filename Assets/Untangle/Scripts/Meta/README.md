# Meta progression: module map

Shop, daily quests, 7-day login and achievements (Figma Puzzle 2, frames 30-33 and A29-A34).
Each module below says what it owns, what it is linked to and how, and what a change affects.

The main direction of every link: **meta depends on the game, the game never depends on meta.**
The game only knows a few small hooks (Module 3). If a meta module breaks or is removed, the game still plays.

| # | Module | Folder | Assembly |
|---|---|---|---|
| 1 | Meta rules | `Scripts/Meta/Rules` + `Tests/Meta` | `Untangle.Meta.Rules` (no Unity code), `Untangle.Meta.Tests` |
| 2 | Meta data + importer | `Resources/Meta/*.json` + `Editor/Meta` | data files; `Untangle.Meta.Editor` (editor only) |
| 3 | Game hooks | `Scripts/Game/Hooks` + small edits in the game | game (`Assembly-CSharp`) |
| 4 | Meta runtime | `Scripts/Meta/Runtime` + `Editor/Meta/MetaDebugMenu.cs` | `Assembly-CSharp` (namespace `Untangle.Meta`) |
| 5 | Meta widgets | `Scripts/Meta/UI` (widgets + `MetaUI.cs`), `Prefabs/Widgets/Meta`, 8 icons in `Resources/Sprites` | `Assembly-CSharp` |
| 6 | Meta screens + Home rail | `Scripts/Meta/UI` (screens, rail, registry), `Prefabs/Screens/{Shop,Quests,Awards}`, Home.prefab, Main.unity | `Assembly-CSharp` |
| 7 | Pause › Home | `Game/Screens/GameScreen.cs` (OpenPause), `Prefabs/Sheets/Pause.prefab` | game |

---

## 1 · Meta rules

**Owns:** every rule of the meta screens, as plain C# with no Unity code.

| File | What |
|---|---|
| `Catalog.cs` | Row types for the three sheet tabs (`AchievementRow`, `QuestRow`, `LoginRow`), the allowed values (`Stat`, `RewardType`, `MetaIcon`) and `Catalog.Build`, which groups achievement tiers. |
| `CatalogValidator.cs` | Checks the sheet data. Messages name the tab and the sheet row, for example `Achievements row 4 (yarn_apprentice): unknown icon 'pow'`. Bad rows are left out, the good ones still load. |
| `MetaConfig.cs` | Fixed numbers from the Figma rules note: 3 quests a day, chest 100 coins + 5 diamonds, 7 login days, 3 tiers max, 3 free-coin videos of 50, Starter Pack 24 h, "moves left" bonus at 2. |
| `MetaState.cs` | The meta save (what the player has done). Plain fields, saved as JSON by Module 4. |
| `MetaModel.cs` | The rules: stats, daily quest pick and reset, chest, login streak, achievement tiers and points, red-dot counts, Starter Pack timer, free coins, shop purchases, owned tools. |

**Linked to:**
- *Nothing in the game.* The assembly has *No Engine References* ticked, so the compiler refuses any Unity or game code here.
- **Money** goes through the `IWallet` interface. Module 4 implements it over the game save (`Save.Data.coins / diamonds`).
- **Time** comes from a clock function passed in (`Func<DateTime>`), local time. Module 4 passes `DateTime.Now`; tests pass a fixed date.
- **Sheet columns:** the field names of the row classes *are* the sheet headers. The importer (Module 2) maps by name.

**If you change it:**
- A new **column** in the sheet: add a field with the same name to the row class, then use it in `MetaModel`. Old JSON without the column still loads (the field gets its default).
- A new **stat**: add it to `Stat.All` (and `Stat.ForQuests` if quests may use it), count it in `MetaModel.RecordWin` (or a new `Record…` method), and add it to the Reference tab of the sheet so the dropdown offers it.
- Changing a **rule** (reset time, streak, chest reward) only changes meta behaviour. Run the tests (*Window > General > Test Runner > EditMode > Untangle.Meta.Tests*).
- A new field in **MetaState** needs a default value. Never rename or remove a field: old saves would lose that data.
- The game itself is not affected by anything in this module.

---

## 2 · Meta data + importer

**Owns:** the three data files and the tools that write them from the Google Sheet.

| Path | What |
|---|---|
| `Resources/Meta/achievements.json` | Achievements tab, one object per row (tier). |
| `Resources/Meta/quests.json` | Quests tab, the daily pool. |
| `Resources/Meta/login.json` | Login tab, days 1-7. |
| `Editor/Meta/MetaImporter.cs` | Menu **Untangle > Meta**: *Pull From Google Sheet*, *Import CSV Files...*, *Validate Meta Data*. |
| `Editor/Meta/MetaSheetLink.txt` | The sheet link used by *Pull From Google Sheet*. Paste another link here to use a different sheet. |

**How the sheet gets into the game:**
1. Edit the sheet (Final Project: tabs Achievements, Quests, Login; Reference lists the allowed values).
2. In Unity: **Untangle > Meta > Pull From Google Sheet**. It downloads each tab as CSV (the sheet must be shared as *Anyone with the link can view*).
   Without sharing: *File > Download > CSV* for each tab into one folder, then **Import CSV Files...**.
3. The importer maps columns to fields **by header name** (column order doesn't matter, extra columns are ignored),
   runs the same checks as the game (`CatalogValidator`), and writes the JSON **only if every tab passes**.
   Problems are listed in the Console by tab and sheet row; nothing is half-written.
4. Commit the changed JSON files. The game reads them at start (Module 4).

**Linked to:**
- **Module 1:** uses the row classes, `Catalog.Build`/`CatalogValidator` for checks and `MetaFiles` for the paths.
- **The game:** none. The editor assembly references only `Untangle.Meta.Rules`, and editor code never ships in a build.
- **Google:** only when you run *Pull From Google Sheet* (a read-only CSV download of the sheet).

**If you change it:**
- Editing **sheet values** (rewards, targets, titles, new rows): pull again. Only the meta screens change.
- **Renaming a column** in the sheet: the importer reports it as missing and writes nothing. Rename the field in Module 1 too.
- **Renaming a tab**: update `Tabs` in `MetaImporter.cs`.
- Editing the **JSON by hand** works too; run *Validate Meta Data* afterwards. The next pull overwrites hand edits.
- A broken data file never stops the game: rows that fail the checks are skipped and logged, the rest still load.

---

## 3 · Game hooks (the only meta-related code inside the game)

**Owns:** the doors the game opens to add-on systems. The game raises facts and asks two optional questions;
it never names Meta. With nothing plugged in, the game behaves exactly as before.

| Hook | File | What the game does with it |
|---|---|---|
| `GameSignals.AttemptStarted(level)` | `Game/Hooks/GameHooks.cs` | Raised when a level loads and when it restarts (Pause > Restart, Retry). |
| `GameSignals.MoveCommitted(level, coveredCushion)` | same | Raised after every committed move. `coveredCushion` = a Mochi cushion that was clear before the move now has a wire on it (the "mrrp?" moment). |
| `GameSignals.ToolUsed(tool)` | same | Raised after Undo, Hint or Eraser is used, paid or owned. |
| `GameSignals.LevelWon(info)` / `LevelLost(level)` | same | Raised on win (level, start crossings, move limit, moves left/used, cushions, first clear) and on out of moves. |
| `GameSignals.OutOfMovesChosen(level, choice)` | same | Raised when the player picks Undo, Retry or Dismiss (X, tap outside, Back) on Out of moves. |
| `GameSignals.LevelExited(level)` | same | Raised when the player leaves a level before finishing it (Pause > Home). |
| `ToolWallet` | same | Asked "how many Undo/Hint/Eraser does the player own?" and "use one". No provider = 0 owned. |
| `AdService.NoAds` | `Game/Ads/AdService.cs` | Remove ads: when it returns true, interstitials are skipped and the banner is hidden. Not set = ads play. |
| `AdService.ShowRewarded(placement, onDone)` | `Game/Ads/AdService.cs` | A video the player chose (free coins); never skipped by "no ads". |

**Edits to existing game files (all additive):**
- `GameScreen.cs`: raises the signals above; `Pay(ToolKind…)` uses an owned tool before charging; "can afford" counts owned tools
  (toolbar, Eraser button, Undo on Out of moves); the erase toast says "Yarn erased" when an owned Eraser was used.
- `ToolButton.cs`: `SetOwned(n)` shows "×N" in the price badge (coin colour, no coin icon). With 0 it shows the price as before.
- `Ads/AdService.cs`: the two ad hooks above.

**Safety:** every signal and question is wrapped: a listener that throws is logged (`Debug.LogException`) and skipped, so a
meta bug can't stop a move, a win or an ad. All hooks reset on play (domain reload is off).

**Linked to:**
- **Module 4** subscribes to the signals and plugs in `ToolWallet` and `AdService.NoAds`. Nothing else uses them yet;
  analytics can listen to the same signals later without touching the game again.

**If you change it:**
- **Renaming or removing a signal** breaks every listener (compile error in Module 4). Add new signals instead of changing old ones.
- **Moving a Raise call** (for example raising `LevelWon` before `Save.Commit`) changes when quests/achievements count, not how the game plays.
- **`CoveredClearCushion`** is the definition of "woke Mochi" (rule A). Changing it changes the *Shh, Mochi's asleep* achievement and nothing else.
- **Tool prices** stay in `Economy` (game). Owned tools are always used first; to change that order, edit `GameScreen.Pay(ToolKind…)`.

---

## 4 · Meta runtime (service, save, wallet)

**Owns:** starting meta when the game starts, its save, and the wiring between the rules (Module 1) and the game hooks (Module 3).

| File | What |
|---|---|
| `Runtime/MetaService.cs` | Boots before the first scene: loads data and save, builds `MetaModel`, subscribes to `GameSignals`, plugs in `ToolWallet` and `AdService.NoAds`. UI reads `MetaService.Model` and listens to `MetaService.Changed`. |
| `Runtime/MetaStorage.cs` | `MetaSave` (PlayerPrefs key `untangle.meta.v1`), `MetaData` (reads `Resources/Meta/*.json`), `GameWallet` (coins/diamonds in the game save). |
| `Editor/Meta/MetaDebugMenu.cs` | **Untangle > Debug > Reset Meta Data** and **Log Meta Save**. |

**How a win becomes quest/achievement progress:**
`GameScreen.Win()` → `GameSignals.LevelWon` → `MetaService.OnLevelWon` adds what the attempt tracker saw
(Undo used, Hint used, Mochi woken, from `AttemptStarted` / `ToolUsed` / `MoveCommitted`) → `MetaModel.RecordWin` →
`Changed` → saved to `untangle.meta.v1` → `MetaService.Changed` → meta UI redraws.

**Linked to:**
- **Module 1** (rules) and **Module 2** (data files, read with `Resources.Load`).
- **Module 3** (hooks): listens to every `GameSignals` event; provides `ToolWallet` and `AdService.NoAds`.
- **The game save** (`Save.Data`), read and written in two places only: `GameWallet` (coins/diamonds for rewards and shop prices)
  and the one-time seed of `Save.Data.completed` into `levelsSolved`. Nothing else in the game save is read or changed.
- **`Levels.Current`** (game): the player's next level, used for the quest `minLevel` filter.

**If you change it:**
- **Boot fails** (bad data, exception): Console says "Meta progression is off for this session", `MetaService.Available` is false,
  the meta UI hides, the hooks keep their defaults: no owned tools, ads play, the game is unchanged.
- **Save format:** new `MetaState` fields need defaults; renaming/removing a field loses that data in existing saves.
  To start over on a device: *Untangle > Debug > Reset Meta Data* (editor) or bump `MetaFiles.SaveKey`.
- **Debug > Reset Save Data** (game) resets coins and levels, not meta. Use both to start a fully fresh player.
- **Rewards go straight into the game save** (`Save.Commit`), so the coin/diamond pills update everywhere at once.

---

## 5 · Meta widgets (Figma Block / Meta)

**Owns:** the six new widget prefabs, their scripts, the shared motion/flight helpers and the 8 new icons.

| Prefab (`Prefabs/Widgets/Meta`) | Script | Figma |
|---|---|---|
| Rail Button | `RailButton` (count dot: `SetCount`) | 58 round badge, 2px border, 4px drop, red dot |
| Reward Chip | `RewardChip` (`Set(Reward)`; tools show "×N") | cream chip, icon 18 + amount |
| Price Pill | `PricePill` (`Set(Kind, text)`: Money, Coin, Diamond, Free, Claim, Claimed, Locked) | 38 tall, r16, min 76, press 0.9 |
| Progress Bar | `MetaProgressBar` (`Set(fraction, animate)`) | locked track, mint value |
| Day Tile | `DayTile` (`Set(day, LoginRow, DayStatus)`) | Claimed / Today / Upcoming; day 7 = gift |
| Goal Card | `GoalCard` (`SetQuest`, `SetAchievement`) | quest tile or medal + 3 stars, text, chip, pill |

`MetaUI.cs`: `MetaColors` (Figma colours the game palette lacks), `MetaArt` (reward icons, "×N"), `MetaMotion`
(Figma's own spring/bouncy curves, rise-in of rows), `RewardFlight` (5-6 icons fly to a pill), `SpendFlash` (A31 pill dip and "-N").

Icons `icon_home, shop, quests, trophy, gift, calendar, star, noads` are rasterized from the Figma SVGs at 72px
(24pt at 3x, transparent; the Figma PNG export put them on white). Same importer settings as the other sprites.

**Edit to an existing game widget (additive):** `CurrencyPill.Hold()` / `Release()`: while held, the pill keeps the old
number; Release shows the new one with a 1.14 bump (the "swap on arrival" of the reward-flight rule). Nothing in the game
calls Hold, so game pills behave as before.

**Linked to:**
- **Module 1** for the data types (`Reward`, `QuestView`, `AchievementView`, `LoginRow`, `DayStatus`).
- **Game UI kit** (`UI`, `Tw`, `Palette`, `Art`, `Fonts`, `PressScale`, `Feedback`, `App.Overlay` for flights).
- Used by Module 6 (screens and rail). The widgets themselves read nothing from `MetaService`.

**If you change it:**
- Edit the **prefabs** in Prefab Mode: every card, pill and chip in the meta screens is an instance, so a change shows everywhere.
- Colours of states are set in the scripts' `Set` methods (Figma variants); layout and sizes are in the prefabs.
- A **new reward type** needs an icon in `MetaArt.RewardIcon`.
- Changing `MetaMotion` curves changes every meta animation that uses them (rail slide, dots, tier slide).

---

## 6 · Meta screens and the Home rail

**Owns:** 30 · Home side rail, 31 · Shop, 32 · Quests, 33 · Achievements (Awards), and motion A29-A33.

| File | What |
|---|---|
| `UI/MetaScreen.cs` | Shared frame: Level Select header (coin + diamond pills, title, Back), ScrollRect + Content (Vertical Layout Group 24/24/6/48, spacing 20), rise-in of rows, redraw on `MetaService.Changed`, Back = Home (push right). |
| `UI/ShopScreen.cs` + `MetaShopCatalog.cs` | Starter Pack (24h timer from the first visit, hidden when bought or expired), Remove ads, tool packs, Tool box, free coins (rewarded video, 3/day), coin packs for diamonds (A31), diamond packs. Prices from the Figma rules note, all in `MetaShopCatalog`. |
| `UI/QuestsScreen.cs` | Reset timer, 7-day login tiles + Claim button, today's 3 quests, daily chest (A32). |
| `UI/AwardsScreen.cs` | Unlocked/points header, filters All/Ready/Done, sections Ready to claim / In progress / Done, claim burst and tier slide (A33). |
| `UI/MetaRail.cs` | On Home.prefab ("Side rail"): three Rail Buttons with counts, A29 slide-in, dot pop, pulse + wiggle, Mochi bob. |
| `UI/MetaScreens.cs` | On "Untangle App" in Main.unity: inits the three screens (children of Canvas/SafeArea/Column, inactive) and opens them with `App.Show(…, PushLeft)`. |

**Edits to existing game assets (additions only):**
- **Home.prefab**: new "Side rail" object; the Hero board and Mochi shrink to 80% and move (Figma 30) so the rail fits.
  `HomeScreen.cs` is unchanged and doesn't know about the rail.
- **Main.unity**: Shop, Quests, Awards prefab instances under Column; `MetaScreens` component on Untangle App.
- **ToolButton.cs** (Module 3 fix): the "×N" owned count now fills and centres in the badge.
- Header layout follows the game's current header (pills left, title + Back right), not the older Figma header.

**Linked to:**
- **Module 4** (`MetaService.Model` for every value, `MetaService.Changed` to redraw, `RefreshDay` on open).
- **Module 5** widgets (instances inside the screens; edit the widget prefab to change all of them).
- **Game**: `App.Show` / `App.Home` (navigation), `CurrencyPill` (header pills), `PillButton` (Button Secondary/Mint),
  `Shop.NeedCoins` / `Shop.OpenDiamonds` (the existing "need more" sheets when a soft-currency price can't be paid),
  `AdService.ShowRewarded` (free coins), `Economy.DiamondPacks` (diamond prices), `Levels.Current`.

**If you change it:**
- **Layout** lives in the prefabs (`Prefabs/Screens/Shop|Quests|Awards`, Home's "Side rail"): edit in Prefab Mode. Rows are
  children of `Scroll area/Content`, each with a `LayoutElement` height and a `Body` child (the part that animates).
  Lists (quests, achievement sections) set their row height from the cards at runtime.
- **Motion timings** are fields on each screen/rail component (A29: `MetaRail`; A30: `ShopScreen`; A33: `AwardsScreen`; rise-in: `MetaScreen`).
- **Prices / pack contents**: `MetaShopCatalog.cs` (diamond packs: `Economy.DiamondPacks` in the game).
- **Quests, achievements, login rewards**: the Google Sheet (Module 2), not these files.
- **Removing the meta screens**: delete the three instances + `MetaScreens` from Main.unity and the "Side rail" from Home.prefab;
  the game runs as before (owned tools and no-ads stay off because Module 4 is what plugs them in).
- If meta can't start, the rail hides itself and the screens stay closed.

---

## 7 · Pause › Home (A34)

**Owns:** the Pause sheet's third button, which used to open Level select and now goes Home (Figma rules note, A34).

- `Pause.prefab`: the button label (and object name) is "Home". The `PauseSheet.levelSelect` field keeps its name so the
  prefab reference isn't lost.
- `GameScreen.OpenPause`: tap Home → the sheet drops out (its normal exit) → after 0.3s gameplay pushes right and Home
  slides in from the left. Level progress isn't saved, no retry ad plays, the level timer resets. All existing guards stay:
  Pause can't open while a move resolves, out of moves or during an ad; a second tap while the sheet closes is ignored.

**Linked to:** the game only (`App.Show`, `SheetView.Close`). No meta code; this is a game flow change from the Figma note.

**If you change it:** to send players to Level select again, change `app.Home` back to `app.LevelSelect` in
`GameScreen.OpenPause` and the label in Pause.prefab. Nothing else depends on it.
