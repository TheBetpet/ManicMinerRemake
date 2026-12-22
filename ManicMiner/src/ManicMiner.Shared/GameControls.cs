namespace ManicMiner.Shared;

/// <summary>Game actions held or pressed since the last input scan.</summary>
[Flags]
public enum GameControls
{
    None = 0,
    Left = 1,
    Right = 2,
    Jump = 4,
    Pause = 8,
    Confirm = 16,
    AlternateConfirm = 32,
    MusicGroupOne = 64,
    MusicGroupTwo = 128
}
