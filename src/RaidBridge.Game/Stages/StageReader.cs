using RaidBridge.Domain.Stages;
using RaidBridge.Game.Il2Cpp;
using RaidBridge.Game.Metadata;

namespace RaidBridge.Game.Stages;

/// <summary>
/// Reads the Account's results on the Stages of the campaign, the dungeons and Faction Wars
/// (https://github.com/ANicholasson/raid-bridge/issues/65), on the route the research in
/// <c>docs/research/2026-11-stage-results.md</c> found at metadata v39: <c>_userWrapper.Stages.StageData</c>'s
/// <c>BattleResultsByStageId</c>, every Stage the Account has fought, history included, by Stage id. The same dictionary
/// holds the Arena, the Clan Boss, the Doom Tower and other modes' results, which are left out by area.
/// <para>
/// A Stage is placed by the static data's regions, never by <c>Stage</c>'s <c>_area</c>, <c>_region</c>,
/// <c>_difficulty</c> and <c>_number</c>, which are lazy caches and mostly empty: <c>StaticStageData.AreasById</c> holds
/// each area's regions, and each region lists its Stage ids by difficulty in <c>StageIdsByDifficulty</c>. A Stage no
/// region lists, or two list, is refused, and so is one <c>StagesById</c> doesn't hold. The number is the id's last
/// three digits, as <c>Stage.GetNumber</c> (RVA 0x2C80C40) takes it in every area but the Clan Boss's. The id must then
/// be the one <c>StaticStageData.BuildStageId</c> (RVA 0x2CA8660) builds from that area, region, difficulty and number,
/// so a game update that changes how ids are built, or a region list that disagrees with its ids, is refused rather
/// than written.
/// </para>
/// </summary>
internal static class StageReader
{
	private const string StageStats = "SharedModel.Meta.Stages.StageStats";
	private const string Stage = "SharedModel.Meta.Stages.Stage";
	private const string Area = "SharedModel.Meta.Stages.Area";
	private const string Region = "SharedModel.Meta.Stages.Region";
	private const string AreaTypeId = "SharedModel.Meta.Stages.AreaTypeId";
	private const string RegionTypeId = "SharedModel.Meta.Stages.RegionTypeId";
	private const string DifficultyId = "SharedModel.Meta.Stages.DifficultyId";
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

		var stages = staticData.Object("StageData", "SharedModel.Meta.Stages.StaticStageData");
		var stagesById = stages.Dictionary("StagesById", $"System.Collections.Generic.Dictionary`2<System.Int32, {Stage}>").ByInt32Key();
		var places = Places(stages);
		var written = new List<StageResult>();
		foreach (var (id, entry) in results)
		{
			var where = $"BattleResultsByStageId[{id}]";
			if (!stagesById.TryGetValue(id, out var stage))
			{
				throw new GameDataException($"{where} is a result for Stage {id}, which the static data's StaticStageData.StagesById doesn't hold.");
			}

			if (!places.TryGetValue(id, out var place))
			{
				throw new GameDataException($"{where} is a result for Stage {id}, which no region in the static data's StaticStageData.AreasById lists, so raid-bridge can't place it.");
			}

			if (!WrittenAreas.Contains(place.Area.Name, StringComparer.Ordinal))
			{
				continue;
			}

			written.Add(Named(where, () => Result(id, place, stage.Object(Stage), entry.Object(StageStats))));
		}

		return written;
	}

	/// <summary>The result on one Stage of a written area, once its place agrees with its id and its counts with each other.</summary>
	private static StageResult Result(int id, Place place, ManagedObject stage, ManagedObject stats)
	{
		_ = stage.Int32("Id").Where(value => value == id, $"the id StagesById keeps it under, {id}");
		var number = id % 1000;
		var built = (((place.Area.Value - (place.Region.Value / 100)) * 100) + place.Region.Value) * 10;
		built = ((built + place.Difficulty.Value) * 1000) + number;
		if (built != id)
		{
			throw new GameDataException(
				$"Stage {id} is in {place.Area.Name}'s {place.Region.Name} at {place.Difficulty.Name} by the static data's regions, but StaticStageData.BuildStageId builds {built} from that place and the number {number}, as the game's code did at metadata v39.");
		}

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
			id,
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

	/// <summary>Where each Stage is, by its id: the area, region and difficulty whose list in the static data holds it.</summary>
	private static Dictionary<int, Place> Places(ManagedObject stages)
	{
		var places = new Dictionary<int, Place>();
		var areas = stages.Dictionary("AreasById", $"System.Collections.Generic.Dictionary`2<{AreaTypeId}, {Area}>").ByEnumKey(AreaTypeId);
		foreach (var (areaId, areaEntry) in areas)
		{
			var area = areaEntry.Object(Area);
			_ = area.Enum("Id", AreaTypeId).Where(name => name == areaId.Name, $"{areaId.Name}, the area AreasById keeps it under");
			var regions = area.Dictionary("RegionsById", $"System.Collections.Generic.Dictionary`2<{RegionTypeId}, {Region}>").ByEnumKey(RegionTypeId);
			foreach (var (regionId, regionEntry) in regions)
			{
				var region = regionEntry.Object(Region);
				_ = region.Enum("Id", RegionTypeId).Where(name => name == regionId.Name, $"{regionId.Name}, the region {areaId.Name}'s RegionsById keeps it under");
				var lists = region
					.Dictionary("StageIdsByDifficulty", $"System.Collections.Generic.Dictionary`2<{DifficultyId}, System.Collections.Generic.List`1<System.Int32>>")
					.ByEnumKey(DifficultyId);
				foreach (var (difficulty, list) in lists)
				{
					foreach (var stageId in list.List().Int32s())
					{
						if (places.TryGetValue(stageId.Value, out var listed))
						{
							throw new GameDataException(
								$"{stageId}, a Stage {areaId.Name}'s {regionId.Name} lists at {difficulty.Name}, but {listed.Area.Name}'s {listed.Region.Name} lists it at {listed.Difficulty.Name} too.");
						}

						places[stageId.Value] = new(areaId, regionId, difficulty);
					}
				}
			}
		}

		return places;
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

	/// <summary>A Stage's area, region and difficulty, as the game's enums name them.</summary>
	private sealed record Place(GameEnumMember Area, GameEnumMember Region, GameEnumMember Difficulty);
}
