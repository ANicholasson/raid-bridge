using RaidBridge.Domain.Accounts;
using RaidBridge.Domain.Arena;
using RaidBridge.Domain.Artifacts;
using RaidBridge.Domain.Champions;
using RaidBridge.Domain.CursedCity;
using RaidBridge.Domain.DoomTower;
using RaidBridge.Domain.Missions;
using RaidBridge.Domain.Relics;
using RaidBridge.Domain.Snapshots;
using RaidBridge.Domain.Stages;
using RaidBridge.Domain.Stats;

namespace RaidBridge.Domain.Tests.Snapshots;

public class TakeSnapshotTests
{
	private static readonly DateTimeOffset Now = new(2026, 10, 31, 21, 40, 0, TimeSpan.Zero);
	private static readonly ArtifactCapacity Capacity = new(1500, 2, 1);
	private static readonly ClassicArena NoClassicArena = new(null, 0, 0, 0, 0, new([]), null);
	private static readonly TagArena NoTagArena = new(null, 0, 0, 0, 0, []);
	private static readonly LiveArena NewLiveArena = new("BronzeI", 900, 0, 0);
	private static readonly MissionGroups NoMissions = new([], []);
	private static readonly DoomTowerProgress NoDoomTower = new(null, [], []);
	private static readonly CursedCityProgress NoCursedCity = new(new(1, null), []);

	[Fact]
	public void Hashes_the_account_id_with_the_salt_and_stamps_the_time()
	{
		var salt = new Salt(new byte[Salt.Length]);

		var snapshot = new TakeSnapshot(new Source(new Account(new AccountId(7), 54, 31_250, 1_234_567.891, Capacity, [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [], NoDoomTower, NoCursedCity, [])), new Salts(salt), new Clock(Now)).Run();

		Assert.Equivalent(new Snapshot(Now, AccountIdHash.Of(new AccountId(7), salt), 54, 31_250, 1_234_567.891, Capacity, [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [], NoDoomTower, NoCursedCity, []), snapshot, strict: true);
	}

	[Fact]
	public void Sorts_the_champions_by_id()
	{
		var account = new Account(new AccountId(7), 54, 31_250, 1_234_567.891, Capacity, [Champion(12), Champion(3), Champion(7)], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [], NoDoomTower, NoCursedCity, []);

		var snapshot = new TakeSnapshot(new Source(account), new Salts(new Salt(new byte[Salt.Length])), new Clock(Now)).Run();

		Assert.Equal([3, 7, 12], snapshot.Champions.Select(champion => champion.Id));
	}

	[Fact]
	public void Sorts_the_unworn_artifacts_by_id()
	{
		var account = new Account(new AccountId(7), 54, 31_250, 1_234_567.891, Capacity, [], [Artifact(105), Artifact(101), Artifact(104)], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [], NoDoomTower, NoCursedCity, []);

		var snapshot = new TakeSnapshot(new Source(account), new Salts(new Salt(new byte[Salt.Length])), new Clock(Now)).Run();

		Assert.Equal([101, 104, 105], snapshot.UnwornArtifacts.Select(artifact => artifact.Id));
	}

	/// <summary>The reader sorts them too, so this pins the sort the use case promises (https://github.com/ANicholasson/raid-bridge/pull/17).</summary>
	[Fact]
	public void Sorts_the_unworn_relics_and_unsocketed_stones_by_id()
	{
		var account = new Account(new AccountId(7), 54, 31_250, 1_234_567.891, Capacity, [], [], [Relic(203), Relic(201)], [Stone(305), Stone(303)], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [], NoDoomTower, NoCursedCity, []);

		var snapshot = new TakeSnapshot(new Source(account), new Salts(new Salt(new byte[Salt.Length])), new Clock(Now)).Run();

		Assert.Equal([201, 203], snapshot.UnwornRelics.Select(relic => relic.Id));
		Assert.Equal([303, 305], snapshot.UnsocketedRelicStones.Select(stone => stone.Id));
	}

	/// <summary>The source gives the Stages in the dictionary's order, which isn't the ids'.</summary>
	[Fact]
	public void Sorts_the_stages_by_id()
	{
		var account = new Account(new AccountId(7), 54, 31_250, 1_234_567.891, Capacity, [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [Stage(2069020), Stage(1011003), Stage(5019001)], NoDoomTower, NoCursedCity, []);

		var snapshot = new TakeSnapshot(new Source(account), new Salts(new Salt(new byte[Salt.Length])), new Clock(Now)).Run();

		Assert.Equal([1011003, 2069020, 5019001], snapshot.Stages!.Select(stage => stage.Id));
	}

	/// <summary>
	/// The source gives the Doom Tower floors in the dictionary's order, which isn't the ids', and the last-played floors
	/// in the order of the game's difficulties, which the Snapshot keeps.
	/// </summary>
	[Fact]
	public void Sorts_the_doom_tower_floors_by_id_and_keeps_the_last_played_floors_in_order()
	{
		DoomTowerFloor[] lastPlayed = [new(7031010, "DoomTower3", "Normal", 10), new(7032001, "DoomTower3", "Hard", 1)];
		var doomTower = new DoomTowerProgress("DoomTower3", lastPlayed, [Floor(7031010), Floor(7011001), Floor(7032001)]);
		var account = new Account(new AccountId(7), 54, 31_250, 1_234_567.891, Capacity, [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [], doomTower, NoCursedCity, []);

		var snapshot = new TakeSnapshot(new Source(account), new Salts(new Salt(new byte[Salt.Length])), new Clock(Now)).Run();

		Assert.Equal([7011001, 7031010, 7032001], snapshot.DoomTower!.Floors.Select(floor => floor.Id));
		Assert.Equal(lastPlayed, snapshot.DoomTower.LastPlayed);
		Assert.Equal("DoomTower3", snapshot.DoomTower.OpenTower);
	}

	/// <summary>
	/// The source gives the Cursed City stages, and each stage's conditions, in the dictionaries' order, which isn't the
	/// ids', and the Snapshot sorts both, keeping the rotation as it is.
	/// </summary>
	[Fact]
	public void Sorts_the_cursed_city_stages_by_id_and_their_conditions_by_condition()
	{
		CursedCityRotation rotation = new(37, Now);
		var cursedCity = new CursedCityProgress(
			rotation,
			[
				CursedCityStage(10012007, [new(4, 1, 1), new(2, 0, 3)]),
				CursedCityStage(10011001, [new(3, 1, 1)]),
				CursedCityStage(10051001, []),
			]);
		var account = new Account(new AccountId(7), 54, 31_250, 1_234_567.891, Capacity, [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [], NoDoomTower, cursedCity, []);

		var snapshot = new TakeSnapshot(new Source(account), new Salts(new Salt(new byte[Salt.Length])), new Clock(Now)).Run();

		Assert.Equal([10011001, 10012007, 10051001], snapshot.CursedCity!.Stages.Select(stage => stage.Id));
		Assert.Equal([2, 4], snapshot.CursedCity.Stages[1].Conditions.Select(condition => condition.Condition));
		Assert.Equal(rotation, snapshot.CursedCity.Rotation);
	}

	/// <summary>The source gives them in the order of the game's enums, and the Saved teams in the player's, which no sort by name would keep.</summary>
	[Fact]
	public void Keeps_all_but_the_champions_and_unworn_artifacts_in_the_order_the_game_gives_them()
	{
		var account = new Account(
			new AccountId(7),
			54,
			31_250,
			1_234_567.891,
			Capacity,
			[],
			[],
			[],
			[],
			[new("Silver", 1_250_000), new("Energy", 130)],
			[new("Mystery", 14), new("Ancient", 2)],
			[new("SkillUpgradeItemEpic", 1), new("HeroXpBooster100P_1Day", 3)],
			[new("Magic", [new("Defence", 4), new("Attack", 2)]), new("Force", [new("Health", 1)])],
			[new("AllianceBoss", [new("Speed", 2), new("Health", 1)]), new("IceGolemCave", [new("Attack", 3)])],
			[new("DarkElves", [new("Legendary", [new([12, 3])])]), new("BannerLords", [new("Rare", [new([7])])])],
			new("SilverIII", 1450, 12, 8, 3, new([12, 3, 7]), new([7, 3, 12])),
			new("BronzeIV", 820, 6, 2, 4, [new([12]), new([7, 3])]),
			new("SilverII", 1520, 14, 9),
			new(["Group1"], [new("Group2", "ArbiterSection", [new(9102, "Dungeons", "InProgress", "Clear a stage", 4, 10), new(9101, "Heroes", "Completed", "Upgrade a Champion", null, 2)])]),
			[new("Hydra", true, [12, 3]), new("GeneralPve", false, [7])],
			[],
			NoDoomTower,
			NoCursedCity,
			[]);

		var snapshot = new TakeSnapshot(new Source(account), new Salts(new Salt(new byte[Salt.Length])), new Clock(Now)).Run();

		Assert.Equal(account.Resources, snapshot.Resources);
		Assert.Equal(account.Shards, snapshot.Shards);
		Assert.Equal(account.Items, snapshot.Items);
		Assert.Equal(account.GreatHall, snapshot.GreatHall);
		Assert.Equal(account.AreaBonuses, snapshot.AreaBonuses);
		Assert.Equal(account.FactionGuardians, snapshot.FactionGuardians);
		Assert.Equal(account.ClassicArena, snapshot.ClassicArena);
		Assert.Equal(account.TagArena, snapshot.TagArena);
		Assert.Equal(account.LiveArena, snapshot.LiveArena);
		Assert.Equal(account.Missions, snapshot.Missions);
		Assert.Equal(account.SavedTeams, snapshot.SavedTeams);
	}

	/// <summary>
	/// A section the source couldn't read stays null, and its Problems come in the order of the Snapshot's keys, whatever
	/// order the source gave them in (https://github.com/ANicholasson/raid-bridge/issues/47).
	/// </summary>
	[Fact]
	public void Passes_on_the_sections_the_source_could_not_read_with_their_problems_in_order()
	{
		Problem missions = new(OptionalSection.Missions, "Mission 9102 has no text.");
		Problem areaBonuses = new(OptionalSection.AreaBonuses, "The areas moved.");
		Problem savedTeams = new(OptionalSection.SavedTeams, "The teams moved.");
		Problem stages = new(OptionalSection.Stages, "Stage 1011003 has 4 stars.");
		Problem doomTower = new(OptionalSection.DoomTower, "Stage 7031010 is on Normal, not Hard.");
		Problem cursedCity = new(OptionalSection.CursedCity, "Revision 36 isn't the rotation's 37.");
		var account = new Account(new AccountId(7), 54, 31_250, 1_234_567.891, Capacity, [], [], [], [], [], [], [], [], null, [], NoClassicArena, NoTagArena, NewLiveArena, null, null, null, null, null, [doomTower, cursedCity, stages, missions, savedTeams, areaBonuses]);

		var snapshot = new TakeSnapshot(new Source(account), new Salts(new Salt(new byte[Salt.Length])), new Clock(Now)).Run();

		Assert.Equal((null, NewLiveArena, null, null, null, null, null), (snapshot.AreaBonuses, snapshot.LiveArena, snapshot.SavedTeams, snapshot.Missions, snapshot.Stages, snapshot.DoomTower, snapshot.CursedCity));
		Assert.Equal([areaBonuses, savedTeams, missions, stages, doomTower, cursedCity], snapshot.Problems);
	}

	/// <summary>A Live Arena the game holds none of is null with no Problem.</summary>
	[Fact]
	public void Takes_a_null_live_arena_with_no_problem()
	{
		var account = new Account(new AccountId(7), 54, 31_250, 1_234_567.891, Capacity, [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, null, NoMissions, [], [], NoDoomTower, NoCursedCity, []);

		Assert.Empty(new TakeSnapshot(new Source(account), new Salts(new Salt(new byte[Salt.Length])), new Clock(Now)).Run().Problems);
	}

	/// <summary>A source whose Problems and sections disagree has a bug, which is never written as a Snapshot that hides it.</summary>
	[Theory]
	[InlineData(true, false, "The Account's source gave AreaBonuses as null with no Problem.")]
	[InlineData(false, true, "The Account's source gave a Problem for Missions but read it too.")]
	[InlineData(true, true, "The Account's source gave more than one Problem for a section: AreaBonuses, Missions, Missions.")]
	public void Refuses_a_source_whose_problems_and_sections_disagree(bool areaBonusesNull, bool missionsProblem, string message)
	{
		List<Problem> problems = areaBonusesNull && missionsProblem
			? [new(OptionalSection.AreaBonuses, "a"), new(OptionalSection.Missions, "b"), new(OptionalSection.Missions, "c")]
			: missionsProblem ? [new(OptionalSection.Missions, "b")] : [];
		var account = new Account(new AccountId(7), 54, 31_250, 1_234_567.891, Capacity, [], [], [], [], [], [], [], [], areaBonusesNull ? null : [], [], NoClassicArena, NoTagArena, NewLiveArena, areaBonusesNull && missionsProblem ? null : NoMissions, [], [], NoDoomTower, NoCursedCity, problems);

		var exception = Assert.Throws<InvalidOperationException>(() => new TakeSnapshot(new Source(account), new Salts(new Salt(new byte[Salt.Length])), new Clock(Now)).Run());

		Assert.Equal(message, exception.Message);
	}

	[Fact]
	public void Refuses_a_source_that_gives_the_saved_teams_as_null_with_no_problem()
	{
		var account = new Account(new AccountId(7), 54, 31_250, 1_234_567.891, Capacity, [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, null, [], NoDoomTower, NoCursedCity, []);

		var exception = Assert.Throws<InvalidOperationException>(() => new TakeSnapshot(new Source(account), new Salts(new Salt(new byte[Salt.Length])), new Clock(Now)).Run());

		Assert.Equal("The Account's source gave SavedTeams as null with no Problem.", exception.Message);
	}

	[Fact]
	public void Refuses_a_source_that_gives_the_stages_as_null_with_no_problem()
	{
		var account = new Account(new AccountId(7), 54, 31_250, 1_234_567.891, Capacity, [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], null, NoDoomTower, NoCursedCity, []);

		var exception = Assert.Throws<InvalidOperationException>(() => new TakeSnapshot(new Source(account), new Salts(new Salt(new byte[Salt.Length])), new Clock(Now)).Run());

		Assert.Equal("The Account's source gave Stages as null with no Problem.", exception.Message);
	}

	[Fact]
	public void Refuses_a_source_that_gives_the_doom_tower_as_null_with_no_problem()
	{
		var account = new Account(new AccountId(7), 54, 31_250, 1_234_567.891, Capacity, [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [], null, NoCursedCity, []);

		var exception = Assert.Throws<InvalidOperationException>(() => new TakeSnapshot(new Source(account), new Salts(new Salt(new byte[Salt.Length])), new Clock(Now)).Run());

		Assert.Equal("The Account's source gave DoomTower as null with no Problem.", exception.Message);
	}

	[Fact]
	public void Refuses_a_source_that_gives_cursed_city_as_null_with_no_problem()
	{
		var account = new Account(new AccountId(7), 54, 31_250, 1_234_567.891, Capacity, [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [], NoDoomTower, null, []);

		var exception = Assert.Throws<InvalidOperationException>(() => new TakeSnapshot(new Source(account), new Salts(new Salt(new byte[Salt.Length])), new Clock(Now)).Run());

		Assert.Equal("The Account's source gave CursedCity as null with no Problem.", exception.Message);
	}

	[Fact]
	public void Loads_the_salt_before_reading_the_game()
	{
		var source = new Source(new Account(new AccountId(7), 54, 31_250, 1_234_567.891, Capacity, [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [], NoDoomTower, NoCursedCity, []));
		var salts = new BrokenSalts();

		Assert.Throws<InvalidDataException>(() => new TakeSnapshot(source, salts, new Clock(Now)).Run());
		Assert.False(source.WasRead);
	}

	private static DoomTowerFloorResult Floor(int id) => new(id, $"DoomTower{id / 10_000 % 10}", id / 1000 % 10 == 1 ? "Normal" : "Hard", id % 1000, 1, 1);

	private static CursedCityStage CursedCityStage(int id, IReadOnlyList<CursedCityConditionResult> conditions) =>
		new(id, $"CursedCityDistrict{id / 10_000 % 10}", id / 1000 % 10 == 1 ? "Normal" : "Hard", id % 1000, conditions.Count > 0 ? conditions[0].Condition : 1, null, conditions);

	private static StageResult Stage(int id) => new(id, "Story", "Region1", "Normal", id % 1000, 3, Now, 30, null, 2, 2);

	private static Champion Champion(int id) =>
		new(id, 5240, "Synthetic Knight", "Legendary", "Void", "DarkElves", "Stars6", 60, null, null, 0, [], [], false, "None", ChampionLocation.Roster, [], [], StatsFormula.For(new Dictionary<Stat, double>(), ChampionBonuses.None));

	private static Artifact Artifact(int id) =>
		new(id, "Boots", "AttackSpeed", "Synthetic Speed", "Six", "Legendary", 16, null, null, new("Speed", 45, true, 0, 0), null, []);

	private static Relic Relic(int id) => new(id, 1, "Synthetic Grail", "Rare", "Rank1", 0, 1, [], [], [], []);

	private static RelicStone Stone(int id) => new(id, 11, "Synthetic Spark", "Rare", "Circle", []);

	private sealed class Source(Account account) : ISnapshotSource
	{
		public bool WasRead { get; private set; }

		public Account Read()
		{
			WasRead = true;
			return account;
		}
	}

	private sealed class Salts(Salt salt) : ISaltStore
	{
		public Salt LoadOrCreate() => salt;
	}

	private sealed class BrokenSalts : ISaltStore
	{
		public Salt LoadOrCreate() => throw new InvalidDataException("broken salt");
	}

	private sealed class Clock(DateTimeOffset now) : TimeProvider
	{
		public override DateTimeOffset GetUtcNow() => now;
	}
}
