namespace RaidBridge.Domain.CursedCity;

/// <summary>
/// One Cursed City stage the Account has a result for: its stage id, its District or the main boss and its difficulty
/// as the game's own enums name them, such as <c>CursedCityDistrict1</c> and <c>Hard</c>, and its number; the condition
/// active on it this rotation, 1 to 5 within the stage; its result this rotation, or null when it has none; and its
/// victories and battles under each condition, which may add up more than one rotation.
/// </summary>
public sealed record CursedCityStage(
	int Id,
	string Region,
	string Difficulty,
	int Number,
	int ActiveCondition,
	CursedCityRotationResult? ThisRotation,
	IReadOnlyList<CursedCityConditionResult> Conditions);
