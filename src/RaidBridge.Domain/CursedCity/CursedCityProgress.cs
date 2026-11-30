namespace RaidBridge.Domain.CursedCity;

/// <summary>
/// The Account's Cursed City, as the game holds it (https://github.com/ANicholasson/raid-bridge/issues/75): the rotation
/// on now, and every Cursed City stage the game holds a result for, this rotation's or an earlier one's.
/// </summary>
public sealed record CursedCityProgress(CursedCityRotation Rotation, IReadOnlyList<CursedCityStage> Stages);
