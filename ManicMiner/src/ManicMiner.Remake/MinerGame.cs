using System.Text;
using ManicMiner.Shared;

namespace ManicMiner.Remake;

/// <summary>
/// Manic Miner implemented with game state, indexed graphics and fixed-step updates.
/// The program flow is written as coroutines: every <c>yield return null</c> waits for the next 1/300s tick.
/// </summary>
public sealed partial class MinerGame : IDisposable
{
    public const int TicksPerSecond = 300;

    public readonly GameData Data;
    public readonly Screen Screen;
    public readonly CpcSound Sound = new();
    readonly Sfx _sfx;

    /// <summary>Currently held game actions.</summary>
    public GameControls Controls;
    GameControls _latchedControls;
    GameControls _observedControls, _pressedControls;
    bool _pauseAllowed, _paused;
    /// <summary>Whether gameplay and its audio are paused.</summary>
    public bool IsPaused
    {
        get => _paused;
        private set { _paused = value; Sound.Paused = value; }
    }
    /// <summary>Retain short presses until the next game input scan.</summary>
    public void LatchControls()
    {
        _latchedControls |= Controls;
        ObserveControls();
    }

    void ObserveControls()
    {
        _pressedControls |= Controls & ~_observedControls;
        _observedControls = Controls;
    }
    public bool EscKey;

    public bool ScreenOn;
    public int BorderInk;
    public long Time;
    public List<LevelData> Levels;
    public Action<int>? LevelStarted;
    /// <summary>When set the game starts directly in this level (editor test-play) and exits to the title on death/finish.</summary>
    public LevelData? TestLevel;
    public bool TestPlayEnded;
    public bool Running { get; private set; }

    // game state shared between the title screen, the caverns and the HUD
    int _raster = 0;                // 300 Hz interrupt phase 1..6
    int _levelIndex;
    int _lives = 3;
    int _demoTimer;                 // non-zero while the attract-mode demo plays
    int _bonusLife;                 // set when the score passes a 10,000 boundary
    bool _musicOff;
    readonly byte[] _score = Digits(), _hiScore = Digits();
    int _musicIndex;
    bool _kLeft, _kRight, _kJump;
    GameControls _kAny, _kAnyPrev;
    // palette: pen 3..0 as hardware inks; the HUD palette is fixed
    readonly byte[] _pal = new byte[4];
    static readonly byte[] HudPal = { 0x0B, 0x0C, 0x17, 0x14 };

    static byte[] Digits() => Enumerable.Repeat((byte)'0', 6).ToArray();

    LevelData Cur => Levels[_levelIndex];

    public MinerGame(GameData data, IEnumerable<LevelData>? levels = null)
    {
        Data = data;
        Screen = new Screen(data.Font);
        Levels = new List<LevelData>(levels ?? data.Levels);
        _sfx = new Sfx();
        Sfx.DefineEnvelopes(Sound);
        _itemMask = 0x0F;
        for (int i = 0; i < _guardians.Length; i++) _guardians[i] = new Guardian();
    }

    // ---- scheduler ------------------------------------------------------------------------
    readonly Stack<IEnumerator<object?>> _stack = new();
    bool _finished;

    public void Start()
    {
        if (Running) return;
        Running = true;
        _stack.Push(Main());
    }

    /// <summary>Advance the game by one fixed 300 Hz tick.</summary>
    public void Tick()
    {
        if (!Running || _finished) return;
        ObserveControls();
        GameControls pressed = _pressedControls;
        _pressedControls = GameControls.None;
        if (_pauseAllowed)
        {
            const GameControls resume = GameControls.Left | GameControls.Right | GameControls.Confirm |
                                        GameControls.AlternateConfirm | GameControls.MusicGroupOne |
                                        GameControls.MusicGroupTwo;
            if ((pressed & GameControls.Pause) != 0) IsPaused = !IsPaused;
            else if (IsPaused && ((pressed & resume) != 0 || EscKey)) IsPaused = false;
            if (IsPaused) { _latchedControls = GameControls.None; return; }
        }
        Time++;
        _raster = _raster == 6 ? 1 : _raster + 1;
        Sound.Step(1.0 / TicksPerSecond);
        while (_stack.Count > 0)
        {
            var top = _stack.Peek();
            if (!top.MoveNext()) { _stack.Pop(); continue; }
            if (top.Current is IEnumerator<object?> sub) { _stack.Push(sub); continue; }
            return;
        }
        _finished = true;
    }

    public void Advance(int ticks) { for (int i = 0; i < ticks; i++) Tick(); }
    public void Dispose() { }

    IEnumerator<object?> Wait(int ticks) { while (ticks-- > 0) yield return null; }

    /// <summary>MC WAIT FLYBACK: wait for raster phase 1.</summary>
    IEnumerator<object?> WaitFlyback() { do yield return null; while (_raster != 1); }

    // ---- display ----------------------------------------------------------------------------
    /// <summary>Convert the current screen to ARGB (Cpc.Width x Cpc.Height).</summary>
    public void RenderScreen(uint[] argb)
    {
        var game = new int[4]; var hud = new int[4];
        for (int i = 0; i < 4; i++) { game[3 - i] = _pal[i] & 31; hud[3 - i] = HudPal[i] & 31; }
        Screen.Render(argb, game, hud);
        if (!ScreenOn) Array.Fill(argb, 0xFF000000u | Cpc.Hw[Cpc.FwToHw[BorderInk % 27]]);
    }

    void ScanKeys()
    {
        var controls = Controls | _latchedControls;
        _kLeft = (controls & GameControls.Left) != 0;
        _kRight = (controls & GameControls.Right) != 0;
        _kJump = (controls & GameControls.Jump) != 0;
        _kAny = controls & (GameControls.Confirm | GameControls.AlternateConfirm |
                            GameControls.MusicGroupOne | GameControls.MusicGroupTwo);
        _latchedControls = GameControls.None;
    }

    // ---- sound -----------------------------------------------------------------------------------
    void Play(SoundBlock b) => b.PlayOn(Sound);

    // ---- main flow --------------------------------------------------------------------------
    IEnumerator<object?> Main()
    {
        if (TestLevel != null) { yield return RunTestPlay(); yield break; }
        bool gameOver = false;
        while (true)
        {
            if (gameOver) { yield return GameOverSequence(); gameOver = false; }

            // title screen
            BorderInk = 1;
            yield return WaitFlyback();
            ScreenOn = false;
            for (int i = 0; i < 4; i++) _pal[i] = HudPal[i];
            _musicOff = false; _levelIndex = 0; _pianoA = -1;
            Screen.Clear();
            DrawTitleScreen();
            DrawHudBackground();
            ScreenOn = true;
            yield return TitleTune();
            bool start = _flag;
            if (!start)
            {
                PianoClear(_pianoA, PianoRow); PianoClear(_pianoB, PianoRow);
                yield return Scroller();
                start = _flag;
            }
            if (!start)
            {
                BlankHud();
                // attract-mode demo
                bool toTitle = false;
                while (true)
                {
                    _demoTimer = 0x3C;
                    if (_levelIndex != 0) yield return FadeIn();
                    yield return RunLevel();
                    if (_outcome == Outcome.Interrupted) { start = true; break; }
                    if (_outcome == Outcome.Quit) { toTitle = true; break; }
                    _levelIndex++;
                    if (_levelIndex == Levels.Count) { toTitle = true; break; }
                }
                if (toTitle) continue;
            }

            // new game
            _levelIndex = 0; _demoTimer = 0; _bonusLife = 0; _lives = 2; _musicOff = true;
            BlankHud();
            while (true)
            {
                yield return RunLevel();
                if (_outcome == Outcome.Quit) break;
                Play(_sfx.Death);
                if (_lives == 0) { gameOver = true; break; }
                _lives--;
            }
        }
    }

    IEnumerator<object?> RunTestPlay()
    {
        BorderInk = 1;
        _levelIndex = 0;
        Levels = new List<LevelData> { TestLevel! };
        _demoTimer = 0; _bonusLife = 0; _lives = 2; _musicOff = true;
        ScreenOn = false;
        Screen.Clear();
        DrawHudBackground();
        BlankHud();
        while (true)
        {
            yield return PlayCavern();
            if (_outcome == Outcome.Completed || _outcome == Outcome.Quit) { TestPlayEnded = true; yield break; }
            Play(_sfx.Death);
            if (_lives == 0) { TestPlayEnded = true; yield break; }
            _lives--;
        }
    }

    /// <summary>Play caverns until Willy dies, the demo ends or the player quits (completed caverns just continue).</summary>
    IEnumerator<object?> RunLevel()
    {
        while (true)
        {
            yield return PlayCavern();
            if (_outcome != Outcome.Completed) yield break;
        }
    }

    enum Outcome { Died, Interrupted, Completed, Quit }
    Outcome _outcome;
    bool _flag;
}
