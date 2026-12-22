using ManicMiner.Shared;
using ManicMiner.Remake;

namespace ManicMiner.Tests;

static class TestAssets
{
    public static readonly string Folder = Find();
    public static readonly GameData Data = GameData.Load(Folder);

    static string Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            string p = Path.Combine(d.FullName, "Assets");
            if (File.Exists(Path.Combine(p, "levels.json"))) return p;
        }
        throw new DirectoryNotFoundException("Assets folder not found above " + AppContext.BaseDirectory);
    }

    public static void Hold(MinerGame g, GameControls controls) => g.Controls = controls;

    public static MinerGame TestPlay(int level)
    {
        var g = new MinerGame(Data) { TestLevel = Data.Levels[level].Clone() };
        g.Start();
        return g;
    }

    public static byte[] Snapshot(MinerGame g) => g.Screen.Pixels.ToArray();
}
