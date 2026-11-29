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
	private const string StageStats = "SharedModel.Meta.Stages.StageStats";
	private const string AreaTypeId = "SharedModel.Meta.Stages.AreaTypeId";
	private const string BattleResultType = "SharedModel.Battle.Core.Result.BattleResultType";
	private const string Victory = "Victory";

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

		// A Stage with no Victory count has 0 victories, but only while the game still names Victory: renamed, every Stage would read 0.
		if (!userWrapper.Runtime.Metadata.Enum(BattleResultType).Members.Any(member => member.Name == Victory))
		{
			throw new GameDataException($"The game's {BattleResultType} has no {Victory}, the battle result the Snapshot counts as victories.");
		}

		var results = userWrapper
			.Object("Stages", "Client.Model.Gameplay.Stages.StageWrapper")
			.Object("StageData", "Client.Model.Gameplay.Stages.Data.UpdatableUserStageData")
			.Dictionary("BattleResultsByStageId", $"System.Collections.Generic.Dictionary`2<System.Int32, {StageStats}>")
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

			written.Add(Named(where, () => Result(place, entry.Object(StageStats))));
		}

		return written;
	}

	/// <summary>The result on one Stage of a written area, once its place agrees with its id and its counts with each other.</summary>
	private static StageResult Result(StagePlace place, ManagedObject stats)
	{
		var number = place.Check();
		var passed = stats.Boolean("Passed");
		var passedAt = stats.NullableDateTime("PassedAt");
		if (passed.Value != passedAt.Value.HasValue)
		{
			throw new GameDataException($"{passed}, but {passedAt.Field} at 0x{passedAt.Address:X} {(passedAt.Value.HasValue ? "has a value" : "has none")}.");
		}

		if (passedAt.Value is { Kind: DateTimeKind.Local })
		{
			throw new GameDataException($"{passedAt.Field} at 0x{passedAt.Address:X} is a local time, where raid-bridge expects one in UTC.");
		}

		var stars = stats.Int32("Stars").Where(value => value is >= 0 and <= 3, "0 to 3 stars");
		if (stars > 0 && !passed.Value)
		{
			throw new GameDataException($"{passed}, but the Stage has {stars} stars, which only a Stage won has.");
		}

		var counts = stats
			.Dictionary("BattleResults", $"System.Collections.Generic.Dictionary`2<{BattleResultType}, System.Int32>")
			.ByEnumKey(BattleResultType)
			.ToDictionary(count => count.Key.Name, count => count.Value.Int32().Where(value => value >= 0, "a count of 0 or more"), StringComparer.Ordinal);
		var battles = counts.Values.Sum(count => (long)count);
		return new(
			place.Id,
			place.Area.Name,
			place.Region.Name,
			place.Difficulty.Name,
			number,
			stars,
			// The server's times read as Unspecified and those the client set this session as Utc, the same clock (seen live, 2026-11-28).
			passedAt.Value is { } at ? new DateTimeOffset(System.DateTime.SpecifyKind(at, DateTimeKind.Utc), TimeSpan.Zero) : null,
			stats.NullableInt32("BestTimeInSeconds").Where(value => value is null or >= 0, "no time, or a time of 0 seconds or more"),
			stats.NullableInt32("BestTurns").Where(value => value is null or >= 0, "no turns, or 0 turns or more"),
			counts.GetValueOrDefault(Victory),
			battles <= int.MaxValue
				? (int)battles
				: throw new GameDataException($"{StageStats}.BattleResults at 0x{stats.Address:X} counts {battles} battles, more than the game's int TotalBattles holds."));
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
