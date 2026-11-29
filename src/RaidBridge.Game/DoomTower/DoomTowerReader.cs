using RaidBridge.Domain.DoomTower;
using RaidBridge.Game.Il2Cpp;
using RaidBridge.Game.Metadata;
using RaidBridge.Game.Stages;

namespace RaidBridge.Game.DoomTower;

/// <summary>
/// Reads the Account's Doom Tower (https://github.com/ANicholasson/raid-bridge/issues/70), on the routes the research in
/// <c>docs/research/2026-11-doom-tower.md</c> found at metadata v39. The Account's own data is
/// <c>_userWrapper.Stages.StageData.DoomTowerData</c>, a <c>UserDoomTowerData</c>: its <c>BattleResultsByStageId</c>
/// holds each floor's battles by outcome, in every tower the Account has climbed, and its <c>StageIndicator</c> the
/// floor last played on each difficulty, by Stage id. The tower open now is the dynamic data's, not the static data's:
/// the static <c>SharedModelManager.DynamicData</c>'s <c>StageData.DoomTowerData.OpenedRegion</c>.
/// <para>
/// Each floor, the last-played ones too, is placed as the Stages are, by <see cref="StagePlaces"/>, and must be in the
/// Doom Tower; a secret room is placed the same way, numbered 800 + n as the game numbers it. A last-played floor must
/// be on the difficulty it is held under, and the open tower must be a region of the Doom Tower.
/// </para>
/// </summary>
internal static class DoomTowerReader
{
	private const string DoomTowerArea = "DoomTower";
	private const string AreaTypeId = "SharedModel.Meta.Stages.AreaTypeId";
	private const string RegionTypeId = "SharedModel.Meta.Stages.RegionTypeId";
	private const string DifficultyId = "SharedModel.Meta.Stages.DifficultyId";
	private const string BattleResultType = "SharedModel.Battle.Core.Result.BattleResultType";
	private const string SharedModelManager = "SharedModel.SharedModelManager";
	private const string DynamicData = "SharedModel.Meta.DynamicData";
	private const string Victory = "Victory";

	/// <summary>The open tower, the last-played floors in the order of the game's difficulties, and each floor's result in the dictionary's order.</summary>
	public static DoomTowerProgress Read(ManagedObject userWrapper, ManagedObject staticData)
	{
		var metadata = userWrapper.Runtime.Metadata;
		if (!metadata.Enum(AreaTypeId).Members.Any(member => member.Name == DoomTowerArea))
		{
			throw new GameDataException($"The game's {AreaTypeId} has no {DoomTowerArea}, the area the Snapshot writes the Doom Tower floors of.");
		}

		// A floor with no Victory count has 0 victories, but only while the game still names Victory: renamed, every floor would read 0.
		if (!metadata.Enum(BattleResultType).Members.Any(member => member.Name == Victory))
		{
			throw new GameDataException($"The game's {BattleResultType} has no {Victory}, the battle result the Snapshot counts as victories.");
		}

		var tower = userWrapper
			.Object("Stages", "Client.Model.Gameplay.Stages.StageWrapper")
			.Object("StageData", "Client.Model.Gameplay.Stages.Data.UpdatableUserStageData")
			.Object("DoomTowerData", "SharedModel.Meta.Stages.UserDoomTowerData");
		var places = StagePlaces.Read(staticData);
		var openTower = OpenTower(userWrapper.Runtime, places);
		var lastPlayed = tower
			.Dictionary("StageIndicator", $"System.Collections.Generic.Dictionary`2<{DifficultyId}, System.Int32>")
			.ByEnumKey(DifficultyId)
			.OrderBy(indicator => indicator.Key.Value)
			.Select(indicator => LastPlayed(indicator.Key, indicator.Value, places))
			.ToList();
		var floors = tower
			.Dictionary("BattleResultsByStageId", $"System.Collections.Generic.Dictionary`2<System.Int32, System.Collections.Generic.Dictionary`2<{BattleResultType}, System.Int32>>")
			.ByInt32Key()
			.Select(result => Floor(result.Key, result.Value, places))
			.ToList();
		return new(openTower, lastPlayed, floors);
	}

	/// <summary>The region of the tower open now, which must be one of the Doom Tower's, or null when none is.</summary>
	private static string? OpenTower(Il2CppRuntime game, StagePlaces places)
	{
		var dynamicData = game.StaticObjectOrNull(SharedModelManager, "DynamicData", DynamicData, DynamicData)
			?? throw new GameDataException($"{SharedModelManager}.DynamicData is null: the Game client holds no dynamic data to say which Doom Tower is open.");
		var opened = dynamicData
			.Object("StageData", "SharedModel.Meta.Stages.DynamicStageData")
			.Object("DoomTowerData", "SharedModel.Meta.Stages.Entities.DoomTowerData")
			.NullableEnumMember("OpenedRegion", RegionTypeId);
		return opened.Value switch
		{
			null => null,
			{ } region when places.IsIn(region, DoomTowerArea) => region.Name,
			{ } region => throw new GameDataException(
				$"{opened.Field} at 0x{opened.Address:X} is {region.Name}, which isn't a region of the Doom Tower in the static data's StaticStageData.AreasById."),
		};
	}

	/// <summary>The floor last played on one difficulty, which must be a Doom Tower floor on that difficulty.</summary>
	private static DoomTowerFloor LastPlayed(GameEnumMember difficulty, ManagedDictionary.Entry indicator, StagePlaces places)
	{
		var where = $"UserDoomTowerData.StageIndicator[{difficulty.Name}]";
		var id = indicator.Int32().Value;
		var (place, number) = Placed(places, id, $"{where} names Stage {id}", where);
		return place.Difficulty == difficulty
			? new(id, place.Region.Name, place.Difficulty.Name, number)
			: throw new GameDataException($"{where} names Stage {id}, a floor of {place.Region.Name} on {place.Difficulty.Name}, not {difficulty.Name}.");
	}

	/// <summary>The result on one Doom Tower floor, its battles every count the game holds, as for a Stage.</summary>
	private static DoomTowerFloorResult Floor(int id, ManagedDictionary.Entry result, StagePlaces places)
	{
		var where = $"UserDoomTowerData.BattleResultsByStageId[{id}]";
		var (place, number) = Placed(places, id, $"{where} is a result for Stage {id}", where);
		var held = result.DictionaryOrNull() ?? throw new GameDataException($"{where} is null, where raid-bridge expects a System.Collections.Generic.Dictionary`2 of battle counts.");
		var counts = Named(where, () => held
			.ByEnumKey(BattleResultType)
			.ToDictionary(count => count.Key.Name, count => count.Value.Int32().Where(value => value >= 0, "a count of 0 or more"), StringComparer.Ordinal));
		var battles = counts.Values.Sum(count => (long)count);
		return new(
			id,
			place.Region.Name,
			place.Difficulty.Name,
			number,
			counts.GetValueOrDefault(Victory),
			battles <= int.MaxValue
				? (int)battles
				: throw new GameDataException($"{where} counts {battles} battles, more than an int holds."));
	}

	/// <summary>Stage <paramref name="id"/>'s place, which must be in the Doom Tower, and its number, once the place agrees with the id.</summary>
	private static (StagePlace Place, int Number) Placed(StagePlaces places, int id, string what, string where)
	{
		var place = places.Of(id, what);
		if (place.Area.Name != DoomTowerArea)
		{
			throw new GameDataException($"{what}, which the static data places in {place.Area.Name}'s {place.Region.Name}, not the Doom Tower.");
		}

		return (place, Named(where, place.Check));
	}

	/// <summary>An error reading one floor names it, as <c>UserDoomTowerData.BattleResultsByStageId[7031010]</c>.</summary>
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
