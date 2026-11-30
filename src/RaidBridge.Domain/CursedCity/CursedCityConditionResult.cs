namespace RaidBridge.Domain.CursedCity;

/// <summary>
/// The Account's victories and battles on a Cursed City stage under one of its conditions, 1 to 5 within the stage, as
/// the game counts them: the game keeps them across rotations and holds nothing to tell the rotations apart.
/// </summary>
public sealed record CursedCityConditionResult(int Condition, int Victories, int Battles);
