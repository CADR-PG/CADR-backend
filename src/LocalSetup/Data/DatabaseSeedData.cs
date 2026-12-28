using LocalSetup.Seeders;
using Shared.ValueObjects;
using System.Globalization;

namespace LocalSetup.Data;

internal sealed class DatabaseSeedData
{
	private const string Password = "TestPassword123!";
	private const int StudyCount = 20;

	private static readonly AccountLocalData Alice = new(
		SeedId("00000000", 1), "alice@example.com", Confirmed: true,
		"Gdańsk", "192.0.2.1", 54.352, 18.6466);
	private static readonly AccountLocalData Bob = new(
		SeedId("00000000", 2), "bob@example.com", Confirmed: false,
		"Warszawa", "192.0.2.2", 52.2297, 21.0122);
	private static readonly AccountLocalData Charlie = new(
		SeedId("00000000", 3), "charlie@example.com", Confirmed: true,
		"Kraków", "192.0.2.3", 50.0647, 19.945);
	private static readonly AccountLocalData Diana = new(
		SeedId("00000000", 4), "diana@example.com", Confirmed: true,
		"Poznań", "192.0.2.4", 52.4064, 16.9252);

	private static readonly AssetLocalData CopperScene = new(SeedId("11000000", 1), "Scenes/Copper.scene", "application/json");
	private static readonly AssetLocalData Tiles = new(SeedId("11000000", 2), "Textures/Tiles.png", "image/png");
	private static readonly AssetLocalData SkylineScene = new(SeedId("11000000", 3), "Scenes/Skyline.scene", "application/json");

	private static readonly ProjectLocalData CopperCube = new(
		SeedId("10000000", 1), Charlie.Id, "Copper Cube", "A simple cube and camera.",
		CopperScene, [CopperScene, Tiles]);
	private static readonly ProjectLocalData Skyline = new(
		SeedId("10000000", 2), Alice.Id, "Skyline", "An evening skyline made of boxes.",
		SkylineScene, [SkylineScene]);

	public UsersLocalData Accounts { get; }
	public IReadOnlyList<ProjectLocalData> Projects { get; }
	public IReadOnlyList<GameLocalData> Games { get; }

	public CommunityLocalData Community { get; } = new(
		User: Alice.Id,
		Friend: Charlie.Id,
		Inviter: Diana.Id,
		Greeting: "Have you tried Copper Cube?",
		Reply: "Yes! Check your library.",
		Avatars:
		[
			new(Alice.Id, "Avatars/alice.webp", "image/webp"),
			new(Charlie.Id, "Avatars/charlie.webp", "image/webp")
		]);

	public DatabaseSeedData()
	{
		List<AccountLocalData> accounts = [Alice, Bob, Charlie, Diana];
		List<ProjectLocalData> projects =
		[
			new(SeedId("10000000", 0), Alice.Id, "Sandbox", "An empty workspace.", null, []),
			CopperCube,
			Skyline
		];
		List<GameLocalData> games =
		[
			CreateGame(1, CopperCube, "Puzzle", reader: Alice.Id),
			CreateGame(2, Skyline, "Simulation", reader: null)
		];

		// Extra projects exercise pagination. Each study owns its scene so edits stay independent.
		for (var index = 1; index <= StudyCount; index++)
		{
			var label = index.ToString("D2", CultureInfo.InvariantCulture);
			var author = new AccountLocalData(
				SeedId("01000000", index), $"creator{label}@example.com", Confirmed: true,
				"Poznań", $"192.0.2.1{label}", 52.4064, 16.9252);

			var (template, genre) = index % 2 == 0 ? (Skyline, "Simulation") : (CopperCube, "Puzzle");
			var studyNumber = 100 + index;
			var scene = MainScene(template) with { Id = SeedId("11000000", studyNumber) };
			var project = new ProjectLocalData(
				SeedId("10000000", studyNumber), author.Id, $"{template.Name} Study {label}",
				template.Description, scene, [scene]);

			accounts.Add(author);
			projects.Add(project);
			games.Add(CreateGame(studyNumber, project, genre, reader: Alice.Id));
		}

		Accounts = new UsersLocalData(Password, accounts.AsReadOnly());
		Projects = projects.AsReadOnly();
		Games = games.AsReadOnly();
	}

	// Keep IDs stable across runs: the prefix identifies the kind of record, the number identifies the sample.
	private static Guid SeedId(string prefix, int number) =>
		Guid.Parse(FormattableString.Invariant($"{prefix}-0000-0000-0000-{number:D12}"));

	private static GameLocalData CreateGame(int number, ProjectLocalData project, string genre, UserId? reader) => new(
		Id: SeedId("20000000", number),
		VersionId: SeedId("21000000", number),
		ProjectId: project.Id,
		SceneId: MainScene(project).Id,
		Author: project.Owner,
		Title: project.Name,
		Description: project.Description,
		Genre: genre,
		Reader: reader,
		Assets: project.Assets);

	private static AssetLocalData MainScene(ProjectLocalData project) =>
		project.Scene ?? throw new InvalidOperationException($"Project '{project.Name}' needs a scene to publish a game.");
}
