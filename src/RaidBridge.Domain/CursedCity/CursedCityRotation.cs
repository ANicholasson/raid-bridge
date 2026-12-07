namespace RaidBridge.Domain.CursedCity;

/// <summary>
/// The Cursed City rotation on now, as the game holds it: its <see cref="Revision"/>, a counter the whole game shares,
/// and when it started, in UTC, or null when the game holds no start.
/// </summary>
public sealed record CursedCityRotation(long Revision, DateTimeOffset? StartedAt);
