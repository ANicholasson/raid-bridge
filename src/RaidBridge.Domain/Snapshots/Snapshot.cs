using RaidBridge.Domain.Accounts;
using RaidBridge.Domain.Arena;
using RaidBridge.Domain.Artifacts;
using RaidBridge.Domain.Champions;
using RaidBridge.Domain.CursedCity;
using RaidBridge.Domain.DoomTower;
using RaidBridge.Domain.FactionGuardians;
using RaidBridge.Domain.GreatHall;
using RaidBridge.Domain.Missions;
using RaidBridge.Domain.Relics;
using RaidBridge.Domain.Resources;
using RaidBridge.Domain.SavedTeams;
using RaidBridge.Domain.Stages;

namespace RaidBridge.Domain.Snapshots;

/// <summary>
/// Everything raid-bridge read from one Account at one moment. The Account id is in it only as its hash, the
/// Champions, the Unworn Artifacts, the Unworn Relics, the Relic stones in no socket, the Stages, the Doom Tower floors and the Cursed City stages are sorted by id, each Cursed City stage's conditions by condition, and the
/// Resources, Shards, Items, the Great Hall, its Area Bonuses, the Faction Guardians, the Missions and the Doom Tower's last-played floors keep the game's order, and the Saved teams the order the game's team screens show them, so two Snapshots diff
/// cleanly. A part raid-bridge couldn't read is null, and its Problem says why (ADR-0006).
/// </summary>
public sealed record Snapshot(
	DateTimeOffset CapturedAt,
	AccountIdHash AccountIdHash,
	int Level,
	long Experience,
	double Power,
	ArtifactCapacity ArtifactCapacity,
	IReadOnlyList<Champion> Champions,
	IReadOnlyList<Artifact> UnwornArtifacts,
	IReadOnlyList<Relic> UnwornRelics,
	IReadOnlyList<RelicStone> UnsocketedRelicStones,
	IReadOnlyList<Resource> Resources,
	IReadOnlyList<Shard> Shards,
	IReadOnlyList<Item> Items,
	IReadOnlyList<GreatHallAffinity> GreatHall,
	IReadOnlyList<AreaBonus>? AreaBonuses,
	IReadOnlyList<GuardianFaction> FactionGuardians,
	ClassicArena ClassicArena,
	TagArena TagArena,
	LiveArena? LiveArena,
	MissionGroups? Missions,
	IReadOnlyList<SavedTeam>? SavedTeams,
	IReadOnlyList<StageResult>? Stages,
	DoomTowerProgress? DoomTower,
	CursedCityProgress? CursedCity,
	IReadOnlyList<Problem> Problems);
