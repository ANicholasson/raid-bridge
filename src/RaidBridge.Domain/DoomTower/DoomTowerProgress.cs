namespace RaidBridge.Domain.DoomTower;

/// <summary>
/// The Account's Doom Tower, as the game holds it (https://github.com/ANicholasson/raid-bridge/issues/70): the tower open
/// now, as the game's own enum names its region, such as <c>DoomTower3</c>, or null when none is; for each difficulty
/// the Account has played in this tower, in the game's order of difficulties, the Doom Tower floor it last fought, won or
/// lost; and its result on every Doom Tower floor it has one for, in every tower the game keeps.
/// </summary>
public sealed record DoomTowerProgress(string? OpenTower, IReadOnlyList<DoomTowerFloor> LastPlayed, IReadOnlyList<DoomTowerFloorResult> Floors);
