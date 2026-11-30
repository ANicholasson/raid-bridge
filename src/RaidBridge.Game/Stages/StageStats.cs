using RaidBridge.Game.Il2Cpp;

namespace RaidBridge.Game.Stages;

/// <summary>
/// What a <c>SharedModel.Meta.Stages.StageStats</c> holds of a result, once its parts agree: its stars, 0 to 3 and only
/// on a Stage won; when it was first won, in UTC, which it holds exactly when it says it was passed; the best time in
/// seconds and the fewest turns, or null where it holds none; and its victories and battles. The Stages and Cursed City
/// read it alike (https://github.com/ANicholasson/raid-bridge/issues/75).
/// </summary>
internal sealed record StageStats(int Stars, DateTimeOffset? PassedAt, int? BestTimeInSeconds, int? BestTurns, int Victories, int Battles)
{
	public const string Class = "SharedModel.Meta.Stages.StageStats";

	/// <summary>The result <paramref name="stats"/> holds, refused when its parts disagree.</summary>
	public static StageStats Of(ManagedObject stats)
	{
		var passed = stats.Boolean("Passed");
		var passedAt = stats.NullableDateTime("PassedAt");
		if (passed.Value != passedAt.Value.HasValue)
		{
			throw new GameDataException($"{passed}, but {passedAt.Field} at 0x{passedAt.Address:X} {(passedAt.Value.HasValue ? "has a value" : "has none")}.");
		}

		var passedAtUtc = InUtc(passedAt);
		var stars = stats.Int32("Stars").Where(value => value is >= 0 and <= 3, "0 to 3 stars");
		if (stars > 0 && !passed.Value)
		{
			throw new GameDataException($"{passed}, but the Stage has {stars} stars, which only a Stage won has.");
		}

		var counts = BattleCounts.Of(
			stats.Dictionary("BattleResults", $"System.Collections.Generic.Dictionary`2<{BattleCounts.BattleResultType}, System.Int32>"),
			$"{Class}.BattleResults at 0x{stats.Address:X}");
		return new(
			stars,
			passedAtUtc,
			stats.NullableInt32("BestTimeInSeconds").Where(value => value is null or >= 0, "no time, or a time of 0 seconds or more"),
			stats.NullableInt32("BestTurns").Where(value => value is null or >= 0, "no turns, or 0 turns or more"),
			counts.Victories,
			counts.Battles);
	}

	/// <summary>
	/// A time the game holds, in UTC, or null when it holds none. The server's times read as Unspecified and those the
	/// client set this session as Utc, the same clock (seen live, 2026-11-28); a local time is refused.
	/// </summary>
	public static DateTimeOffset? InUtc(FieldValue<DateTime?> time) =>
		time.Value switch
		{
			null => null,
			{ Kind: DateTimeKind.Local } => throw new GameDataException($"{time.Field} at 0x{time.Address:X} is a local time, where raid-bridge expects one in UTC."),
			{ } at => new DateTimeOffset(DateTime.SpecifyKind(at, DateTimeKind.Utc), TimeSpan.Zero),
		};
}
