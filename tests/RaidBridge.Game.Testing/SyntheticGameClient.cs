using System.Buffers.Binary;
using System.Text;
using RaidBridge.Domain.Snapshots;
using RaidBridge.Game.Memory;
using RaidBridge.Game.Metadata;
using RaidBridge.Game.Snapshots;
using RaidBridge.Game.Testing.Accounts;
using RaidBridge.Game.Testing.Arena;
using RaidBridge.Game.Testing.Artifacts;
using RaidBridge.Game.Testing.Champions;
using RaidBridge.Game.Testing.CursedCity;
using RaidBridge.Game.Testing.DoomTower;
using RaidBridge.Game.Testing.FactionGuardians;
using RaidBridge.Game.Testing.GreatHall;
using RaidBridge.Game.Testing.Il2Cpp;
using RaidBridge.Game.Testing.Memory;
using RaidBridge.Game.Testing.Missions;
using RaidBridge.Game.Testing.Relics;
using RaidBridge.Game.Testing.Resources;
using RaidBridge.Game.Testing.Stages;
using static RaidBridge.Game.Testing.Il2Cpp.Unity6000Layout;

namespace RaidBridge.Game.Testing;

/// <summary>
/// A running Game client made up for tests: its install folder in a temporary directory, its memory in a
/// <see cref="FakeGameMemory"/> with the game's objects laid out as Unity 6000.3.18f1's IL2CPP runtime lays them out,
/// the heroes of a <see cref="SyntheticHeroData"/>, the Artifacts of a <see cref="SyntheticArtifactData"/>, the Relics
/// of a <see cref="SyntheticRelicData"/>, the Resources, Shards and Items of a <see cref="SyntheticResourceData"/>, the Great Hall of a
/// <see cref="SyntheticGreatHallData"/> with its Area Bonuses, the Faction Guardians of a <see cref="SyntheticGuardianData"/>, the Classic,
/// Tag and Live Arena of a <see cref="SyntheticArenaData"/>, the quests of a <see cref="SyntheticMissionData"/> and the Stage results of a <see cref="SyntheticStageData"/>, the Doom Tower of a <see cref="SyntheticDoomTowerData"/> and Cursed City of a <see cref="SyntheticCursedCityData"/> among them, and a matching description of its metadata. Every id
/// and name is synthetic (spec #20). The methods that break it stand for what a game update or a bad read can do.
/// Each feature's layout, and the methods that break it, are in a partial file in that feature's folder.
/// </summary>
public sealed partial class SyntheticGameClient : IDisposable
{
	/// <summary>An address with nothing mapped at it.</summary>
	public const ulong Unmapped = 0xDEAD_0000_0000;

	public const long DefaultAccountId = 4_000_123_456;

	private const ulong ImageBase = 0x1_8000_0000;
	private const ulong PreferredImageBase = 0x1_0000_0000;
	private const uint ThisBuild = 0x6A2F_1C2B;
	private const uint AnotherBuild = 0x6A30_8D4E;
	private const ulong GenericClassRva = 0x1000;
	private const ulong FixedTypeInfoRva = 0x1100;
	private const ulong ResolverTypeInfoRva = 0x1108;
	private const ulong BattleStatsTypeInfoRva = 0x1110;
	private const string Root = "Client.App.SingleInstance`1<Client.Model.AppModel>";
	private const string Fixed = "Plarium.Common.Numerics.Fixed";
	private const string Resolver = "SharedModel.Meta.Artifacts.ArtifactStorage.ArtifactStorageResolver";

	private static readonly DateTimeOffset Started = new(2026, 10, 31, 20, 0, 0, TimeSpan.Zero);

	private readonly SyntheticHeap _image;
	private readonly SyntheticHeap _heap;
	private readonly SyntheticRuntime _runtime;
	private readonly SyntheticMetadata _metadata;
	private readonly Dictionary<string, ulong> _slots = new(StringComparer.Ordinal);
	private readonly List<(ulong Address, int Length)> _socialData = [];
	private readonly Dictionary<string, ulong> _typeInfoSlots = new(StringComparer.Ordinal);
	private ulong _clientStaticData;

	private SyntheticGameClient(
		long userId,
		long userIdOnUser,
		string unityVersion,
		SyntheticHeroData heroData,
		SyntheticArtifactData artifactData,
		SyntheticRelicData relicData,
		SyntheticResourceData resourceData,
		SyntheticAccountData accountData,
		SyntheticGreatHallData greatHallData,
		SyntheticGuardianData guardianData,
		SyntheticArenaData arenaData,
		SyntheticMissionData missionData,
		SyntheticStageData stageData,
		SyntheticDoomTowerData doomTowerData,
		SyntheticCursedCityData cursedCityData)
	{
		Directory = System.IO.Directory.CreateTempSubdirectory("raid-bridge-client-").FullName;
		var gameAssembly = WriteInstallFolder(Directory, ThisBuild);
		Memory = new FakeGameMemory(new GameModule(ImageBase, gameAssembly), Started);
		_image = new SyntheticHeap(Memory, ImageBase, 0x2000);
		_heap = new SyntheticHeap(Memory, 0x2_0000_0000, 0x40000);
		_runtime = new SyntheticRuntime(_heap);
		_metadata = new SyntheticMetadata(new GameVersions(39, unityVersion));
		LayOutTheAccount(userId, userIdOnUser, heroData, artifactData, relicData, resourceData, accountData, greatHallData, guardianData, arenaData, missionData, stageData, doomTowerData, cursedCityData);
	}

	/// <summary>The install folder, holding GameAssembly.dll and the other files the reader looks for.</summary>
	public string Directory { get; }

	public FakeGameMemory Memory { get; }

	/// <summary>The GameAssembly.dll the reader took the installed game's files from, once it has.</summary>
	public string? MetadataReadFrom { get; private set; }

	public bool SocialDataWasRead => _socialData.Any(range => Memory.WasRead(range.Address, range.Length));

	public static SyntheticGameClient Create(
		long userId = DefaultAccountId,
		long userIdOnUser = DefaultAccountId,
		string unityVersion = UnityVersion,
		SyntheticHeroData? heroData = null,
		SyntheticArtifactData? artifactData = null,
		SyntheticRelicData? relicData = null,
		SyntheticResourceData? resourceData = null,
		SyntheticAccountData? accountData = null,
		SyntheticGreatHallData? greatHallData = null,
		SyntheticGuardianData? guardianData = null,
		SyntheticArenaData? arenaData = null,
		SyntheticMissionData? missionData = null,
		SyntheticStageData? stageData = null,
		SyntheticDoomTowerData? doomTowerData = null,
		SyntheticCursedCityData? cursedCityData = null) =>
		new(
			userId,
			userIdOnUser,
			unityVersion,
			heroData ?? SyntheticHeroData.Default,
			artifactData ?? SyntheticArtifactData.Default,
			relicData ?? SyntheticRelicData.Default,
			resourceData ?? SyntheticResourceData.Default,
			accountData ?? SyntheticAccountData.Default,
			greatHallData ?? SyntheticGreatHallData.Default,
			guardianData ?? SyntheticGuardianData.Default,
			arenaData ?? SyntheticArenaData.Default,
			missionData ?? SyntheticMissionData.Default,
			stageData ?? SyntheticStageData.Default,
			doomTowerData ?? SyntheticDoomTowerData.Default,
			cursedCityData ?? SyntheticCursedCityData.Default);

	/// <summary>The reader over this Game client, as the command line makes it, with this game's metadata in place of the parsed files.</summary>
	public ISnapshotSource Source(string? gameDirectory = null) =>
		new GameSnapshotSource(Memory, gameDirectory, files =>
		{
			MetadataReadFrom = files.GameAssembly;
			WhileParsing?.Invoke();
			return _metadata;
		});

	/// <summary>A game update renamed a class: the metadata has it under the new name only.</summary>
	public void RenameClass(string fullName, string newName) => _metadata.Rename(fullName, newName);

	/// <summary>A game update dropped a field from the metadata.</summary>
	public void UndeclareField(string className, string fieldName) => _metadata.Undeclare(className, fieldName);

	/// <summary>A game update changed a field's declared type.</summary>
	public void RetypeField(string className, string fieldName, string type) => _metadata.Retype(className, fieldName, type);

	/// <summary>A game update dropped a member from an enum.</summary>
	public void RemoveEnumMember(string enumName, string memberName) => _metadata.RemoveEnumMember(enumName, memberName);

	/// <summary>A game update changed the type an enum is over.</summary>
	public void RetypeEnum(string enumName, string underlyingType) => _metadata.RetypeEnum(enumName, underlyingType);

	/// <summary>A game update added a member to an enum.</summary>
	public void AddEnumMember(string enumName, string memberName, long value) => _metadata.AddEnumMember(enumName, memberName, value);

	/// <summary>A runtime class names another as the class it is nested in, as a corrupt read might see it.</summary>
	public void SetDeclaringType(string className, ulong declaringType) => _heap.Pointer(_runtime.RuntimeClass(className) + ClassDeclaringType, declaringType);

	/// <summary>A runtime class names another as its base class, as a corrupt read might see it.</summary>
	public void SetBaseClass(string className, ulong parent) => _heap.Pointer(_runtime.RuntimeClass(className) + ClassParent, parent);

	/// <summary>The runtime class names the field differently from the metadata.</summary>
	public void RenameRuntimeField(string className, string fieldName, string newName) =>
		_heap.Pointer(_runtime.FieldInfo($"{className}.{fieldName}") + FieldInfoName, _heap.CString(newName));

	/// <summary>A field's FieldInfo points at nothing past its name, as a field the reader doesn't use might.</summary>
	public void BreakRuntimeFieldType(string className, string fieldName) =>
		_heap.Pointer(_runtime.FieldInfo($"{className}.{fieldName}") + FieldInfoType, Unmapped);

	/// <summary>The runtime class gives the field another type code than its declaration.</summary>
	public void SetRuntimeTypeCode(string className, string fieldName, byte typeCode)
	{
		_heap.Pointer(_runtime.FieldInfo($"{className}.{fieldName}") + FieldInfoType, _runtime.Type(typeCode));
	}

	/// <summary>A reference field, or the static root, points somewhere else.</summary>
	public void PointField(string className, string fieldName, ulong address) => _heap.Pointer(_slots[$"{className}.{fieldName}"], address);

	/// <summary>The Game client exits when the reader reads a reference field, or the static root.</summary>
	public void ExitWhenFieldRead(string className, string fieldName) => Memory.ExitWhenRead(_slots[$"{className}.{fieldName}"]);

	/// <summary>The object a reference field, or the static root, points to.</summary>
	public ulong Target(string className, string fieldName)
	{
		var slot = new byte[8];
		Memory.Read(_slots[$"{className}.{fieldName}"], slot);
		return BitConverter.ToUInt64(slot);
	}

	public ulong RuntimeClass(string fullName) => _runtime.RuntimeClass(fullName);

	/// <summary>
	/// The root's generic class record holds another runtime class: 0 when the IL2CPP runtime hasn't set it up yet,
	/// or one that doesn't lead back to the record when the layout table doesn't fit.
	/// </summary>
	public void SetRootClass(ulong runtimeClass) => _image.Pointer(ImageBase + GenericClassRva + GenericClassCachedClass, runtimeClass);

	/// <summary>
	/// A class's TypeInfo slot holds something else: the encoded reference the binary shipped with, when the IL2CPP
	/// runtime hasn't set the class up yet, or another runtime class.
	/// </summary>
	public void SetTypeInfoSlot(string fullName, ulong value) => _image.Pointer(_typeInfoSlots[fullName], value);

	/// <summary>A game update changed one of the game's constants, such as Fixed.ONE.</summary>
	public void SetConstant(string className, string fieldName, long value) => _metadata.Constant(className, fieldName, value);

	/// <summary>
	/// The launcher put another build's GameAssembly.dll in the install folder after the Game client started, keeping
	/// the file's old time, as an update that restores the times from its archive does.
	/// </summary>
	public void ReplaceGameAssemblyAfterStart() => WriteGameAssembly(GameAssemblyHeaders(PreferredImageBase, AnotherBuild));

	/// <summary>GameAssembly.dll's SizeOfHeaders says another size, as a corrupt file might.</summary>
	public void SetSizeOfHeaders(uint size)
	{
		var headers = GameAssemblyHeaders(PreferredImageBase, ThisBuild);
		BinaryPrimitives.WriteUInt32LittleEndian(headers.AsSpan(0x58 + 60), size);
		WriteGameAssembly(headers);
	}

	/// <summary>The launcher wrote one of the game's files after the Game client started: its time changed, and nothing else.</summary>
	public void TouchAfterStart(string relativePath) =>
		File.SetLastWriteTimeUtc(Path.Combine(Directory, relativePath), Started.AddHours(1).UtcDateTime);

	/// <summary>What happens while the reader parses the installed game's files, such as the launcher replacing one.</summary>
	public Action? WhileParsing { get; set; }

	/// <summary>A second install folder inside this one, holding this build's files, or another build's.</summary>
	public string AnotherInstall(bool sameBuild)
	{
		var directory = Path.Combine(Directory, sameBuild ? "copy" : "other-build");
		WriteInstallFolder(directory, sameBuild ? ThisBuild : AnotherBuild);
		return directory;
	}

	public void Dispose() => System.IO.Directory.Delete(Directory, recursive: true);

	private void WriteGameAssembly(byte[] bytes)
	{
		var path = Path.Combine(Directory, "GameAssembly.dll");
		File.WriteAllBytes(path, bytes);
		File.SetLastWriteTimeUtc(path, Started.AddDays(-1).UtcDateTime);
	}

	private static IEnumerable<string> InstallFiles(string directory) =>
		new[] { "GameAssembly.dll", "UnityPlayer.dll", Path.Combine("Raid_Data", "data.unity3d"), Path.Combine("Raid_Data", "il2cpp_data", "Metadata", "global-metadata.dat") }
			.Select(file => Path.Combine(directory, file));

	/// <summary>The install folder's files, GameAssembly.dll with the headers of the build stamped <paramref name="build"/>, at the image base it prefers.</summary>
	private static string WriteInstallFolder(string directory, uint build)
	{
		foreach (var path in InstallFiles(directory))
		{
			System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllBytes(path, Path.GetFileName(path) == "GameAssembly.dll" ? GameAssemblyHeaders(PreferredImageBase, build) : Encoding.ASCII.GetBytes("synthetic"));
			File.SetLastWriteTimeUtc(path, Started.AddDays(-1).UtcDateTime);
		}

		return Path.Combine(directory, "GameAssembly.dll");
	}

	/// <summary>
	/// A 64-bit PE DLL's headers and nothing more: the DOS header, the PE signature, the file header stamped with the
	/// build, and an optional header with no sections, taking 0x200 bytes as its SizeOfHeaders says.
	/// </summary>
	private static byte[] GameAssemblyHeaders(ulong imageBase, uint build)
	{
		const int optionalHeader = 0x58;
		var headers = new byte[0x200];
		BinaryPrimitives.WriteUInt16LittleEndian(headers.AsSpan(0x00), 0x5A4D);
		BinaryPrimitives.WriteUInt32LittleEndian(headers.AsSpan(0x3C), 0x40);
		BinaryPrimitives.WriteUInt32LittleEndian(headers.AsSpan(0x40), 0x0000_4550);
		BinaryPrimitives.WriteUInt16LittleEndian(headers.AsSpan(0x44), 0x8664);
		BinaryPrimitives.WriteUInt32LittleEndian(headers.AsSpan(0x48), build);
		BinaryPrimitives.WriteUInt16LittleEndian(headers.AsSpan(0x54), 240);
		BinaryPrimitives.WriteUInt16LittleEndian(headers.AsSpan(0x56), 0x2022);
		BinaryPrimitives.WriteUInt16LittleEndian(headers.AsSpan(optionalHeader), 0x20B);
		BinaryPrimitives.WriteUInt64LittleEndian(headers.AsSpan(optionalHeader + 24), imageBase);
		BinaryPrimitives.WriteUInt32LittleEndian(headers.AsSpan(optionalHeader + 32), 0x1000);
		BinaryPrimitives.WriteUInt32LittleEndian(headers.AsSpan(optionalHeader + 36), 0x200);
		BinaryPrimitives.WriteUInt32LittleEndian(headers.AsSpan(optionalHeader + 56), 0x2000);
		BinaryPrimitives.WriteUInt32LittleEndian(headers.AsSpan(optionalHeader + 60), (uint)headers.Length);
		BinaryPrimitives.WriteUInt32LittleEndian(headers.AsSpan(optionalHeader + 108), 16);
		return headers;
	}

	/// <summary>
	/// spec #20's path to the Account: the static root on the generic instance SingleInstance&lt;AppModel&gt;,
	/// AppModel's id, and the fallback through _userWrapper.User, with Social beside it holding the UserSocialData
	/// the reader must never read; then the heroes, and the static data that names them.
	/// </summary>
	private void LayOutTheAccount(
		long userId,
		long userIdOnUser,
		SyntheticHeroData heroData,
		SyntheticArtifactData artifactData,
		SyntheticRelicData relicData,
		SyntheticResourceData resourceData,
		SyntheticAccountData accountData,
		SyntheticGreatHallData greatHallData,
		SyntheticGuardianData guardianData,
		SyntheticArenaData arenaData,
		SyntheticMissionData missionData,
		SyntheticStageData stageData,
		SyntheticDoomTowerData doomTowerData,
		SyntheticCursedCityData cursedCityData)
	{
		// The loader moved the image from the base it prefers and wrote the new one into its headers.
		_image.Bytes(ImageBase, GameAssemblyHeaders(ImageBase, ThisBuild));
		var systemObject = _runtime.SystemObject;
		DeclareTheClassLibrary();

		var singleInstance = _runtime.Class("Client.App", "SingleInstance`1", systemObject, new SyntheticField("_instance", ClassTypeCode, 0, IsStatic: true));
		_metadata.Class("Client.App.SingleInstance`1", "System.Object", ("_instance", "T", true));
		var record = ImageBase + GenericClassRva;
		_image.Pointer(record + GenericClassType, _runtime.Type(ClassTypeCode));
		_image.Pointer(record + GenericClassClassInstance, _heap.Allocate(16));
		_image.Pointer(record + GenericClassCachedClass, singleInstance);
		_heap.Pointer(singleInstance + ClassGenericClass, record);
		_metadata.GenericClass(Root, GenericClassRva);

		var appModel = Declare(
			"Client.Model",
			"AppModel",
			singleInstance,
			"Client.App.SingleInstance`1",
			("_userWrapper", "Client.Model.Guard.UserWrapper", ClassTypeCode, 0x18),
			("<UserId>k__BackingField", "System.Int64", Int64TypeCode, 0x48),
			("<StaticDataManager>k__BackingField", "Client.Model.Gameplay.StaticData.IClientStaticDataManager", ClassTypeCode, 0x50));
		var userWrapper = Declare(
			"Client.Model.Guard",
			"UserWrapper",
			systemObject,
			"System.Object",
			("Social", "Client.Model.Gameplay.Social.SocialWrapper", ClassTypeCode, 0x10),
			("User", "Client.Model.Gameplay.User.User", ClassTypeCode, 0x18),
			("Heroes", "Client.Model.Gameplay.Heroes.HeroesWrapper", ClassTypeCode, 0x20),
			("Artifacts", "Client.Model.Gameplay.Artifacts.EquipmentWrapper", ClassTypeCode, 0x28),
			("Account", "Client.Model.Gameplay.Account.AccountWrapper", ClassTypeCode, 0x30),
			("Shards", "Client.Model.Gameplay.Shards.ShardWrapper", ClassTypeCode, 0x38),
			("BlackMarket", "Client.Model.Gameplay.BlackMarket.BlackMarketWrapper", ClassTypeCode, 0x40),
			("Village", "Client.Model.Gameplay.Village.VillageWrapper", ClassTypeCode, 0x48),
			("Academy", "Client.Model.Gameplay.Academy.AcademyWrapper", ClassTypeCode, 0x50),
			("Arena", "Client.Model.Gameplay.Battle.ArenaWrapper", ClassTypeCode, 0x58),
			("Arena3x3", "Client.Model.Gameplay.Arena3x3.Arena3x3Wrapper", ClassTypeCode, 0x60),
			("Relics", "Client.Model.Gameplay.Relics.RelicsWrapper", ClassTypeCode, 0x68),
			("Quests", "Client.Model.Gameplay.Quests.QuestWrapper", ClassTypeCode, 0x70),
			("LiveArena", "Client.Model.Gameplay.LiveArena.LiveArenaWrapper", ClassTypeCode, 0x78),
			("Stages", "Client.Model.Gameplay.Stages.StageWrapper", ClassTypeCode, 0x80));
		var user = Declare("Client.Model.Gameplay.User", "User", systemObject, "System.Object", ("Id", "System.Int64", Int64TypeCode, 0x20));
		var socialWrapper = Declare(
			"Client.Model.Gameplay.Social",
			"SocialWrapper",
			systemObject,
			"System.Object",
			("SocialData", "Client.Model.Gameplay.Social.Data.UserSocialData", ClassTypeCode, 0x10));
		var socialData = Declare("Client.Model.Gameplay.Social.Data", "UserSocialData", systemObject, "System.Object");

		var statics = _heap.Allocate(8);
		_heap.Pointer(singleInstance + ClassStaticFields, statics);
		var appModelObject = _runtime.Object(appModel, 0x58);
		Slot("Client.App.SingleInstance`1._instance", statics, appModelObject);
		_heap.Int64(appModelObject + 0x48, userId);

		var userWrapperObject = _runtime.Object(userWrapper, 0x88);
		Slot("Client.Model.AppModel._userWrapper", appModelObject + 0x18, userWrapperObject);
		var userObject = _runtime.Object(user, 0x28);
		Slot("Client.Model.Guard.UserWrapper.User", userWrapperObject + 0x18, userObject);
		_heap.Int64(userObject + 0x20, userIdOnUser);

		var socialWrapperObject = _runtime.Object(socialWrapper, 0x18);
		Slot("Client.Model.Guard.UserWrapper.Social", userWrapperObject + 0x10, socialWrapperObject);
		var socialDataObject = _runtime.Object(socialData, 0x40);
		Slot("Client.Model.Gameplay.Social.SocialWrapper.SocialData", socialWrapperObject + 0x10, socialDataObject);
		_socialData.Add((socialWrapperObject, 0x18));
		_socialData.Add((socialDataObject, 0x40));

		Slot("Client.Model.AppModel.<StaticDataManager>k__BackingField", appModelObject + 0x50, LayOutTheStaticData(heroData, artifactData, missionData));
		Slot("Client.Model.Guard.UserWrapper.Heroes", userWrapperObject + 0x20, LayOutTheHeroes(heroData));
		Slot("Client.Model.Guard.UserWrapper.Artifacts", userWrapperObject + 0x28, LayOutTheArtifacts(artifactData));
		LayOutTheResources(userWrapperObject, resourceData, accountData);
		LayOutTheGreatHall(userWrapperObject, greatHallData);
		LayOutTheFactionGuardians(userWrapperObject, guardianData, heroData);
		LayOutTheArena(userWrapperObject, arenaData);
		LayOutTheRelics(userWrapperObject, relicData);
		LayOutTheMissions(userWrapperObject, missionData);
		LayOutTheStages(userWrapperObject, stageData, doomTowerData, cursedCityData);
	}

	/// <summary>The class library's classes the reader looks into, and the game's enums, as the metadata declares them.</summary>
	private void DeclareTheClassLibrary()
	{
		_metadata.Class("System.Object", baseClass: null);
		_metadata.Class("System.Collections.Generic.List`1", "System.Object", ("_items", "T[]", false), ("_size", "System.Int32", false));
		_metadata.Class(
			"System.Collections.Generic.Dictionary`2",
			"System.Object",
			("_entries", "System.Collections.Generic.Dictionary`2+Entry<TKey, TValue>[]", false),
			("_count", "System.Int32", false),
			("_freeCount", "System.Int32", false));
		_metadata.Class(
			"System.Collections.Generic.Dictionary`2+Entry",
			"System.ValueType",
			("hashCode", "System.Int32", false),
			("next", "System.Int32", false),
			("key", "TKey", false),
			("value", "TValue", false));
		_metadata.Class("System.Nullable`1", "System.ValueType", ("hasValue", "System.Boolean", false), ("value", "T", false));
		_metadata.Class("System.ValueTuple`2", "System.ValueType", ("Item1", "T1", false), ("Item2", "T2", false));

		_metadata.Enum("SharedModel.Meta.Heroes.HeroGrade", ("Stars1", 1), ("Stars2", 2), ("Stars3", 3), ("Stars4", 4), ("Stars5", 5), ("Stars6", 6));
		_metadata.Enum("SharedModel.Meta.Heroes.HeroRarity", ("Common", 1), ("Uncommon", 2), ("Rare", 3), ("Epic", 4), ("Legendary", 5), ("Mythical", 6));
		_metadata.Enum("SharedModel.Meta.Heroes.HeroFraction", ("Unknown", 0), ("BannerLords", 1), ("HighElves", 2), ("DarkElves", 11));
		_metadata.Enum("SharedModel.Meta.Heroes.Element", ("Magic", 1), ("Force", 2), ("Spirit", 3), ("Void", 4));
		_metadata.Enum(
			"SharedModel.Meta.Village.ObservatoryLocationId",
			("PotionKeeps", 1), ("IceGolemCave", 2), ("DragonsLair", 4), ("Hydra", 6), ("AllianceBoss", 7), ("Siege", 14));
		_metadata.Enum("SharedModel.Meta.Heroes.HeroMarker", ("None", 0), ("Favorite", 1));
		_metadata.Enum(
			"SharedModel.Meta.Skills.Visibility",
			("Visible", 0), ("HiddenOnHud", 1), ("HiddenOnHudWithVisualization", 2), ("HiddenOnHudVisibleForAl", 3), ("HiddenOnHudWithVisualisationVisibleForAI", 4));
		_metadata.Enum("SharedModel.Meta.DoubleAscend.User.DoubleAscendGrade", ("Stars1", 1), ("Stars2", 2), ("Stars3", 3), ("Stars4", 4), ("Stars5", 5), ("Stars6", 6));
		_metadata.Enum("SharedModel.Meta.DoubleAscend.Static.BlessingTypeId", ("Necromancy", 1101), ("TimeSlowdown", 1102));
		_metadata.Enum(
			"SharedModel.Meta.Artifacts.ArtifactKindId",
			("UnknownArtifact", 0), ("Helmet", 1), ("Chest", 2), ("Gloves", 3), ("Boots", 4), ("Weapon", 5), ("Shield", 6), ("Ring", 7), ("Cloak", 8), ("Banner", 9));
		_metadata.Enum("SharedModel.Meta.Artifacts.ArtifactRankId", ("Unknown", 0), ("One", 1), ("Two", 2), ("Three", 3), ("Four", 4), ("Five", 5), ("Six", 6));
		_metadata.Enum("SharedModel.Meta.ItemRarity", ("None", 0), ("Common", 1), ("Uncommon", 2), ("Rare", 3), ("Epic", 4), ("Legendary", 5), ("Mythical", 6));
		_metadata.Enum("SharedModel.Meta.Artifacts.Sets.ArtifactSetKindId", ("None", 0), ("Hp", 1), ("AttackPower", 2), ("Defense", 3), ("AttackSpeed", 4), ("GrowthByPiece", 9));
		_metadata.Enum(
			"SharedModel.Battle.Effects.StatKindId",
			("Health", 1), ("Attack", 2), ("Defence", 3), ("Speed", 4), ("Resistance", 5), ("Accuracy", 6), ("CriticalChance", 7), ("CriticalDamage", 8), ("CriticalHeal", 9), ("IgnoreDefence", 10));
		_metadata.Enum("SharedModel.Meta.Account.ResourceTypeId", ("Energy", 1), ("Silver", 2), ("Token", 3), ("Gem", 4), ("Meteor", 4000));
		_metadata.Enum("SharedModel.Meta.Shards.ShardTypeId", ("Mystery", 1), ("Ancient", 3), ("Legendary", 5), ("Void", 6), ("Mythical", 7));
		_metadata.Enum(
			"SharedModel.Meta.BlackMarket.BlackMarketItemId",
			("HeroXpBooster100P_1Day", 3001), ("SkillUpgradeItemRare", 5001), ("SkillUpgradeItemEpic", 5002), ("HeroRankUpItemGrade2", 6501), ("Carbon_Rank1", 19001), ("Carbon_Rank2", 19002));
		_metadata.Enum("SharedModel.Meta.Relics.StaticData.RelicRank", ("Rank1", 1), ("Rank2", 2), ("Rank3", 3), ("Rank4", 4), ("Rank5", 5), ("Rank6", 6));
		_metadata.Enum("SharedModel.Meta.Relics.StaticData.RelicStoneShapeKindId", ("Circle", 1), ("Triangle", 2), ("Square", 3), ("Diamond", 4), ("Pentagon", 5));
		_metadata.Enum(
			"SharedModel.Meta.Battle.Arena.ArenaLeagueId",
			("None", 0), ("BronzeI", 1), ("BronzeIV", 4), ("SilverIII", 13), ("GoldII", 22), ("Platinum", 30));
		_metadata.Enum(
			"SharedModel.Meta.LiveArena.LiveArenaLeagueId",
			("None", 0), ("BronzeI", 1), ("BronzeII", 2), ("SilverI", 11), ("SilverII", 12), ("GoldIV", 24), ("Platinum", 30));
		_metadata.Enum("SharedModel.Meta.Quests.QuestCategoryId", ("None", 0), ("Periodic", 3), ("Recommended", 7));
		_metadata.Enum("SharedModel.Meta.Quests.QuestStateId", ("Undefined", 0), ("New", 10), ("InProgress", 20), ("Completed", 30));
		_metadata.Enum("SharedModel.Meta.Quests.RecommendedQuestCategoryId", ("Dungeons", 1), ("Heroes", 5), ("Clan", 6));
		_metadata.Enum(
			"SharedModel.Meta.Quests.RecommendedQuestGroupId",
			("Undefined", 0), ("Group1", 1), ("Group2", 2), ("Group3", 3), ("Group4", 4), ("Group5", 5), ("Group6", 6), ("Group7", 7));
		_metadata.Enum("SharedModel.Meta.Quests.RecommendedQuestSectionId", ("Undefined", 0), ("ArbiterSection", 1), ("RamantuSection", 2));
		_metadata.Enum("SharedModel.Meta.Stages.AreaTypeId", ("Unknown", 0), ("Story", 1), ("Dungeon", 2), ("Arena", 3), ("AllianceBoss", 4), ("Fractions", 5), ("DoomTower", 7), ("CursedCity", 10));
		_metadata.Enum("SharedModel.Meta.Stages.DifficultyId", ("Normal", 1), ("Hard", 2), ("Brutal", 3), ("Insane", 4), ("None", 9));
		_metadata.Enum("SharedModel.Battle.Core.Result.BattleResultType", ("Victory", 1), ("Defeat", 2), ("Draw", 3));
		_metadata.Enum(
			"SharedModel.Meta.Heroes.HeroesAiPresetType",
			("GeneralPve", 1), ("Pvp", 2), ("Hydra", 3), ("Fractions", 4), ("DoomTower", 5), ("Chimera", 6), ("CooperationEventWorldBoss", 7), ("Siege", 8), ("IronTwins", 9), ("PotionKeeps", 10), ("ArtifactAscendAndMasteries", 11), ("EventDungeon", 12), ("ArtifactDungeons", 13));
		_metadata.Enum(
			"SharedModel.Meta.Stages.RegionTypeId",
			("InDevelopment", -1), ("Region1", 101), ("Region6", 106), ("DragonsLair", 206), ("Arena", 301), ("AllianceBoss", 401), ("Fraction_BannerLords", 501), ("Arena3x3", 601), ("DoomTower1", 701), ("DoomTower2", 702), ("DoomTower3", 703), ("CursedCityDistrict1", 1001), ("CursedCityMainBoss", 1005));
	}

	/// <summary>
	/// AppModel's static data manager, holding ClientStaticData: hero types by id, skill types by id, and the two
	/// localization tables, from string to string.
	/// </summary>
	private ulong LayOutTheStaticData(SyntheticHeroData heroData, SyntheticArtifactData artifactData, SyntheticMissionData missionData)
	{
		const string Table = "System.Collections.Generic.Dictionary`2<System.String, System.String>";
		var systemObject = _runtime.SystemObject;

		_ = Declare(
			"SharedModel.Common.Localization",
			"SharedLTextKey",
			systemObject,
			"System.Object",
			("Key", "System.String", StringTypeCode, 0x10),
			("DefaultValue", "System.String", StringTypeCode, 0x18));
		var battleStats = LayOutTheBattleStats(heroData);
		var heroForm = Declare(
			"SharedModel.Meta.Heroes",
			"HeroForm",
			systemObject,
			"System.Object",
			("Element", "SharedModel.Meta.Heroes.Element", ValueTypeTypeCode, 0x10),
			("BaseStats", BattleStats, ClassTypeCode, 0x18));
		var heroType = Declare(
			"SharedModel.Meta.Heroes",
			"HeroType",
			systemObject,
			"System.Object",
			("Id", "System.Int32", Int32TypeCode, 0x10),
			("Name", "SharedModel.Common.Localization.SharedLTextKey", ClassTypeCode, 0x18),
			("Fraction", "SharedModel.Meta.Heroes.HeroFraction", ValueTypeTypeCode, 0x20),
			("Rarity", "SharedModel.Meta.Heroes.HeroRarity", ValueTypeTypeCode, 0x24),
			("Forms", "SharedModel.Meta.Heroes.HeroForm[]", SingleDimensionArrayTypeCode, 0x28));
		var skillBonus = Declare("SharedModel.Meta.Skills", "SkillBonus", systemObject, "System.Object");
		var nullableSkillId = _runtime.Class(
			"System",
			"Nullable`1",
			_runtime.ValueType,
			new SyntheticField("hasValue", BooleanTypeCode, ObjectHeaderSize),
			new SyntheticField("value", Int32TypeCode, ObjectHeaderSize + 0x4));
		var skillType = _runtime.Class(
			"SharedModel.Meta.Skills",
			"SkillType",
			systemObject,
			new SyntheticField("Id", Int32TypeCode, 0x10),
			new SyntheticField("Name", ClassTypeCode, 0x18),
			new SyntheticField("Visibility", ValueTypeTypeCode, 0x20),
			new SyntheticField("SkillLevelBonuses", GenericInstanceTypeCode, 0x28),
			new SyntheticField("UseLevelOfSkillId", GenericInstanceTypeCode, 0x30, GenericClass: _runtime.GenericClass(nullableSkillId)));
		_metadata.Class(
			"SharedModel.Meta.Skills.SkillType",
			"System.Object",
			("Id", "System.Int32", false),
			("Name", "SharedModel.Common.Localization.SharedLTextKey", false),
			("Visibility", "SharedModel.Meta.Skills.Visibility", false),
			("SkillLevelBonuses", "System.Collections.Generic.List`1<SharedModel.Meta.Skills.SkillBonus>", false),
			("UseLevelOfSkillId", "System.Nullable`1<System.Int32>", false));
		var staticHeroData = Declare(
			"SharedModel.Meta.Heroes",
			"StaticHeroData",
			systemObject,
			"System.Object",
			("HeroTypeById", "System.Collections.Generic.Dictionary`2<System.Int32, SharedModel.Meta.Heroes.HeroType>", GenericInstanceTypeCode, 0x10),
			("PresetInfoByType", "System.Collections.Generic.Dictionary`2<SharedModel.Meta.Heroes.HeroesAiPresetType, SharedModel.Meta.Heroes.HeroesAiPresetInfo>", GenericInstanceTypeCode, 0x18));
		var staticSkillData = Declare(
			"SharedModel.Meta.Skills",
			"StaticSkillData",
			systemObject,
			"System.Object",
			("_skillTypeById", "System.Collections.Generic.Dictionary`2<System.Int32, SharedModel.Meta.Skills.SkillType>", GenericInstanceTypeCode, 0x10));
		var staticData = Declare(
			"SharedModel.Meta",
			"StaticData",
			systemObject,
			"System.Object",
			("HeroData", "SharedModel.Meta.Heroes.StaticHeroData", ClassTypeCode, 0x10),
			("SkillData", "SharedModel.Meta.Skills.StaticSkillData", ClassTypeCode, 0x18),
			("RelicData", "SharedModel.Meta.Relics.StaticData.StaticRelicData", ClassTypeCode, 0x40),
			("MasteryData", "SharedModel.Meta.Masteries.StaticMasteryData", ClassTypeCode, 0x48),
			("AcademyData", "SharedModel.Meta.Academy.Static.StaticAcademyData", ClassTypeCode, 0x50),
			("DoubleAscendData", "SharedModel.Meta.DoubleAscend.Static.StaticDoubleAscendData", ClassTypeCode, 0x58),
			("ArenaData", "SharedModel.Meta.Battle.Arena.StaticStandardArenaData", ClassTypeCode, 0x60),
			("QuestData", "SharedModel.Meta.Quests.Data.StaticQuestData", ClassTypeCode, 0x68),
			("LiveArenaData", "SharedModel.Meta.LiveArena.StaticLiveArenaData", ClassTypeCode, 0x70),
			("StageData", "SharedModel.Meta.Stages.StaticStageData", ClassTypeCode, 0x78));
		var clientStaticData = Declare(
			"SharedModel.Meta",
			"ClientStaticData",
			staticData,
			"SharedModel.Meta.StaticData",
			("StaticDataLocalization", Table, GenericInstanceTypeCode, 0x20),
			("ClientLocalization", Table, GenericInstanceTypeCode, 0x28),
			("ArtifactData", "SharedModel.Meta.Artifacts.StaticArtifactData", ClassTypeCode, 0x30),
			("VillageData", "SharedModel.Meta.Village.StaticVillageData", ClassTypeCode, 0x38));
		var manager = Declare(
			"Client.Model.Gameplay.StaticData",
			"ClientStaticDataManager",
			systemObject,
			"System.Object",
			("<StaticData>k__BackingField", "SharedModel.Meta.ClientStaticData", ClassTypeCode, 0x10));

		var forms = _runtime.ArrayClass(heroForm, "HeroForm", sizeof(ulong));
		var heroTypes = heroData.HeroTypes.Select(type =>
		{
			var heroTypeObject = _runtime.Object(heroType, 0x30);
			_heap.Int32(heroTypeObject + 0x10, type.Id);
			_heroTypes[type.Id] = heroTypeObject;
			_heap.Pointer(heroTypeObject + 0x18, Text(type.Name));
			_heap.Int32(heroTypeObject + 0x20, type.Fraction);
			_heap.Int32(heroTypeObject + 0x24, type.Rarity);
			_heap.Pointer(heroTypeObject + 0x28, _runtime.ReferenceArray(forms, [.. type.FormElements.Select((element, index) =>
			{
				var form = _runtime.Object(heroForm, 0x20);
				_heap.Int32(form + 0x10, element);
				var stats = index == 0 ? type.BaseStats : SyntheticBattleStats.OtherForm;
				_heap.Pointer(form + 0x18, stats is null ? 0 : BattleStatsObject(battleStats, stats));
				return form;
			})]));
			return ((ulong)type.Id, heroTypeObject);
		});
		var staticHeroDataObject = _runtime.Object(staticHeroData, 0x20);
		_heap.Pointer(staticHeroDataObject + 0x10, _runtime.Dictionary(_runtime.DictionaryType(Int32TypeCode, ClassTypeCode), [.. heroTypes]));
		_heap.Pointer(staticHeroDataObject + 0x18, PresetInfoByType(heroData));

		var skillBonuses = _runtime.ListType(skillBonus, "SkillBonus", sizeof(ulong));
		var skillTypes = heroData.SkillTypes.Select(type =>
		{
			var skillTypeObject = _runtime.Object(skillType, 0x38);
			_heap.Int32(skillTypeObject + 0x10, type.Id);
			_skillTypes[type.Id] = skillTypeObject;
			_heap.Pointer(skillTypeObject + 0x18, Text(type.Name));
			_heap.Int32(skillTypeObject + 0x20, type.Visibility);
			if (type.LevelBonuses is { } count)
			{
				_heap.Pointer(skillTypeObject + 0x28, _runtime.List(skillBonuses, [.. Enumerable.Range(0, count).Select(_ => _runtime.Object(skillBonus, 0x20))]));
			}

			if (type.UseLevelOfSkillId is { } borrowed)
			{
				_heap.Bytes(skillTypeObject + 0x30, [1]);
				_heap.Int32(skillTypeObject + 0x34, borrowed);
			}

			return ((ulong)type.Id, skillTypeObject);
		});
		var staticSkillDataObject = _runtime.Object(staticSkillData, 0x18);
		_heap.Pointer(staticSkillDataObject + 0x10, _runtime.Dictionary(_runtime.DictionaryType(Int32TypeCode, ClassTypeCode), [.. skillTypes]));

		var table = _runtime.DictionaryType(StringTypeCode, StringTypeCode);
		ulong Localization(IReadOnlyDictionary<string, string> texts) =>
			_runtime.Dictionary(table, [.. texts.Select(text => (_runtime.String(text.Key), _runtime.String(text.Value)))]);

		const string StatBonuses = "System.Collections.Generic.List`1<SharedModel.Meta.General.StatBonus>";
		var statBonus = Declare(
			"SharedModel.Meta.General",
			"StatBonus",
			systemObject,
			"System.Object",
			("StatKindId", "SharedModel.Battle.Effects.StatKindId", ValueTypeTypeCode, 0x10),
			("IsAbsolute", "System.Boolean", BooleanTypeCode, 0x14),
			("Value", Fixed, ValueTypeTypeCode, 0x18));
		var subSetInfo = Declare(
			"SharedModel.Meta.Artifacts.Sets",
			"ArtifactSubSetInfo",
			systemObject,
			"System.Object",
			("ArtifactCount", "System.Int32", Int32TypeCode, 0x10),
			("StatBonuses", StatBonuses, GenericInstanceTypeCode, 0x18));
		var setInfo = Declare(
			"SharedModel.Meta.Artifacts.Sets",
			"ArtifactSetInfo",
			systemObject,
			"System.Object",
			("ArtifactSetKindId", "SharedModel.Meta.Artifacts.Sets.ArtifactSetKindId", ValueTypeTypeCode, 0x10),
			("ArtifactCount", "System.Int32", Int32TypeCode, 0x14),
			("Name", "SharedModel.Common.Localization.SharedLTextKey", ClassTypeCode, 0x18),
			("StatBonus", "SharedModel.Meta.General.StatBonus", ClassTypeCode, 0x20),
			("SubSetInfos", "System.Collections.Generic.List`1<SharedModel.Meta.Artifacts.Sets.ArtifactSubSetInfo>", GenericInstanceTypeCode, 0x28),
			("StatBonuses", StatBonuses, GenericInstanceTypeCode, 0x30));
		var statBonuses = _runtime.ListType(statBonus, "StatBonus", sizeof(ulong));
		ulong StatBonusObject(SyntheticStatBonus bonus)
		{
			var bonusObject = _runtime.Object(statBonus, 0x20);
			_heap.Int32(bonusObject + 0x10, bonus.Stat);
			_heap.Bytes(bonusObject + 0x14, [Bool(bonus.Absolute)]);
			_heap.Int64(bonusObject + 0x18, bonus.Value);
			return bonusObject;
		}

		ulong StatBonusList(IReadOnlyList<SyntheticStatBonus> bonuses) => _runtime.List(statBonuses, [.. bonuses.Select(StatBonusObject)]);
		var staticArtifactData = Declare(
			"SharedModel.Meta.Artifacts",
			"StaticArtifactData",
			systemObject,
			"System.Object",
			("SetInfos", "System.Collections.Generic.List`1<SharedModel.Meta.Artifacts.Sets.ArtifactSetInfo>", GenericInstanceTypeCode, 0x10),
			("MaxArtifactsCount", "System.Int32", Int32TypeCode, 0x18));
		var staticArtifactDataObject = _runtime.Object(staticArtifactData, 0x20);
		_heap.Int32(staticArtifactDataObject + 0x18, artifactData.MaxArtifactsCount);
		_heap.Pointer(staticArtifactDataObject + 0x10, _runtime.List(_runtime.ListType(setInfo, "ArtifactSetInfo", sizeof(ulong)), [.. artifactData.Sets.Select(set =>
		{
			var setInfoObject = _runtime.Object(setInfo, 0x38);
			_heap.Int32(setInfoObject + 0x10, set.Kind);
			_heap.Int32(setInfoObject + 0x14, set.SubSets is null ? set.PiecesPerSet : 0);
			_heap.Pointer(setInfoObject + 0x18, Text(set.Name));
			_heap.Pointer(setInfoObject + 0x20, set.Bonus is { } bonus ? StatBonusObject(bonus) : 0);
			_heap.Pointer(setInfoObject + 0x30, StatBonusList(set.Bonuses));
			if (set.SubSets is { } subSets)
			{
				_heap.Pointer(setInfoObject + 0x28, _runtime.List(_runtime.ListType(subSetInfo, "ArtifactSubSetInfo", sizeof(ulong)), [.. subSets.Select(subSet =>
				{
					var subSetObject = _runtime.Object(subSetInfo, 0x20);
					_heap.Int32(subSetObject + 0x10, subSet.Pieces);
					_heap.Pointer(subSetObject + 0x18, StatBonusList(subSet.Bonuses));
					return subSetObject;
				})]));
			}

			return setInfoObject;
		})]));

		var clientStaticDataObject = _runtime.Object(clientStaticData, 0x80);
		_clientStaticData = clientStaticDataObject;
		_heap.Pointer(clientStaticDataObject + 0x10, staticHeroDataObject);
		_heap.Pointer(clientStaticDataObject + 0x18, staticSkillDataObject);
		_heap.Pointer(clientStaticDataObject + 0x20, Localization(heroData.StaticDataLocalization.Concat(missionData.Localization).ToDictionary()));
		_heap.Pointer(clientStaticDataObject + 0x28, Localization(heroData.ClientLocalization));
		_heap.Pointer(clientStaticDataObject + 0x30, staticArtifactDataObject);
		_heap.Pointer(clientStaticDataObject + 0x48, LayOutTheMasteries(heroData, statBonus));
		_heap.Pointer(clientStaticDataObject + 0x58, LayOutTheAwakening(heroData, statBonus));

		var managerObject = _runtime.Object(manager, 0x18);
		_heap.Pointer(managerObject + 0x10, clientStaticDataObject);
		return managerObject;
	}

	/// <summary>A SharedLTextKey holding the text's key and default text.</summary>
	private ulong Text(SyntheticText text)
	{
		var key = _runtime.Object(_runtime.RuntimeClass("SharedModel.Common.Localization.SharedLTextKey"), 0x20);
		_heap.Pointer(key + 0x10, _runtime.String(text.Key));
		_heap.Pointer(key + 0x18, _runtime.String(text.DefaultValue));
		return key;
	}

	/// <summary>The TypeInfo slot the binary keeps for a class, holding the runtime class as the IL2CPP runtime leaves it once it has set the class up.</summary>
	private void TypeInfoSlot(string fullName, ulong rva, ulong runtimeClass)
	{
		_metadata.TypeInfo(fullName, rva);
		_typeInfoSlots[fullName] = ImageBase + rva;
		_image.Pointer(ImageBase + rva, runtimeClass);
	}

	private static byte Bool(bool value) => value ? (byte)1 : (byte)0;

	/// <summary>A class of the game, declared alike in the runtime and in the metadata.</summary>
	private ulong Declare(string ns, string name, ulong parent, string? baseClass, params (string Name, string Type, byte TypeCode, int Offset)[] fields)
	{
		_metadata.Class($"{ns}.{name}", baseClass, [.. fields.Select(field => (field.Name, field.Type, false))]);
		return _runtime.Class(ns, name, parent, [.. fields.Select(field => new SyntheticField(field.Name, field.TypeCode, field.Offset))]);
	}

	private void Slot(string field, ulong slot, ulong value)
	{
		_heap.Pointer(slot, value);
		_slots[field] = slot;
	}
}
