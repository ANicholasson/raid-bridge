using System.Text;
using System.Text.RegularExpressions;
using RaidBridge.Domain.Accounts;
using RaidBridge.Domain.Arena;
using RaidBridge.Domain.Artifacts;
using RaidBridge.Domain.Champions;
using RaidBridge.Domain.CursedCity;
using RaidBridge.Domain.DoomTower;
using RaidBridge.Domain.Missions;
using RaidBridge.Domain.Relics;
using RaidBridge.Domain.Snapshots;
using RaidBridge.Domain.Stats;
using RaidBridge.Export.Snapshots;

namespace RaidBridge.Export.Tests.Snapshots;

/// <summary>
/// docs/snapshot.md's example is what the writer writes for the synthetic Account, Champions, Artifacts, Resources,
/// Shards, Items, Great Hall, Faction Guardians and Classic and Tag Arena it describes (spec #20, #33, #34, #35, #36,
/// #37).
/// </summary>
public partial class SnapshotFormatTests
{
	private static readonly ClassicArena NoClassicArena = new(null, 0, 0, 0, 0, new([]), null);
	private static readonly TagArena NoTagArena = new(null, 0, 0, 0, 0, []);
	private static readonly LiveArena NewLiveArena = new("BronzeI", 900, 0, 0);
	private static readonly MissionGroups NoMissions = new([], []);
	private static readonly DoomTowerProgress NoDoomTower = new(null, [], []);
	private static readonly CursedCityProgress NoCursedCity = new(new(1, null), []);

	/// <summary>A helmet that was ascended, a weapon with a Glyph, and a ring locked to a Faction. 0.06 is the nearest Fixed to it, 257698038 / 2^32.</summary>
	private static readonly Artifact[] KnightWears =
	[
		new(102, "Helmet", "Hp", "Synthetic Life", "Five", "Epic", 12, 2, null, new("Health", 2120, true, 0, 0), new("Defence", 171798692 / 4294967296.0, false, 0, 0), []),
		new(101, "Weapon", "AttackSpeed", "Synthetic Speed", "Six", "Legendary", 16, null, null, new("Attack", 265, true, 0, 0), null, [new("Speed", 12, true, 3, 2), new("CriticalChance", 257698038 / 4294967296.0, false, 0, 1)]),
		new(103, "Ring", "Hp", "Synthetic Life", "Six", "Legendary", 8, null, "DarkElves", new("Health", 1640, true, 0, 0), null, [new("Attack", 22, true, 0, 0)]),
	];

	/// <summary>The bonuses of what the knight wears, each with its Glyph added on, as the reader gives them.</summary>
	private static readonly StatBonus[] KnightBonuses =
	[
		new(Stat.Health, 2120, true), new(Stat.Defence, 171798692 / 4294967296.0, false),
		new(Stat.Attack, 265, true), new(Stat.Speed, 12 + 3, true), new(Stat.CriticalChance, 257698038 / 4294967296.0, false),
		new(Stat.Health, 1640, true), new(Stat.Attack, 22, true),
	];

	/// <summary>The knight's helmet and ring make a complete two-piece Life set, made up to give 15% Health, the nearest Fixed being 644245094 / 2^32.</summary>
	private static readonly StatBonus KnightSetBonus = new(Stat.Health, 644245094 / 4294967296.0, false);

	/// <summary>
	/// The knight's two masteries: one made up to add 75 Attack, and one like Lore of Steel, made up to add 15% of its
	/// set bonuses: 15% of the Life set's 15% Health, 2.25%, which raises 12,375 Health to 12,653.4…, rounded to 12,653.
	/// </summary>
	private static readonly MasteryBonuses KnightMasteries = new([new(Stat.Attack, 75, true)], [644245094 / 4294967296.0]);

	/// <summary>The knight's Awakening to Stars2 with its blessing, made up to give 7,500 Health and 750 Attack.</summary>
	private static readonly StatBonus[] KnightAwakening = [new(Stat.Health, 7500, true), new(Stat.Attack, 750, true)];

	/// <summary>The knight's Empowerment to level 1, made up to give 10 Resistance and 10 Accuracy.</summary>
	private static readonly StatBonus[] KnightEmpowerment = [new(Stat.Resistance, 10, true), new(Stat.Accuracy, 10, true)];

	/// <summary>
	/// SilverIII's bonus, which every Champion gets while the Account has a Classic Arena defence team: 10% of Health,
	/// Attack and Defence, the nearest Fixed being 429496730 / 2^32, as the reader gives it, never a plain 0.1
	/// (https://github.com/ANicholasson/raid-bridge/pull/24).
	/// </summary>
	private static readonly StatBonus[] SilverIII =
	[
		new(Stat.Health, 429496730 / 4294967296.0, false), new(Stat.Attack, 429496730 / 4294967296.0, false), new(Stat.Defence, 429496730 / 4294967296.0, false),
	];

	/// <summary>Level 10 of the Void Great Hall's CriticalDamage, made up to give 25%. The knight is Void.</summary>
	private static readonly StatBonus[] KnightGreatHall = [new(Stat.CriticalDamage, 0.25, false)];

	/// <summary>
	/// The archers fill both places of the Banner Lords' first Rare guardian slot, made up to give 10% Health, the nearest
	/// Fixed being 429496730 / 2^32. The knight guards alone, so its slot isn't full and gives nothing.
	/// </summary>
	private static readonly StatBonus[] ArcherGuardians = [new(Stat.Health, 429496730 / 4294967296.0, false)];

	/// <summary>Boots with no Substats, and a cloak locked to a Faction with a Glyph on its Substat.</summary>
	private static readonly Artifact[] WornByNobody =
	[
		new(104, "Boots", "AttackSpeed", "Synthetic Speed", "Six", "Legendary", 16, null, null, new("Speed", 45, true, 0, 0), null, []),
		new(105, "Cloak", "Hp", "Synthetic Life", "Five", "Epic", 4, null, "HighElves", new("Attack", 120, true, 0, 0), null, [new("Speed", 5, true, 2, 1)]),
	];

	/// <summary>A synthetic stone, in a socket or not.</summary>
	private static readonly RelicStone Spark = new(301, 11, "Synthetic Spark", "Rare", "Circle", [new(4000010, "Turn Meter effects are stronger.")]);

	/// <summary>
	/// A grail at level 15, every stat open, CriticalDamage as a fraction; its own skill and the one it adds for a Dark
	/// Elf; a stone in one socket and the other empty. 0.36 is the nearest Fixed to it, 1546188227 / 2^32.
	/// </summary>
	private static readonly Relic KnightRelic = new(
		201,
		1,
		"Synthetic Grail",
		"Epic",
		"Rank5",
		15,
		5,
		[new("Attack", 308, true), new("Health", 5400, true), new("CriticalDamage", 1546188227 / 4294967296.0, false)],
		[new(3000000, "Wearer deals more damage.")],
		[new("DarkElves", 3200000, "Dark Elves strike first.")],
		[new("Circle", Spark), new("Diamond", null)]);

	/// <summary>The grail's bonuses, as the reader gives them to the knight's stats.</summary>
	private static readonly StatBonus[] KnightRelicBonuses = [new(Stat.Attack, 308, true), new(Stat.Health, 5400, true), new(Stat.CriticalDamage, 1546188227 / 4294967296.0, false)];

	/// <summary>A harp at level 0: only its first stat is open, and its one socket is empty.</summary>
	private static readonly Relic UnwornRelic = new(203, 2, "Synthetic Harp", "Legendary", "Rank3", 0, 1, [new("Health", 900, true)], [new(3000001, "Wearer gains Turn Meter.")], [], [new("Pentagon", null)]);

	[Fact]
	public void The_documented_example_is_what_the_writer_writes()
	{
		var salt = new Salt([.. Enumerable.Range(0, Salt.Length).Select(value => (byte)value)]);
		var snapshot = new Snapshot(
			new DateTimeOffset(2026, 10, 31, 21, 40, 0, TimeSpan.Zero),
			AccountIdHash.Of(new AccountId(123456789), salt),
			54,
			31_250,
			1_234_567.891,
			new(1500, 1, 1),
			[
				new(3, 5240, "Synthetic Knight", "Legendary", "Void", "DarkElves", "Stars6", 60, "Stars2", "Necromancy", 1, [new(52401, "Synthetic Strike", 4, 5), new(52402, "Synthetic Guard", 3, 3)], [new(500111, "Synthetic Might"), new(500112, "Synthetic Lore")], true, "Favorite", ChampionLocation.Roster, KnightWears, [KnightRelic], StatsFormula.For(Base(12375, 660, 742, 101, 40, 10, 0.14999999990686774, 0.5), new ChampionBonuses(KnightBonuses, [KnightSetBonus], KnightMasteries, KnightGreatHall, [], KnightAwakening, KnightEmpowerment, KnightRelicBonuses, SilverIII))),
				new(7, 6010, "Synthetic Archer", "Rare", "Force", "BannerLords", "Stars3", 30, null, null, 0, [new(60101, "Synthetic Volley", 1, 2)], [], false, "None", ChampionLocation.Vault, [], [], StatsFormula.For(Base(3780, 396, 216, 98, 30, 0, 0.14999999990686774, 0.5700000000651926), ChampionBonuses.None with { FactionGuardians = ArcherGuardians, ArenaLeague = SilverIII })),
				new(12, 6010, "Synthetic Archer", "Rare", "Force", "BannerLords", "Stars5", 50, "Stars1", null, 0, [new(60101, "Synthetic Volley", 2, 2)], [], false, "None", ChampionLocation.DeepVault, [], [], StatsFormula.For(Base(6300, 660, 360, 98, 30, 0, 0.14999999990686774, 0.5700000000651926), ChampionBonuses.None with { FactionGuardians = ArcherGuardians, ArenaLeague = SilverIII })),
			],
			WornByNobody,
			[UnwornRelic],
			[Spark with { Id = 303 }],
			[new("Energy", 130), new("Silver", 1_250_000), new("Gem", 42)],
			[new("Mystery", 14), new("Ancient", 2)],
			[new("HeroXpBooster100P_1Day", 3), new("SkillUpgradeItemEpic", 1)],
			[new("Magic", [new("Health", 3), new("Attack", 2)]), new("Void", [new("CriticalDamage", 10)])],
			[new("IceGolemCave", [new("Speed", 2), new("Accuracy", 1)]), new("AllianceBoss", [new("Attack", 4)])],
			[new("BannerLords", [new("Rare", [new([7, 12])])]), new("DarkElves", [new("Legendary", [new([3])])])],
			new("SilverIII", 1450, 12, 8, 3, new([12, 3, 7]), new([7, 3, 12])),
			new("BronzeIV", 820, 6, 2, 4, [new([3]), new([7, 12]), new([])]),
			new("SilverII", 1520, 14, 9),
			new(
				["Group1"],
				[new("Group2", "ArbiterSection", [
					new(9101, "Heroes", "Completed", "Upgrade 2 Champions to Level 30", null, 2),
					new(9102, "Dungeons", "InProgress", "Clear Stage 10 of a Synthetic Keep 10 times", 4, 10),
					new(9103, "Clan", "New", "Deal 2,000,000 damage to the Synthetic Boss", 0, 2_000_000),
				])]),
			[new("GeneralPve", false, [7]), new("Hydra", true, [12, 3])],
			[
				new(1123007, "Story", "Region12", "Brutal", 7, 3, new DateTimeOffset(2026, 10, 2, 18, 4, 51, TimeSpan.Zero), 41, null, 12, 13),
				new(2069020, "Dungeon", "DragonsLair", "None", 20, 0, new DateTimeOffset(2026, 10, 30, 20, 15, 26, TimeSpan.Zero), 187, 96, 204, 211),
				new(5019007, "Fractions", "Fraction_BannerLords", "None", 7, 0, null, null, null, 0, 2),
			],
			new(
				"DoomTower3",
				[new(7031002, "DoomTower3", "Normal", 2), new(7032001, "DoomTower3", "Hard", 1)],
				[
					new(7011010, "DoomTower1", "Normal", 10, 1, 2),
					new(7011801, "DoomTower1", "Normal", 801, 1, 1),
					new(7031001, "DoomTower3", "Normal", 1, 2, 2),
					new(7031002, "DoomTower3", "Normal", 2, 0, 3),
					new(7032001, "DoomTower3", "Hard", 1, 1, 1),
				]),
			new(
				new(12, new DateTimeOffset(2026, 10, 27, 14, 15, 0, TimeSpan.Zero)),
				[
					new(10011001, "CursedCityDistrict1", "Normal", 1, 3, new(new DateTimeOffset(2026, 10, 28, 19, 2, 11, TimeSpan.Zero), 95, 31, 2, 2), [new(1, 1, 1), new(3, 2, 2)]),
					new(10011002, "CursedCityDistrict1", "Normal", 2, 5, new(null, null, null, 0, 1), [new(5, 0, 1)]),
					new(10012007, "CursedCityDistrict1", "Hard", 7, 2, null, [new(4, 1, 3)]),
					new(10051001, "CursedCityMainBoss", "Normal", 1, 4, new(new DateTimeOffset(2026, 11, 3, 20, 41, 6, TimeSpan.Zero), 412, 58, 1, 1), [new(4, 1, 1)]),
				]),
			[]);

		var written = Encoding.UTF8.GetString(SnapshotJson.Write(snapshot, new Generator("raid-bridge", "0.1.0")));

		Assert.Equal(DocumentedExample(), written);
	}

	[Fact]
	public void Writes_the_capture_time_in_utc()
	{
		var snapshot = new Snapshot(new DateTimeOffset(2026, 11, 1, 1, 40, 0, TimeSpan.FromHours(2)), AccountIdHash.Of(new AccountId(1), new Salt(new byte[Salt.Length])), 1, 0, 0, new(1, 0, 0), [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [], NoDoomTower, NoCursedCity, []);

		var written = Encoding.UTF8.GetString(SnapshotJson.Write(snapshot, new Generator("raid-bridge", "0.1.0")));

		Assert.Contains("\"capturedAt\": \"2026-10-31T23:40:00Z\"", written, StringComparison.Ordinal);
	}

	/// <summary>Each object is written even when the Account holds nothing in it, so "none" reads apart from "not yet read".</summary>
	[Fact]
	public void Writes_empty_resources_shards_items_great_hall_area_bonuses_and_faction_guardians_as_empty_objects()
	{
		var snapshot = new Snapshot(DateTimeOffset.UnixEpoch, AccountIdHash.Of(new AccountId(1), new Salt(new byte[Salt.Length])), 1, 0, 0, new(1, 0, 0), [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [], NoDoomTower, NoCursedCity, []);

		var written = Encoding.UTF8.GetString(SnapshotJson.Write(snapshot, new Generator("raid-bridge", "0.1.0")));

		Assert.Contains("\"resources\": {},\n  \"shards\": {},\n  \"items\": {},\n  \"greatHall\": {},\n  \"areaBonuses\": {},\n  \"factionGuardians\": {},\n  \"classicArena\": {", written, StringComparison.Ordinal);
	}

	/// <summary>
	/// An Arena with no league and no defence team is written with a null league and empty teams, and no Last attack
	/// team as null, never left out, and so are no Saved teams, Missions with no group open or finished, no Stages, a
	/// Doom Tower with no tower open and no floor, and a Cursed City rotation with no start and no stage.
	/// </summary>
	[Fact]
	public void Writes_an_arena_and_missions_with_nothing_set_up()
	{
		var snapshot = new Snapshot(DateTimeOffset.UnixEpoch, AccountIdHash.Of(new AccountId(1), new Salt(new byte[Salt.Length])), 1, 0, 0, new(1, 0, 0), [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [], NoDoomTower, NoCursedCity, []);

		var written = Encoding.UTF8.GetString(SnapshotJson.Write(snapshot, new Generator("raid-bridge", "0.1.0")));

		Assert.EndsWith(
			"""
			  "classicArena": {
			    "league": null,
			    "points": 0,
			    "battles": 0,
			    "wins": 0,
			    "losses": 0,
			    "defenceTeam": [],
			    "lastAttackTeam": null
			  },
			  "tagArena": {
			    "league": null,
			    "points": 0,
			    "battles": 0,
			    "wins": 0,
			    "losses": 0,
			    "defenceTeams": []
			  },
			  "liveArena": {
			    "league": "BronzeI",
			    "points": 900,
			    "wins": 0,
			    "losses": 0
			  },
			  "savedTeams": [],
			  "missions": {
			    "completedGroups": [],
			    "openGroups": []
			  },
			  "stages": [],
			  "doomTower": {
			    "openTower": null,
			    "lastPlayed": [],
			    "floors": []
			  },
			  "cursedCity": {
			    "rotation": {
			      "revision": 1,
			      "startedAt": null
			    },
			    "stages": []
			  }
			}

			""".ReplaceLineEndings("\n"),
			written,
			StringComparison.Ordinal);
	}

	/// <summary>An Account with no Live Arena data is written with a null liveArena, never left out.</summary>
	[Fact]
	public void Writes_no_live_arena_as_null()
	{
		var snapshot = new Snapshot(DateTimeOffset.UnixEpoch, AccountIdHash.Of(new AccountId(1), new Salt(new byte[Salt.Length])), 1, 0, 0, new(1, 0, 0), [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, null, NoMissions, [], [], NoDoomTower, NoCursedCity, []);

		var written = Encoding.UTF8.GetString(SnapshotJson.Write(snapshot, new Generator("raid-bridge", "0.1.0")));

		Assert.Contains("\"defenceTeams\": []\n  },\n  \"liveArena\": null,\n  \"savedTeams\": [],\n  \"missions\": {", written, StringComparison.Ordinal);
	}

	/// <summary>
	/// A section raid-bridge couldn't read is written as null, never left out, and each Problem names its section by its
	/// key, in the order of the keys (https://github.com/ANicholasson/raid-bridge/issues/47).
	/// </summary>
	[Fact]
	public void Writes_the_sections_it_could_not_read_as_null_and_names_them_in_problems()
	{
		Problem[] problems = [new(OptionalSection.AreaBonuses, "The areas moved."), new(OptionalSection.LiveArena, "The leagues moved."), new(OptionalSection.SavedTeams, "The teams moved."), new(OptionalSection.Missions, "Mission 9102 has no text."), new(OptionalSection.Stages, "Stage 1011003 has 4 stars."), new(OptionalSection.DoomTower, "Stage 7031002 is on Normal, not Hard."), new(OptionalSection.CursedCity, "Revision 11, but the rotation is 12.")];
		var snapshot = new Snapshot(DateTimeOffset.UnixEpoch, AccountIdHash.Of(new AccountId(1), new Salt(new byte[Salt.Length])), 1, 0, 0, new(1, 0, 0), [], [], [], [], [], [], [], [], null, [], NoClassicArena, NoTagArena, null, null, null, null, null, null, problems);

		var written = Encoding.UTF8.GetString(SnapshotJson.Write(snapshot, new Generator("raid-bridge", "0.1.0")));

		Assert.Contains(
			"""
			  "capturedAt": "1970-01-01T00:00:00Z",
			  "problems": [
			    {
			      "section": "areaBonuses",
			      "message": "The areas moved."
			    },
			    {
			      "section": "liveArena",
			      "message": "The leagues moved."
			    },
			    {
			      "section": "savedTeams",
			      "message": "The teams moved."
			    },
			    {
			      "section": "missions",
			      "message": "Mission 9102 has no text."
			    },
			    {
			      "section": "stages",
			      "message": "Stage 1011003 has 4 stars."
			    },
			    {
			      "section": "doomTower",
			      "message": "Stage 7031002 is on Normal, not Hard."
			    },
			    {
			      "section": "cursedCity",
			      "message": "Revision 11, but the rotation is 12."
			    }
			  ],
			  "account": {
			""".ReplaceLineEndings("\n"),
			written,
			StringComparison.Ordinal);
		Assert.Contains("\"greatHall\": {},\n  \"areaBonuses\": null,\n  \"factionGuardians\": {}", written, StringComparison.Ordinal);
		Assert.EndsWith("\"liveArena\": null,\n  \"savedTeams\": null,\n  \"missions\": null,\n  \"stages\": null,\n  \"doomTower\": null,\n  \"cursedCity\": null\n}\n", written, StringComparison.Ordinal);
	}

	/// <summary>A Stage's first win is written in UTC to the second, as <c>capturedAt</c> is, whatever offset and fraction it holds.</summary>
	[Fact]
	public void Writes_when_a_stage_was_first_won_in_utc_to_the_second()
	{
		var snapshot = new Snapshot(DateTimeOffset.UnixEpoch, AccountIdHash.Of(new AccountId(1), new Salt(new byte[Salt.Length])), 1, 0, 0, new(1, 0, 0), [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [new(1011001, "Story", "Region1", "Normal", 1, 3, new DateTimeOffset(2026, 7, 18, 1, 19, 20, 999, TimeSpan.FromHours(2)), 12, 6, 1, 1)], NoDoomTower, NoCursedCity, []);

		var written = Encoding.UTF8.GetString(SnapshotJson.Write(snapshot, new Generator("raid-bridge", "0.1.0")));

		Assert.Contains("\"passedAt\": \"2026-07-17T23:19:20Z\"", written, StringComparison.Ordinal);
	}

	/// <summary>A Cursed City stage's first win this rotation, and the rotation's start, are written in UTC to the second, as <c>capturedAt</c> is.</summary>
	[Fact]
	public void Writes_cursed_city_times_in_utc_to_the_second()
	{
		var cursedCity = new CursedCityProgress(
			new(12, new DateTimeOffset(2026, 10, 27, 16, 15, 0, 500, TimeSpan.FromHours(2))),
			[new(10011001, "CursedCityDistrict1", "Normal", 1, 3, new(new DateTimeOffset(2026, 10, 28, 1, 2, 11, 999, TimeSpan.FromHours(2)), 95, 31, 1, 1), [new(3, 1, 1)])]);
		var snapshot = new Snapshot(DateTimeOffset.UnixEpoch, AccountIdHash.Of(new AccountId(1), new Salt(new byte[Salt.Length])), 1, 0, 0, new(1, 0, 0), [], [], [], [], [], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [], NoDoomTower, cursedCity, []);

		var written = Encoding.UTF8.GetString(SnapshotJson.Write(snapshot, new Generator("raid-bridge", "0.1.0")));

		Assert.Contains("\"startedAt\": \"2026-10-27T14:15:00Z\"", written, StringComparison.Ordinal);
		Assert.Contains("\"passedAt\": \"2026-10-27T23:02:11Z\"", written, StringComparison.Ordinal);
	}

	/// <summary>An amount the game holds as a fraction is written as held, never rounded.</summary>
	[Fact]
	public void Writes_a_resource_amount_exactly_as_the_game_holds_it()
	{
		var snapshot = new Snapshot(DateTimeOffset.UnixEpoch, AccountIdHash.Of(new AccountId(1), new Salt(new byte[Salt.Length])), 1, 0, 0, new(1, 0, 0), [], [], [], [], [new("Energy", 0.1 + 0.2)], [], [], [], [], [], NoClassicArena, NoTagArena, NewLiveArena, NoMissions, [], [], NoDoomTower, NoCursedCity, []);

		var written = Encoding.UTF8.GetString(SnapshotJson.Write(snapshot, new Generator("raid-bridge", "0.1.0")));

		Assert.Contains("\"Energy\": 0.30000000000000004", written, StringComparison.Ordinal);
	}

	/// <summary>Base stats in the game's order of stats, as the Game client's own arithmetic gives them for the made-up scaling of the example.</summary>
	private static Dictionary<Stat, double> Base(double health, double attack, double defence, double speed, double resistance, double accuracy, double criticalChance, double criticalDamage) =>
		new()
		{
			[Stat.Health] = health,
			[Stat.Attack] = attack,
			[Stat.Defence] = defence,
			[Stat.Speed] = speed,
			[Stat.Resistance] = resistance,
			[Stat.Accuracy] = accuracy,
			[Stat.CriticalChance] = criticalChance,
			[Stat.CriticalDamage] = criticalDamage,
		};

	private static string DocumentedExample()
	{
		var document = File.ReadAllText(Path.Combine(RepositoryRoot(), "docs", "snapshot.md")).ReplaceLineEndings("\n");
		return JsonBlock().Match(document) is { Success: true } match
			? match.Groups["json"].Value
			: throw new InvalidOperationException("docs/snapshot.md has no ```json example.");
	}

	private static string RepositoryRoot()
	{
		for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
		{
			if (File.Exists(Path.Combine(directory.FullName, "RaidBridge.slnx")))
			{
				return directory.FullName;
			}
		}

		throw new InvalidOperationException($"No RaidBridge.slnx above {AppContext.BaseDirectory}.");
	}

	[GeneratedRegex(@"```json\n(?<json>.*?\n)```", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
	private static partial Regex JsonBlock();
}
