using RaidBridge.Game.Il2Cpp;
using RaidBridge.Game.Metadata;

namespace RaidBridge.Game.Stages;

/// <summary>
/// A Stage's or a Doom Tower floor's victories and battles, from the game's count of battles by outcome: the
/// <c>Victory</c> count, 0 when it holds none, and every count added up, a draw included, as the game's
/// <c>TotalBattles</c> works it out. A negative count is refused (https://github.com/ANicholasson/raid-bridge/issues/70).
/// </summary>
internal sealed record BattleCounts(int Victories, int Battles)
{
	public const string BattleResultType = "SharedModel.Battle.Core.Result.BattleResultType";
	private const string Victory = "Victory";

	/// <summary>
	/// Refuses a game whose battle results no longer name <c>Victory</c>: a count with no Victory key is 0 victories only
	/// while the game still names it, and renamed, every count would read 0.
	/// </summary>
	public static void RequireVictory(IGameMetadata metadata)
	{
		if (!metadata.Enum(BattleResultType).Members.Any(member => member.Name == Victory))
		{
			throw new GameDataException($"The game's {BattleResultType} has no {Victory}, the battle result the Snapshot counts as victories.");
		}
	}

	/// <summary>The counts a <c>Dictionary&lt;BattleResultType, int&gt;</c> holds, which <paramref name="where"/> names if they add up past an int.</summary>
	public static BattleCounts Of(ManagedDictionary counts, string where)
	{
		var byResult = counts
			.ByEnumKey(BattleResultType)
			.ToDictionary(count => count.Key.Name, count => count.Value.Int32().Where(value => value >= 0, "a count of 0 or more"), StringComparer.Ordinal);
		var battles = byResult.Values.Sum(count => (long)count);
		return new(
			byResult.GetValueOrDefault(Victory),
			battles <= int.MaxValue
				? (int)battles
				: throw new GameDataException($"{where} counts {battles} battles, more than the game's int TotalBattles holds."));
	}
}
