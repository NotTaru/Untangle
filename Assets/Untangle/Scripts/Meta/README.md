# Meta progression: module map

Shop, daily quests, 7-day login and achievements (Figma Puzzle 2, frames 30-33 and A29-A34).
Each module below says what it owns, what it is linked to and how, and what a change affects.

The main direction of every link: **meta depends on the game, the game never depends on meta.**
The game only knows a few small hooks (Module 3). If a meta module breaks or is removed, the game still plays.

| # | Module | Folder | Assembly |
|---|---|---|---|
| 1 | Meta rules | `Scripts/Meta/Rules` + `Tests/Meta` | `Untangle.Meta.Rules` (no Unity code), `Untangle.Meta.Tests` |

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
