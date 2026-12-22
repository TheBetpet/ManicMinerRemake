using ManicMiner.Shared;

namespace ManicMiner.Remake;

/// <summary>Settings for one synthesised sound.</summary>
public sealed class SoundBlock
{
    public SoundChannels Channels;
    public bool Flush;
    public byte AmpEnv, ToneEnv, Noise, Vol;
    public int Period, Duration;

    public void PlayOn(CpcSound s) =>
        s.Queue(Channels, Flush, AmpEnv, ToneEnv, Period, Noise, Vol, unchecked((short)Duration));
}

/// <summary>Sound effects and music settings used by the game.</summary>
public sealed class Sfx
{
    public readonly SoundBlock Note, Kong, TitleA, TitleB, Skylab, Collect, Death, SolarHit, GameOver, Portal, Jump;

    public Sfx()
    {
        Note = new() { Channels = SoundChannels.A, AmpEnv = 1, Vol = 5 };
        Kong = new() { Channels = SoundChannels.C, Flush = true, ToneEnv = 1, Period = 50, Vol = 15, Duration = 255 };
        TitleA = new() { Channels = SoundChannels.A, Vol = 15 };
        TitleB = new() { Channels = SoundChannels.C, Vol = 15 };
        Skylab = new() { Channels = SoundChannels.C, Flush = true, AmpEnv = 2, Noise = 15, Vol = 15 };
        Collect = new() { Channels = SoundChannels.B, Flush = true, AmpEnv = 3, Period = 20, Vol = 15 };
        Death = new() { Channels = SoundChannels.C, Flush = true, AmpEnv = 4, ToneEnv = 3, Period = 5, Vol = 15, Duration = 10 };
        SolarHit = new() { Channels = SoundChannels.C, Noise = 7, Vol = 15, Duration = 20 };
        GameOver = new() { Channels = SoundChannels.C, ToneEnv = 2, Period = 255, Vol = 15, Duration = 200 };
        Portal = new() { Channels = SoundChannels.C, Flush = true, ToneEnv = 1, Period = 256, Vol = 15, Duration = 511 };
        Jump = new() { Channels = SoundChannels.B, Period = 200, Vol = 15, Duration = 1 };
    }

    /// <summary>Install the amplitude/tone envelopes the sound blocks refer to.</summary>
    public static void DefineEnvelopes(CpcSound s)
    {
        s.DefineAmpEnvelope(1, new(5, 2, 1), new(15, -1, 8));
        s.DefineAmpEnvelope(2, new EnvelopeSection(15, -1, 16));
        s.DefineAmpEnvelope(3, new EnvelopeSection(15, -1, 4));
        s.DefineAmpEnvelope(4, new EnvelopeSection(5, -1, 2));
        s.DefineToneEnvelope(1, new EnvelopeSection(239, 1, 4));
        s.DefineToneEnvelope(2, new EnvelopeSection(200, -1, 1));
        s.DefineToneEnvelope(3, new EnvelopeSection(10, 5, 1));
    }
}
