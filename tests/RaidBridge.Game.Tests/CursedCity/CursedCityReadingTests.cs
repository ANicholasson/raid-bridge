using RaidBridge.Domain.Accounts;
using RaidBridge.Domain.CursedCity;
using RaidBridge.Game.Testing;
using RaidBridge.Game.Testing.CursedCity;
using RaidBridge.Game.Testing.DoomTower;
using RaidBridge.Game.Testing.Stages;
using static RaidBridge.Game.Testing.Stages.SyntheticStageData;

namespace RaidBridge.Game.Tests.CursedCity;

/// <summary>
/// The Account's Cursed City, read end to end through the fake memory port: a synthetic Game client in, the rotation and
/// every Cursed City stage either record holds, placed by the static data's regions, with its active condition, this
/// rotation's result and its counts per condition, or a named refusal, out
/// (https://github.com/ANicholasson/raid-bridge/issues/75). Nothing here looks at the reader's internals.
/// </summary>
public sealed class CursedCityReadingTests : IDisposable
{
	private static readonly SyntheticCursedCityData City = SyntheticCursedCityData.Default;
	private static readonly DateTimeOffset RotationStartUtc = new(SyntheticCursedCityData.RotationStart.Ticks, TimeSpan.Zero);

	private readonly SyntheticGameClient _game = SyntheticGameClient.Create();

	/// <summary>
	/// The rotation, then the stages the main dictionary holds this rotation in its order, then those only the per-condition
	/// record holds: a stage lost, a stage won under its active condition and won earlier under another, the main boss, and
	/// a Hard stage from an earlier rotation.
	/// </summary>
	[Fact]
	public void Reads_the_rotation_and_every_stage_either_record_holds()
	{
		Assert.Equivalent(
			new CursedCityProgress(
				new(SyntheticCursedCityData.DefaultRevision, RotationStartUtc),
				[
					new(10011002, "CursedCityDistrict1", "Normal", 2, 5, new(null, null, null, 0, 2), [new(5, 0, 2)]),
					new(10011001, "CursedCityDistrict1", "Normal", 1, 3, new(RotationStartUtc.AddDays(1), 95, 31, 1, 1), [new(3, 1, 1), new(1, 2, 3)]),
					new(10051001, "CursedCityMainBoss", "Normal", 1, 2, new(RotationStartUtc.AddDays(3), 412, 58, 1, 2), [new(2, 1, 2)]),
					new(10012007, "CursedCityDistrict1", "Hard", 7, 2, null, [new(4, 1, 1)]),
				]),
			CursedCity(_game),
			strict: true);
	}

	/// <summary>A stage won this rotation under its active condition has this rotation's result, and the same counts under that condition.</summary>
	[Fact]
	public void Reads_a_stage_won_this_rotation_under_its_active_condition()
	{
		var stage = Stage(_game, 10011001);

		Assert.Equal(3, stage.ActiveCondition);
		Assert.Equal(new CursedCityRotationResult(RotationStartUtc.AddDays(1), 95, 31, 1, 1), stage.ThisRotation);
		Assert.Equal(new CursedCityConditionResult(3, 1, 1), stage.Conditions.Single(condition => condition.Condition == 3));
	}

	/// <summary>A stage only lost this rotation has no first win, best time or turns, and 0 victories with no Victory count.</summary>
	[Fact]
	public void Reads_a_stage_only_lost_this_rotation()
	{
		var stage = Stage(_game, 10011002);

		Assert.Equal(new CursedCityRotationResult(null, null, null, 0, 2), stage.ThisRotation);
		Assert.Equal([new CursedCityConditionResult(5, 0, 2)], stage.Conditions);
	}

	/// <summary>A stage only the per-condition record holds, under a condition not active now, is from an earlier rotation: it has no result this rotation.</summary>
	[Fact]
	public void Reads_a_stage_held_only_under_another_condition_with_no_result_this_rotation()
	{
		var stage = Stage(_game, 10012007);

		Assert.Equal(("Hard", 2, null), (stage.Difficulty, stage.ActiveCondition, stage.ThisRotation));
		Assert.Equal([new CursedCityConditionResult(4, 1, 1)], stage.Conditions);
	}

	/// <summary>A stage fought under two conditions keeps each one's counts, the active one's beside an earlier rotation's.</summary>
	[Fact]
	public void Reads_a_stage_with_two_conditions_one_active()
	{
		var stage = Stage(_game, 10011001);

		Assert.Equal([new CursedCityConditionResult(3, 1, 1), new CursedCityConditionResult(1, 2, 3)], stage.Conditions);
	}

	[Fact]
	public void Reads_the_main_boss()
	{
		var stage = Stage(_game, 10051001);

		Assert.Equal(("CursedCityMainBoss", "Normal", 1), (stage.Region, stage.Difficulty, stage.Number));
	}

	/// <summary>Battles are every count the game holds, a draw included, as for a Stage.</summary>
	[Fact]
	public void Counts_every_battle_result_in_a_condition()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City.WithResults(10012007, stage => stage with { Conditions = [new(4, [(Victory, 1), (Defeat, 2), (3, 1)])] }));

		Assert.Equal([new CursedCityConditionResult(4, 1, 4)], Stage(game, 10012007).Conditions);
	}

	/// <summary>A stage this rotation's record holds and the per-condition record doesn't is written with no conditions.</summary>
	[Fact]
	public void Reads_a_stage_held_only_this_rotation_with_no_conditions()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City with { Results = [.. City.Results.Where(stage => stage.Id != 10011002)] });

		var stage = Stage(game, 10011002);

		Assert.Equal(new CursedCityRotationResult(null, null, null, 0, 2), stage.ThisRotation);
		Assert.Empty(stage.Conditions);
	}

	[Fact]
	public void Reads_no_stages()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: SyntheticCursedCityData.NoResults);

		Assert.Equivalent(new CursedCityProgress(new(SyntheticCursedCityData.DefaultRevision, RotationStartUtc), []), CursedCity(game), strict: true);
	}

	[Fact]
	public void Reads_a_rotation_with_no_start()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City with { LastUpdateTime = null });

		Assert.Null(CursedCity(game).Rotation.StartedAt);
	}

	/// <summary>A time the server sent has no kind, one the client set has Utc; both are the same clock, written in UTC.</summary>
	[Fact]
	public void Reads_a_rotation_start_the_client_set_in_utc()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City with { LastUpdateTime = DateTime.SpecifyKind(SyntheticCursedCityData.RotationStart, DateTimeKind.Utc) });

		Assert.Equal(RotationStartUtc, CursedCity(game).Rotation.StartedAt);
	}

	[Fact]
	public void Refuses_a_rotation_start_in_local_time()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City with { LastUpdateTime = DateTime.SpecifyKind(SyntheticCursedCityData.RotationStart, DateTimeKind.Local) });

		RefusesMatching(game, @"^SharedModel\.Meta\.Stages\.Entities\.CursedCityData\.LastUpdateTime at 0x[0-9A-F]+ is a local time, where raid-bridge expects one in UTC\.$");
	}

	/// <summary>A Stage of another area in the per-condition record is refused, not written as a Cursed City stage.</summary>
	[Fact]
	public void Refuses_a_result_for_a_stage_outside_cursed_city()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City with { Results = [.. City.Results, new(1011001, [new(1, [(Victory, 1)])])] });

		Refuses(game, "UserCursedCityData.BattleResultsByStageId[1011001] is a result for Stage 1011001, which the static data places in Story's Region1, not Cursed City.");
	}

	[Fact]
	public void Refuses_a_result_for_a_stage_the_static_data_does_not_hold()
	{
		using var game = SyntheticGameClient.Create(stageData: SyntheticStageData.Default with { StageIds = [.. StaticStageIds.Where(id => id != 10012007)] });

		Refuses(game, "UserCursedCityData.BattleResultsByStageId[10012007] is a result for Stage 10012007, which the static data's StaticStageData.StagesById doesn't hold.");
	}

	/// <summary>This rotation's record is placed as strictly: a stage the static data doesn't hold is refused there too.</summary>
	[Fact]
	public void Refuses_a_result_this_rotation_for_a_stage_the_static_data_does_not_hold()
	{
		using var game = SyntheticGameClient.Create(stageData: SyntheticStageData.Default with { StageIds = [.. StaticStageIds.Where(id => id != 10051001)] });

		Refuses(game, "UserStageData.BattleResultsByStageId[10051001] is a result for Stage 10051001, which the static data's StaticStageData.StagesById doesn't hold.");
	}

	/// <summary>A stage its region list places where its id says otherwise is refused, as a game update that changed how ids are built would be.</summary>
	[Fact]
	public void Refuses_a_stage_its_region_list_places_where_its_id_does_not()
	{
		using var game = SyntheticGameClient.Create(
			stageData: SyntheticStageData.Default with
			{
				Areas =
				[
					.. StaticAreas.Where(area => area.Id != SyntheticStageData.CursedCity),
					new(SyntheticStageData.CursedCity,
					[
						new(1001, new Dictionary<int, IReadOnlyList<int>> { [Normal] = [10011001, 10011002, 10011003, 10012007], [Hard] = [10012001] }),
						new(1005, new Dictionary<int, IReadOnlyList<int>> { [Normal] = [10051001], [Hard] = [10052001] }),
					]),
				],
			});

		Refuses(game, "UserCursedCityData.BattleResultsByStageId[10012007]: Stage 10012007 is in CursedCity's CursedCityDistrict1 at Normal by the static data's regions, but StaticStageData.BuildStageId builds 10011007 from that place and the number 7, as the game's code did at metadata v39.");
	}

	[Fact]
	public void Refuses_a_battle_result_the_game_does_not_name()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City.WithResults(10012007, stage => stage with { Conditions = [new(4, [(Victory, 1), (7, 1)])] }));

		RefusesMatching(game, @"^UserCursedCityData\.BattleResultsByStageId\[10012007\]: .+ is 7, which isn't a member of the game's SharedModel\.Battle\.Core\.Result\.BattleResultType\.$");
	}

	[Fact]
	public void Refuses_a_negative_count()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City.WithResults(10012007, stage => stage with { Conditions = [new(4, [(Victory, 3), (Defeat, -1)])] }));

		RefusesMatching(game, @"^UserCursedCityData\.BattleResultsByStageId\[10012007\]: .+\[Defeat\] at 0x[0-9A-F]+ is -1, where raid-bridge expects a count of 0 or more\.$");
	}

	/// <summary>This rotation's result is checked as a Stage's is.</summary>
	[Fact]
	public void Refuses_a_negative_count_this_rotation()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City with { ThisRotation = [.. City.ThisRotation.Select(result => result.Id == 10011002 ? result with { BattleResults = [(Defeat, -2)] } : result)] });

		RefusesMatching(game, @"^UserStageData\.BattleResultsByStageId\[10011002\]: .+\[Defeat\] at 0x[0-9A-F]+ is -2, where raid-bridge expects a count of 0 or more\.$");
	}

	/// <summary>The Snapshot writes no stars for a Cursed City stage, so one holding some is refused rather than have them dropped.</summary>
	[Fact]
	public void Refuses_stars_on_a_stage_this_rotation()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City with { ThisRotation = [.. City.ThisRotation.Select(result => result.Id == 10011001 ? result with { Stars = 2 } : result)] });

		RefusesMatching(game, @"^UserStageData\.BattleResultsByStageId\[10011001\]: The SharedModel\.Meta\.Stages\.StageStats at 0x[0-9A-F]+ has 2 stars, where raid-bridge expects none on a Cursed City stage\.$");
	}

	[Fact]
	public void Refuses_a_condition_held_twice()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City.WithResults(10012007, stage => stage with { Conditions = [new(4, [(Victory, 1)]), new(4, [(Defeat, 1)])] }));

		RefusesMatching(game, @"^UserCursedCityData\.BattleResultsByStageId\[10012007\]: SharedModel\.Meta\.CursedCity\.User\.CursedCityBattleResultsInfo\.ConditionId at 0x[0-9A-F]+ is 4, a condition the Cursed City stage holds earlier in its list too\.$");
	}

	[Fact]
	public void Refuses_a_condition_that_is_not_the_stages_own()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City.WithResults(10012007, stage => stage with { Conditions = [new(6, [(Victory, 1)])] }));

		RefusesMatching(game, @"^UserCursedCityData\.BattleResultsByStageId\[10012007\]: SharedModel\.Meta\.CursedCity\.User\.CursedCityBattleResultsInfo\.ConditionId at 0x[0-9A-F]+ is 6, where raid-bridge expects one of Stage 10012007's own conditions, 1, 2, 3, 4 or 5\.$");
	}

	/// <summary>A condition is the stage's own only when the static data lists it on that stage, so one another stage has is refused.</summary>
	[Fact]
	public void Refuses_a_condition_the_static_data_does_not_list_on_the_stage()
	{
		using var game = SyntheticGameClient.Create(stageData: SyntheticStageData.Default with { HeroConditionIds = new Dictionary<int, IReadOnlyList<int?>>(StaticHeroConditionIds) { [10012007] = [1, 2, 3] } });

		RefusesMatching(game, @"^UserCursedCityData\.BattleResultsByStageId\[10012007\]: .+ConditionId at 0x[0-9A-F]+ is 4, where raid-bridge expects one of Stage 10012007's own conditions, 1, 2 or 3\.$");
	}

	[Fact]
	public void Refuses_a_condition_with_no_id_in_the_static_data()
	{
		using var game = SyntheticGameClient.Create(stageData: SyntheticStageData.Default with { HeroConditionIds = new Dictionary<int, IReadOnlyList<int?>>(StaticHeroConditionIds) { [10012007] = [1, null, 3, 4, 5] } });

		RefusesMatching(game, @"^UserCursedCityData\.BattleResultsByStageId\[10012007\]: SharedModel\.Meta\.Stages\.StageHeroCondition\.Id at 0x[0-9A-F]+ is , where raid-bridge expects a condition id\.$");
	}

	/// <summary>A Cursed City stage the static data gives no conditions has none its active condition can be.</summary>
	[Fact]
	public void Refuses_an_active_condition_on_a_stage_the_static_data_gives_no_conditions()
	{
		using var game = SyntheticGameClient.Create(stageData: SyntheticStageData.Default with { HeroConditionIds = StaticHeroConditionIds.Where(stage => stage.Key != 10012007).ToDictionary() });

		RefusesMatching(game, @"ActiveConditionByStageId\[10012007\] at 0x[0-9A-F]+ is 2, where raid-bridge expects one of Stage 10012007's own conditions, of which the static data holds none\.$");
	}

	[Fact]
	public void Refuses_a_listed_stage_with_no_active_condition()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City with { ActiveConditions = [.. City.ActiveConditions.Where(active => active.StageId != 10012007)] });

		RefusesMatching(game, @"^UserCursedCityData\.BattleResultsByStageId\[10012007\] is a result for Stage 10012007, but the CursedCityData at 0x[0-9A-F]+ holds no active condition for it in ActiveConditionByStageId\.$");
	}

	[Fact]
	public void Refuses_an_active_condition_that_is_not_the_stages_own()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City with { ActiveConditions = [.. City.ActiveConditions.Select(active => active.StageId == 10011001 ? (active.StageId, 6) : active)] });

		RefusesMatching(game, @"^SharedModel\.Meta\.Stages\.Entities\.CursedCityData\.ActiveConditionByStageId\[10011001\] at 0x[0-9A-F]+ is 6, where raid-bridge expects one of Stage 10011001's own conditions, 1, 2, 3, 4 or 5\.$");
	}

	/// <summary>Only the stages written are checked: the map's other active conditions aren't read.</summary>
	[Fact]
	public void Reads_past_an_active_condition_on_a_stage_with_no_result()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City with { ActiveConditions = [.. City.ActiveConditions.Select(active => active.StageId == 10052001 ? (active.StageId, 6) : active)] });

		Assert.Equal(4, CursedCity(game).Stages.Count);
	}

	/// <summary>The Account's record of another rotation than the game's can't tell this rotation's results from a past one's (the moments before the game resets it).</summary>
	[Fact]
	public void Refuses_an_account_revision_that_is_not_the_rotations()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City with { AccountRevision = SyntheticCursedCityData.DefaultRevision - 1 });

		RefusesMatching(game, @"^SharedModel\.Meta\.CursedCity\.User\.UserCursedCityData\.Revision at 0x[0-9A-F]+ is 11, but SharedModel\.Meta\.Stages\.Entities\.CursedCityData\.Revision at 0x[0-9A-F]+ is 12: the Account's Cursed City is of another rotation than the game's until the game resets it, so this rotation's results can't be told from a past one's\.$");
	}

	[Fact]
	public void Refuses_a_game_client_with_no_dynamic_data()
	{
		using var game = SyntheticGameClient.Create(doomTowerData: SyntheticDoomTowerData.Default with { HasDynamicData = false });

		Refuses(game, "SharedModel.SharedModelManager.DynamicData is null: the Game client holds no dynamic data to say which Cursed City rotation is on.");
	}

	[Fact]
	public void Refuses_an_area_type_with_no_cursed_city()
	{
		_game.RemoveEnumMember("SharedModel.Meta.Stages.AreaTypeId", "CursedCity");

		Refuses(_game, "The game's SharedModel.Meta.Stages.AreaTypeId has no CursedCity, the area the Snapshot writes the Cursed City stages of.");
	}

	/// <summary>Only Cursed City is lost to a refusal: the rest of the Account, the Stages and the Doom Tower among it, is read as ever, and the Problem names the section (ADR-0006).</summary>
	[Fact]
	public void Writes_cursed_city_as_null_with_a_problem_when_the_game_refuses_it()
	{
		using var game = SyntheticGameClient.Create(cursedCityData: City with { AccountRevision = 3 });

		var account = game.Source().Read();

		Assert.Null(account.CursedCity);
		Assert.NotEmpty(account.Champions);
		Assert.NotNull(account.Stages);
		Assert.NotNull(account.DoomTower);
		Assert.Equal(OptionalSection.CursedCity, Assert.Single(account.Problems).Section);
	}

	public void Dispose() => _game.Dispose();

	private static CursedCityStage Stage(SyntheticGameClient game, int id) => CursedCity(game).Stages.Single(stage => stage.Id == id);

	private static CursedCityProgress CursedCity(SyntheticGameClient game)
	{
		var account = game.Source().Read();
		Assert.Empty(account.Problems);
		Assert.NotNull(account.CursedCity);
		return account.CursedCity;
	}

	private static void Refuses(SyntheticGameClient game, string message) =>
		Assert.Equal(message, Problem(game));

	private static void RefusesMatching(SyntheticGameClient game, string pattern) =>
		Assert.Matches(pattern, Problem(game));

	private static string Problem(SyntheticGameClient game)
	{
		var account = game.Source().Read();
		Assert.Null(account.CursedCity);
		Assert.NotEmpty(account.Champions);
		// Cursed City shares the static data's region lists, the dynamic data and the game's enums with the Stages and the Doom Tower, so a refusal there costs them too.
		return Assert.Single(account.Problems, problem => problem.Section == OptionalSection.CursedCity).Message;
	}
}
