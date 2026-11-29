using RaidBridge.Domain.Accounts;
using RaidBridge.Domain.Stages;
using RaidBridge.Game.Testing;
using RaidBridge.Game.Testing.Stages;
using static RaidBridge.Game.Testing.Stages.SyntheticStageData;

namespace RaidBridge.Game.Tests.Stages;

/// <summary>
/// The Account's results on the Stages of the campaign, the dungeons and Faction Wars, read end to end through the fake
/// memory port: a synthetic Game client in, each Stage placed by the static data's regions with its result, or a named
/// refusal, out (https://github.com/ANicholasson/raid-bridge/issues/65). Nothing here looks at the reader's internals.
/// </summary>
public sealed class StageReadingTests : IDisposable
{
	private static readonly DateTimeOffset FirstWonUtc = new(FirstWon.Ticks, TimeSpan.Zero);

	private readonly SyntheticGameClient _game = SyntheticGameClient.Create();

	/// <summary>
	/// A dungeon, a campaign and a crypt Stage are written in the dictionary's order, the Arena, Clan Boss and Doom Tower
	/// results beside them left out by area.
	/// </summary>
	[Fact]
	public void Reads_the_campaign_dungeon_and_faction_wars_stages_and_leaves_out_the_rest()
	{
		Assert.Equivalent(
			new StageResult[]
			{
				new(2069003, "Dungeon", "DragonsLair", "None", 3, 0, FirstWonUtc.AddDays(28), 187, 96, 204, 211),
				new(1011001, "Story", "Region1", "Normal", 1, 3, FirstWonUtc, 41, null, 12, 13),
				new(5019002, "Fractions", "Fraction_BannerLords", "None", 2, 0, null, null, null, 0, 2),
				new(1014001, "Story", "Region1", "Insane", 1, 1, new DateTimeOffset(2026, 11, 28, 16, 30, 50, 250, TimeSpan.Zero), 95, 40, 1, 1),
			},
			Stages(_game),
			strict: true);
	}

	[Fact]
	public void Reads_no_stages_when_the_account_has_no_result()
	{
		using var game = SyntheticGameClient.Create(stageData: NoResults);

		Assert.Empty(Stages(game));
	}

	/// <summary>A Stage tried and never won has no first win, no best time or turns, and 0 victories with no Victory count.</summary>
	[Fact]
	public void Reads_a_stage_tried_and_lost()
	{
		var lost = Stages(_game).Single(stage => stage.Id == 5019002);

		Assert.Equal((null, null, null, 0, 2), (lost.PassedAt, lost.BestTimeInSeconds, lost.BestTurns, lost.Victories, lost.Battles));
	}

	/// <summary>Battles are every count the game holds, a draw included, as the game's TotalBattles works them out.</summary>
	[Fact]
	public void Counts_every_battle_result_in_the_battles()
	{
		using var game = WithResult(1011001, result => result with { BattleResults = [(Victory, 4), (Defeat, 2), (3, 1)] });

		var stage = Stages(game).Single(result => result.Id == 1011001);

		Assert.Equal((4, 7), (stage.Victories, stage.Battles));
	}

	[Fact]
	public void Reads_a_stage_with_no_battle_counted()
	{
		using var game = WithResult(5019002, result => result with { BattleResults = [] });

		var stage = Stages(game).Single(result => result.Id == 5019002);

		Assert.Equal((0, 0), (stage.Victories, stage.Battles));
	}

	/// <summary>A time the server sent has no kind, one the client set has Utc; both are the same clock, written in UTC.</summary>
	[Theory]
	[InlineData(DateTimeKind.Unspecified)]
	[InlineData(DateTimeKind.Utc)]
	public void Reads_the_first_win_in_utc(DateTimeKind kind)
	{
		using var game = WithResult(1011001, result => result with { PassedAt = DateTime.SpecifyKind(FirstWon, kind) });

		Assert.Equal(FirstWonUtc, Stages(game).Single(stage => stage.Id == 1011001).PassedAt);
	}

	[Fact]
	public void Refuses_a_first_win_in_local_time()
	{
		using var game = WithResult(1011001, result => result with { PassedAt = new DateTime(FirstWon.Ticks, DateTimeKind.Local) });

		RefusesMatching(game, @"^BattleResultsByStageId\[1011001\]: SharedModel\.Meta\.Stages\.StageStats\.PassedAt at 0x[0-9A-F]+ is a local time, where raid-bridge expects one in UTC\.$");
	}

	[Fact]
	public void Refuses_a_result_for_a_stage_the_static_data_does_not_hold()
	{
		using var game = SyntheticGameClient.Create(stageData: Default with { StageIds = [.. StaticStageIds.Where(id => id != 2069003)] });

		Refuses(game, "BattleResultsByStageId[2069003] is a result for Stage 2069003, which the static data's StaticStageData.StagesById doesn't hold.");
	}

	/// <summary>A Stage no region lists can't be placed, even one of an area the Snapshot leaves out.</summary>
	[Theory]
	[InlineData(1011001)]
	[InlineData(3019001)]
	public void Refuses_a_stage_no_region_lists(int id)
	{
		using var game = SyntheticGameClient.Create(stageData: Default with { Areas = [.. StaticAreas.Select(area => Unlisting(area, id))] });

		Refuses(game, $"BattleResultsByStageId[{id}] is a result for Stage {id}, which no region in the static data's StaticStageData.AreasById lists, so raid-bridge can't place it.");
	}

	[Fact]
	public void Refuses_a_stage_two_regions_list()
	{
		using var game = SyntheticGameClient.Create(stageData: Default with
		{
			Areas = [.. StaticAreas, new(6, [new(601, new Dictionary<int, IReadOnlyList<int>> { [None] = [1011002] })])],
		});
		game.AddEnumMember("SharedModel.Meta.Stages.AreaTypeId", "Arena3X3", 6);

		RefusesMatching(game, @"^System\.Collections\.Generic\.List`1\._items\[0\] at 0x[0-9A-F]+ is 1011002, a Stage Arena3X3's Arena3x3 lists at None, but Story's Region1 lists it at Normal too\.$");
	}

	/// <summary>A region list that places a Stage where its id says otherwise is refused, as a game update that changed how ids are built would be.</summary>
	[Fact]
	public void Refuses_a_stage_its_region_list_places_where_its_id_does_not()
	{
		using var game = SyntheticGameClient.Create(stageData: Default with
		{
			Areas =
			[
				new(Story, [new(101, new Dictionary<int, IReadOnlyList<int>> { [Normal] = [1011002, 1011003], [Insane] = [1014001] }), new(106, new Dictionary<int, IReadOnlyList<int>> { [Normal] = [1011001] })]),
				.. StaticAreas.Skip(1),
			],
		});

		Refuses(game, "BattleResultsByStageId[1011001]: Stage 1011001 is in Story's Region6 at Normal by the static data's regions, but StaticStageData.BuildStageId builds 1061001 from that place and the number 1, as the game's code did at metadata v39.");
	}

	[Fact]
	public void Refuses_an_area_held_under_another_key()
	{
		using var game = SyntheticGameClient.Create(stageData: Default with { Areas = [StaticAreas[0] with { HeldId = Dungeon }, .. StaticAreas.Skip(1)] });

		RefusesMatching(game, @"^SharedModel\.Meta\.Stages\.Area\.Id at 0x[0-9A-F]+ is Dungeon, where raid-bridge expects Story, the area AreasById keeps it under\.$");
	}

	[Fact]
	public void Refuses_a_difficulty_the_game_does_not_name()
	{
		using var game = SyntheticGameClient.Create(stageData: Default with
		{
			Areas = [new(Story, [new(101, new Dictionary<int, IReadOnlyList<int>> { [Normal] = [1011001, 1011002, 1011003], [5] = [1014001] })]), .. StaticAreas.Skip(1)],
		});

		RefusesMatching(game, @"is 5, which isn't a member of the game's SharedModel\.Meta\.Stages\.DifficultyId\.$");
	}

	[Fact]
	public void Refuses_an_area_type_with_no_member_the_snapshot_writes()
	{
		_game.RemoveEnumMember("SharedModel.Meta.Stages.AreaTypeId", "Fractions");

		Refuses(_game, "The game's SharedModel.Meta.Stages.AreaTypeId has no Fractions, an area the Snapshot writes the Stages of.");
	}

	[Fact]
	public void Refuses_a_battle_result_type_with_no_victory()
	{
		_game.RemoveEnumMember("SharedModel.Battle.Core.Result.BattleResultType", "Victory");

		Refuses(_game, "The game's SharedModel.Battle.Core.Result.BattleResultType has no Victory, the battle result the Snapshot counts as victories.");
	}

	[Theory]
	[InlineData(-1)]
	[InlineData(4)]
	public void Refuses_stars_out_of_range(int stars)
	{
		using var game = WithResult(1011001, result => result with { Stars = stars });

		RefusesMatching(game, $@"^BattleResultsByStageId\[1011001\]: SharedModel\.Meta\.Stages\.StageStats\.Stars at 0x[0-9A-F]+ is {stars}, where raid-bridge expects 0 to 3 stars\.$");
	}

	[Fact]
	public void Refuses_stars_on_a_stage_not_won()
	{
		using var game = WithResult(5019002, result => result with { Stars = 2 });

		RefusesMatching(game, @"^BattleResultsByStageId\[5019002\]: SharedModel\.Meta\.Stages\.StageStats\.Passed at 0x[0-9A-F]+ is False, but the Stage has 2 stars, which only a Stage won has\.$");
	}

	[Theory]
	[InlineData(true, false, "True", "has none")]
	[InlineData(false, true, "False", "has a value")]
	public void Refuses_passed_and_passed_at_that_disagree(bool passed, bool passedAt, string held, string other)
	{
		using var game = WithResult(1011001, result => result with { Passed = passed, Stars = 0, PassedAt = passedAt ? FirstWon : null });

		RefusesMatching(game, $@"^BattleResultsByStageId\[1011001\]: SharedModel\.Meta\.Stages\.StageStats\.Passed at 0x[0-9A-F]+ is {held}, but SharedModel\.Meta\.Stages\.StageStats\.PassedAt at 0x[0-9A-F]+ {other}\.$");
	}

	[Fact]
	public void Refuses_a_battle_result_the_game_does_not_name()
	{
		using var game = WithResult(1011001, result => result with { BattleResults = [(Victory, 1), (7, 1)] });

		RefusesMatching(game, @"^BattleResultsByStageId\[1011001\]: .+ is 7, which isn't a member of the game's SharedModel\.Battle\.Core\.Result\.BattleResultType\.$");
	}

	[Fact]
	public void Refuses_a_negative_count()
	{
		using var game = WithResult(1011001, result => result with { BattleResults = [(Victory, 3), (Defeat, -1)] });

		RefusesMatching(game, @"^BattleResultsByStageId\[1011001\]: SharedModel\.Meta\.Stages\.StageStats\.BattleResults\[Defeat\] at 0x[0-9A-F]+ is -1, where raid-bridge expects a count of 0 or more\.$");
	}

	[Fact]
	public void Refuses_a_negative_best_time()
	{
		using var game = WithResult(1011001, result => result with { BestTimeInSeconds = -5 });

		RefusesMatching(game, @"^BattleResultsByStageId\[1011001\]: SharedModel\.Meta\.Stages\.StageStats\.BestTimeInSeconds at 0x[0-9A-F]+ is -5, where raid-bridge expects no time, or a time of 0 seconds or more\.$");
	}

	[Fact]
	public void Refuses_a_result_with_no_battle_counts()
	{
		using var game = WithResult(1011001, result => result with { BattleResults = null });

		RefusesMatching(game, @"^BattleResultsByStageId\[1011001\]: SharedModel\.Meta\.Stages\.StageStats\.BattleResults at 0x[0-9A-F]+ is null, where raid-bridge expects a System\.Collections\.Generic\.Dictionary`2\.$");
	}

	/// <summary>Only the Stages are lost to a refusal: the rest of the Account is read as ever, and the Problem names the section (ADR-0006).</summary>
	[Fact]
	public void Writes_the_stages_as_null_with_a_problem_when_the_game_refuses_them()
	{
		using var game = WithResult(1011001, result => result with { Stars = 4 });

		var account = game.Source().Read();

		Assert.Null(account.Stages);
		Assert.NotEmpty(account.Champions);
		Assert.NotNull(account.Missions);
		Assert.Equal(OptionalSection.Stages, Assert.Single(account.Problems).Section);
	}

	public void Dispose() => _game.Dispose();

	private static SyntheticArea Unlisting(SyntheticArea area, int id) =>
		area with
		{
			Regions = [.. area.Regions.Select(region => region with
			{
				StageIdsByDifficulty = region.StageIdsByDifficulty.ToDictionary(list => list.Key, list => (IReadOnlyList<int>)[.. list.Value.Where(listed => listed != id)]),
			})],
		};

	private static SyntheticGameClient WithResult(int id, Func<SyntheticStageResult, SyntheticStageResult> change) =>
		SyntheticGameClient.Create(stageData: Default.With(id, change));

	private static IReadOnlyList<StageResult> Stages(SyntheticGameClient game)
	{
		var account = game.Source().Read();
		Assert.Empty(account.Problems);
		Assert.NotNull(account.Stages);
		return account.Stages;
	}

	private static void Refuses(SyntheticGameClient game, string message) =>
		Assert.Equal(message, Problem(game));

	private static void RefusesMatching(SyntheticGameClient game, string pattern) =>
		Assert.Matches(pattern, Problem(game));

	private static string Problem(SyntheticGameClient game)
	{
		var account = game.Source().Read();
		Assert.Null(account.Stages);
		Assert.NotEmpty(account.Champions);
		// The Stages and the Doom Tower share the static data's region lists and the game's enums, so a refusal there costs both.
		return Assert.Single(account.Problems, problem => problem.Section == OptionalSection.Stages).Message;
	}
}
