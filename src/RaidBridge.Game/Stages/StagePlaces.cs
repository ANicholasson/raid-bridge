using RaidBridge.Game.Il2Cpp;
using RaidBridge.Game.Metadata;

namespace RaidBridge.Game.Stages;

/// <summary>
/// Where each Stage is, by the static data's regions, never by <c>Stage</c>'s <c>_area</c>, <c>_region</c>,
/// <c>_difficulty</c> and <c>_number</c>, which are lazy caches and mostly empty: <c>StaticStageData.AreasById</c> holds
/// each area's regions, and each region lists its Stage ids by difficulty in <c>StageIdsByDifficulty</c>. A Stage no
/// region lists, or two list, is refused, and so is one <c>StagesById</c> doesn't hold. The Stages and the Doom Tower
/// are placed alike (https://github.com/ANicholasson/raid-bridge/issues/70).
/// </summary>
internal sealed class StagePlaces
{
	private const string Stage = "SharedModel.Meta.Stages.Stage";
	private const string Area = "SharedModel.Meta.Stages.Area";
	private const string Region = "SharedModel.Meta.Stages.Region";
	private const string AreaTypeId = "SharedModel.Meta.Stages.AreaTypeId";
	private const string RegionTypeId = "SharedModel.Meta.Stages.RegionTypeId";
	private const string DifficultyId = "SharedModel.Meta.Stages.DifficultyId";

	private readonly IReadOnlyDictionary<int, ManagedDictionary.Entry> _stagesById;
	private readonly Dictionary<int, (GameEnumMember Area, GameEnumMember Region, GameEnumMember Difficulty)> _places;
	private readonly HashSet<(GameEnumMember Region, string Area)> _regionsInAreas;

	private StagePlaces(
		IReadOnlyDictionary<int, ManagedDictionary.Entry> stagesById,
		Dictionary<int, (GameEnumMember Area, GameEnumMember Region, GameEnumMember Difficulty)> places,
		HashSet<(GameEnumMember Region, string Area)> regionsInAreas)
	{
		_stagesById = stagesById;
		_places = places;
		_regionsInAreas = regionsInAreas;
	}

	/// <summary>The places of every Stage in the static data's <c>StageData</c>.</summary>
	public static StagePlaces Read(ManagedObject staticData)
	{
		var stages = staticData.Object("StageData", "SharedModel.Meta.Stages.StaticStageData");
		var stagesById = stages.Dictionary("StagesById", $"System.Collections.Generic.Dictionary`2<System.Int32, {Stage}>").ByInt32Key();
		var places = new Dictionary<int, (GameEnumMember Area, GameEnumMember Region, GameEnumMember Difficulty)>();
		var regionsInAreas = new HashSet<(GameEnumMember Region, string Area)>();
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
				regionsInAreas.Add((regionId, areaId.Name));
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

						places[stageId.Value] = (areaId, regionId, difficulty);
					}
				}
			}
		}

		return new(stagesById, places, regionsInAreas);
	}

	/// <summary>
	/// The place of Stage <paramref name="id"/>, which <paramref name="what"/> names, such as
	/// <c>BattleResultsByStageId[1011003] is a result for Stage 1011003</c>; refused when <c>StagesById</c> doesn't hold
	/// it or no region lists it. Its number and id aren't checked until <see cref="StagePlace.CheckedNumber"/>.
	/// </summary>
	public StagePlace Of(int id, string what)
	{
		if (!_stagesById.TryGetValue(id, out var stage))
		{
			throw new GameDataException($"{what}, which the static data's StaticStageData.StagesById doesn't hold.");
		}

		return _places.TryGetValue(id, out var place)
			? new(id, place.Area, place.Region, place.Difficulty, stage)
			: throw new GameDataException($"{what}, which no region in the static data's StaticStageData.AreasById lists, so raid-bridge can't place it.");
	}

	/// <summary>Whether the static data's <c>AreasById</c> holds <paramref name="region"/> in the area named <paramref name="area"/>.</summary>
	public bool IsIn(GameEnumMember region, string area) => _regionsInAreas.Contains((region, area));
}
