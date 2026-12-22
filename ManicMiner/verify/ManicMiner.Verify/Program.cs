using System.Text;
using ManicMiner.Shared;
using ManicMiner.Remake;

string root = args.Length > 0 ? args[0] : "../../..";
string mode = args.Length > 1 ? args[1] : "all";
var data = GameData.Load(Path.Combine(root, "Assets"));

if (mode is not ("all" or "smoke" or "preview" or "pack"))
{
    Console.Error.WriteLine("Choose all, smoke, preview, or pack.");
    return 2;
}

if (mode is "all" or "smoke")
{
    for (int level = 0; level < data.Levels.Count; level++)
    {
        using var game = new MinerGame(data) { TestLevel = data.Levels[level].Clone() };
        game.Start();
        var random = new Random(level);
        for (int tick = 0; tick < 3000 && !game.TestPlayEnded; tick++)
        {
            if (tick % 20 == 0) game.Controls = (GameControls)random.Next(8);
            game.LatchControls();
            game.Tick();
        }
        var pixels = new uint[Cpc.Width * Cpc.Height];
        game.RenderScreen(pixels);
        if (pixels.Any(pixel => (pixel >> 24) != 255))
            throw new InvalidDataException($"Cavern {level + 1} produced an incomplete frame.");
        Console.WriteLine($"Cavern {level + 1}: OK");
    }
}

if (mode is "all" or "pack")
{
    var pack = new ExpansionPack { Name = "Test Pack", Levels = data.Levels.Skip(3).Take(4).Select(l => l.Clone()).ToList() };
    string path = Path.Combine(Path.GetTempPath(), $"manic-miner-{Guid.NewGuid():N}{ExpansionPack.Extension}");
    try
    {
        pack.Save(path);
        var loaded = ExpansionPack.Load(path);
        if (loaded.Name != pack.Name || loaded.Levels.Count != pack.Levels.Count ||
            loaded.Levels.Where((level, index) => level.ToJson() != pack.Levels[index].ToJson()).Any())
            throw new InvalidDataException("Expansion pack round-trip failed.");
        Console.WriteLine("Expansion pack: OK");
    }
    finally
    {
        File.Delete(path);
    }
}

if (mode == "preview")
{
    string folder = Path.Combine(Path.GetTempPath(), "ManicMinerPreviews");
    Directory.CreateDirectory(folder);
    using var game = new MinerGame(data);
    var pixels = new uint[Cpc.Width * Cpc.Height];
    for (int i = 0; i < data.Levels.Count; i++)
    {
        game.RenderPreview(data.Levels[i], pixels);
        string path = Path.Combine(folder, $"cavern-{i + 1:D2}.ppm");
        using var file = File.Create(path);
        file.Write(Encoding.ASCII.GetBytes($"P6\n{Cpc.Width} {Cpc.Height}\n255\n"));
        foreach (uint pixel in pixels)
        {
            file.WriteByte((byte)(pixel >> 16));
            file.WriteByte((byte)(pixel >> 8));
            file.WriteByte((byte)pixel);
        }
    }
    Console.WriteLine($"Previews written to {folder}");
}
return 0;
