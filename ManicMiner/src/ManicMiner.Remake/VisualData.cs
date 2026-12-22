using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ManicMiner.Remake;

internal sealed class VisualData
{
    public required int[] HudTiles { get; init; }
    public required int[] TitleTiles { get; init; }
    public required int[] HudColours { get; init; }
    public required int[] ConveyorA { get; init; }
    public required int[] ConveyorB { get; init; }
    public required int[] TitlePalette { get; init; }
    public required string ScrollText { get; init; }

    [JsonIgnore]
    public byte[] ScrollGlyphs { get; private set; } = Array.Empty<byte>();

    public static VisualData Load(string path, int tileCount)
    {
        var data = JsonSerializer.Deserialize<VisualData>(File.ReadAllText(path))
            ?? throw new InvalidDataException($"Visual data is empty: {path}");
        if (data.HudTiles is not { Length: > 0 } || data.TitleTiles is not { Length: > 0 } ||
            data.HudTiles.Any(i => i < 0 || i >= tileCount) ||
            data.TitleTiles.Any(i => i < 0 || i >= tileCount) ||
            data.HudColours is not { Length: > 0 } || data.HudColours.Any(c => c is < 1 or > 255) ||
            data.ConveyorA is not { Length: 8 } || data.ConveyorB is not { Length: 8 } ||
            data.ConveyorA.Any(c => c is < 0 or > 255) || data.ConveyorB.Any(c => c is < 0 or > 255) ||
            data.TitlePalette is not { Length: > 0 } || data.TitlePalette.Any(c => c is < 0 or > 31) ||
            data.ScrollText is not { Length: >= 32 } || data.ScrollText.Any(c => c > 255))
            throw new InvalidDataException($"Visual data contains invalid values: {path}");
        data.ScrollGlyphs = Encoding.Latin1.GetBytes(data.ScrollText);
        return data;
    }
}
