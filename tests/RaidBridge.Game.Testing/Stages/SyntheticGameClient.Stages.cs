using RaidBridge.Game.Testing.CursedCity;
using RaidBridge.Game.Testing.DoomTower;
using RaidBridge.Game.Testing.Il2Cpp;
using RaidBridge.Game.Testing.Stages;
using static RaidBridge.Game.Testing.Il2Cpp.Unity6000Layout;

namespace RaidBridge.Game.Testing;

/// <summary>The Stage results of a synthetic Game client, and the static data that places each Stage.</summary>
public sealed partial class SyntheticGameClient
{
	private const string StageNamespace = "SharedModel.Meta.Stages";
	private const ulong DateTimeTypeInfoRva = 0x1120;

	/// <summary>
	/// UserWrapper's Stages, whose read-only base class declares the StageData, a UserStageData holding
	/// BattleResultsByStageId, each Stage's StageStats by its id, the Cursed City stages' this rotation among them, the
	/// DoomTowerData and the CursedCityData; System.DateTime, reached through its TypeInfo slot; and the static data's
	/// StageData, whose AreasById holds each area's regions, each listing its Stage ids by difficulty, and whose StagesById
	/// holds each Stage, with the ids of its StartCondition's HeroConditions where it has one.
	/// </summary>
	private void LayOutTheStages(ulong userWrapperObject, SyntheticStageData stageData, SyntheticDoomTowerData doomTowerData, SyntheticCursedCityData cursedCityData)
	{
		const string AreaTypeId = $"{StageNamespace}.AreaTypeId";
		const string RegionTypeId = $"{StageNamespace}.RegionTypeId";
		const string DifficultyId = $"{StageNamespace}.DifficultyId";
		const string BattleResultType = "SharedModel.Battle.Core.Result.BattleResultType";
		var systemObject = _runtime.SystemObject;

		var dateTime = _runtime.Class("System", "DateTime", _runtime.ValueType, new SyntheticField("_dateData", UInt64TypeCode, ObjectHeaderSize));
		_metadata.Class("System.DateTime", "System.ValueType", ("_dateData", "System.UInt64", false));
		TypeInfoSlot("System.DateTime", DateTimeTypeInfoRva, dateTime);

		var stageStats = _runtime.Class(
			StageNamespace,
			"StageStats",
			systemObject,
			new SyntheticField("Passed", BooleanTypeCode, 0x10),
			new SyntheticField("Stars", Int32TypeCode, 0x14),
			new SyntheticField("BestTimeInSeconds", GenericInstanceTypeCode, 0x18, GenericClass: NullableOf(Int32TypeCode, 0x4)),
			new SyntheticField("BestTurns", GenericInstanceTypeCode, 0x20, GenericClass: NullableOf(Int32TypeCode, 0x4)),
			new SyntheticField("BattleResults", GenericInstanceTypeCode, 0x28),
			new SyntheticField("PassedAt", GenericInstanceTypeCode, 0x30, GenericClass: NullableOf(ValueTypeTypeCode, 0x8)));
		_metadata.Class(
			$"{StageNamespace}.StageStats",
			"System.Object",
			("Passed", "System.Boolean", false),
			("Stars", "System.Int32", false),
			("BestTimeInSeconds", "System.Nullable`1<System.Int32>", false),
			("BestTurns", "System.Nullable`1<System.Int32>", false),
			("BattleResults", $"System.Collections.Generic.Dictionary`2<{BattleResultType}, System.Int32>", false),
			("PassedAt", "System.Nullable`1<System.DateTime>", false));
		var userStageData = Declare(
			StageNamespace,
			"UserStageData",
			systemObject,
			"System.Object",
			("BattleResultsByStageId", $"System.Collections.Generic.Dictionary`2<System.Int32, {StageNamespace}.StageStats>", GenericInstanceTypeCode, 0x18),
			("DoomTowerData", $"{StageNamespace}.UserDoomTowerData", ClassTypeCode, 0x20),
			("CursedCityData", "SharedModel.Meta.CursedCity.User.UserCursedCityData", ClassTypeCode, 0x28));
		var updatableUserStageData = Declare("Client.Model.Gameplay.Stages.Data", "UpdatableUserStageData", userStageData, $"{StageNamespace}.UserStageData");
		var stageWrapperReadOnly = Declare(
			"Client.Model.Gameplay.Stages",
			"StageWrapperReadOnly",
			systemObject,
			"System.Object",
			("StageData", "Client.Model.Gameplay.Stages.Data.UpdatableUserStageData", ClassTypeCode, 0x10));
		var stageWrapper = Declare("Client.Model.Gameplay.Stages", "StageWrapper", stageWrapperReadOnly, "Client.Model.Gameplay.Stages.StageWrapperReadOnly");

		var counts = _runtime.DictionaryType(ValueTypeTypeCode, Int32TypeCode);
		var results = _runtime.Dictionary(_runtime.DictionaryType(Int32TypeCode, ClassTypeCode), [.. stageData.Results.Concat(cursedCityData.ThisRotation).Select(result =>
		{
			var stats = _runtime.Object(stageStats, 0x40);
			_heap.Bytes(stats + 0x10, [Bool(result.Passed)]);
			_heap.Int32(stats + 0x14, result.Stars);
			NullableInt32(stats + 0x18, result.BestTimeInSeconds);
			NullableInt32(stats + 0x20, result.BestTurns);
			if (result.BattleResults is { } battleResults)
			{
				_heap.Pointer(stats + 0x28, _runtime.Dictionary(counts, [.. battleResults.Select(count => ((ulong)count.Type, (ulong)(long)count.Count))]));
			}

			if (result.PassedAt is { } passedAt)
			{
				var kind = passedAt.Kind switch
				{
					DateTimeKind.Utc => 1UL,
					DateTimeKind.Local => 2UL,
					_ => 0UL,
				};
				_heap.Bytes(stats + 0x30, [1]);
				_heap.Int64(stats + 0x38, (long)((ulong)passedAt.Ticks | (kind << 62)));
			}

			return ((ulong)result.Id, stats);
		})]);
		var userStageDataObject = _runtime.Object(updatableUserStageData, 0x30);
		var cursedCity = LayOutTheCursedCity(cursedCityData);
		Slot($"{StageNamespace}.UserStageData.BattleResultsByStageId", userStageDataObject + 0x18, results);
		Slot($"{StageNamespace}.UserStageData.DoomTowerData", userStageDataObject + 0x20, LayOutTheDoomTower(doomTowerData, cursedCity.Rotation));
		Slot($"{StageNamespace}.UserStageData.CursedCityData", userStageDataObject + 0x28, cursedCity.Account);
		var stageWrapperObject = _runtime.Object(stageWrapper, 0x18);
		_heap.Pointer(stageWrapperObject + 0x10, userStageDataObject);
		Slot("Client.Model.Guard.UserWrapper.Stages", userWrapperObject + 0x80, stageWrapperObject);

		var heroCondition = _runtime.Class(StageNamespace, "StageHeroCondition", systemObject, new SyntheticField("Id", GenericInstanceTypeCode, 0x10, GenericClass: NullableOf(Int32TypeCode, 0x4)));
		_metadata.Class($"{StageNamespace}.StageHeroCondition", "System.Object", ("Id", "System.Nullable`1<System.Int32>", false));
		var startCondition = Declare(
			StageNamespace,
			"StageStartCondition",
			systemObject,
			"System.Object",
			("HeroConditions", $"System.Collections.Generic.List`1<{StageNamespace}.StageHeroCondition>", GenericInstanceTypeCode, 0x10));
		var heroConditions = _runtime.ListType(heroCondition, "StageHeroCondition", sizeof(ulong));
		var stage = Declare(
			StageNamespace,
			"Stage",
			systemObject,
			"System.Object",
			("Id", "System.Int32", Int32TypeCode, 0x10),
			("StartCondition", $"{StageNamespace}.StageStartCondition", ClassTypeCode, 0x18));
		var region = Declare(
			StageNamespace,
			"Region",
			systemObject,
			"System.Object",
			("Id", RegionTypeId, ValueTypeTypeCode, 0x10),
			("StageIdsByDifficulty", $"System.Collections.Generic.Dictionary`2<{DifficultyId}, System.Collections.Generic.List`1<System.Int32>>", GenericInstanceTypeCode, 0x18));
		var area = Declare(
			StageNamespace,
			"Area",
			systemObject,
			"System.Object",
			("Id", AreaTypeId, ValueTypeTypeCode, 0x10),
			("RegionsById", $"System.Collections.Generic.Dictionary`2<{RegionTypeId}, {StageNamespace}.Region>", GenericInstanceTypeCode, 0x18));
		var staticStageData = Declare(
			StageNamespace,
			"StaticStageData",
			systemObject,
			"System.Object",
			("AreasById", $"System.Collections.Generic.Dictionary`2<{AreaTypeId}, {StageNamespace}.Area>", GenericInstanceTypeCode, 0x10),
			("StagesById", $"System.Collections.Generic.Dictionary`2<System.Int32, {StageNamespace}.Stage>", GenericInstanceTypeCode, 0x18));

		var byEnum = _runtime.DictionaryType(ValueTypeTypeCode, ClassTypeCode);
		var stageIds = _runtime.ListType(_runtime.SystemInt32, "Int32", sizeof(int));
		var areas = _runtime.Dictionary(byEnum, [.. stageData.Areas.Select(synthetic =>
		{
			var areaObject = _runtime.Object(area, 0x20);
			_heap.Int32(areaObject + 0x10, synthetic.HeldId ?? synthetic.Id);
			_heap.Pointer(areaObject + 0x18, _runtime.Dictionary(byEnum, [.. synthetic.Regions.Select(syntheticRegion =>
			{
				var regionObject = _runtime.Object(region, 0x20);
				_heap.Int32(regionObject + 0x10, syntheticRegion.Id);
				_heap.Pointer(regionObject + 0x18, _runtime.Dictionary(byEnum, [.. syntheticRegion.StageIdsByDifficulty.Select(list =>
					((ulong)list.Key, _runtime.List(stageIds, [.. list.Value.Select(id => (ulong)id)])))]));
				return ((ulong)syntheticRegion.Id, regionObject);
			})]));
			return ((ulong)synthetic.Id, areaObject);
		})]);
		var stages = _runtime.Dictionary(_runtime.DictionaryType(Int32TypeCode, ClassTypeCode), [.. stageData.StageIds.Select(id =>
		{
			var stageObject = _runtime.Object(stage, 0x20);
			_heap.Int32(stageObject + 0x10, id);
			if ((stageData.HeroConditionIds ?? SyntheticStageData.StaticHeroConditionIds).TryGetValue(id, out var conditionIds))
			{
				var startConditionObject = _runtime.Object(startCondition, 0x18);
				_heap.Pointer(startConditionObject + 0x10, _runtime.List(heroConditions, [.. conditionIds.Select(conditionId =>
				{
					var conditionObject = _runtime.Object(heroCondition, 0x18);
					NullableInt32(conditionObject + 0x10, conditionId);
					return conditionObject;
				})]));
				_heap.Pointer(stageObject + 0x18, startConditionObject);
			}

			return ((ulong)id, stageObject);
		})]);
		var staticStageDataObject = _runtime.Object(staticStageData, 0x20);
		_heap.Pointer(staticStageDataObject + 0x10, areas);
		_heap.Pointer(staticStageDataObject + 0x18, stages);
		Slot("SharedModel.Meta.StaticData.StageData", _clientStaticData + 0x78, staticStageDataObject);

		void NullableInt32(ulong address, int? value)
		{
			if (value is { } held)
			{
				_heap.Bytes(address, [1]);
				_heap.Int32(address + 4, held);
			}
		}

		// A Nullable<T> whose value, of this type code, sits valueOffset bytes after its hasValue, as T's alignment puts it.
		ulong NullableOf(byte typeCode, int valueOffset) =>
			_runtime.GenericClass(_runtime.Class(
				"System",
				"Nullable`1",
				_runtime.ValueType,
				new SyntheticField("hasValue", BooleanTypeCode, ObjectHeaderSize),
				new SyntheticField("value", typeCode, ObjectHeaderSize + valueOffset)));
	}
}
