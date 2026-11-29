using static RaidBridge.Game.Testing.Stages.SyntheticStageData;

namespace RaidBridge.Game.Testing.DoomTower;

/// <summary>
/// The Doom Tower a synthetic Game client holds, in the game's own terms
/// (https://github.com/ANicholasson/raid-bridge/issues/70): <see cref="Results"/> are UserDoomTowerData's
/// BattleResultsByStageId, laid out in the order given here; <see cref="StageIndicator"/> its StageIndicator, each
/// difficulty's floor by Stage id; and <see cref="OpenedRegion"/> the dynamic data's DoomTowerData.OpenedRegion, or
/// null when it has no value. Without <see cref="HasDynamicData"/>, SharedModelManager.DynamicData is null. The floors
/// are placed by <see cref="StaticAreas"/>. Regions, difficulties and battle results hold the game's numbers, such as
/// 703 for DoomTower3, 2 for Hard and 1 for Victory.
/// </summary>
public sealed record SyntheticDoomTowerData(
	IReadOnlyList<SyntheticFloorResult> Results,
	IReadOnlyList<(int Difficulty, int StageId)> StageIndicator,
	int? OpenedRegion,
	bool HasDynamicData = true)
{
	public const int DoomTower1 = 701;
	public const int DoomTower3 = 703;

	/// <summary>
	/// An Account in the third tower, out of id order: on Normal its floor 1 won and lost, its secret room 1 won, and its
	/// boss floor 10 tried and lost, last played; on Hard its floor 1 won, last played; and from the first tower, floor 1
	/// on Normal won, boss floor 10 on Hard won after two losses, and secret room 1 on Hard won.
	/// </summary>
	public static SyntheticDoomTowerData Default { get; } = new(
		Results:
		[
			new(7031010, [(Defeat, 3)]),
			new(7011001, [(Victory, 2)]),
			new(7031001, [(Victory, 4), (Defeat, 1)]),
			new(7032001, [(Victory, 1)]),
			new(7031801, [(Victory, 1)]),
			new(7012010, [(Victory, 1), (Defeat, 2)]),
			new(7012801, [(Victory, 1)]),
		],
		StageIndicator: [(Normal, 7031010), (Hard, 7032001)],
		OpenedRegion: DoomTower3);

	/// <summary>The default results, with the one for <paramref name="id"/> replaced.</summary>
	public SyntheticDoomTowerData With(int id, Func<SyntheticFloorResult, SyntheticFloorResult> change) =>
		this with { Results = [.. Results.Select(result => result.Id == id ? change(result) : result)] };
}

/// <summary>One Doom Tower floor's battles by outcome, as UserDoomTowerData holds them. Null <see cref="BattleResults"/> hold no dictionary.</summary>
public sealed record SyntheticFloorResult(int Id, IReadOnlyList<(int Type, int Count)>? BattleResults);
