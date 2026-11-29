using RaidBridge.Domain.Accounts;
using RaidBridge.Domain.DoomTower;
using RaidBridge.Game.Testing;
using RaidBridge.Game.Testing.DoomTower;
using RaidBridge.Game.Testing.Stages;
using static RaidBridge.Game.Testing.Stages.SyntheticStageData;

namespace RaidBridge.Game.Tests.DoomTower;

/// <summary>
/// The Account's Doom Tower, read end to end through the fake memory port: a synthetic Game client in, the open tower,
/// the last-played floors and each floor's result, placed by the static data's regions, or a named refusal, out
/// (https://github.com/ANicholasson/raid-bridge/issues/70). Nothing here looks at the reader's internals.
/// </summary>
public sealed class DoomTowerReadingTests : IDisposable
{
	private static readonly SyntheticDoomTowerData Tower = SyntheticDoomTowerData.Default;

	private readonly SyntheticGameClient _game = SyntheticGameClient.Create();

	/// <summary>
	/// A floor, a boss floor and a secret room on Normal and Hard across two towers, in the dictionary's order, the open
	/// tower, and the floor last played on each difficulty: lost on Normal, won on Hard.
	/// </summary>
	[Fact]
	public void Reads_the_open_tower_the_last_played_floors_and_every_floor()
	{
		Assert.Equivalent(
			new DoomTowerProgress(
				"DoomTower3",
				[new(7031010, "DoomTower3", "Normal", 10), new(7032001, "DoomTower3", "Hard", 1)],
				[
					new(7031010, "DoomTower3", "Normal", 10, 0, 3),
					new(7011001, "DoomTower1", "Normal", 1, 2, 2),
					new(7031001, "DoomTower3", "Normal", 1, 4, 5),
					new(7032001, "DoomTower3", "Hard", 1, 1, 1),
					new(7031801, "DoomTower3", "Normal", 801, 1, 1),
					new(7012010, "DoomTower1", "Hard", 10, 1, 3),
					new(7012801, "DoomTower1", "Hard", 801, 1, 1),
				]),
			DoomTower(_game),
			strict: true);
	}

	/// <summary>A floor tried and never won holds no Victory count, which is 0 victories.</summary>
	[Fact]
	public void Reads_a_floor_with_no_victory_count()
	{
		var lost = DoomTower(_game).Floors.Single(floor => floor.Id == 7031010);

		Assert.Equal((0, 3), (lost.Victories, lost.Battles));
	}

	/// <summary>Battles are every count the game holds, a draw included, as for a Stage.</summary>
	[Fact]
	public void Counts_every_battle_result_in_the_battles()
	{
		using var game = WithResult(7031001, result => result with { BattleResults = [(Victory, 4), (Defeat, 2), (3, 1)] });

		var floor = DoomTower(game).Floors.Single(result => result.Id == 7031001);

		Assert.Equal((4, 7), (floor.Victories, floor.Battles));
	}

	/// <summary>A floor the game holds with no battle counted is written as held, with 0 of each.</summary>
	[Fact]
	public void Reads_a_floor_with_no_battle_counted()
	{
		using var game = WithResult(7031001, result => result with { BattleResults = [] });

		var floor = DoomTower(game).Floors.Single(result => result.Id == 7031001);

		Assert.Equal((0, 0), (floor.Victories, floor.Battles));
	}

	/// <summary>A difficulty not played since the tower opened has no indicator, and no last-played floor is made up for it.</summary>
	[Fact]
	public void Leaves_out_a_difficulty_with_no_indicator()
	{
		using var game = SyntheticGameClient.Create(doomTowerData: Tower with { StageIndicator = [(Normal, 7031010)] });

		Assert.Equal([new DoomTowerFloor(7031010, "DoomTower3", "Normal", 10)], DoomTower(game).LastPlayed);
	}

	/// <summary>The last-played floors come in the order of the game's difficulties, whatever order the dictionary holds them in.</summary>
	[Fact]
	public void Reads_the_last_played_floors_in_the_order_of_the_difficulties()
	{
		using var game = SyntheticGameClient.Create(doomTowerData: Tower with { StageIndicator = [(Hard, 7032001), (Normal, 7031010)] });

		Assert.Equal(["Normal", "Hard"], DoomTower(game).LastPlayed.Select(floor => floor.Difficulty));
	}

	/// <summary>A last-played floor is written even when the Account holds no result for it, and so is one of another tower than the open one.</summary>
	[Theory]
	[InlineData(Hard, 7032002, "DoomTower3", 2)]
	[InlineData(Hard, 7012010, "DoomTower1", 10)]
	public void Reads_a_last_played_floor_as_held(int difficulty, int id, string region, int number)
	{
		using var game = SyntheticGameClient.Create(doomTowerData: Tower with { StageIndicator = [(difficulty, id)] });

		Assert.Equal([new DoomTowerFloor(id, region, "Hard", number)], DoomTower(game).LastPlayed);
	}

	[Fact]
	public void Reads_no_open_tower_as_null()
	{
		using var game = SyntheticGameClient.Create(doomTowerData: Tower with { OpenedRegion = null });

		Assert.Null(DoomTower(game).OpenTower);
	}

	[Fact]
	public void Reads_no_floors_and_no_last_played_floor()
	{
		using var game = SyntheticGameClient.Create(doomTowerData: new([], [], SyntheticDoomTowerData.DoomTower1));

		Assert.Equivalent(new DoomTowerProgress("DoomTower1", [], []), DoomTower(game), strict: true);
	}

	/// <summary>A Stage of another area in the Doom Tower's dictionary is refused, not written as a floor.</summary>
	[Fact]
	public void Refuses_a_result_for_a_stage_outside_the_doom_tower()
	{
		using var game = SyntheticGameClient.Create(doomTowerData: Tower with { Results = [.. Tower.Results, new(1011001, [(Victory, 1)])] });

		Refuses(game, "UserDoomTowerData.BattleResultsByStageId[1011001] is a result for Stage 1011001, which the static data places in Story's Region1, not the Doom Tower.");
	}

	[Fact]
	public void Refuses_a_result_for_a_stage_the_static_data_does_not_hold()
	{
		using var game = SyntheticGameClient.Create(stageData: SyntheticStageData.Default with { StageIds = [.. StaticStageIds.Where(id => id != 7031801)] });

		Refuses(game, "UserDoomTowerData.BattleResultsByStageId[7031801] is a result for Stage 7031801, which the static data's StaticStageData.StagesById doesn't hold.");
	}

	/// <summary>A floor its region list places where its id says otherwise is refused, as a game update that changed how ids are built would be.</summary>
	[Fact]
	public void Refuses_a_floor_its_region_list_places_where_its_id_does_not()
	{
		using var game = SyntheticGameClient.Create(
			stageData: SyntheticStageData.Default with
			{
				Areas =
				[
					.. StaticAreas.SkipLast(1),
					new(SyntheticStageData.DoomTower, [StaticAreas[^1].Regions[0], new(703, new Dictionary<int, IReadOnlyList<int>> { [Normal] = [7031001, 7031002, 7031010, 7031801, 7032002], [Hard] = [7032001] })]),
				],
			},
			doomTowerData: Tower with { Results = [.. Tower.Results, new(7032002, [(Defeat, 1)])] });

		Refuses(game, "UserDoomTowerData.BattleResultsByStageId[7032002]: Stage 7032002 is in DoomTower's DoomTower3 at Normal by the static data's regions, but StaticStageData.BuildStageId builds 7031002 from that place and the number 2, as the game's code did at metadata v39.");
	}

	[Fact]
	public void Refuses_a_battle_result_the_game_does_not_name()
	{
		using var game = WithResult(7031001, result => result with { BattleResults = [(Victory, 1), (7, 1)] });

		RefusesMatching(game, @"^UserDoomTowerData\.BattleResultsByStageId\[7031001\]: .+ is 7, which isn't a member of the game's SharedModel\.Battle\.Core\.Result\.BattleResultType\.$");
	}

	[Fact]
	public void Refuses_a_last_played_difficulty_the_game_does_not_name()
	{
		using var game = SyntheticGameClient.Create(doomTowerData: Tower with { StageIndicator = [(Normal, 7031010), (5, 7032001)] });

		RefusesMatching(game, @"is 5, which isn't a member of the game's SharedModel\.Meta\.Stages\.DifficultyId\.$");
	}

	[Fact]
	public void Refuses_a_negative_count()
	{
		using var game = WithResult(7031001, result => result with { BattleResults = [(Victory, 3), (Defeat, -1)] });

		RefusesMatching(game, @"^UserDoomTowerData\.BattleResultsByStageId\[7031001\]: SharedModel\.Meta\.Stages\.UserDoomTowerData\.BattleResultsByStageId\[7031001\]\[Defeat\] at 0x[0-9A-F]+ is -1, where raid-bridge expects a count of 0 or more\.$");
	}

	[Fact]
	public void Refuses_a_floor_with_no_battle_counts()
	{
		using var game = WithResult(7031001, result => result with { BattleResults = null });

		Refuses(game, "UserDoomTowerData.BattleResultsByStageId[7031001] is null, where raid-bridge expects a System.Collections.Generic.Dictionary`2 of battle counts.");
	}

	/// <summary>A last-played floor must be on the difficulty the game holds it under.</summary>
	[Fact]
	public void Refuses_a_last_played_floor_on_another_difficulty()
	{
		using var game = SyntheticGameClient.Create(doomTowerData: Tower with { StageIndicator = [(Normal, 7031010), (Hard, 7031001)] });

		Refuses(game, "UserDoomTowerData.StageIndicator[Hard] names Stage 7031001, a floor of DoomTower3 on Normal, not Hard.");
	}

	[Fact]
	public void Refuses_a_last_played_stage_outside_the_doom_tower()
	{
		using var game = SyntheticGameClient.Create(doomTowerData: Tower with { StageIndicator = [(Normal, 1011001)] });

		Refuses(game, "UserDoomTowerData.StageIndicator[Normal] names Stage 1011001, which the static data places in Story's Region1, not the Doom Tower.");
	}

	[Fact]
	public void Refuses_an_open_region_that_is_not_a_doom_tower()
	{
		using var game = SyntheticGameClient.Create(doomTowerData: Tower with { OpenedRegion = 101 });

		RefusesMatching(game, @"^SharedModel\.Meta\.Stages\.Entities\.DoomTowerData\.OpenedRegion at 0x[0-9A-F]+ is Region1, which isn't a region of the Doom Tower in the static data's StaticStageData\.AreasById\.$");
	}

	[Fact]
	public void Refuses_an_open_region_the_game_does_not_name()
	{
		using var game = SyntheticGameClient.Create(doomTowerData: Tower with { OpenedRegion = 799 });

		RefusesMatching(game, @"is 799, which isn't a member of the game's SharedModel\.Meta\.Stages\.RegionTypeId\.$");
	}

	[Fact]
	public void Refuses_a_game_client_with_no_dynamic_data()
	{
		using var game = SyntheticGameClient.Create(doomTowerData: Tower with { HasDynamicData = false });

		Refuses(game, "SharedModel.SharedModelManager.DynamicData is null: the Game client holds no dynamic data to say which Doom Tower is open.");
	}

	[Fact]
	public void Refuses_an_area_type_with_no_doom_tower()
	{
		_game.RemoveEnumMember("SharedModel.Meta.Stages.AreaTypeId", "DoomTower");

		Refuses(_game, "The game's SharedModel.Meta.Stages.AreaTypeId has no DoomTower, the area the Snapshot writes the Doom Tower floors of.");
	}

	/// <summary>Only the Doom Tower is lost to a refusal: the rest of the Account, the Stages among it, is read as ever, and the Problem names the section (ADR-0006).</summary>
	[Fact]
	public void Writes_the_doom_tower_as_null_with_a_problem_when_the_game_refuses_it()
	{
		using var game = WithResult(7031001, result => result with { BattleResults = [(Defeat, -2)] });

		var account = game.Source().Read();

		Assert.Null(account.DoomTower);
		Assert.NotEmpty(account.Champions);
		Assert.NotNull(account.Stages);
		Assert.Equal(OptionalSection.DoomTower, Assert.Single(account.Problems).Section);
	}

	public void Dispose() => _game.Dispose();

	private static SyntheticGameClient WithResult(int id, Func<SyntheticFloorResult, SyntheticFloorResult> change) =>
		SyntheticGameClient.Create(doomTowerData: Tower.With(id, change));

	private static DoomTowerProgress DoomTower(SyntheticGameClient game)
	{
		var account = game.Source().Read();
		Assert.Empty(account.Problems);
		Assert.NotNull(account.DoomTower);
		return account.DoomTower;
	}

	private static void Refuses(SyntheticGameClient game, string message) =>
		Assert.Equal(message, Problem(game));

	private static void RefusesMatching(SyntheticGameClient game, string pattern) =>
		Assert.Matches(pattern, Problem(game));

	private static string Problem(SyntheticGameClient game)
	{
		var account = game.Source().Read();
		Assert.Null(account.DoomTower);
		Assert.NotEmpty(account.Champions);
		// The Stages and the Doom Tower share the static data's region lists and the game's enums, so a refusal there costs both.
		return Assert.Single(account.Problems, problem => problem.Section == OptionalSection.DoomTower).Message;
	}
}
