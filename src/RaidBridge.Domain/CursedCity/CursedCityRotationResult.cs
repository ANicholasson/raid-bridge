namespace RaidBridge.Domain.CursedCity;

/// <summary>
/// The Account's result on a Cursed City stage this rotation, the one the Cursed City screen shows: when it was first won,
/// in UTC, or null while it hasn't been; the best time in seconds and the fewest turns, or null where the game holds none;
/// and its victories and battles, as the game counts them.
/// </summary>
public sealed record CursedCityRotationResult(DateTimeOffset? PassedAt, int? BestTimeInSeconds, int? BestTurns, int Victories, int Battles);
