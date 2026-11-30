using RaidBridge.Domain.CursedCity;
using RaidBridge.Game.Il2Cpp;
using RaidBridge.Game.Stages;

namespace RaidBridge.Game.CursedCity;

/// <summary>
/// Reads the Account's Cursed City (https://github.com/ANicholasson/raid-bridge/issues/75), on the routes the research in
/// <c>docs/research/2026-11-cursed-city.md</c> found at metadata v39. The game keeps the Account's results twice:
/// <c>_userWrapper.Stages.StageData</c>'s <c>BattleResultsByStageId</c>, the one the Stages are read from, holds this
/// rotation's full result on each Cursed City stage, which the Cursed City screen shows and the game clears each rotation;
/// and its <c>CursedCityData</c>, a <c>UserCursedCityData</c>, holds each Cursed City stage's battles by outcome per condition, across
/// rotations. The rotation itself is the dynamic data's: the static <c>SharedModelManager.DynamicData</c>'s
/// <c>StageData.CursedCityData</c>, with its <c>Revision</c>, its start and each stage's active condition.
/// <para>
/// Each stage either record holds is placed as the Stages are, by <see cref="StagePlaces"/>, and must be in Cursed City;
/// its active condition, and each condition it holds counts under, must be one of its own in the static data's
/// <c>StartCondition.HeroConditions</c>, and the Account's <c>Revision</c> must be the rotation's, since otherwise the
/// main dictionary may still hold a past rotation's results.
/// </para>
/// </summary>
internal static class CursedCityReader
{
	private const string CursedCityArea = "CursedCity";
	private const string AreaTypeId = "SharedModel.Meta.Stages.AreaTypeId";
	private const string StageClass = "SharedModel.Meta.Stages.Stage";
	private const string SharedModelManager = "SharedModel.SharedModelManager";
	private const string DynamicData = "SharedModel.Meta.DynamicData";
	private const string UserCursedCityData = "SharedModel.Meta.CursedCity.User.UserCursedCityData";
	private const string BattleResultsInfo = "SharedModel.Meta.CursedCity.User.CursedCityBattleResultsInfo";
	private const string HeroCondition = "SharedModel.Meta.Stages.StageHeroCondition";

	/// <summary>The rotation, and every Cursed City stage either record holds, in the order the main dictionary, then <c>CursedCityData</c>, holds them.</summary>
	public static CursedCityProgress Read(ManagedObject userWrapper, ManagedObject staticData)
	{
		var metadata = userWrapper.Runtime.Metadata;
		if (!metadata.Enum(AreaTypeId).Members.Any(member => member.Name == CursedCityArea))
		{
			throw new GameDataException($"The game's {AreaTypeId} has no {CursedCityArea}, the area the Snapshot writes the Cursed City stages of.");
		}

		BattleCounts.RequireVictory(metadata);

		var stageData = userWrapper
			.Object("Stages", "Client.Model.Gameplay.Stages.StageWrapper")
			.Object("StageData", "Client.Model.Gameplay.Stages.Data.UpdatableUserStageData");
		var account = stageData.Object("CursedCityData", UserCursedCityData);
		var rotationData = RotationData(userWrapper.Runtime);
		var rotation = Rotation(account, rotationData);
		var active = rotationData.Dictionary("ActiveConditionByStageId", "System.Collections.Generic.Dictionary`2<System.Int32, System.Int32>").ByInt32Key();

		var places = StagePlaces.Read(staticData);
		var thisRotation = new Dictionary<int, (StagePlace Place, ManagedDictionary.Entry Entry)>();
		foreach (var (id, entry) in stageData.Dictionary("BattleResultsByStageId", $"System.Collections.Generic.Dictionary`2<System.Int32, {StageStats.Class}>").ByInt32Key())
		{
			var place = places.Of(id, $"UserStageData.BattleResultsByStageId[{id}] is a result for Stage {id}");
			if (place.Area.Name == CursedCityArea)
			{
				thisRotation[id] = (place, entry);
			}
		}

		var byCondition = account
			.Dictionary("BattleResultsByStageId", $"System.Collections.Generic.Dictionary`2<System.Int32, System.Collections.Generic.List`1<{BattleResultsInfo}>>")
			.ByInt32Key();
		var stages = new List<CursedCityStage>();
		foreach (var (id, (place, entry)) in thisRotation)
		{
			stages.Add(Stage(place, rotationData, active, entry, byCondition.GetValueOrDefault(id)));
		}

		foreach (var (id, entry) in byCondition.Where(held => !thisRotation.ContainsKey(held.Key)))
		{
			var what = $"UserCursedCityData.BattleResultsByStageId[{id}] is a result for Stage {id}";
			var place = places.Of(id, what);
			if (place.Area.Name != CursedCityArea)
			{
				throw new GameDataException($"{what}, which the static data places in {place.Area.Name}'s {place.Region.Name}, not Cursed City.");
			}

			stages.Add(Stage(place, rotationData, active, thisRotation: null, entry));
		}

		return new(rotation, stages);
	}

	/// <summary>The dynamic data's Cursed City rotation, a <c>SharedModel.Meta.Stages.Entities.CursedCityData</c>.</summary>
	private static ManagedObject RotationData(Il2CppRuntime game)
	{
		var dynamicData = game.StaticObjectOrNull(SharedModelManager, "DynamicData", DynamicData, DynamicData)
			?? throw new GameDataException($"{SharedModelManager}.DynamicData is null: the Game client holds no dynamic data to say which Cursed City rotation is on.");
		return dynamicData
			.Object("StageData", "SharedModel.Meta.Stages.DynamicStageData")
			.Object("CursedCityData", "SharedModel.Meta.Stages.Entities.CursedCityData");
	}

	/// <summary>The rotation on now, once the Account's data is of it: the game resets the Account's Cursed City when the two differ.</summary>
	private static CursedCityRotation Rotation(ManagedObject account, ManagedObject rotationData)
	{
		var revision = rotationData.Int64("Revision");
		var accountRevision = account.Int64("Revision");
		if (accountRevision.Value != revision.Value)
		{
			throw new GameDataException(
				$"{accountRevision}, but {revision}: the Account's Cursed City is of another rotation than the game's until the game resets it, so this rotation's results can't be told from a past one's.");
		}

		return new(revision.Value, StageStats.InUtc(rotationData.NullableDateTime("LastUpdateTime")));
	}

	/// <summary>
	/// One Cursed City stage: its place, its active condition, this rotation's result from the main dictionary, when it
	/// holds one, and its counts under each condition from <c>CursedCityData</c>, when it holds the Cursed City stage.
	/// </summary>
	private static CursedCityStage Stage(
		StagePlace place,
		ManagedObject rotationData,
		IReadOnlyDictionary<int, ManagedDictionary.Entry> active,
		ManagedDictionary.Entry? thisRotation,
		ManagedDictionary.Entry? byCondition)
	{
		var id = place.Id;
		var where = thisRotation is null ? $"UserCursedCityData.BattleResultsByStageId[{id}]" : $"UserStageData.BattleResultsByStageId[{id}]";
		var number = Named(where, place.CheckedNumber);
		var own = Named(where, () => OwnConditions(place));
		var expected = Expected(id, own);
		var activeCondition = active.TryGetValue(id, out var held)
			? held.Int32().Where(own.Contains, expected)
			: throw new GameDataException(
				$"{where} is a result for Stage {id}, but the CursedCityData at 0x{rotationData.Address:X} holds no active condition for it in ActiveConditionByStageId.");
		var result = thisRotation is null ? null : Named(where, () => ThisRotation(thisRotation.Object(StageStats.Class)));
		var conditions = byCondition is null ? [] : Conditions(id, byCondition, own, expected);
		return new(
			id,
			place.Region.Name,
			place.Difficulty.Name,
			number,
			activeCondition,
			result is null ? null : new(result.PassedAt, result.BestTimeInSeconds, result.BestTurns, result.Victories, result.Battles),
			conditions);
	}

	/// <summary>
	/// This rotation's result, read as a Stage's is. The Snapshot writes no stars for a Cursed City stage, since the game
	/// gives none, so a Cursed City stage holding some is refused rather than have them dropped.
	/// </summary>
	private static StageStats ThisRotation(ManagedObject stats)
	{
		var result = StageStats.Of(stats);
		return result.Stars == 0
			? result
			: throw new GameDataException($"The {StageStats.Class} at 0x{stats.Address:X} has {result.Stars} stars, where raid-bridge expects none on a Cursed City stage.");
	}

	/// <summary>A Cursed City stage's counts under each condition, each condition one of its own and held once.</summary>
	private static List<CursedCityConditionResult> Conditions(int id, ManagedDictionary.Entry held, IReadOnlySet<int> own, string expected)
	{
		var where = $"UserCursedCityData.BattleResultsByStageId[{id}]";
		return Named(where, () =>
		{
			var conditions = new List<CursedCityConditionResult>();
			foreach (var info in held.List().Objects(BattleResultsInfo))
			{
				var conditionId = info.Int32("ConditionId");
				var condition = conditionId.Where(own.Contains, expected);
				if (conditions.Any(earlier => earlier.Condition == condition))
				{
					throw new GameDataException($"{conditionId}, a condition the Cursed City stage holds earlier in its list too.");
				}

				var counts = BattleCounts.Of(
					info.Dictionary("BattleResults", $"System.Collections.Generic.Dictionary`2<{BattleCounts.BattleResultType}, System.Int32>"),
					$"{BattleResultsInfo}.BattleResults at 0x{info.Address:X}");
				conditions.Add(new(condition, counts.Victories, counts.Battles));
			}

			return conditions;
		});
	}

	/// <summary>
	/// The ids of the Cursed City stage's own conditions, the static data's <c>StartCondition.HeroConditions</c>; none
	/// when it holds no start condition or no list, which leaves no condition to accept. A condition with no id is refused.
	/// </summary>
	private static HashSet<int> OwnConditions(StagePlace place)
	{
		var start = place.Stage.Object(StageClass).ObjectOrNull("StartCondition", "SharedModel.Meta.Stages.StageStartCondition");
		var conditions = start?.ListOrNull("HeroConditions", $"System.Collections.Generic.List`1<{HeroCondition}>")?.Objects(HeroCondition) ?? [];
		return [.. conditions.Select(condition => condition.NullableInt32("Id").Where(id => id is not null, "a condition id")!.Value)];
	}

	/// <summary>What a condition of the Cursed City stage must be, such as <c>one of Stage 10011001's own conditions, 1, 2, 3, 4 or 5</c>.</summary>
	private static string Expected(int id, IReadOnlySet<int> own)
	{
		var ids = own.Order().ToList();
		return ids.Count switch
		{
			0 => $"one of Stage {id}'s own conditions, of which the static data holds none",
			1 => $"one of Stage {id}'s own conditions, {ids[0]}",
			_ => $"one of Stage {id}'s own conditions, {string.Join(", ", ids.SkipLast(1))} or {ids[^1]}",
		};
	}

	/// <summary>An error reading one stage names it, as <c>UserStageData.BattleResultsByStageId[10011001]</c>.</summary>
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
