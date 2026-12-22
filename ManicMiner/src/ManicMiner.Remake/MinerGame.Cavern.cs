using System.Text;
using ManicMiner.Shared;

namespace ManicMiner.Remake;

// Playing a cavern: loading, Willy's movement, the per-frame loop and the cavern HUD.
public sealed partial class MinerGame
{
    enum CellType
    {
        Empty, Wall, Item, NastyA, NastyB, Floor, Crumble, ConveyorRight, ConveyorLeft, Invisible, Switch
    }

    [Flags]
    enum GroundContact { None = 0, Solid = 1, ConveyorRight = 2, ConveyorLeft = 4 }

    struct CavernCell
    {
        public CellType Type;
        public int Wear;
        public readonly bool IsEmpty => Type == CellType.Empty && Wear == 0;

        public CavernCell(int levelValue)
        {
            int value = unchecked((byte)levelValue);
            Type = (CellType)(value & 15);
            Wear = value >> 4;
        }

        public CavernCell(CellType type)
        {
            Type = type;
            Wear = 0;
        }
    }

    /// <summary>The cavern map, with padding for collision checks at its edges.</summary>
    readonly CavernCell[] _map = new CavernCell[16 * 32 + 128];

    sealed class WillyState
    {
        public int X, Y;                  // x in 2-pixel units, y in pixels
        public int Dir;                   // -1, 0, +1
        public int Facing = 1;            // +1 right, -1 left
        public int Phase;                 // jump arc position (-8..9), 9 = not jumping / falling
        public bool Airborne;
        public GroundContact Floor;
        public int Fall;                  // fall distance
        public int OldFrame = GameData.Blank, XOff, OldY;
    }
    readonly WillyState _w = new();

    // cavern working state
    int _frame;
    int _air;
    int _sw;                              // switch flag / Kong state
    int _kongCount;
    int _itemCount, _itemMask = 0x0F, _itemGfx;
    readonly int[] _itemCell = new int[8];
    readonly bool[] _itemActive = new bool[8];
    readonly List<int> _conveyorCells = new();
    int _portalFrame;
    byte[] _name = new byte[32];

    bool ItemsLeft { get { foreach (bool a in _itemActive) if (a) return true; return false; } }

    static int CellX(int idx) => (idx % 32) * 2;
    static int CellY(int idx) => (idx / 32) * 8;

    CavernCell Cell(int idx) => (uint)idx < (uint)_map.Length ? _map[idx] : default;

    /// <summary>Index of the map cell under Willy's x at pixel row y.</summary>
    int CellIndex(int y) => (((y & 0x7F) >> 3) * 32) + ((_w.X >> 2) & 0x1F);

    // ---- loading -----------------------------------------------------------------------------
    void LoadCavern(LevelData L)
    {
        for (int i = 0; i < 4; i++) _pal[i] = 0x0B;
        Array.Clear(_map);
        _conveyorCells.Clear();
        for (int r = 0; r < 16; r++)
            for (int c = 0; c < 32; c++) _map[r * 32 + c] = new CavernCell(L.Layout[r][c]);

        for (int idx = 0; idx < 512; idx++)
        {
            var cell = _map[idx];
            CellType tile = cell.Type;
            if (cell.Wear == 0)
            {
                if (tile is CellType.ConveyorRight or CellType.ConveyorLeft) _conveyorCells.Add(idx);
                if (tile == CellType.Item) { RegisterItem(idx); tile = CellType.Empty; }
            }
            Screen.TileAt(Data.TileGfx(L.TileGfx[(int)tile]), CellX(idx), CellY(idx));
        }
        _itemGfx = L.TileGfx[2];
        BorderInk = L.Border;
        _pal[1] = (byte)L.Pen2; _pal[2] = (byte)L.Pen1; _pal[3] = (byte)L.Pen0;
        DrawTileList(Data.Visuals.HudTiles, 0, HudTop);
        string nm = L.Name.PadRight(32).Substring(0, 32);
        for (int i = 0; i < 32; i++) _name[i] = (byte)nm[i];
        Screen.TextAt(_name, 0, 132, 0xFF);

        int count = Math.Min(L.Guardians.Count, 8);
        _guardianCount = count;
        for (int i = 0; i < _guardians.Length; i++) _guardians[i] = new Guardian();
        for (int i = 0; i < count; i++) _guardians[i].Init(L.Guardians[i]);

        _portalX = (byte)L.PortalX;
        _portalY = (byte)L.PortalY;
        _portalIndex = L.PortalGfx < 0 ? _levelIndex % 20 : L.PortalGfx;
        _portalFrame = GameData.PortalFrame(_portalIndex);
        DrawPortal(0);
        DrawHudLine();
    }

    int _portalX, _portalY, _portalIndex;

    /// <summary>draw / flash the portal.</summary>
    void DrawPortal(int c)
    {
        int e = (_portalIndex == 1 || _portalIndex == 9) ? 0xF0 : 0xFF;
        Screen.Xor(Data.Sprite(_portalFrame), _portalX >> 1, _portalY >> 1, e ^ c, false);
    }

    void DrawHudLine()
    {
        var line = new byte[32];
        Encoding.ASCII.GetBytes("High Score ").CopyTo(line, 0);
        _hiScore.CopyTo(line, 11);
        Encoding.ASCII.GetBytes("   Score ").CopyTo(line, 17);
        _score.CopyTo(line, 26);
        Screen.TextAt(line, 0, 169, 0);
    }

    void RegisterItem(int cell)
    {
        if (_itemCount == 8) return;
        _itemCell[_itemCount] = cell;
        _itemActive[_itemCount] = true;
        _itemCount++;
    }

    // ---- conveyors, items, floors -----------------------------------------------------------------------
    /// <summary>animate the conveyor and advance the frame counter.</summary>
    void AnimateConveyors()
    {
        foreach (int cell in _conveyorCells)
        {
            CellType type = Cell(cell).Type;
            if (type is not (CellType.ConveyorLeft or CellType.ConveyorRight)) continue;
            bool left = type == CellType.ConveyorLeft;
            ConveyorRow(CellX(cell), CellY(cell), left ? Data.Visuals.ConveyorA : Data.Visuals.ConveyorB);
            ConveyorRow(CellX(cell), CellY(cell) + 2, left ? Data.Visuals.ConveyorB : Data.Visuals.ConveyorA);
        }
        _frame = (_frame + 1) & 0xFF;
    }

    void ConveyorRow(int x, int y, int[] pattern)
    {
        int offset = (_frame * 2) & 6;
        Screen.SetByte(x, y, pattern[offset] & 0xF0);
        Screen.SetByte(x + 1, y, pattern[offset + 1] & 0xF0);
    }

    /// <summary>draw (XOR) every uncollected item with the current flash colours.</summary>
    void DrawItems()
    {
        for (int i = 0; i < _itemCount; i++)
            if (_itemActive[i]) Screen.XorTileAt(Data.TileGfx(_itemGfx), CellX(_itemCell[i]), CellY(_itemCell[i]), _itemMask);
    }

    /// <summary>flash the items.</summary>
    void FlashItems()
    {
        DrawItems();
        _itemMask = (_itemMask >> 1) | ((_itemMask & 1) << 7);
        DrawItems();
    }

    /// <summary>Willy touched an item.</summary>
    void CollectItem(int idx)
    {
        _map[idx] = default;
        for (int j = 0; j < _itemCount; j++)
        {
            if (_itemCell[j] != idx) continue;
            _itemActive[j] = false;
            Screen.XorTileAt(Data.TileGfx(_itemGfx), CellX(idx), CellY(idx), _itemMask);
            AddScore(3, 1);
            Play(_sfx.Collect);
            return;
        }
    }

    /// <summary>add to the ASCII score (digit 0 is the 100,000s) and redraw it.</summary>
    void AddScore(int digit, int amount)
    {
        int a;
        while (true)
        {
            a = _score[digit] + amount;
            if (a < 0x3A || digit == 0) break;
            _score[digit] = (byte)(a - 10);
            amount = 1;
            digit--;
        }
        _score[digit] = (byte)a;
        if (digit == 1) _bonusLife = a;
        Screen.TextAt(_score, 52, 169, 0);
    }

    /// <summary>a crumbling floor cell has been stepped on.</summary>
    void StepCrumble(int idx)
    {
        ref var cell = ref _map[idx];
        cell.Wear = (cell.Wear + 1) % 16;
        if (cell.Wear != 9) _w.Floor |= GroundContact.Solid;
        else cell = default;
        SinkCell(idx);
    }

    /// <summary>shift a cell's 8 pixel rows down by one and clear the top row.</summary>
    void SinkCell(int idx)
    {
        int x = CellX(idx), y = CellY(idx);
        for (int line = 6; line >= 0; line--)
        {
            Screen.SetByte(x, y + line + 1, Screen.GetByte(x, y + line));
            Screen.SetByte(x + 1, y + line + 1, Screen.GetByte(x + 1, y + line));
        }
        Screen.SetByte(x, y, 0);
        Screen.SetByte(x + 1, y, 0);
    }

    // ---- HUD: air, lives ------------------------------------------------------------------------------------
    /// <summary>use up some air. Returns true when the air has run out.</summary>
    bool UseAir()
    {
        int a = _air - 1;
        if (a == 0) return true;
        _air = a;
        int b = a & 3, c;
        if (b == 0) c = 0;
        else
        {
            int v = 0x0F;
            for (int i = 0; i < b; i++) v = ((v >> 1) | ((v & 1) << 7)) & 0xFF;
            c = v & 0xF0;
        }
        c |= (c >> 4) | ((c & 15) << 4);
        c &= 0xFF;
        int x = 8 + (a >> 2);
        c |= Screen.GetByte(x, 145);
        for (int i = 0; i < 4; i++) Screen.SetByte(x, 146 + i, c);
        return false;
    }

    /// <summary>draw the remaining lives as a row of little Willys.</summary>
    void DrawLives()
    {
        int frame = GameData.WillyFrame(1) + ((_frame & 0x0C) >> 2);
        int n = _lives;
        if (n == 0) { frame = GameData.Blank; n = 1; }
        var sprite = Data.Sprite(frame);
        int copies = ((n - 1) * 4) & 0xFF;
        for (int r = 0; r < 16; r++)
        {
            int x = 0, y = 152 + r;
            for (int i = 0; i < 4; i++) Screen.SetByte(x++, y, sprite[r * 4 + i]);
            int source = 0;
            for (int i = 0; i < copies; i++) Screen.SetByte(x++, y, Screen.GetByte(source++, y));
            for (int i = 0; i < 4; i++) Screen.SetByte(x++, y, 0);
        }
    }

    // ---- music ---------------------------------------------------------------------------------------------------
    /// <summary>queue the next in-game music note when the channel is free.</summary>
    void PlayMusic()
    {
        if (_musicOff) return;
        if (!Sound.IsIdle(SoundChannels.A)) return;
        var notes = Data.Music.Cavern;
        if (_musicIndex == notes.Length) _musicIndex = 0;
        var note = notes[_musicIndex++];
        _sfx.Note.Period = note.Period;
        _sfx.Note.Duration = note.Duration;
        Play(_sfx.Note);
    }

    // ---- guardians ---------------------------------------------------------------------------------------------------
    sealed class Guardian
    {
        public byte Tick, Reload, Steps, StepsReload, X, Y, Colour;
        public int VelocityX, VelocityY, AnimationMask;
        public bool HorizontalAnimation, DirectionalAnimation;
        public int SpriteBase, Frame = GameData.Blank, OldXByte, OldY;

        public void Init(GuardianData g)
        {
            int flags = (byte)g.Flags;
            Tick = Reload = (byte)((flags >> 4) & 3);
            Colour = (byte)GameData.GuardianColour(flags >> 2);
            SetAnimation((flags & 0x80) != 0, (flags & 0x40) != 0, flags & 3);
            Steps = (byte)g.Steps;
            StepsReload = (byte)g.Reload;
            int velocity = unchecked((sbyte)g.Velocity);
            if (HorizontalAnimation) VelocityX = velocity; else VelocityY = velocity;
            X = (byte)g.X;
            Y = (byte)g.Y;
            SpriteBase = GameData.GuardianSet(g.SpriteSet);
        }

        public void SetAnimation(bool horizontal, bool directional, int frameMask)
        {
            HorizontalAnimation = horizontal;
            DirectionalAnimation = directional;
            AnimationMask = frameMask;
        }

        public void Advance()
        {
            if (unchecked(--Tick) != 0) return;
            Tick = Reload;
            if (unchecked(--Steps) == 0)
            {
                Steps = StepsReload;
                VelocityX = unchecked((sbyte)-VelocityX);
                VelocityY = unchecked((sbyte)-VelocityY);
            }
            X = unchecked((byte)(X + VelocityX));
            Y = unchecked((byte)(Y + VelocityY));
        }

        public int CurrentFrame =>
            SpriteBase + (DirectionalAnimation && VelocityX < 0 ? 4 : 0) +
            ((HorizontalAnimation ? X : Steps) & AnimationMask);
    }

    readonly Guardian[] _guardians = new Guardian[8];
    int _guardianCount;

    /// <summary>move and draw the guardians. Returns true if one touched Willy.</summary>
    bool MoveGuardians()
    {
        for (int b = _guardianCount; b > 0; b--)
        {
            var g = _guardians[_guardianCount - b];
            g.Advance();
            int xByte = ((g.X % 128) / 4) * 2;
            int frame = g.CurrentFrame;
            Screen.Xor(Data.Sprite(g.Frame), g.OldXByte, g.OldY, g.Colour, false);   // erase the old image
            g.Frame = frame; g.OldXByte = xByte; g.OldY = g.Y;
            if (Screen.Xor(Data.Sprite(frame), xByte, g.Y, g.Colour, true)) return true;
            if ((b & 1) != 0) PlayMusic();
        }
        return false;
    }
}
