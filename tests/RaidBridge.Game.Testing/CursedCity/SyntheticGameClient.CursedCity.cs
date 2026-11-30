using RaidBridge.Game.Testing.CursedCity;
using RaidBridge.Game.Testing.Il2Cpp;
using static RaidBridge.Game.Testing.Il2Cpp.Unity6000Layout;

namespace RaidBridge.Game.Testing;

/// <summary>Cursed City of a synthetic Game client: the Account's results per condition, and the rotation.</summary>
public sealed partial class SyntheticGameClient
{
	/// <summary>
	/// The UserCursedCityData UserStageData's CursedCityData refers to, holding Revision and BattleResultsByStageId, each
	/// stage's list of CursedCityBattleResultsInfo by its id; and the rotation the dynamic data's StageData refers to, a
	/// SharedModel.Meta.Stages.Entities.CursedCityData holding Revision, LastUpdateTime, a Nullable&lt;DateTime&gt;, and
	/// ActiveConditionByStageId. System.DateTime must be declared first.
	/// </summary>
	private (ulong Account, ulong Rotation) LayOutTheCursedCity(SyntheticCursedCityData cursedCityData)
	{
		const string UserNamespace = "SharedModel.Meta.CursedCity.User";
		const string BattleResultType = "SharedModel.Battle.Core.Result.BattleResultType";
		var systemObject = _runtime.SystemObject;

		var info = Declare(
			UserNamespace,
			"CursedCityBattleResultsInfo",
			systemObject,
			"System.Object",
			("ConditionId", "System.Int32", Int32TypeCode, 0x10),
			("BattleResults", $"System.Collections.Generic.Dictionary`2<{BattleResultType}, System.Int32>", GenericInstanceTypeCode, 0x18));
		var userCursedCityData = Declare(
			UserNamespace,
			"UserCursedCityData",
			systemObject,
			"System.Object",
			("Revision", "System.Int64", Int64TypeCode, 0x10),
			("BattleResultsByStageId", $"System.Collections.Generic.Dictionary`2<System.Int32, System.Collections.Generic.List`1<{UserNamespace}.CursedCityBattleResultsInfo>>", GenericInstanceTypeCode, 0x18));
		var counts = _runtime.DictionaryType(ValueTypeTypeCode, Int32TypeCode);
		var infos = _runtime.ListType(info, "CursedCityBattleResultsInfo", sizeof(ulong));
		var results = _runtime.Dictionary(_runtime.DictionaryType(Int32TypeCode, ClassTypeCode), [.. cursedCityData.Results.Select(stage =>
			((ulong)stage.Id, _runtime.List(infos, [.. stage.Conditions.Select(condition =>
			{
				var infoObject = _runtime.Object(info, 0x20);
				_heap.Int32(infoObject + 0x10, condition.ConditionId);
				_heap.Pointer(infoObject + 0x18, _runtime.Dictionary(counts, [.. condition.BattleResults.Select(count => ((ulong)count.Type, (ulong)(long)count.Count))]));
				return infoObject;
			})])))]);
		var account = _runtime.Object(userCursedCityData, 0x20);
		_heap.Int64(account + 0x10, cursedCityData.AccountRevision);
		Slot($"{UserNamespace}.UserCursedCityData.BattleResultsByStageId", account + 0x18, results);

		const string RotationClass = "SharedModel.Meta.Stages.Entities.CursedCityData";
		var nullableDateTime = _runtime.GenericClass(_runtime.Class(
			"System",
			"Nullable`1",
			_runtime.ValueType,
			new SyntheticField("hasValue", BooleanTypeCode, ObjectHeaderSize),
			new SyntheticField("value", ValueTypeTypeCode, ObjectHeaderSize + 0x8)));
		var rotationClass = _runtime.Class(
			"SharedModel.Meta.Stages.Entities",
			"CursedCityData",
			systemObject,
			new SyntheticField("Revision", Int64TypeCode, 0x10),
			new SyntheticField("LastUpdateTime", GenericInstanceTypeCode, 0x18, GenericClass: nullableDateTime),
			new SyntheticField("ActiveConditionByStageId", GenericInstanceTypeCode, 0x28));
		_metadata.Class(
			RotationClass,
			"System.Object",
			("Revision", "System.Int64", false),
			("LastUpdateTime", "System.Nullable`1<System.DateTime>", false),
			("ActiveConditionByStageId", "System.Collections.Generic.Dictionary`2<System.Int32, System.Int32>", false));
		var rotation = _runtime.Object(rotationClass, 0x30);
		_heap.Int64(rotation + 0x10, cursedCityData.Revision);
		if (cursedCityData.LastUpdateTime is { } started)
		{
			var kind = started.Kind switch
			{
				DateTimeKind.Utc => 1UL,
				DateTimeKind.Local => 2UL,
				_ => 0UL,
			};
			_heap.Bytes(rotation + 0x18, [1]);
			_heap.Int64(rotation + 0x20, (long)((ulong)started.Ticks | (kind << 62)));
		}

		Slot(
			$"{RotationClass}.ActiveConditionByStageId",
			rotation + 0x28,
			_runtime.Dictionary(_runtime.DictionaryType(Int32TypeCode, Int32TypeCode), [.. cursedCityData.ActiveConditions.Select(active => ((ulong)active.StageId, (ulong)active.Condition))]));
		return (account, rotation);
	}
}
