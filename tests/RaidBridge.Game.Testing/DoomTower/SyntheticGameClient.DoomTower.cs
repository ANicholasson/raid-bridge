using RaidBridge.Game.Testing.DoomTower;
using RaidBridge.Game.Testing.Il2Cpp;
using static RaidBridge.Game.Testing.Il2Cpp.Unity6000Layout;

namespace RaidBridge.Game.Testing;

/// <summary>The Doom Tower of a synthetic Game client: the Account's floors and last-played floors, and the open tower.</summary>
public sealed partial class SyntheticGameClient
{
	private const ulong SharedModelManagerTypeInfoRva = 0x1128;
	private const string SharedModelManager = "SharedModel.SharedModelManager";

	/// <summary>
	/// The UserDoomTowerData UserStageData's DoomTowerData refers to, holding StageIndicator, each difficulty's floor by
	/// Stage id, and BattleResultsByStageId, each floor's battle counts by its id; and the static
	/// SharedModelManager.DynamicData, reached through its TypeInfo slot, whose StageData's DoomTowerData holds the
	/// OpenedRegion, a Nullable&lt;RegionTypeId&gt;, and whose CursedCityData is <paramref name="cursedCityRotation"/>.
	/// </summary>
	private ulong LayOutTheDoomTower(SyntheticDoomTowerData doomTowerData, ulong cursedCityRotation)
	{
		const string StageNamespace = "SharedModel.Meta.Stages";
		const string DifficultyId = $"{StageNamespace}.DifficultyId";
		const string BattleResultType = "SharedModel.Battle.Core.Result.BattleResultType";
		var systemObject = _runtime.SystemObject;

		var userDoomTowerData = Declare(
			StageNamespace,
			"UserDoomTowerData",
			systemObject,
			"System.Object",
			("StageIndicator", $"System.Collections.Generic.Dictionary`2<{DifficultyId}, System.Int32>", GenericInstanceTypeCode, 0x10),
			("BattleResultsByStageId", $"System.Collections.Generic.Dictionary`2<System.Int32, System.Collections.Generic.Dictionary`2<{BattleResultType}, System.Int32>>", GenericInstanceTypeCode, 0x18));
		var counts = _runtime.DictionaryType(ValueTypeTypeCode, Int32TypeCode);
		var results = _runtime.Dictionary(_runtime.DictionaryType(Int32TypeCode, ClassTypeCode), [.. doomTowerData.Results.Select(result =>
			((ulong)result.Id, result.BattleResults is { } battleResults ? _runtime.Dictionary(counts, [.. battleResults.Select(count => ((ulong)count.Type, (ulong)(long)count.Count))]) : 0UL))]);
		var indicator = _runtime.Dictionary(_runtime.DictionaryType(ValueTypeTypeCode, Int32TypeCode), [.. doomTowerData.StageIndicator.Select(entry => ((ulong)entry.Difficulty, (ulong)entry.StageId))]);
		var userDoomTowerDataObject = _runtime.Object(userDoomTowerData, 0x20);
		Slot($"{StageNamespace}.UserDoomTowerData.StageIndicator", userDoomTowerDataObject + 0x10, indicator);
		Slot($"{StageNamespace}.UserDoomTowerData.BattleResultsByStageId", userDoomTowerDataObject + 0x18, results);

		var nullableRegion = _runtime.GenericClass(_runtime.Class(
			"System",
			"Nullable`1",
			_runtime.ValueType,
			new SyntheticField("hasValue", BooleanTypeCode, ObjectHeaderSize),
			new SyntheticField("value", ValueTypeTypeCode, ObjectHeaderSize + 0x4)));
		var doomTower = _runtime.Class(
			$"{StageNamespace}.Entities",
			"DoomTowerData",
			systemObject,
			new SyntheticField("OpenedRegion", GenericInstanceTypeCode, 0x10, GenericClass: nullableRegion));
		_metadata.Class($"{StageNamespace}.Entities.DoomTowerData", "System.Object", ("OpenedRegion", $"System.Nullable`1<{StageNamespace}.RegionTypeId>", false));
		var dynamicStageData = Declare(
			StageNamespace,
			"DynamicStageData",
			systemObject,
			"System.Object",
			("DoomTowerData", $"{StageNamespace}.Entities.DoomTowerData", ClassTypeCode, 0x10),
			("CursedCityData", $"{StageNamespace}.Entities.CursedCityData", ClassTypeCode, 0x18));
		var dynamicData = Declare("SharedModel.Meta", "DynamicData", systemObject, "System.Object", ("StageData", $"{StageNamespace}.DynamicStageData", ClassTypeCode, 0x10));
		var manager = _runtime.Class("SharedModel", "SharedModelManager", systemObject, new SyntheticField("DynamicData", ClassTypeCode, 0x10, IsStatic: true));
		_metadata.Class(SharedModelManager, "System.Object", ("DynamicData", "SharedModel.Meta.DynamicData", true));
		TypeInfoSlot(SharedModelManager, SharedModelManagerTypeInfoRva, manager);

		var statics = _heap.Allocate(0x18);
		_heap.Pointer(manager + ClassStaticFields, statics);
		var dynamicDataObject = 0UL;
		if (doomTowerData.HasDynamicData)
		{
			var doomTowerObject = _runtime.Object(doomTower, 0x18);
			if (doomTowerData.OpenedRegion is { } opened)
			{
				_heap.Bytes(doomTowerObject + 0x10, [1]);
				_heap.Int32(doomTowerObject + 0x14, opened);
			}

			var dynamicStageDataObject = _runtime.Object(dynamicStageData, 0x20);
			_heap.Pointer(dynamicStageDataObject + 0x10, doomTowerObject);
			_heap.Pointer(dynamicStageDataObject + 0x18, cursedCityRotation);
			dynamicDataObject = _runtime.Object(dynamicData, 0x18);
			_heap.Pointer(dynamicDataObject + 0x10, dynamicStageDataObject);
		}

		Slot($"{SharedModelManager}.DynamicData", statics + 0x10, dynamicDataObject);
		return userDoomTowerDataObject;
	}
}
