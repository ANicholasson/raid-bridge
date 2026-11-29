namespace RaidBridge.Domain.DoomTower;

/// <summary>
/// The Account's result on one Doom Tower floor, placed as <see cref="DoomTowerFloor"/> is, with its victories and
/// battles as the game counts them, which seem to add up every visit to that tower, not only this one.
/// </summary>
public sealed record DoomTowerFloorResult(int Id, string Region, string Difficulty, int Number, int Victories, int Battles);
