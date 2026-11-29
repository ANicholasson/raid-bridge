using RaidBridge.Game.Il2Cpp;
using RaidBridge.Game.Metadata;

namespace RaidBridge.Game.Stages;

/// <summary>A Stage's area, region and difficulty, as the game's enums name them, by the static data's regions.</summary>
internal sealed record StagePlace(int Id, GameEnumMember Area, GameEnumMember Region, GameEnumMember Difficulty, ManagedDictionary.Entry Stage)
{
	private const string StageClass = "SharedModel.Meta.Stages.Stage";

	/// <summary>
	/// The Stage's number, once its place agrees with its id. The number is the id's last three digits, as
	/// <c>Stage.GetNumber</c> (RVA 0x2C80C40) takes it in every area but the Clan Boss's. The id must then be the one
	/// <c>StaticStageData.BuildStageId</c> (RVA 0x2CA8660) builds from that area, region, difficulty and number, so a game
	/// update that changes how ids are built, or a region list that disagrees with its ids, is refused rather than written.
	/// </summary>
	public int CheckedNumber()
	{
		_ = Stage.Object(StageClass).Int32("Id").Where(value => value == Id, $"the id StagesById keeps it under, {Id}");
		var number = Id % 1000;
		var built = (((Area.Value - (Region.Value / 100)) * 100) + Region.Value) * 10;
		built = ((built + Difficulty.Value) * 1000) + number;
		return built == Id
			? number
			: throw new GameDataException(
				$"Stage {Id} is in {Area.Name}'s {Region.Name} at {Difficulty.Name} by the static data's regions, but StaticStageData.BuildStageId builds {built} from that place and the number {number}, as the game's code did at metadata v39.");
	}
}
