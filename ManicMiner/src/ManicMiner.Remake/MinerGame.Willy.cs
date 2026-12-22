using ManicMiner.Shared;

namespace ManicMiner.Remake;

// One cavern from start to finish, and Miner Willy's movement.
public sealed partial class MinerGame
{
    static int JumpOffset(int phase) => phase >> 1;

    /// <summary>play one cavern; the result is left in _outcome.</summary>
    IEnumerator<object?> PlayCavern()
    {
        _pauseAllowed = _demoTimer == 0;
        try { yield return PlayCavernCore(); }
        finally { _pauseAllowed = false; IsPaused = false; }
    }

    IEnumerator<object?> PlayCavernCore()
    {
        _musicIndex = 0;
        var L = Cur;
        _w.X = L.WillyX;
        _w.Y = L.WillyY;
        if (_bonusLife != 0 && _lives != 7) _lives++;
        _w.Floor = GroundContact.None; _w.Fall = 0; _bonusLife = 0; _w.Airborne = false; _w.Phase = 0;
        _itemCount = 0; _sw = 0; _kongCount = 0; ResetBeam();
        Array.Clear(_itemActive);
        _w.Facing = 1;
        _w.OldFrame = GameData.Blank;
        _air = L.Air;
        LevelStarted?.Invoke(_levelIndex);
        LoadCavern(L);
        DrawLives();
        DrawItems();
        AnimateConveyors();
        ScreenOn = true;

        while (true)
        {
            long frameStart = Time;
            ScanKeys();
            bool skipWilly = false;
            if (_demoTimer != 0)
            {
                int a = _demoTimer - 1;
                if (a == 0) { _outcome = Outcome.Died; yield break; }
                _demoTimer = a;
                if (_kAny != 0) { _outcome = Outcome.Interrupted; yield break; }
                skipWilly = true;
            }
            if (!skipWilly && StepWilly()) { _outcome = Outcome.Died; yield break; }

            AnimateConveyors();
            if ((_frame & 7) == 0 && UseAir()) { _outcome = Outcome.Interrupted; yield break; }
            FlashItems();
            if (MoveGuardians()) { _outcome = Outcome.Died; yield break; }
            RunSpecial(L);
            DrawLives();
            if (!ItemsLeft)
            {
                DrawPortal((_frame & 1) != 0 ? 0x0F : 0xF0);
                if ((_portalX & 0xFC) == (_w.X & 0xFC) && ((((_w.Y * 2) & 0xFF) - _portalY + 8) & 0xFF) < 0x20)
                {
                    Play(_sfx.Portal);
                    PixelMerge(0x0F);
                    bool outOfAir;
                    do
                    {
                        outOfAir = UseAir();
                        AddScore(5, 4);
                        yield return Wait(6);
                    } while (!outOfAir);
                    Sound.Reset();
                    if (TestLevel != null) { _outcome = Outcome.Completed; yield break; }
                    _levelIndex++;
                    if (_levelIndex == Levels.Count) _levelIndex = 0;
                    _outcome = Outcome.Completed;
                    yield break;
                }
            }

            while (Time - frameStart < 25) yield return null;
            if (_demoTimer != 0) continue;

            GameControls k = _kAny, prev = _kAnyPrev;
            _kAnyPrev = k;
            if (k != 0 && k != prev)
            {
                _musicOff = !_musicOff;
                const byte musicNote = 0xED;
                Screen.TextAt(new[] { _musicOff ? (byte)' ' : musicNote }, 56, 157, 0);
            }
            if (EscKey)
            {
                ResetScore();
                _outcome = Outcome.Quit;
                yield break;
            }
        }
    }

    /// <summary>Willy's movement, collisions and drawing for one frame. Returns true if he died.</summary>
    bool StepWilly()
    {
        var w = _w;
        StartJump();
        if (MoveVertically() || CheckHead() || MoveHorizontally()) return true;

        if (w.Phase != 9) w.Phase++;
        w.Y &= 0x7F;
        if (w.Y >= 0x6E) w.Y = 0x50;

        if (w.Floor == GroundContact.None || w.Airborne)
        {
            if (!Sound.IsPlaying(SoundChannels.B)) Play(_sfx.Jump);
            _sfx.Jump.Period = (Math.Abs(w.Phase) * 2 + 50 + w.Fall) & 0xFF;
        }
        DrawWilly();
        return false;
    }

    int MovementDirection() => (_kRight ? 1 : 0) - (_kLeft ? 1 : 0);

    void StartJump()
    {
        var w = _w;
        if (w.Airborne || w.Floor == GroundContact.None || !_kJump) return;

        int cell = CellIndex((w.Y + 16) & 0xFF);
        bool onConveyor = false;
        for (int i = 0; i < 2; i++)
        {
            var tile = Cell(cell + i);
            if (tile.Wear == 0 && (tile.Type == CellType.ConveyorRight || tile.Type == CellType.ConveyorLeft))
            {
                onConveyor = true;
                break;
            }
        }
        if (!onConveyor) w.Dir = MovementDirection();
        _sfx.Jump.Period = 90;
        w.Phase = -8;
        w.Airborne = true;
    }

    bool MoveVertically()
    {
        var w = _w;
        int previousY = w.Y;
        w.Y = (w.Y + JumpOffset(w.Phase)) & 0xFF;
        if ((previousY & 7) != 0 || w.Phase < 0) return false;

        int cell = CellIndex((w.Y + 16) & 0xFF);
        w.Floor = GroundContact.None;
        for (int i = 0; i < 2; i++)
        {
            switch (Cell(cell + i).Type)
            {
                case CellType.Wall: case CellType.Floor: case CellType.Invisible:
                    w.Floor |= GroundContact.Solid; break;
                case CellType.NastyA: case CellType.NastyB: return true;
                case CellType.Crumble: StepCrumble(cell + i); break;
                case CellType.ConveyorRight: w.Floor |= GroundContact.ConveyorRight; break;
                case CellType.ConveyorLeft: w.Floor |= GroundContact.ConveyorLeft; break;
            }
        }

        bool onRightConveyor = (w.Floor & GroundContact.ConveyorRight) != 0;
        bool onLeftConveyor = (w.Floor & GroundContact.ConveyorLeft) != 0;
        bool land = onRightConveyor || onLeftConveyor || (w.Floor & GroundContact.Solid) != 0;
        if (onRightConveyor || onLeftConveyor)
            ApplyConveyorControls(onRightConveyor);
        else if (!land && w.Phase == 9)
        {
            w.Dir = 0;
            w.Fall = (w.Fall + 8) & 0xFF;
        }

        if (land)
        {
            int extra = w.Airborne ? 20 : 0;
            if (((w.Fall + extra) & 0xFF) >= 40) return true;
            w.Y = previousY & 0xFF;
            w.Airborne = false;
            w.Fall = 0;
            w.Phase = 9;
        }
        return false;
    }

    void ApplyConveyorControls(bool right)
    {
        ref bool against = ref (right ? ref _kLeft : ref _kRight);
        ref bool along = ref (right ? ref _kRight : ref _kLeft);
        int direction = right ? 1 : -1;
        if (_w.Dir == 0)
        {
            against = true;
            return;
        }
        if (_w.Dir == direction && (against || along) && !against) return;
        against = true;
        along = false;
    }

    bool CheckHead()
    {
        var w = _w;
        if (!w.Airborne || w.Phase >= 0 || ((w.Y - JumpOffset(w.Phase)) & 7) != 0) return false;
        int cell = CellIndex(w.Y);
        for (int i = 0; i < 2; i++)
        {
            CellType tile = Cell(cell + i).Type;
            if (tile == CellType.Wall)
            {
                w.Y = (w.Y - JumpOffset(w.Phase)) & 0xFF;
                w.Phase = 7;
                break;
            }
            if (tile == CellType.NastyA || tile == CellType.NastyB) return true;
            if (tile == CellType.Item) CollectItem(cell + i);
            if (tile == CellType.Switch) _sw |= 1;
        }
        return false;
    }

    bool MoveHorizontally()
    {
        var w = _w;
        if (!w.Airborne && w.Floor != GroundContact.None) w.Dir = MovementDirection();
        w.X = (w.X + w.Dir) & 0xFF;
        int rows = (w.Y & 7) == 0 ? 2 : 3;
        int cell = CellIndex(w.Y);
        bool blocked = false;
        for (int row = 0; row < rows && !blocked; row++)
        {
            for (int column = 0; column < 2; column++)
            {
                CellType tile = Cell(cell + column).Type;
                if (tile == CellType.Wall) { blocked = true; break; }
                if (tile == CellType.Item) CollectItem(cell + column);
                if (tile == CellType.NastyA || tile == CellType.NastyB) return true;
                if (tile == CellType.Switch) _sw |= 1;
            }
            cell += 32;
        }
        if (blocked) w.X = (w.X - w.Dir) & 0xFF;
        return false;
    }

    void DrawWilly()
    {
        var w = _w;
        if (w.Dir != 0) w.Facing = w.Dir;
        bool left = w.Facing < 0;
        int facingOffset = left ? 1 : 0;
        int xByte = ((((w.X + facingOffset) & 0xFF) >> 2) & 0x1F) * 2;
        int frame = GameData.WillyFrame(((w.X + facingOffset) & 3) + 1 + (left ? 4 : 0));
        Screen.Xor(Data.Sprite(w.OldFrame), w.XOff, w.OldY, 0xFF, false);
        w.OldFrame = frame; w.XOff = xByte; w.OldY = w.Y;
        Screen.Xor(Data.Sprite(frame), xByte, w.Y, 0xFF, false);
    }
}

public sealed partial class MinerGame
{
    /// <summary>Render a static picture of a cavern (used by the level editor). Must not be called while the game is running.</summary>
    public void RenderPreview(LevelData level, uint[] argb)
    {
        if (Running) throw new InvalidOperationException("Preview needs a non-started game.");
        Levels = new List<LevelData> { level };
        Screen.Clear();
        _w.Floor = GroundContact.None; _w.Fall = 0; _bonusLife = 0; _w.Airborne = false; _w.Phase = 0;
        _itemCount = 0; _sw = 0; _kongCount = 0; Array.Clear(_itemActive); ResetBeam();
        _levelIndex = 0; _musicOff = true; _lives = 2;
        _w.X = level.WillyX; _w.Y = level.WillyY; _w.Facing = 1; _w.OldFrame = GameData.Blank;
        LoadCavern(level);
        MoveGuardians();
        Screen.Xor(Data.Sprite(GameData.WillyFrame((_w.X & 3) + 1)), ((_w.X >> 2) & 0x1F) * 2, _w.Y, 0xFF, false);
        ScreenOn = true;
        RenderScreen(argb);
    }
}
