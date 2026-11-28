# What the game keeps about stage results (2026-11-28)

Findings for https://github.com/ANicholasson/raid-bridge/issues/62: whether the Game client holds the Account's results for the campaign, every dungeon and every Faction Wars crypt in a form a Snapshot can read, and exactly how. The decisions this feeds are on https://github.com/ANicholasson/raid-bridge/issues/30.

Sources: the installed game's own files, `global-metadata.dat` and `GameAssembly.dll` at IL2CPP metadata v39 and Unity 6000.3.18f1, parsed with the vendored LibCpp2IL, and a disassembly of the getters named below. Then a read-only probe of the running Game client through the Linux adapter, logged in to the maintainer's main Account, about ten minutes after the client started ("Live check" below). The probe was throwaway code and isn't committed. Nothing here is pinned by the gated installed-files check yet.

## In short

- **One dictionary holds every stage result, history included.** `UserStageData.BattleResultsByStageId` held 672 entries, last fought between July 2026 and the minute of the read. The server sends them at sign-in, so a Snapshot gets the whole history, not only this session's battles.
- **A stage's area, region, difficulty and number come from its id.** The game's `Stage` getters work them out from the id each time and cache the answer. The cache fields were filled on fewer than half the stages at the read, so a reader can't use them.
- **The dictionary is shared.** Beside the campaign, dungeons and Faction Wars it holds the Arena, Tag and Live Arena, the Clan Boss, the Hydra, the Chimera, Siege, the co-operation event boss, the current Doom Tower and some of Cursed City. A reader for the first slice has to choose its areas.
- **`BestTeam` and `BestPoints` are empty** on every entry. **Dungeons and Faction Wars have no `Normal`**: their normal mode is `DifficultyId.None`. Both bear on the decided shape (open questions below).

## The route

Like every other route, it starts from `Client.Model.AppModel._userWrapper` (a `Client.Model.Guard.UserWrapper`):

- `UserWrapper.Stages` is a `Client.Model.Gameplay.Stages.StageWrapper`.
- Its `StageData`, declared on `StageWrapperReadOnly`, is an `UpdatableUserStageData`, which adds nothing to its base `SharedModel.Meta.Stages.UserStageData`.

`UserStageData` holds:

| Field | Type | What it is |
| --- | --- | --- |
| `BattleResultsByStageId` | `Dictionary<int, StageStats>` | **Each stage's result**, by stage id |
| `LastBattleTime` | `DateTime` | The Account's last battle anywhere in the dictionary |
| `CollectedRewards` | `Dictionary<DifficultyId, List<int>>` | The campaign star chests claimed, as star thresholds, per difficulty |
| `CollectedFactionWarRewardsByDifficulty` | `Dictionary<DifficultyId, List<int>>` | The Faction Wars star rewards claimed, as thresholds |
| `CollectedFactionWarMainRewards` | `List<DifficultyId>` | The Faction Wars main rewards claimed |
| `CollectedFactionWarRewards`, `FactionWarMainRewardTaken` | `List<int>`, `Nullable<bool>` | Their legacy forms. The game uses them in place of the new ones when they're set |
| `_starsByDifficulty` | `Dictionary<DifficultyId, int>` | A lazy sum of `Stars` over the whole dictionary, by difficulty |
| `SelectedDifficulty`, `MaxSeenDifficultyId`, `FactionWarsMaxSeenDifficultyId`, `MaxSeenDifficultyPopupId` | `DifficultyId` | Screen state |
| `SelectedDungeonDifficultyIds`, `MaxSeenDungeonDifficultyIds` | `Dictionary<RegionTypeId, DifficultyId>` | Screen state per dungeon |
| `AreaAutoBattleModes`, `FreeStageData` | | Auto-battle settings and free areas |
| `DoomTowerData`, `CursedCityData`, `EventDungeonData`, `FoggyForestData`, `ChampionJourneyData` | | Those modes' own data |

## A stage's result

`SharedModel.Meta.Stages.StageStats`:

| Field | Type | Notes |
| --- | --- | --- |
| `Passed` | `bool` | Whether the stage has been won |
| `Stars` | `int` | 0 to 3. Only the campaign and Faction Wars give stars; everything else holds 0 |
| `BattleResults` | `Dictionary<BattleResultType, int>` | Battles by outcome: `Victory` = 1, `Defeat` = 2, `Draw` = 3 |
| `PassedAt` | `Nullable<DateTime>` | When it was first won |
| `BestTimeInSeconds` | `Nullable<int>` | |
| `BestTurns` | `Nullable<int>` | |
| `LastBattleTime` | `DateTime` | |
| `BestPoints` | `Nullable<long>` | Empty on every entry read, the Hydra and Chimera included |
| `BestTeam` | `List<int>` | Null on every entry read |
| `BestBattleTime` | `DateTime` | `DateTime.MinValue` on every entry read |

The game works out `Victories` as `BattleResults`' `Victory` count (`SafeGet`), and `TotalBattles` as the sum of all its counts.

## What a stage is

The static data is `ClientStaticData.StageData`, a `StaticStageData` declared on the base `SharedModel.Meta.StaticData`: the same root the other readers already use. Its `StagesById` (`Dictionary<int, Stage>`) held 2,900 stages. `Areas` and `AreasById` hold each `Area` (`Id`, an `AreaTypeId`, and its `Regions` and `RegionsById`). Each `Region` holds its `Id`, a `RegionTypeId`, and `StageIdsByDifficulty`.

The game builds a stage's id as `StaticStageData.BuildStageId` does: `(region × 10 + difficulty) × 1000 + number`, where a region's number is its area's times 100 plus its place. So Brutal stage 7 of the campaign's twelfth chapter is `1123007`. `Stage`'s getters undo it:

- `get_Area`: the `Area` whose `Id` is `Id / 1000000`.
- `get_Region`: `Area.RegionsById[Id / 10000]`.
- `get_Difficulty`: `(Id / 1000) % 10`.
- `get_Number`: `Id % 1000`, except in the Clan Boss's area, where it is divided by a count from other static data.

Each caches its answer in `_area`, `_region`, `_difficulty` or `_number`. At the read, of the 2,900 stages, `_area` was filled on 1,307, `_region` on 673, `_difficulty` on 691 and `_number` on 47. All the filled ones agreed with the arithmetic.

The enums, as the files give them:

- `AreaTypeId`: `Unknown` = 0, `Story` = 1 (the campaign), `Dungeon`, `Arena`, `AllianceBoss`, `Fractions` = 5 (Faction Wars), `Arena3X3`, `DoomTower`, `Hydra`, `LiveArena`, `CursedCity`, `Siege` = 11, `Chimera` = 13, `FoggyForest`, `CooperationEventWorldBoss` = 15.
- `RegionTypeId`: the campaign's `Region1` to `Region12` = 101 to 112. Dungeons 201 to 219: `VoidKeep`, `SpiritKeep`, `MagicKeep`, `ForceKeep`, `ArcaneKeep`, `DragonsLair`, `IceGolemCave`, `FireGolemCave`, `SpiderCave`, `MinotaurCave`, the four Affinity keeps of Iron Twins and `DoubleAscendDungeon`, `ArtifactAscendDungeon` (Sand Devil), `AccessoryAscendDungeon` (Phantom Shogun), `EventDungeon`, `ChampionJourney`. Faction Wars' crypts `Fraction_BannerLords` = 501 to `Fraction_Olympians` = 517, with no 504. Then the Arena, the Clan Boss, the Tag Arena, `DoomTower1` to `3`, six Hydra seasons, the Live Arena, Cursed City's districts, Siege's layers, four Chimera rotations, four Foggy Forest zones and the co-operation boss. `InDevelopment` is -1.
- `DifficultyId`: `Normal` = 1, `Hard`, `Brutal`, `Insane` = 4, `None` = 9. There is no 0.

## Live check (2026-11-28)

Read about ten minutes after the client started. One Ice Golem's Peak battle had been fought in between, and its entry already held it: `LastBattleTime` a few seconds before the read, the same as `UserStageData.LastBattleTime`. So the dictionary is updated as the Account plays.

`BattleResultsByStageId` held **672** entries. Their `LastBattleTime`s ran from July 2026 to the read, and 18 were fought that day, several before the client started. Every id was in `StagesById`, and every id's arithmetic named an area, a region and a difficulty.

| Area | Entries | Notes |
| --- | --- | --- |
| `Story` | 288 | All passed, 862 stars |
| `Dungeon` | 217 | 214 passed, all with 0 stars |
| `Fractions` | 80 | 76 passed, 184 stars |
| `DoomTower` | 40 | `DoomTower3`, `Normal` 1 to 40: the current tower only |
| `AllianceBoss` | 20 | None passed: every Clan Boss battle is stored as a `Defeat` |
| `CursedCity` | 9 | |
| `Chimera` | 7 | |
| `Arena`, `Siege` | 3 each | |
| `CooperationEventWorldBoss` | 2 | |
| `Arena3X3`, `Hydra`, `LiveArena` | 1 each | |

- **The campaign** uses `Normal`, `Hard`, `Brutal` and `Insane`. On this Account, the first three were each 12 chapters of 7 stages, all at 3 stars; `Insane` had chapters 1 to 5 at 3 stars and chapter 6's first stage at 1.
- **Dungeons** were all `None`, with no `Hard` entry yet, although the static data holds `Hard` stages 1 to 10 for the Dragon, both golems and the Spider. An entry exists for a stage tried and lost: Void Keep had 19 at two defeats, not passed, and 18 passed.
- **Faction Wars** were all `None` too, with stars per crypt stage, and a stage tried and lost held 0 stars, not passed.
- Every passed entry had a `PassedAt` and at least one victory, and no entry had stars without being passed. `BestTimeInSeconds` was set on 630 entries and `BestTurns` on 337.
- `_starsByDifficulty`, already worked out by the game, was `Normal` 252, `Hard` 252, `Brutal` 252, `Insane` 106 and `None` 184, the same as summing `Stars`. `None` is Faction Wars' stars.
- `CollectedRewards` held the claimed campaign chest thresholds per difficulty, in the order claimed: all 16 (15 to 252) on the first three, 15 to 105 on `Insane`. `CollectedFactionWarRewardsByDifficulty` held `None`: 5 to 170 by fives. The legacy fields were unset and `CollectedFactionWarMainRewards` was empty. These claimed rewards are the only thing beside the dictionary that it doesn't already say.
- `FactionWarsMaxSeenDifficultyId` and `MaxSeenDifficultyPopupId` held 0, which `DifficultyId` doesn't name. Neither is needed.

**Doom Tower and Cursed City hold more than the main dictionary.** `DoomTowerData.BattleResultsByStageId` is a `Dictionary<int, Dictionary<BattleResultType, int>>`, outcomes only, no stars or times. It held 191 entries across three towers (`DoomTower1` `Normal` 1 to 29, `DoomTower2` `Normal` 1 to 120 plus a secret room and `Hard` 1, `DoomTower3` `Normal` 1 to 40), and its `StageIndicator` names the current floor per difficulty. So Doom Tower history outlives a rotation there, and only there. `CursedCityData.BattleResultsByStageId` (`Dictionary<int, List<CursedCityBattleResultsInfo>>`, results per condition) held 13 entries against the main dictionary's 9.

**A Super Raid battle counts twice.** A second read about two hours later, after the maintainer had played, found the counts updated in place (Ice Golem's Peak 20 from 6 victories of 10 battles to 8 of 14; best time and turns unchanged) and 16 new entries. Every dungeon stage first cleared in between held exactly 2 victories, and Sand Devil's 12 held 8 of 8, while Faction Wars clears held 1. Older dungeon entries show it too: Fire Knight's Castle 17 holds 2 victories of 2, with `PassedAt` and `LastBattleTime` the same second. The maintainer had played in Super Raid mode, which spends double energy for double rewards. So `BattleResults` counts a Super Raid battle as two: inferred from these counts and the maintainer's account of the session, not traced in the code.

**Only the best is kept.** No field holds each battle's time or turns, or the last battle's: `BestTimeInSeconds` and `BestTurns` are bests, `LastBattleTime` is when, not how long, and `BestBattleTime` is always empty. The last battle's length lives only on its result screen (`BattleFinishDialogState`) and, until the server takes it, in the client's queue of unsent results.

## Confirmed on the screen (2026-11-28)

The maintainer compared these with the game's screens, and all matched:

- the campaign's hardest difficulty, `Insane`, which the screen calls Nightmare: chapters 1 to 5 at 3 stars on every stage, and chapter 6's first stage at 1 star;
- Dragon's Lair, Ice Golem's Peak and Spirit Keep cleared to 20, and Void Keep to 18, with 19 tried and lost;
- Dwarves at 2 stars on all 7 stages, and Samurai at 2 stars on stages 1 to 3.

## Open questions for the build

The decisions on https://github.com/ANicholasson/raid-bridge/issues/30 mostly hold. These needed settling first. All but 5 were settled on 2026-11-28 as recommended here: `"None"` is written as the game holds it, the first slice writes the `Story`, `Dungeon` and `Fractions` areas, `stars` is written as `0` where a mode gives none, and Doom Tower gets its own short grill. 5 is for the build.

1. **Dungeons' and Faction Wars' normal difficulty.** The game holds `None`, not `Normal`. Decision 5 says to write the game's own names, which writes `"difficulty": "None"` for Dragon's Lair 20 and needs the docs to say what it means.
2. **Which areas the first slice writes.** Decision 1 names the campaign, dungeons and Faction Wars: the `Story`, `Dungeon` and `Fractions` areas. Leaving out the rest of the shared dictionary is a choice by area, not a skip, and the docs should say so. `Dungeon` includes the event dungeon and Champion Journey regions.
3. **Stars where a mode gives none.** Dungeons hold 0 stars on every stage. Write `0` as the game holds it, with the docs saying only the campaign and Faction Wars give stars, or leave `stars` out there.
4. **`BestTeam` stays out** (decision 4's condition isn't met: it is always null), and so does `BestPoints`, always empty here. `bestTimeInSeconds` and `bestTurns` are null when the game holds none, as on a stage never won.
5. **Area, region and difficulty from the id.** The reader has to work them out as the game's getters do, either from the id's arithmetic or by finding the stage in the static data's regions (`Region.StageIdsByDifficulty`), and refuse a stage it can't place. The installed-files check can pin `BuildStageId`'s formula against the static data.
6. **Doom Tower, for its own slice.** Decision 6 assumed the tower's results reset each rotation. `DoomTowerData` keeps past towers' floors, so that slice's grill should ask whether to write them.
