using RaidBridge.Domain.Stages;
using RaidBridge.Game.Il2Cpp;

namespace RaidBridge.Game.Stages;

/// <summary>
/// Reads the Account's results on the Stages of the campaign, the dungeons and Faction Wars
/// (https://github.com/ANicholasson/raid-bridge/issues/65), on the route the research in
/// <c>docs/research/2026-11-stage-results.md</c> found at metadata v39: <c>_userWrapper.Stages.StageData</c>'s
/// <c>BattleResultsByStageId</c>, every Stage the Account has fought, history included, by Stage id. The same dictionary
/// holds the Arena, the Clan Boss, the Doom Tower and other modes' results, which are left out by area.
/// Each Stage is placed by <see cref="StagePlaces"/>, the static data's region lists, and its id checked against the
/// place.
/// </summary>
internal static class StageReader
{
	private const string AreaTypeId = "SharedModel.Meta.Stages.AreaTypeId";

	/// <summary>The areas the Snapshot writes: the campaign, the dungeons, the event dungeon and Champion Journey among them, and Faction Wars.</summary>
	private static readonly string[] WrittenAreas = ["Story", "Dungeon", "Fractions"];

	/// <summary>The results in the written areas, in the dictionary's order; or none when it holds none.</summary>
	public static IReadOnlyList<StageResult> Read(ManagedObject userWrapper, ManagedObject staticData)
	{
		var areaNames = userWrapper.Runtime.Metadata.Enum(AreaTypeId).Members.Select(member => member.Name).ToHashSet(StringComparer.Ordinal);
		var unknown = WrittenAreas.Where(area => !areaNames.Contains(area)).ToList();
		if (unknown.Count > 0)
		{
			throw new GameDataException($"The game's {AreaTypeId} has no {string.Join(" or ", unknown)}, an area the Snapshot writes the Stages of.");
		}

		BattleCounts.RequireVictory(userWrapper.Runtime.Metadata);

		var results = userWrapper
			.Object("Stages", "Client.Model.Gameplay.Stages.StageWrapper")
			.Object("StageData", "Client.Model.Gameplay.Stages.Data.UpdatableUserStageData")
			.Dictionary("BattleResultsByStageId", $"System.Collections.Generic.Dictionary`2<System.Int32, {StageStats.Class}>")
			.ByInt32Key();
		if (results.Count == 0)
		{
			return [];
		}

		var places = StagePlaces.Read(staticData);
		var written = new List<StageResult>();
		foreach (var (id, entry) in results)
		{
			var where = $"BattleResultsByStageId[{id}]";
			var place = places.Of(id, $"{where} is a result for Stage {id}");
			if (!WrittenAreas.Contains(place.Area.Name, StringComparer.Ordinal))
			{
				continue;
			}

			written.Add(Named(where, () => Result(place, entry.Object(StageStats.Class))));
		}

		return written;
	}

	/// <summary>The result on one Stage of a written area, once its place agrees with its id and its counts with each other.</summary>
	private static StageResult Result(StagePlace place, ManagedObject stats)
	{
		var number = place.CheckedNumber();
		var result = StageStats.Of(stats);
		return new(
			place.Id,
			place.Area.Name,
			place.Region.Name,
			place.Difficulty.Name,
			number,
			result.Stars,
			result.PassedAt,
			result.BestTimeInSeconds,
			result.BestTurns,
			result.Victories,
			result.Battles);
	}

	/// <summary>An error reading one Stage's result names the result, as <c>BattleResultsByStageId[1011003]</c>.</summary>
	private static T Named<T>(string where, Func<T> read)
	{
		try
		{
			return read();
		}
		catch (GameDataException exception)
		{
			throw new GameDataException($"{where}: {exception.Message}", exception);
		}
	}
}
