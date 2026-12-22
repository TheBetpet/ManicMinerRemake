using ManicMiner.Shared;

namespace ManicMiner.Remake;

/// <summary>
/// Graphics, visual layouts, music and cavern definitions used by the game.
/// </summary>
public sealed class GameData
{
    static readonly byte[] EmptySprite = new byte[64];
    static readonly int[] GuardianFrames =
    {
        0, 8, 9, 13, 17, 21, 29, 30, 38, 46, 47, 55, 63, 71, 79, 83,
        87, 91, 99, 103, 107, 111, 119, 123, 131, 135, 139, 143, 147, 151, 81
    };
    byte[] _sprites = Array.Empty<byte>();
    byte[] _titleArt = Array.Empty<byte>();
    public byte[] Font { get; }
    /// <summary>The 8x8 tile graphics (16 bytes each).</summary>
    public byte[] Tiles { get; }
    public List<LevelData> Levels { get; }
    internal MusicScore Music { get; }
    internal VisualData Visuals { get; }

    GameData(byte[] font, byte[] tiles, List<LevelData> levels, MusicScore music, VisualData visuals)
    {
        Font = font; Tiles = tiles; Levels = levels; Music = music; Visuals = visuals;
    }

    public static GameData Load(string dir)
    {
        byte[] F(string n) => File.ReadAllBytes(Path.Combine(dir, n));
        byte[] font = F("font.bin");
        byte[] tiles = F("tiles.bin");
        byte[] sprites = F("sprites.bin");
        byte[] titleArt = F("title-sprites.bin");
        if (font.Length < 256 * 8 || tiles.Length == 0 || tiles.Length % 16 != 0 ||
            sprites.Length < 188 * 64 || titleArt.Length < 20 * 64)
            throw new InvalidDataException($"Graphics assets are incomplete or malformed: {dir}");
        var d = new GameData(font, tiles, LevelData.LoadOriginal(Path.Combine(dir, "levels.json")),
            MusicScore.Load(Path.Combine(dir, "music.json")),
            VisualData.Load(Path.Combine(dir, "visuals.json"), tiles.Length / 16));
        d._sprites = sprites;
        d._titleArt = titleArt;
        return d;
    }

    // ---- graphics ---------------------------------------------------------------------
    /// <summary>Willy's eight 16x16 frames (1..4 facing right, 5..8 facing left).</summary>
    public static int WillyFrame(int n) => 20 + n;
    public const int Blank = -1;
    public static int PortalFrame(int n) => 168 + n;
    public static int GuardianSet(int set) => GuardianFrames[set];
    public const int KongFrame = 81;
    public const int Switch1 = 40, Switch2 = 41;
    public const int FootA = 155, FootB = 23, FootC = 46;
    public ReadOnlySpan<byte> Sprite(int frame) =>
        frame == Blank ? EmptySprite : _sprites.AsSpan(frame * 64, 64);
    public ReadOnlySpan<byte> TileGfx(int tile) => Tiles.AsSpan(tile * 16, 16);
    public ReadOnlySpan<byte> TitleArt(int frame) => _titleArt.AsSpan(frame * 64, 64);
    public ReadOnlySpan<byte> TitleStripRow(int row) => _sprites.AsSpan((156 + row) * 64, 64);

    /// <summary>Pen colours (0..3 as bit patterns) used by guardians.</summary>
    public static int GuardianColour(int n) => ((n & 1) != 0 ? 0x0F : 0) | ((n & 2) != 0 ? 0xF0 : 0);
}
