# What the game keeps about Cursed City (2026-11-30)

Findings for https://github.com/ANicholasson/raid-bridge/issues/72: what the Game client holds about the Account's Cursed City stages, their conditions, the rotation and the milestones, for the `cursedCity` section decided on https://github.com/ANicholasson/raid-bridge/issues/30 (2026-11-30). It builds on `docs/research/2026-11-stage-results.md` and `docs/research/2026-11-doom-tower.md`.

Sources: the installed game's own files, `global-metadata.dat` and `GameAssembly.dll` at IL2CPP metadata v39 and Unity 6000.3.18f1, parsed with the vendored LibCpp2IL, and a disassembly of the methods named below. Then a read-only probe of the running Game client through the Linux adapter, logged in to the maintainer's main Account, about 40 minutes after the client started and minutes after the maintainer had fought in Cursed City ("Live check" below). The maintainer's check against the Cursed City screen is under "On the screen". The probe was throwaway code and isn't committed. Nothing here is pinned by the gated installed-files check yet.

## In short

- **The Account's Cursed City results are kept twice.** `UserCursedCityData.BattleResultsByStageId` holds each stage's wins and losses per condition, with no passed flag, date or time, and keeps stages from earlier rotations. The main `UserStageData.BattleResultsByStageId` holds the full `StageStats` of this rotation's stages only: the game removes every Cursed City stage from it when a rotation ends.
- **The game's own screens read the main dictionary, not `CursedCityData`.** Whether a stage is passed or open, the passed counts behind the quest rewards, the stage last played and the main boss's lock are all worked out from the main dictionary. The client's code reads `CursedCityData.BattleResultsByStageId` nowhere but where it unpacks the server's data.
- **A condition is a restriction on the team**, such as Champions of five named Factions. Each stage has five, numbered 1 to 5 within the stage, and each rotation makes one of them active per stage. The active one is dynamic data, `ActiveConditionByStageId`, not the Account's.
- **The rotation is a counter, `Revision`**, that the Account's data shares with the dynamic data. A rotation lasts 30 days. At the read, the counter was the number of 30-day periods since the start date the settings give for Cursed City, plus one.
- **Milestones hold no progress the stage results don't.** They and the quest data list the rewards the Account has claimed, per difficulty.

## The Account's data

`UserStageData.CursedCityData` (the route `stages` already reads, `_userWrapper.Stages.StageData`) is a `SharedModel.Meta.CursedCity.User.UserCursedCityData`:

| Field | Type | What it is |
| --- | --- | --- |
| `BattleResultsByStageId` | `Dictionary<int, List<CursedCityBattleResultsInfo>>` | **Each stage's battles by outcome, per condition**, by stage id |
| `Revision` | `long` | The rotation the data belongs to, a counter the whole game shares, not the Account's id |
| `DifficultyData` | `List<UserCursedCityDifficultyData>` | Per difficulty: the first win this rotation and the rewards claimed |
| `SeenCursedCity`, `SeenCursedCityUnlock`, `SeenRatingArchive` | `bool` | Screen state |

Each `CursedCityBattleResultsInfo` holds `ConditionId` (`int`) and `BattleResults` (`Dictionary<BattleResultType, int>`), the same counts as a `StageStats`' `BattleResults`. There is no passed flag, stars, first-win date, last battle, best time or best turns.

`UserCursedCityDifficultyData`, one per difficulty:

| Field | Type | What it is |
| --- | --- | --- |
| `DifficultyId` | `DifficultyId` | `Normal` or `Hard` |
| `FirstVictoryTimeInRotation` | `Nullable<DateTime>` | The Account's first win on this difficulty this rotation |
| `QuestData` | `UserCursedCityQuestData` | The quest rewards claimed: `TakenStageRewards` and `TakenDoubleAscendStageRewards`, each a `List<int>` of thresholds, and `MainBossStageRewardTaken` |
| `MilestoneData` | `UserCursedCityMilestoneData` | The milestones claimed: `TakenMilestoneRewards`, a `List<int>` of point thresholds, and `LastTakenSoulFromChest`, a `Nullable<DoubleAscendGrade>` |
| `SeenMainBossUnlock` | `bool` | Screen state |

## The rotation

The rotation is dynamic data, like the open Doom Tower: the static `SharedModel.SharedModelManager.DynamicData` → `StageData` (`DynamicStageData`) → `CursedCityData`, a `SharedModel.Meta.Stages.Entities.CursedCityData`:

| Field | Type | What it is |
| --- | --- | --- |
| `Revision` | `long` | The rotation |
| `LastUpdateTime` | `Nullable<DateTime>` | When it started |
| `ActiveConditionByStageId` | `Dictionary<int, int>` | **This rotation's condition on each stage**, by stage id |
| `ActiveBarrierStageIds` | `List<int>` | This rotation's barrier stages: passing them all opens the main boss (`MainBossKeysRequired` counts them) |
| `LastConditionsByStageId` | `Dictionary<int, List<int>>` | Conditions per stage from earlier rotations, from the name; empty at the read, and its use wasn't traced |
| `IsFirstRotation`, `AllConditionsUsedAtLeastOnce` | `bool` | |

The settings, `StaticStageData.Settings.CursedCitySettings`, give Cursed City's start date, a `RefreshPeriodDays` of 30, a refresh time of 14:15, the level that unlocks it, and the first stage of each difficulty (`StartStageIds`). The wrapper's `NextRefreshTime` is the next refresh worked out from them.

When the game sees that the Account's `Revision` differs from the dynamic data's, it resets the Account's Cursed City (`NEventResetCursedCity`, read from the disassembly):

1. It gives the rewards for stages passed but not claimed, then clears each difficulty's `FirstVictoryTimeInRotation`, `SeenMainBossUnlock` and `QuestData`. It leaves `MilestoneData` alone.
2. It sets the Account's `Revision` to the dynamic data's, and clears `SeenCursedCity` and `SeenRatingArchive`.
3. It removes every Cursed City stage from the main `BattleResultsByStageId`.

`CursedCityData.BattleResultsByStageId` isn't touched, which fits it keeping earlier rotations ("Live check" below). The server's own reset, which sends the Account's data, isn't in the client's code.

## Stages, districts and conditions

The static data is reached as the other readers reach it, through `ClientStaticData.StageData` (`StaticStageData`): its `CursedCityData` (`StaticCursedCityData`), its `Settings.CursedCitySettings`, and the stages through `RegionsById` → `Region.StageIdsByDifficulty` and `StagesById`. Like `StagesById`, it is only in memory, not in the installed files.

Cursed City is area `CursedCity` = 10. Its regions are `CursedCityDistrict1` to `4` = 1001 to 1004, the districts, and `CursedCityMainBoss` = 1005. Its difficulties are `Normal` and `Hard`, the two in the static `StaticCursedCityData.DifficultyData`. A stage's id follows `BuildStageId` like every other: `10012007` is the first district's stage 7 on `Hard`.

Each district has 25 stages on each difficulty, plus one main boss stage per difficulty, so 202 in all. Within a district:

- six stages have a boss, and three of the boss stages are barrier stages (`CursedCityStageData.IsBarrierStage`), except in the fourth district, which has none;
- stages 23 to 25 have an Awakening condition, `StartCondition.DoubleAscendCondition` with a `TotalGrades` of 5 to 20, beside the team restriction. From the names, the team needs that much Awakening in all; that wasn't traced;
- each stage's `CursedCityStageData.RelatedStageIds` names its neighbours on the map, both ways, some in another district.

A condition is a `StageHeroCondition` in the stage's `StartCondition.HeroConditions`. Each stage has five, with `Id` 1 to 5 in order, so a condition id means something only with its stage. Each says which Champions it allows, from `MinCount` 1 to `MaxCount` 5 of them: most by a list of Factions, often also by role, Affinity or rarity, and a few by a role, Affinity, rarity or `Race` without Factions. `Race` (`HeroRace`) is a field of its own beside the Faction; what it means wasn't traced. The team selection dialog's code picks the stage's condition whose `Id` is the stage's `ActiveConditionByStageId`. How the game judges a team against it wasn't traced.

## How the game works out a stage's progress

The wrapper is `UserWrapper.CursedCity` (`CursedCityWrapper`, reached from `Client.Model.AppModel._userWrapper` like `Stages`), with its stages in `CursedCityStagesWrapper`. From their code:

- `IsPassed(stage)` is the main dictionary's `StageStats.Passed`, through `StageWrapperReadOnly.IsPassed`.
- `IsOpened(stage)` is true for the difficulty's start stage, and for the main boss once it is passed or once every active barrier stage of the difficulty is passed. Any other stage is open when one of its `RelatedStageIds` is passed.
- `StagesPassedCount` counts `IsPassed` over the difficulty's stages, and `DoubleAscendPassedStages` over those with an Awakening condition.
- `LastPlayedStage(difficulty)` is the difficulty's stage with the latest `LastBattleTime` in the main dictionary. Unlike the Doom Tower's `StageIndicator`, nothing holds it.

So the screen's progress is this rotation's, and `CursedCityData.BattleResultsByStageId` isn't part of it. A search of the code for its types found them only in the unpacking of server data.

## Milestones and quest rewards

Both are rewards, per difficulty, in `StaticCursedCityData.DifficultyData`:

- **Quest rewards**, `StaticCursedCityQuestData`, come for stages passed (25, 50 and 101), for Awakening stages passed (6 and 12) and for the main boss. The quests screen and the reward commands count them with `StagesPassedCount` and `DoubleAscendPassedStages`. The quest data also names the difficulty's quest point Resource, `CursedCity_QuestPoint_Normal` or `CursedCity_QuestPoint_Hard`. The Account's `QuestData` lists the rewards claimed, and the reset clears it.
- **Milestones**, `StaticCursedCityMilestoneData`, are rewards at quest point thresholds (`RewardByPoints`), and a chest with a price. On `Normal` the game's data has no milestone thresholds, only the chest; on `Hard` it has 25, from 10 to 500 points. The Account's `MilestoneData` lists those claimed, and the client's reset leaves it alone. How the Account earns the points wasn't traced.

## Live check (2026-11-30)

- **Static data.** All 202 Cursed City stages in `StagesById` were listed exactly once by the regions' lists and agreed with `BuildStageId`'s formula. Every stage had five conditions with ids 1 to 5, and `MinCount` 1 and `MaxCount` 5 throughout. The districts' bosses, barrier and Awakening stages, the map's links, the settings and the quest and milestone thresholds above are as the static data held them at this read.
- **The rotation.** The Account's `Revision` was the same as the dynamic data's, so its data is this rotation's. `LastUpdateTime` was within a minute of the 14:15 refresh, and the wrapper's `NextRefreshTime` 30 days after it. `ActiveConditionByStageId` held all 202 stages, each condition one of the stage's own. `ActiveBarrierStageIds` held one barrier stage per district for the first three districts on each difficulty. `LastConditionsByStageId` was empty, and both flags false. The settings' start date plus 30 days per rotation before this one gave the day `LastUpdateTime` held: worked out by hand from the values read, not traced in the code.
- **The Account's difficulties.** Where set, `FirstVictoryTimeInRotation` was the same second as that difficulty's first `PassedAt` this rotation in the main dictionary. `QuestData` and `MilestoneData` read as their types say on both, and what they listed matched the screen (below).
- **`CursedCityData.BattleResultsByStageId`** held stages of the first and third districts on `Normal`, and of the first district on `Hard`; none of the fourth district or the main boss. Every id was a static stage placed exactly once. Every `ConditionId` was one of the stage's own, no stage held a condition twice, and every entry held a count. The outcomes were `Victory` and `Defeat`, and a stage tried and lost is held with its defeats, as in the main dictionary.
- **Against the main dictionary.** The main dictionary held only stages `CursedCityData` also held, all of this rotation, and on each the counts were exactly those of the entry under the stage's active condition. `Passed` was true exactly where there was a victory, with `PassedAt`, best time and best turns set; `Stars` was 0 and `BestPoints` empty throughout. Dates the client wrote itself came back as UTC and the server's as unspecified, as in the stage results research.
- **Earlier rotations.** Some `Hard` stages were in `CursedCityData` and not in the main dictionary, each with one entry under a condition that isn't active this rotation, and a stage could hold two: one under its active condition, which the main dictionary also held, and one under another. So `CursedCityData` keeps stages from earlier rotations, by condition, with nothing saying which rotation. Whether a condition's counts add up when it comes back in a later rotation couldn't be seen: no stage held the same condition from two rotations. That it would is inferred from the counts being kept per condition, not traced.
- **Resources.** A Snapshot taken at the same time wrote `CursedCity_Key` among `resources`, but neither quest point Resource: the game kept no count of them on the Account.

### On the screen

The maintainer checked the same day, and all matched: one district's stages on `Normal`, won, lost and not played, two of its stages' restrictions this rotation, the `Hard` stage won this rotation, no reward or milestone claimed, and the time left in the rotation. The maintainer opened Cursed City only recently, which fits the `Hard` results from an earlier rotation coming from a recent one; which rotation the data doesn't say.

## Open questions for round 2

The decisions on https://github.com/ANicholasson/raid-bridge/issues/30 mostly hold: `cursedCity` can list each stage with a result, sorted by id, with `id`, `region`, `difficulty` and `number` placed as `stages` does. Settled here: milestones stay out, as decision 6 has it, since they and the quest data list rewards claimed and hold no stage progress; the quest points are Resources, which `resources` writes once the game keeps a count of them. These still need settling first:

1. **Which record a stage's result comes from.** Decision 3 writes each stage as the game holds it, with what it holds per condition. `CursedCityData` holds counts per condition across rotations, with no rotation mark. The main dictionary's `StageStats` hold this rotation's only, with what `CursedCityData` lacks, and are what the game's screens read, so decision 7's condition for leaving them out isn't met. The choice is per-condition `victories` and `battles` from `CursedCityData`, with the docs saying they span rotations, this rotation's `StageStats` from the main dictionary, or both.
2. **Rotations aren't kept as such.** Decision 4 writes every rotation the game keeps, but the game keeps entries by condition, not by rotation. An entry under a condition that isn't active now is from an earlier rotation; one under the active condition may be this rotation's, an earlier one's or both added up.
3. **The current rotation.** The game holds `Revision`, a counter, and the rotation's start, `LastUpdateTime`; its end is worked out from the settings. Which to write, and whether to write each stage's active condition, which is dynamic data, the same for everyone, but is what tells this rotation's entry from the others.
4. **What a condition is written as.** Its id, 1 to 5, means something only with the stage's static conditions. Write the id as held, or also the restriction: the Factions, roles, Affinities, rarities or `Race` it allows.
5. **Words.** The glossary has no term yet for a Cursed City stage, a district or a condition. A Stage means the campaign, a dungeon or a Faction Wars crypt, so these need their own entry, as Doom Tower floor has.
