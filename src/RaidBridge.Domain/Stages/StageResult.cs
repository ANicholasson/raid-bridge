namespace RaidBridge.Domain.Stages;

/// <summary>
/// The Account's result on one Stage of the campaign, a dungeon or a Faction Wars crypt
/// (https://github.com/ANicholasson/raid-bridge/issues/65): the Stage's id, and its area, region and difficulty as the
/// game's own enums name them, such as <c>Dungeon</c>, <c>DragonsLair</c> and <c>None</c>, and its number; its stars,
/// 0 to 3 and 0 where the mode gives none; when it was first won, in UTC, or null while it hasn't been; the best time
/// in seconds and the fewest turns, or null where the game holds none; and its victories and battles, as the game counts
/// them, a Super Raid battle as two.
/// </summary>
public sealed record StageResult(
	int Id,
	string Area,
	string Region,
	string Difficulty,
	int Number,
	int Stars,
	DateTimeOffset? PassedAt,
	int? BestTimeInSeconds,
	int? BestTurns,
	int Victories,
	int Battles);
