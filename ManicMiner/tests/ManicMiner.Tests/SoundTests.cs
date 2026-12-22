using ManicMiner.Shared;
using ManicMiner.Remake;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Xunit;

namespace ManicMiner.Tests;

public class SoundTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PausedGameRendersSilenceWithoutConsumingSound(bool capture)
    {
        using var game = TestAssets.TestPlay(0);
        game.Advance(100);
        game.Sound.Reset();
        if (capture) game.Sound.CaptureRate = 3000;
        game.Sound.Queue(SoundChannels.C, false, 0, 0, 256, 0, 15, 100);
        game.Tick();

        game.Controls = GameControls.Pause;
        game.LatchControls();
        game.Tick();
        var silent = Enumerable.Repeat((short)1, 10).ToArray();
        game.Sound.Render(silent, silent.Length, 3000);
        Assert.All(silent, sample => Assert.Equal(0, sample));

        game.Controls = GameControls.None;
        game.LatchControls();
        game.Tick();
        game.Controls = GameControls.Pause;
        game.LatchControls();
        game.Tick();
        var actual = new short[10];
        game.Sound.Render(actual, actual.Length, 3000);

        var expectedSound = new CpcSound();
        if (capture) expectedSound.CaptureRate = 3000;
        expectedSound.Queue(SoundChannels.C, false, 0, 0, 256, 0, 15, 100);
        expectedSound.Step(1.0 / MinerGame.TicksPerSecond);
        var expected = new short[10];
        expectedSound.Render(expected, expected.Length, 3000);
        Assert.Contains(actual, sample => sample != 0);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void SoundQueuesOnlyOnSelectedChannels()
    {
        var sound = new CpcSound();
        var effect = new SoundBlock { Channels = SoundChannels.A | SoundChannels.C, Period = 200, Vol = 6, Duration = 7 };
        effect.PlayOn(sound);
        Assert.Equal(3, sound.FreeSlots(SoundChannels.A));
        Assert.Equal(4, sound.FreeSlots(SoundChannels.B));
        Assert.Equal(3, sound.FreeSlots(SoundChannels.C));
    }

    [Fact]
    public void SoundSettingsAreIndependentBetweenGames()
    {
        var first = new Sfx();
        var second = new Sfx();
        first.Jump.Period = 42;
        Assert.Equal(200, second.Jump.Period);
    }

    [Fact]
    public void NoisePeriodControlsHowQuicklyNoiseChanges()
    {
        static int Changes(int period)
        {
            var sound = new CpcSound();
            sound.Queue(SoundChannels.C, false, 0, 0, 0, period, 15, 100);
            sound.Step(1.0 / 300);
            var samples = new short[4410];
            sound.Render(samples, samples.Length, 44100);
            return samples.Zip(samples.Skip(1), (a, b) => a != b ? 1 : 0).Sum();
        }

        Assert.True(Changes(3) > Changes(30));
    }

    [Fact]
    public void TonePeriodMatchesReferencePitch()
    {
        var sound = new CpcSound();
        sound.Queue(SoundChannels.A, false, 0, 0, 256, 0, 15, 200);
        sound.Step(1.0 / 300);
        var samples = new short[44100];
        sound.Render(samples, samples.Length, 44100);
        int crossings = samples.Zip(samples.Skip(1), (a, b) => (a < 0) != (b < 0) ? 1 : 0).Sum();
        Assert.InRange(crossings, 487, 489);
    }

    [Theory]
    [InlineData(true, "A0E8DBEEBE25D3CD764E7F29867860A3EEB770FE41CCA848645020563DAC3069")]
    [InlineData(false, "983BB908F3E96BF712C705E511A118D4EA0BE76776D4E330F9AEE592BC2764CE")]
    public void MusicPlaybackRemainsStable(bool title, string expected)
    {
        using var game = new MinerGame(TestAssets.Data) { TestLevel = title ? null : TestAssets.Data.Levels[0].Clone() };
        game.Sound.CaptureRate = 3000;
        game.Start();
        var samples = new short[2000];
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        for (int tick = 0; tick < (title ? 12000 : 6000); tick += 200)
        {
            game.Controls = !title && tick == 200 ? GameControls.Confirm : GameControls.None;
            game.LatchControls();
            game.Advance(200);
            game.Sound.Render(samples, samples.Length, 3000);
            var bytes = new byte[samples.Length * 2];
            for (int i = 0; i < samples.Length; i++)
            {
                bytes[i * 2] = (byte)samples[i];
                bytes[i * 2 + 1] = (byte)(samples[i] >> 8);
            }
            hash.AppendData(bytes);
        }
        Assert.Equal(expected, Convert.ToHexString(hash.GetHashAndReset()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MusicUsesTheLoadedScore(bool title)
    {
        string folder = Path.Combine(Path.GetTempPath(), $"manic-miner-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            foreach (string file in new[] { "font.bin", "tiles.bin", "sprites.bin", "title-sprites.bin" })
                File.Copy(Path.Combine(TestAssets.Folder, file), Path.Combine(folder, file));
            File.Copy(Path.Combine(TestAssets.Folder, "levels.json"), Path.Combine(folder, "levels.json"));
            File.Copy(Path.Combine(TestAssets.Folder, "visuals.json"), Path.Combine(folder, "visuals.json"));
            var score = JsonNode.Parse(File.ReadAllText(Path.Combine(TestAssets.Folder, "music.json")))!;
            if (title)
            {
                score["Title"]![0]!["FirstPeriod"] = 100;
                score["Title"]![0]!["SecondPeriod"] = 100;
            }
            else score["Cavern"]![0]!["Period"] = 100;
            File.WriteAllText(Path.Combine(folder, "music.json"), score.ToJsonString());

            using var original = new MinerGame(TestAssets.Data);
            using var modified = new MinerGame(GameData.Load(folder));
            if (!title)
            {
                original.TestLevel = TestAssets.Data.Levels[0].Clone();
                modified.TestLevel = TestAssets.Data.Levels[0].Clone();
            }
            original.Sound.CaptureRate = modified.Sound.CaptureRate = 3000;
            original.Start();
            modified.Start();
            if (!title)
            {
                original.Advance(200);
                modified.Advance(200);
                var discard = new short[2000];
                original.Sound.Render(discard, discard.Length, 3000);
                modified.Sound.Render(discard, discard.Length, 3000);
                original.Controls = modified.Controls = GameControls.Confirm;
                original.LatchControls();
                modified.LatchControls();
            }
            original.Advance(100);
            modified.Advance(100);
            var expected = new short[1000];
            var actual = new short[1000];
            original.Sound.Render(expected, expected.Length, 3000);
            modified.Sound.Render(actual, actual.Length, 3000);
            Assert.Contains(expected, sample => sample != 0);
            Assert.False(expected.SequenceEqual(actual));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void JumpSoundIsAudibleWhenWillyJumps()
    {
        using var g = TestAssets.TestPlay(0);
        g.Sound.CaptureRate = 44100;
        g.Advance(200);
        TestAssets.Hold(g, GameControls.Jump);
        var pcm = new short[44100 / 60];
        bool heard = false;
        for (int f = 0; f < 60 && !heard; f++)
        {
            g.LatchControls();
            g.Advance(5);
            g.Sound.Render(pcm, pcm.Length, 44100);
            heard = pcm.Any(s => s != 0);
        }
        Assert.True(heard);
    }
}
