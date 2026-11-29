namespace RaidBridge.Domain.DoomTower;

/// <summary>
/// One Doom Tower floor: its Stage id, its tower and difficulty as the game's own enums name them, such as
/// <c>DoomTower3</c> and <c>Hard</c>, and its number, 1 to 120 for a floor and 800 + n for secret room n.
/// </summary>
public sealed record DoomTowerFloor(int Id, string Region, string Difficulty, int Number);
