using RaidBridge.Game.Testing.Stages;
using static RaidBridge.Game.Testing.Stages.SyntheticStageData;

namespace RaidBridge.Game.Testing.CursedCity;

/// <summary>
/// The Cursed City a synthetic Game client holds, in the game's own terms
/// (https://github.com/ANicholasson/raid-bridge/issues/75): <see cref="ThisRotation"/> are the Cursed City stages' results
/// in UserStageData's BattleResultsByStageId, laid out after the Stages'; <see cref="Results"/> are UserCursedCityData's
/// BattleResultsByStageId, each stage's battle results per condition, laid out in the order given here, and
/// <see cref="AccountRevision"/> its Revision; <see cref="Revision"/>, <see cref="LastUpdateTime"/> and
/// <see cref="ActiveConditions"/> are the dynamic data's CursedCityData, the rotation. The stages are placed by
/// <see cref="StaticAreas"/>, and their own conditions are the static data's. Battle results hold the game's numbers,
/// such as 1 for Victory.
/// </summary>
public sealed record SyntheticCursedCityData(
	IReadOnlyList<SyntheticStageResult> ThisRotation,
	IReadOnlyList<SyntheticConditionResults> Results,
	long AccountRevision,
	long Revision,
	DateTime? LastUpdateTime,
	IReadOnlyList<(int StageId, int Condition)> ActiveConditions)
{
	public const long DefaultRevision = 12;

	/// <summary>When the synthetic rotation started, as the server sends such a time: with no kind.</summary>
	public static readonly DateTime RotationStart = new(2026, 10, 27, 14, 15, 0, DateTimeKind.Unspecified);

	/// <summary>
	/// An Account in the twelfth rotation, out of id order. This rotation: the first District's Normal stage 2 tried and
	/// lost, its stage 1 won, and the main boss on Normal won after a loss. From earlier rotations: stage 1 won and lost
	/// under condition 1, and the first District's Hard stage 7 won under condition 4. Every stage of the static areas has
	/// an active condition.
	/// </summary>
	public static SyntheticCursedCityData Default { get; } = new(
		ThisRotation:
		[
			new(10011002, Passed: false, Stars: 0, PassedAt: null, BestTimeInSeconds: null, BestTurns: null, [(Defeat, 2)]),
			new(10011001, Passed: true, Stars: 0, RotationStart.AddDays(1), BestTimeInSeconds: 95, BestTurns: 31, [(Victory, 1)]),
			new(10051001, Passed: true, Stars: 0, RotationStart.AddDays(3), BestTimeInSeconds: 412, BestTurns: 58, [(Victory, 1), (Defeat, 1)]),
		],
		Results:
		[
			new(10011002, [new(5, [(Defeat, 2)])]),
			new(10012007, [new(4, [(Victory, 1)])]),
			new(10011001, [new(3, [(Victory, 1)]), new(1, [(Victory, 2), (Defeat, 1)])]),
			new(10051001, [new(2, [(Victory, 1), (Defeat, 1)])]),
		],
		AccountRevision: DefaultRevision,
		Revision: DefaultRevision,
		LastUpdateTime: RotationStart,
		ActiveConditions:
		[
			(10011001, 3), (10011002, 5), (10011003, 1), (10012001, 4), (10012007, 2), (10051001, 2), (10052001, 1),
		]);

	/// <summary>No result in either record.</summary>
	public static SyntheticCursedCityData NoResults { get; } = Default with { ThisRotation = [], Results = [] };

	/// <summary>The default per-condition results, with the ones for <paramref name="id"/> replaced.</summary>
	public SyntheticCursedCityData WithResults(int id, Func<SyntheticConditionResults, SyntheticConditionResults> change) =>
		this with { Results = [.. Results.Select(result => result.Id == id ? change(result) : result)] };
}

/// <summary>One stage's battle results per condition, as UserCursedCityData holds them, a CursedCityBattleResultsInfo each.</summary>
public sealed record SyntheticConditionResults(int Id, IReadOnlyList<SyntheticConditionResult> Conditions);

/// <summary>One CursedCityBattleResultsInfo: its ConditionId and its battle results by outcome.</summary>
public sealed record SyntheticConditionResult(int ConditionId, IReadOnlyList<(int Type, int Count)> BattleResults);
