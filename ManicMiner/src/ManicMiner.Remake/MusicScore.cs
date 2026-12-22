using System.Text.Json;

namespace ManicMiner.Remake;

internal readonly record struct TitleNote
{
    public required int Duration { get; init; }
    public required int FirstPeriod { get; init; }
    public required int SecondPeriod { get; init; }
}

internal readonly record struct CavernNote
{
    public required int Period { get; init; }
    public required int Duration { get; init; }
}

internal sealed class MusicScore
{
    public required TitleNote[] Title { get; init; }
    public required CavernNote[] Cavern { get; init; }

    public static MusicScore Load(string path)
    {
        var score = JsonSerializer.Deserialize<MusicScore>(File.ReadAllText(path))
            ?? throw new InvalidDataException($"Music score is empty: {path}");
        if (score.Title is not { Length: > 0 } || score.Cavern is not { Length: > 0 } ||
            score.Title.Any(n => n.Duration is < 0 or > 255 ||
                n.FirstPeriod is < 0 or > 510 || n.FirstPeriod % 2 != 0 ||
                n.SecondPeriod is < 0 or > 510 || n.SecondPeriod % 2 != 0) ||
            score.Cavern.Any(n => n.Duration is < 0 or > 255 || n.Period is < 0 or > 510))
            throw new InvalidDataException($"Music score contains invalid notes: {path}");
        return score;
    }
}
