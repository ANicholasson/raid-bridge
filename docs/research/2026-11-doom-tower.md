# What the game keeps about the Doom Tower (2026-11-29)

Findings for https://github.com/ANicholasson/raid-bridge/issues/67: what the Game client holds about the Account's Doom Tower floors, the open tower and the current floor, for the `doomTower` section decided on https://github.com/ANicholasson/raid-bridge/issues/30 (2026-11-29). It builds on `docs/research/2026-11-stage-results.md`.

Sources: the installed game's own files, `global-metadata.dat` and `GameAssembly.dll` at IL2CPP metadata v39 and Unity 6000.3.18f1, parsed with the vendored LibCpp2IL, and a disassembly of the getters named below. Then a read-only probe of the running Game client through the Linux adapter, logged in to the maintainer's main Account, read again after one win on a difficulty not yet played in the open tower ("Live check" below). The maintainer checked the probe against the Doom Tower screen. The probe was throwaway code and isn't committed. Nothing here is pinned by the gated installed-files check yet.

## In short

- **The Account's Doom Tower results are one dictionary of wins and losses per floor**, `UserDoomTowerData.BattleResultsByStageId`, with no stars, first-win date or best time. It held floors from all three towers, and one more after a win.
- **The counts seem to add up every visit to a tower, across rotations.** On the open tower, its first few floors counted more battles there than in the main stage dictionary, which holds only this rotation's. That is inferred, not traced in the code (open question 1).
- **The open tower is the dynamic data's `OpenedRegion`**, and the user data says which rotation it belongs to.
- **`StageIndicator` holds the stage last played per difficulty**, a stage id, not a floor number. After a win it stays on the floor won, not the next one. A difficulty not played in this rotation has none.
- **Secret rooms are numbered 801 to 812** and placed by the static data's region lists like every other floor.

## The Account's data

`UserStageData.DoomTowerData` (the route `stages` already reads, `_userWrapper.Stages.StageData`) is a `SharedModel.Meta.Stages.UserDoomTowerData`:

| Field | Type | What it is |
| --- | --- | --- |
| `BattleResultsByStageId` | `Dictionary<int, Dictionary<BattleResultType, int>>` | **Each floor's battles by outcome**, by stage id. No passed flag, stars, times or dates |
| `StageIndicator` | `Dictionary<DifficultyId, int>` | The stage id last played on each difficulty |
| `StartTimeByDifficulty` | `Dictionary<DifficultyId, DateTime>` | When the Account started each difficulty of this tower |
| `Id` | `Nullable<int>` | The rotation the data belongs to, a counter the whole game shares, not the Account's id |
| `LastUpdate` | `Nullable<DateTime>` | When that rotation started |
| `SeenSecretChambers` | `List<int>` | Secret rooms the screen has shown |
| `SelectedDifficulty`, `MaxSeenDifficultyId` | `DifficultyId` | Screen state |
| `SeenDoomTower`, `SeenRatingArchive`, `AutoClimbMode` | `bool` | Screen state |

## The open tower

The tower open to everyone is dynamic data, not static data: the static `SharedModel.SharedModelManager.DynamicData` → `StageData` (`DynamicStageData`) → `DoomTowerData`, a `SharedModel.Meta.Stages.Entities.DoomTowerData`: `Id` (`int`), `LastUpdateTime`, and `OpenedRegion`, `LastOpenedRegion`, `PreviousOpenedRegion` and `MaxOpenedRegion`, each a `Nullable<RegionTypeId>`. Server responses replace it, and when its `LastUpdateTime` differs from the one the Account's data was made for, the game refreshes the Account's data: that is the rotation.

The game's wrapper is `UserWrapper.DoomTower` (`DoomTowerWrapper`). From its getters:

- `IsActive` is `OpenedRegion.HasValue`.
- `RegionType` is `OpenedRegion`, or `DoomTower1` when none is open; `Region` is the static region with that id.
- `GetDifficulty` is the difficulty picked on screen this session, or else `SelectedDifficulty`; `Stages` is the open region's floors on that difficulty, and `GetDifficulties` the open region's difficulties.
- `GetCurrentTowerId(t)` is 0 with no tower open, otherwise `Id`, or `Id − 1` for a time before `LastUpdateTime`.

## The current floor

`StageIndicator` names a stage, not a floor: the wrapper's `LastPlayedStage()` is `StagesById[StageIndicator[difficulty]]`. The map's current floor (`DoomTowerMapContext.LastOpenedStageId`) is, in order:

1. floor 1 while the tutorial runs;
2. the stage a background auto-battle is fighting, while one runs;
3. otherwise the number of `LastPlayedStage()`;
4. without one, the last floor of the open tower's list, not counting secret rooms, that `StageWrapper.IsOpened` passes.

So the screen works the floor out each time, and only step 3 is a value the game holds. `StageIndicator` stays on the floor last fought, won or lost: after a win it named the floor won, not the next one ("After a win" below). Which floor the `Hard` map then showed as current wasn't checked on the screen.

## Floors and secret rooms

Doom Tower floors are numbered like every other Stage: `DoomTower1` to `3` are regions 701 to 703, so `7031010` is the third tower's floor 10 on `Normal`. Each tower has `Normal` and `Hard`, and each list holds 132 stages: floors 1 to 120, bosses on every tenth, and secret rooms 801 to 812.

A Stage is a secret room when its `SecretChamber` (`DoomTowerSecretChamberData`, with an `OpenStageId`) is set. `Stage.SecretChamberCoefficient` is a constant 800: secret room *n* is numbered 800 + *n* and opens after floor 10*n* − 5, so after floors 5, 15, …, 115. `Stage.GetNumber` gives 802 for the second; the screen names it with `Id % 100`, "Secret Room 2". The name keys are `doom-tower-floor`, `doom-tower-boss` (a floor with a boss), `doom-tower-final-boss` and `doom-tower-secret-room`.

The static data's region lists (`Region.StageIdsByDifficulty`) list secret rooms with the floors, so `stages`' placing works unchanged.

## Live check (2026-11-29)

- **Static data.** The three towers' `Normal` and `Hard` lists held 132 stages each. All 792 Doom Tower stages in `StagesById` were listed exactly once and agreed with `BuildStageId`'s formula. The settings name `DoomTower1` to `3` as the towers on offer, and a tower lasts 43,200 minutes, 30 days.
- **The open tower.** `OpenedRegion`, `LastOpenedRegion` and `MaxOpenedRegion` were all `DoomTower3`, `PreviousOpenedRegion` was `DoomTower2`. The Account's `Id` and `LastUpdate` were the same as the open tower's `Id` and `LastUpdateTime`, so its data is this rotation's.
- **The current floor.** `StageIndicator` held only `Normal`: a boss floor of the open tower, lost and not yet won. `StartTimeByDifficulty` held only `Normal`, the same second as floor 1's first win this rotation. `SelectedDifficulty` was `Normal` and `MaxSeenDifficultyId` `Hard`. `SeenSecretChambers` was empty.
- **`BattleResultsByStageId`** held floors of all three towers, on `Normal` and `Hard`, a secret room among them, each placed exactly once and agreeing with the formula, with no value its enum doesn't name. The history reaches back to the Account's first tower, and a floor tried and lost is held with its defeats.
- **Against the main dictionary.** The main `BattleResultsByStageId` that `stages` reads held only the open tower's floors, and no Doom Tower floor `DoomTowerData` lacked. Most floors had the same counts in both, but the first few counted more battles in `DoomTowerData` than in the main dictionary, where each had one win, first won and last fought the same second this rotation. So the extra battles were fought before this rotation: `DoomTowerData` seems to add up every visit to a tower, while the main dictionary holds this rotation's. That fits an earlier, short visit to the same tower. It is inferred from these counts, not traced in the code.

### On the screen

The maintainer checked the same day: the open tower, the current `Normal` floor and the floors won below it, and that no secret room has been fought in this tower, all matched. The maintainer's recollection of earlier towers fits the history above, including the short earlier visit to the open tower behind the extra battles on its first floors.

### After a win

The maintainer then won one floor on `Hard`, not yet played in the open tower, and the probe read the client again. Only these changed:

- `BattleResultsByStageId` gained that floor with one victory. The main dictionary gained the same stage: passed, with a best time and turns, first won and last fought the same second.
- `StageIndicator` gained `Hard`, naming **the floor won, not the next one**. With `Normal` on a boss not yet won, the indicator is the floor last played either way.
- `StartTimeByDifficulty` gained `Hard`, the second of that battle.
- `SelectedDifficulty` went from `Normal` to `Hard`.

`DoomTowerData` counted the win at once, the same as the main dictionary. Dates the client wrote itself came back as UTC and the server's as unspecified, as in the stage results research. A `Hard` floor of an earlier tower kept its one defeat.

## Open questions for the build

The decisions on https://github.com/ANicholasson/raid-bridge/issues/30 mostly hold. Settled here: `StageIndicator` is the floor last played, won or lost, and it appears for a difficulty once it is played in the rotation. These still need settling first:

1. **What `victories` and `battles` mean.** If the counts add up across rotations, a floor's counts are lifetime counts for that tower, a victory doesn't mean the floor was cleared this rotation, and the history can't tell rotations apart. The choice is to write them as the game holds them, with the docs saying so, or to take the open tower's counts from the main dictionary instead.
2. **What the current floor means.** The game holds the floor last played. It can be written as held, and a reader tells won from lost by its victories, or as the next floor to fight, which is a number the game doesn't hold.
3. **A difficulty with no `StageIndicator`**, one not played in this rotation: write no current floor for it, or work it out as the screen does from which floors are open.
