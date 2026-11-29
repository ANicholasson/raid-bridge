namespace RaidBridge.Game.Testing.Stages;

/// <summary>
/// The Stage results a synthetic Game client holds, in the game's own terms
/// (https://github.com/ANicholasson/raid-bridge/issues/65): <see cref="Results"/> are UserStageData's
/// BattleResultsByStageId, laid out in the order given here; <see cref="Areas"/> are the static data's AreasById, each
/// area's regions listing their Stage ids by difficulty; and <see cref="StageIds"/> are the ids StagesById holds. Areas,
/// regions, difficulties and battle results hold the game's numbers, such as 2 for Dungeon, 206 for DragonsLair, 9 for
/// None and 1 for Victory.
/// </summary>
public sealed record SyntheticStageData(IReadOnlyList<SyntheticStageResult> Results, IReadOnlyList<SyntheticArea> Areas, IReadOnlyList<int> StageIds)
{
	public const int Story = 1;
	public const int Dungeon = 2;
	public const int Arena = 3;
	public const int AllianceBoss = 4;
	public const int Fractions = 5;
	public const int DoomTower = 7;

	public const int Normal = 1;
	public const int Hard = 2;
	public const int Insane = 4;
	public const int None = 9;

	public const int Victory = 1;
	public const int Defeat = 2;

	/// <summary>When the synthetic Account first won its Stages, as the server sends such a time: with no kind.</summary>
	public static readonly DateTime FirstWon = new(2026, 10, 2, 18, 4, 51, DateTimeKind.Unspecified);

	/// <summary>
	/// The static data's areas: the campaign's Region1 at Normal and Insane, Dragon's Lair at None and Hard, the Banner
	/// Lords' crypt at None and Hard, one region each of the Arena and the Clan Boss, and two Doom Tower regions at Normal
	/// and Hard, each with a floor and a boss floor, and secret room 1 on the first tower's Hard and both towers' Normal.
	/// </summary>
	public static IReadOnlyList<SyntheticArea> StaticAreas { get; } =
	[
		new(Story, [new(101, new Dictionary<int, IReadOnlyList<int>> { [Normal] = [1011001, 1011002, 1011003], [Insane] = [1014001] })]),
		new(Dungeon, [new(206, new Dictionary<int, IReadOnlyList<int>> { [None] = [2069001, 2069002, 2069003], [Hard] = [2062001] })]),
		new(Arena, [new(301, new Dictionary<int, IReadOnlyList<int>> { [None] = [3019001] })]),
		new(AllianceBoss, [new(401, new Dictionary<int, IReadOnlyList<int>> { [None] = [4019001] })]),
		new(Fractions, [new(501, new Dictionary<int, IReadOnlyList<int>> { [None] = [5019001, 5019002], [Hard] = [5012001] })]),
		new(DoomTower,
		[
			new(701, new Dictionary<int, IReadOnlyList<int>> { [Normal] = [7011001, 7011002, 7011010, 7011801], [Hard] = [7012001, 7012010, 7012801] }),
			new(703, new Dictionary<int, IReadOnlyList<int>> { [Normal] = [7031001, 7031002, 7031010, 7031801], [Hard] = [7032001, 7032002] }),
		]),
	];

	/// <summary>Every Stage the static areas list, as StagesById holds them.</summary>
	public static IReadOnlyList<int> StaticStageIds { get; } = [.. StaticAreas.SelectMany(area => area.Regions).SelectMany(region => region.StageIdsByDifficulty.Values).SelectMany(ids => ids)];

	/// <summary>
	/// An Account with results out of id order: Dragon's Lair 3 won, the campaign's first Normal Stage won at 3 stars
	/// and its first Insane at 1, the Banner Lords' second crypt Stage tried and lost, and an Arena, a Clan Boss and a Doom
	/// Tower result beside them, which aren't written.
	/// </summary>
	public static SyntheticStageData Default { get; } = new(
		Results:
		[
			new(2069003, Passed: true, Stars: 0, FirstWon.AddDays(28), BestTimeInSeconds: 187, BestTurns: 96, [(Victory, 204), (Defeat, 7)]),
			new(1011001, Passed: true, Stars: 3, FirstWon, BestTimeInSeconds: 41, BestTurns: null, [(Victory, 12), (Defeat, 1)]),
			new(3019001, Passed: true, Stars: 0, FirstWon, BestTimeInSeconds: 1, BestTurns: null, [(Victory, 5), (Defeat, 3)]),
			new(5019002, Passed: false, Stars: 0, PassedAt: null, BestTimeInSeconds: null, BestTurns: null, [(Defeat, 2)]),
			new(4019001, Passed: false, Stars: 0, PassedAt: null, BestTimeInSeconds: null, BestTurns: null, [(Defeat, 9)]),
			new(1014001, Passed: true, Stars: 1, new DateTime(2026, 11, 28, 16, 30, 50, 250, DateTimeKind.Utc), BestTimeInSeconds: 95, BestTurns: 40, [(Victory, 1)]),
			new(7011001, Passed: true, Stars: 0, FirstWon, BestTimeInSeconds: 60, BestTurns: 30, [(Victory, 1)]),
		],
		Areas: StaticAreas,
		StageIds: StaticStageIds);

	/// <summary>An Account with no result at all.</summary>
	public static SyntheticStageData NoResults { get; } = new([], StaticAreas, StaticStageIds);

	/// <summary>The default results, with the one for <paramref name="id"/> replaced.</summary>
	public SyntheticStageData With(int id, Func<SyntheticStageResult, SyntheticStageResult> change) =>
		this with { Results = [.. Results.Select(result => result.Id == id ? change(result) : result)] };
}

/// <summary>
/// One Stage's result, as SharedModel.Meta.Stages.StageStats holds it. <see cref="PassedAt"/>'s kind is the kind the
/// DateTime holds. Null <see cref="BattleResults"/> hold no dictionary.
/// </summary>
public sealed record SyntheticStageResult(
	int Id,
	bool Passed,
	int Stars,
	DateTime? PassedAt,
	int? BestTimeInSeconds,
	int? BestTurns,
	IReadOnlyList<(int Type, int Count)>? BattleResults);

/// <summary>An Area of the static data: its AreaTypeId, its regions, and the Id it holds, which is its key unless given.</summary>
public sealed record SyntheticArea(int Id, IReadOnlyList<SyntheticRegion> Regions, int? HeldId = null);

/// <summary>A Region of the static data: its RegionTypeId, and its StageIdsByDifficulty, each difficulty by the game's number.</summary>
public sealed record SyntheticRegion(int Id, IReadOnlyDictionary<int, IReadOnlyList<int>> StageIdsByDifficulty);
