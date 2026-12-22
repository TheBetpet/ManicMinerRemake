using ManicMiner.Shared;
using ManicMiner.Remake;
using Xunit;

namespace ManicMiner.Tests;

public class GameTests
{
    static void Run(MinerGame g, int ticks, GameControls? controls = null)
    {
        for (int t = 0; t < ticks; t++)
        {
            if (controls.HasValue) TestAssets.Hold(g, controls.Value);
            g.LatchControls();
            g.Tick();
        }
    }

    [Fact]
    public void GameStartsOnTheTitleScreen()
    {
        using var g = new MinerGame(TestAssets.Data);
        g.Start();
        g.Advance(40);
        Assert.True(g.Running);
        Assert.True(g.ScreenOn);
        Assert.Contains(g.Screen.Pixels.ToArray(), b => b != 0);
    }

    [Fact]
    public void TickAdvancesTime()
    {
        using var g = new MinerGame(TestAssets.Data);
        g.Start();
        g.Advance(10);
        Assert.Equal(10, g.Time);
    }

    [Fact]
    public void TestPlayShowsTheCavern()
    {
        using var g = TestAssets.TestPlay(0);
        g.Advance(100);
        Assert.True(g.ScreenOn);
        Assert.False(g.TestPlayEnded);
        Assert.Equal(TestAssets.Data.Levels[0].Border, g.BorderInk);
    }

    [Fact]
    public void LevelStartedCallbackReportsTheIndex()
    {
        using var g = TestAssets.TestPlay(3);
        int seen = -1;
        g.LevelStarted = i => seen = i;
        g.Advance(100);
        Assert.Equal(0, seen);      // test play always runs a single-cavern list
    }

    [Fact]
    public void CompletingACampaignAdvancesThroughEveryCavernAndLoops()
    {
        var levels = TestAssets.Data.Levels.Select(original =>
        {
            var level = original.Clone();
            foreach (var row in level.Layout) Array.Clear(row);
            level.Layout[8][5] = level.Layout[8][6] = 5;
            level.Guardians.Clear();
            level.Special = SpecialHandler.None;
            level.WillyX = level.PortalX = 20;
            level.WillyY = 48;
            level.PortalY = 96;
            level.Air = 2;
            return level;
        }).ToList();
        using var game = new MinerGame(TestAssets.Data, levels);
        var started = new List<int>();
        game.LevelStarted = started.Add;
        game.Start();
        for (int tick = 0; tick < 10000 && started.Count < levels.Count + 1; tick++)
        {
            game.Controls = started.Count == 0 ? GameControls.Confirm : GameControls.None;
            game.LatchControls();
            game.Tick();
        }

        Assert.Equal(Enumerable.Range(0, levels.Count).Append(0), started);
    }

    [Fact]
    public void AirBonusAwardsTwoHundredPointsPerSecond()
    {
        var level = TestAssets.Data.Levels[0].Clone();
        foreach (var row in level.Layout) Array.Clear(row);
        level.Layout[8][5] = level.Layout[8][6] = 5;
        level.Guardians.Clear();
        level.Special = SpecialHandler.None;
        level.WillyX = level.PortalX = 20;
        level.WillyY = 48;
        level.PortalY = 96;
        level.Air = 223;
        using var game = new MinerGame(TestAssets.Data) { TestLevel = level };
        game.Start();
        game.Advance(MinerGame.TicksPerSecond);

        var expected = new Screen(TestAssets.Data.Font);
        expected.TextAt("000200"u8, 52, 169, 0);
        static byte[] Score(Screen screen) => Enumerable.Range(169, 8)
            .SelectMany(y => Enumerable.Range(52, 12).Select(x => screen.GetByte(x, y))).ToArray();
        Assert.Equal(Score(expected), Score(game.Screen));
    }

    [Fact]
    public void GameOverSequenceMatchesTheRecordedDuration()
    {
        var level = TestAssets.Data.Levels[0].Clone();
        foreach (var row in level.Layout) Array.Clear(row);
        level.Layout[0][31] = 2;
        level.Layout[14][0] = level.Layout[14][1] = 5;
        level.Guardians.Clear();
        level.Special = SpecialHandler.None;
        level.WillyX = 0;
        level.WillyY = 96;
        level.Air = 1;
        using var game = new MinerGame(TestAssets.Data, new[] { level });
        bool started = false;
        game.LevelStarted = _ => started = true;
        game.Start();
        var expected = new Screen(TestAssets.Data.Font);
        expected.TextAt("GAME"u8, 17, 56, 0x0F);
        static byte[] Word(Screen screen) => Enumerable.Range(56, 8)
            .SelectMany(y => Enumerable.Range(17, 8).Select(x => screen.GetByte(x, y))).ToArray();
        var gameOverWord = Word(expected);

        for (int tick = 0; tick < 10000 && !Word(game.Screen).SequenceEqual(gameOverWord); tick++)
        {
            game.Controls = started ? GameControls.None : GameControls.Confirm;
            game.LatchControls();
            game.Tick();
        }
        Assert.Equal(gameOverWord, Word(game.Screen));
        int elapsed = 0;
        while (elapsed < 1500 && Word(game.Screen).SequenceEqual(gameOverWord))
        {
            game.Tick();
            elapsed++;
        }

        Assert.InRange(elapsed, 1275, 1285);
    }

    [Fact]
    public void SameInputGivesTheSameScreen()
    {
        byte[] Play()
        {
            using var g = TestAssets.TestPlay(1);
            for (int t = 0; t < 1500; t++)
            {
                if (t % 100 == 0) TestAssets.Hold(g, (t / 100) % 2 == 0 ? GameControls.Right : GameControls.Jump);
                g.LatchControls(); g.Tick();
            }
            return TestAssets.Snapshot(g);
        }
        Assert.Equal(Play(), Play());
    }

    [Fact]
    public void HoldingRightMovesWilly()
    {
        using var g = TestAssets.TestPlay(0);
        g.Advance(200);
        var before = TestAssets.Snapshot(g);
        Run(g, 150, GameControls.Right);
        Assert.NotEqual(before, TestAssets.Snapshot(g));
    }

    [Fact]
    public void ShortControlPressIsRetainedUntilTheNextScan()
    {
        using var pressed = TestAssets.TestPlay(0);
        using var untouched = TestAssets.TestPlay(0);
        pressed.Advance(200);
        untouched.Advance(200);
        pressed.Controls = GameControls.Right;
        pressed.LatchControls();
        pressed.Controls = GameControls.None;
        pressed.Advance(50);
        untouched.Advance(50);
        Assert.NotEqual(TestAssets.Snapshot(untouched), TestAssets.Snapshot(pressed));
    }

    [Fact]
    public void PauseAndResumeTakeEffectOnTheNextTick()
    {
        using var game = TestAssets.TestPlay(0);
        game.Advance(100);
        long time = game.Time;
        var screen = TestAssets.Snapshot(game);
        game.Controls = GameControls.Pause;
        game.LatchControls();
        game.Tick();
        game.Advance(300);
        Assert.True(game.IsPaused);
        Assert.Equal(time, game.Time);
        Assert.Equal(screen, TestAssets.Snapshot(game));

        game.Controls = GameControls.None;
        game.LatchControls();
        game.Tick();
        Assert.Equal(time, game.Time);
        game.Controls = GameControls.Pause;
        game.LatchControls();
        game.Tick();
        Assert.False(game.IsPaused);
        Assert.Equal(time + 1, game.Time);
        game.Advance(30);
        Assert.Equal(time + 31, game.Time);
    }

    [Fact]
    public void PauseAcceptsShortPressesAndMovementResumesWithoutRetriggeringAHeldPause()
    {
        using var game = TestAssets.TestPlay(0);
        game.Advance(100);
        long time = game.Time;
        game.Controls = GameControls.Pause | GameControls.Right;
        game.LatchControls();
        game.Controls = GameControls.Pause;
        game.LatchControls();
        game.Tick();
        game.Advance(50);
        Assert.Equal(time, game.Time);

        game.Controls = GameControls.Pause | GameControls.Right;
        game.LatchControls();
        game.Controls = GameControls.Pause;
        game.LatchControls();
        game.Tick();
        game.Advance(30);
        Assert.Equal(time + 31, game.Time);
    }

    [Fact]
    public void ShortPauseTapsAreNotLostBetweenTicks()
    {
        using var game = TestAssets.TestPlay(0);
        game.Advance(100);
        long time = game.Time;
        void TapPause()
        {
            game.Controls = GameControls.Pause;
            game.LatchControls();
            game.Controls = GameControls.None;
            game.LatchControls();
            game.Tick();
        }

        TapPause();
        Assert.Equal(time, game.Time);
        TapPause();
        Assert.Equal(time + 1, game.Time);
    }

    [Fact]
    public void PausingFreezesSoundProgress()
    {
        using var game = TestAssets.TestPlay(0);
        game.Advance(100);
        game.Sound.Reset();
        game.Sound.Queue(SoundChannels.C, false, 0, 0, 256, 0, 10, 10);
        game.Tick();
        Assert.True(game.Sound.IsPlaying(SoundChannels.C));

        game.Controls = GameControls.Pause;
        game.LatchControls();
        game.Tick();
        game.Advance(100);
        Assert.True(game.Sound.IsPlaying(SoundChannels.C));

        game.Controls = GameControls.None;
        game.LatchControls();
        game.Tick();
        game.Controls = GameControls.Pause;
        game.LatchControls();
        game.Tick();
        game.Advance(40);
        Assert.False(game.Sound.IsPlaying(SoundChannels.C));
    }

    [Fact]
    public void EscapeCanExitWhilePaused()
    {
        using var game = TestAssets.TestPlay(0);
        game.Advance(100);
        game.Controls = GameControls.Pause;
        game.LatchControls();
        game.Tick();
        Assert.True(game.IsPaused);
        game.Controls = GameControls.None;
        game.EscKey = true;
        game.Advance(50);
        Assert.False(game.IsPaused);
        Assert.True(game.TestPlayEnded);
    }

    [Fact]
    public void WillyDoesNotMoveWithoutInput()
    {
        using var g = TestAssets.TestPlay(0);
        g.Advance(200);
        // only the conveyor, items, guardians and air animate; Willy's own rows must stay put
        var l = TestAssets.Data.Levels[0];
        int xb = (l.WillyX >> 2) * 2;
        byte[] Row(int y) => Enumerable.Range(0, 4).Select(i => g.Screen.GetByte(xb + i, y)).ToArray();
        var a = Row(l.WillyY + 8);
        Run(g, 200);
        Assert.Equal(a, Row(l.WillyY + 8));
    }

    [Fact]
    public void JumpingChangesTheScreenAndThenWillyLands()
    {
        using var g = TestAssets.TestPlay(0);
        g.Advance(200);
        var start = TestAssets.Snapshot(g);
        Run(g, 25 * 6, GameControls.Jump);
        Assert.NotEqual(start, TestAssets.Snapshot(g));
        Run(g, 25 * 40);                      // let him land
        Assert.True(g.Running);
        Assert.False(g.TestPlayEnded);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void JumpWorksWithSupportUnderEitherFoot(bool leftFootSupported, bool rightFootSupported)
    {
        var level = TestAssets.Data.Levels[0].Clone();
        foreach (var row in level.Layout) Array.Clear(row);
        level.Layout[0][0] = 2;
        if (leftFootSupported) level.Layout[8][5] = 5;
        if (rightFootSupported) level.Layout[8][6] = 5;
        level.Guardians.Clear();
        level.Special = SpecialHandler.None;
        level.WillyX = 20;
        level.WillyY = 48;
        using var jumping = new MinerGame(TestAssets.Data) { TestLevel = level };
        using var stationary = new MinerGame(TestAssets.Data) { TestLevel = level.Clone() };
        jumping.Start();
        stationary.Start();
        jumping.Advance(75);
        stationary.Advance(75);

        Run(jumping, 25, GameControls.Jump);
        stationary.Advance(25);
        Assert.NotEqual(TestAssets.Snapshot(stationary), TestAssets.Snapshot(jumping));
    }

    [Fact]
    public void AirSupplyRunsOut_EndingTestPlayEventually()
    {
        var l = TestAssets.Data.Levels[0].Clone();
        l.Air = 10;                           // a tiny air supply: three lives run out quickly
        using var g = new MinerGame(TestAssets.Data) { TestLevel = l };
        g.Start();
        Run(g, 12000);
        Assert.True(g.TestPlayEnded);
    }

    [Fact]
    public void EscapeQuitsTestPlay()
    {
        using var g = TestAssets.TestPlay(0);
        g.Advance(200);
        g.EscKey = true;
        g.Advance(100);
        Assert.True(g.TestPlayEnded);
    }

    [Fact]
    public void EveryOriginalCavernSurvivesRandomPlay()
    {
        for (int i = 0; i < TestAssets.Data.Levels.Count; i++)
        {
            using var g = TestAssets.TestPlay(i);
            var rng = new Random(i);
            for (int t = 0; t < 3000; t++)
            {
                if (t % 20 == 0) g.Controls = (GameControls)rng.Next(256);
                g.LatchControls(); g.Tick();
            }
        }
    }

    [Fact]
    public void SolarBeamConsumesAirWhenWillyCrossesIt()
    {
        var level = TestAssets.Data.Levels[18].Clone();
        foreach (var row in level.Layout) Array.Clear(row);
        Array.Fill(level.Layout[15], 5);
        level.Layout[0][0] = 2;
        level.Guardians.Clear();
        level.WillyX = 92;
        level.WillyY = 16;
        var withoutBeam = level.Clone();
        withoutBeam.Special = SpecialHandler.None;
        using var withBeam = new MinerGame(TestAssets.Data) { TestLevel = level };
        using var control = new MinerGame(TestAssets.Data) { TestLevel = withoutBeam };
        withBeam.Start();
        control.Start();
        withBeam.Advance(1000);
        control.Advance(1000);
        byte[] AirBar(MinerGame game) => Enumerable.Range(8, 56).Select(x => game.Screen.GetByte(x, 146)).ToArray();
        Assert.NotEqual(AirBar(control), AirBar(withBeam));
    }

    [Fact]
    public void SolarBeamCanReachTheEdgeOfAnOpenCavern()
    {
        var level = TestAssets.Data.Levels[18].Clone();
        foreach (var row in level.Layout) Array.Clear(row);
        level.Layout[0][31] = 2;
        level.Guardians.Clear();
        level.WillyX = 0;
        level.WillyY = 0;
        using var game = new MinerGame(TestAssets.Data) { TestLevel = level };
        game.Start();
        game.Advance(200);
        Assert.False(game.TestPlayEnded);
    }

    [Fact]
    public void KongSwitchRemovesItsBarrier()
    {
        var level = TestAssets.Data.Levels[7].Clone();
        foreach (var row in level.Layout) Array.Clear(row);
        level.Layout[0][6] = 10;
        level.Layout[0][31] = 2;
        level.Layout[2][6] = level.Layout[2][7] = 5;
        level.Layout[11][17] = level.Layout[12][17] = 5;
        level.Guardians.Clear();
        level.WillyX = 24;
        level.WillyY = 0;
        var withoutKong = level.Clone();
        withoutKong.Special = SpecialHandler.None;
        using var withKong = new MinerGame(TestAssets.Data) { TestLevel = level };
        using var control = new MinerGame(TestAssets.Data) { TestLevel = withoutKong };
        withKong.Start();
        control.Start();
        withKong.Advance(600);
        control.Advance(600);

        static byte[] Barrier(MinerGame game) => Enumerable.Range(88, 16)
            .SelectMany(y => new[] { game.Screen.GetByte(34, y), game.Screen.GetByte(35, y) }).ToArray();
        Assert.All(Barrier(withKong), b => Assert.Equal(0, b));
        Assert.Contains(Barrier(control), b => b != 0);
    }

    [Fact]
    public void EugeneDescendsAfterAllItemsAreCollected()
    {
        var level = TestAssets.Data.Levels[4].Clone();
        foreach (var row in level.Layout) Array.Clear(row);
        Array.Fill(level.Layout[15], 5);
        level.Guardians.RemoveRange(1, level.Guardians.Count - 1);
        var eugene = level.Guardians[0];
        eugene.X = 80;
        eugene.Y = 40;
        eugene.Steps = 1;
        eugene.Reload = 85;
        level.WillyX = 4;
        level.WillyY = 104;
        var withItem = level.Clone();
        withItem.Layout[0][0] = 2;
        using var cleared = new MinerGame(TestAssets.Data) { TestLevel = level };
        using var waiting = new MinerGame(TestAssets.Data) { TestLevel = withItem };
        cleared.Start();
        waiting.Start();
        cleared.Advance(300);
        waiting.Advance(300);

        static byte[] EugeneArea(MinerGame game) => Enumerable.Range(48, 16)
            .SelectMany(y => Enumerable.Range(40, 4).Select(x => game.Screen.GetByte(x, y))).ToArray();
        Assert.Contains(EugeneArea(cleared), b => b != 0);
        Assert.All(EugeneArea(waiting), b => Assert.Equal(0, b));
    }

    [Fact]
    public void SkylabRelocatesAndDropsAfterLanding()
    {
        var level = TestAssets.Data.Levels[13].Clone();
        foreach (var row in level.Layout) Array.Clear(row);
        Array.Fill(level.Layout[15], 5);
        level.Layout[0][0] = 2;
        level.Guardians.RemoveRange(1, level.Guardians.Count - 1);
        var skylab = level.Guardians[0];
        skylab.X = 100;
        skylab.Y = 20;
        skylab.Steps = 2;
        skylab.Reload = 19;
        skylab.Velocity = 1;
        level.WillyX = 112;
        level.WillyY = 104;
        var withoutSkylab = level.Clone();
        withoutSkylab.Special = SpecialHandler.None;
        using var active = new MinerGame(TestAssets.Data) { TestLevel = level };
        using var control = new MinerGame(TestAssets.Data) { TestLevel = withoutSkylab };
        active.Start();
        control.Start();
        active.Advance(201);
        control.Advance(201);

        static byte[] DropArea(MinerGame game) => Enumerable.Range(8, 16)
            .SelectMany(y => Enumerable.Range(2, 4).Select(x => game.Screen.GetByte(x, y))).ToArray();
        Assert.Contains(DropArea(active), b => b != 0);
        Assert.All(DropArea(control), b => Assert.Equal(0, b));
    }

    [Fact]
    public void FinalBarrierReversesItsConveyor()
    {
        var level = TestAssets.Data.Levels[19].Clone();
        foreach (var row in level.Layout) Array.Clear(row);
        Array.Fill(level.Layout[10], 7);
        level.Layout[0][0] = 2;
        level.Guardians.Clear();
        level.WillyX = 64;
        level.WillyY = 64;
        var fixedConveyor = level.Clone();
        fixedConveyor.Special = SpecialHandler.None;
        using var reversing = new MinerGame(TestAssets.Data) { TestLevel = level };
        using var control = new MinerGame(TestAssets.Data) { TestLevel = fixedConveyor };
        reversing.Start();
        control.Start();
        reversing.Advance(1625);
        control.Advance(1625);

        static byte[] Conveyor(MinerGame game) => Enumerable.Range(0, 64)
            .Select(x => game.Screen.GetByte(x, 80)).ToArray();
        Assert.NotEqual(Conveyor(control), Conveyor(reversing));
    }

    [Fact]
    public void SeparateConveyorsAnimateAtTheirOwnPositionsAndDirections()
    {
        var level = TestAssets.Data.Levels[0].Clone();
        foreach (var row in level.Layout) Array.Clear(row);
        level.Layout[0][31] = 2;
        level.Guardians.Clear();
        level.Special = SpecialHandler.None;
        level.WillyX = 0;
        level.WillyY = 96;

        MinerGame Start(bool first, bool second)
        {
            var copy = level.Clone();
            if (first) copy.Layout[4][3] = 7;
            if (second) copy.Layout[10][15] = 8;
            var game = new MinerGame(TestAssets.Data) { TestLevel = copy };
            game.Start();
            game.Advance(50);
            return game;
        }

        using var firstOnly = Start(true, false);
        using var secondOnly = Start(false, true);
        using var both = Start(true, true);
        static byte[] Area(MinerGame game, int x, int y, int width) => Enumerable.Range(y, 4)
            .SelectMany(row => Enumerable.Range(x, width).Select(column => game.Screen.GetByte(column, row))).ToArray();

        Assert.Equal(Area(firstOnly, 6, 32, 4), Area(both, 6, 32, 4));
        Assert.Equal(Area(secondOnly, 30, 80, 2), Area(both, 30, 80, 2));
    }

    [Fact]
    public void FinalBarrierReversesSeparatedConveyorsWithoutFillingTheGap()
    {
        var level = TestAssets.Data.Levels[19].Clone();
        foreach (var row in level.Layout) Array.Clear(row);
        level.Layout[0][31] = 2;
        level.Layout[10][0] = level.Layout[10][1] = 5;
        level.Layout[10][4] = level.Layout[10][15] = 7;
        level.Guardians.Clear();
        level.WillyX = 0;
        level.WillyY = 64;
        var fixedConveyors = level.Clone();
        fixedConveyors.Special = SpecialHandler.None;

        using var reversing = new MinerGame(TestAssets.Data) { TestLevel = level };
        using var control = new MinerGame(TestAssets.Data) { TestLevel = fixedConveyors };
        reversing.Start();
        control.Start();
        reversing.Advance(1625);
        control.Advance(1625);

        static byte[] Area(MinerGame game, int x, int width) => Enumerable.Range(80, 4)
            .SelectMany(row => Enumerable.Range(x, width).Select(column => game.Screen.GetByte(column, row))).ToArray();
        Assert.NotEqual(Area(control, 8, 2), Area(reversing, 8, 2));
        Assert.NotEqual(Area(control, 30, 2), Area(reversing, 30, 2));
        Assert.Equal(Area(control, 10, 20), Area(reversing, 10, 20));
    }

    [Fact]
    public void CrumblingFloorDisappearsAfterRepeatedContact()
    {
        var level = TestAssets.Data.Levels[0].Clone();
        foreach (var row in level.Layout) Array.Clear(row);
        level.Layout[0][0] = 2;
        level.Layout[8][5] = 6;
        level.Layout[8][6] = 5;
        level.Guardians.Clear();
        level.Special = SpecialHandler.None;
        level.WillyX = 20;
        level.WillyY = 48;
        using var game = new MinerGame(TestAssets.Data) { TestLevel = level };
        game.Start();
        game.Advance(75);

        byte[] CrumblingTile() => Enumerable.Range(64, 8)
            .SelectMany(y => new[] { game.Screen.GetByte(10, y), game.Screen.GetByte(11, y) }).ToArray();
        Assert.Contains(CrumblingTile(), b => b != 0);
        game.Advance(600);
        Assert.All(CrumblingTile(), b => Assert.Equal(0, b));
    }

    [Fact]
    public void RenderScreenFillsTheWholeFrame()
    {
        using var g = TestAssets.TestPlay(0);
        g.Advance(100);
        var px = new uint[Cpc.Width * Cpc.Height];
        g.RenderScreen(px);
        Assert.All(px, p => Assert.Equal(0xFFu, p >> 24));
        Assert.True(px.Distinct().Count() > 2);
    }

    [Fact]
    public void PreviewDrawsACavernWithoutRunning()
    {
        using var g = new MinerGame(TestAssets.Data);
        var px = new uint[Cpc.Width * Cpc.Height];
        g.RenderPreview(TestAssets.Data.Levels[4].Clone(), px);
        Assert.False(g.Running);
        Assert.True(px.Distinct().Count() > 2);
    }

    [Fact]
    public void PreviewRefusesWhileRunning()
    {
        using var g = new MinerGame(TestAssets.Data);
        g.Start();
        Assert.Throws<InvalidOperationException>(() => g.RenderPreview(TestAssets.Data.Levels[0], new uint[Cpc.Width * Cpc.Height]));
    }

    [Fact]
    public void PortalPixelPositionMatchesItsPreview()
    {
        var level = TestAssets.Data.Levels[0].Clone();
        foreach (var row in level.Layout) Array.Clear(row);
        level.Guardians.Clear();
        level.PortalX = 40;
        level.PortalGfx = 0;
        level.PortalPixelY = 80;
        level.WillyX = 0;
        level.WillyY = 0;
        using var game = new MinerGame(TestAssets.Data);
        game.RenderPreview(level, new uint[Cpc.Width * Cpc.Height]);

        static byte[] Area(MinerGame game, int y) => Enumerable.Range(y, 16)
            .SelectMany(row => Enumerable.Range(20, 4).Select(x => game.Screen.GetByte(x, row))).ToArray();
        Assert.All(Area(game, 40), b => Assert.Equal(0, b));
        Assert.Contains(Area(game, 80), b => b != 0);
        Assert.Equal(160, level.Clone().PortalY);
    }

    [Fact]
    public void EditedCavernIsPlayable()
    {
        var l = TestAssets.Data.Levels[0].Clone();
        l.Layout[10][5] = 1;
        l.Guardians.Clear();
        using var g = new MinerGame(TestAssets.Data) { TestLevel = l };
        g.Start();
        Run(g, 1000, GameControls.Right);
        Assert.True(g.Running);
    }
}
