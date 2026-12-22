using ManicMiner.Shared;

namespace ManicMiner.Remake;

// The per-cavern special behaviours (Skylabs, Eugene, Kong, the Solar Power Generator beam, the Final Barrier).
public sealed partial class MinerGame
{
    int _skylabRnd = 0x5A;
    static readonly (byte Y, byte Steps, byte Speed)[] SkylabDrops =
    {
        (0, 33, 1),
        (2, 19, 3),
        (0, 19, 4)
    };

    readonly List<int> _beamPath = new();
    int _beamLength;
    bool _beamActive, _beamProbePhase;

    void ResetBeam()
    {
        _beamPath.Clear();
        _beamLength = 0;
        _beamActive = false;
        _beamProbePhase = false;
    }

    void RunSpecial(LevelData L)
    {
        switch (L.Special)
        {
            case SpecialHandler.Eugene: Eugene(); break;
            case SpecialHandler.Kong: Kong(); break;
            case SpecialHandler.Skylab: Skylabs(); break;
            case SpecialHandler.SolarGenerator: SolarBeam(); break;
            case SpecialHandler.FinalBarrier: FinalBarrier(); break;
        }
    }

    // Skylab Landing Bay
    void Skylabs()
    {
        for (int n = 3, i = 0; n > 0; n--, i++)
        {
            var g = _guardians[i];
            if (g.VelocityY == 0)
            {
                int e = g.X;
                if ((e & 3) != 0) continue;
                g.X = (byte)(e + 0x20);
                var drop = SkylabDrops[n - 1];
                g.Y = drop.Y;
                g.Steps = drop.Steps;
                g.VelocityY = drop.Speed;
                g.VelocityX = 0;
                g.SetAnimation(horizontal: false, directional: false, frameMask: 0);
            }
            else
            {
                if (g.Steps != 1) continue;
                g.VelocityY = 0;
                g.Steps = 4;
                g.StepsReload = 4;
                g.VelocityX = 1;
                g.SetAnimation(horizontal: true, directional: true, frameMask: 3);
                _skylabRnd = (_skylabRnd * 5 + 17 + _frame) & 0xFF;
                _sfx.Skylab.Noise = (byte)((_skylabRnd & 0x0F) | 0x01);
                Play(_sfx.Skylab);
            }
        }
    }

    // Eugene's Lair
    void Eugene()
    {
        if (ItemsLeft) return;
        var g = _guardians[0];
        if (_sw == 0)
        {
            _sw++;
            g.VelocityY = 1;
            g.Steps = 0xFF;
        }
        if (g.Y == 0x58) g.VelocityY = 0;
        (_pal[1], _pal[2]) = (_pal[2], _pal[1]);
    }

    // Kong Beast levels
    void Kong()
    {
        int a = _sw;
        if (a == 0) return;
        if (a == 1)
        {
            a = 2;
            _sw = 2;
            ToggleSwitch(6);
            _kongCount = 0x10;
        }
        if (a == 2)
        {
            int v = _kongCount;
            if (v == 0xFF) return;
            if (v != 0)
            {
                _kongCount--;
                SinkCell(v >= 9 ? 11 * 32 + 17 : 12 * 32 + 17);
                return;
            }
            _kongCount = 0xFF;
            _map[11 * 32 + 17] = default;
            _map[12 * 32 + 17] = default;
            var gr = _guardians[2];
            gr.StepsReload = 0x1F;
            if (gr.VelocityX >= 0) gr.Steps += 0x0C;
        }
        a = _sw;
        var k = _guardians[0];
        if (a == 3)
        {
            k.SpriteBase = GameData.KongFrame;
            k.VelocityY = 4;
            k.Steps = 0xFF;
            k.VelocityX = 0;
            k.SetAnimation(horizontal: false, directional: false, frameMask: 1);
            k.Reload = 1;
            Play(_sfx.Kong);
            ToggleSwitch(18);
            a++;
            _sw = a;
        }
        if (a != 4) return;
        if (k.Y != 0x68) return;
        k.SpriteBase = GameData.Blank;
        k.SetAnimation(horizontal: false, directional: false, frameMask: 0);
        _sw = 0;
        Play(_sfx.Death);
        AddScore(2, 1);
        AddScore(3, 5);
    }

    void ToggleSwitch(int cell)
    {
        Screen.XorTileAt(Data.TileGfx(GameData.Switch1), CellX(cell), CellY(cell), 0xFF);
        Screen.XorTileAt(Data.TileGfx(GameData.Switch2), CellX(cell), CellY(cell), 0xFF);
        _map[cell] = default;
    }

    // The beam alternates between checking Willy and redrawing its path around obstacles.
    void SolarBeam()
    {
        const int beamColour = 0x0F;
        if (!_beamActive)
        {
            _beamActive = true;
            for (int row = 0; row < 15; row++)
            {
                int cell = row * 32 + 23;
                _beamPath.Add(cell);
                for (int y = 0; y < 8; y++)
                {
                    Screen.SetByte(CellX(cell), CellY(cell) + y, beamColour);
                    Screen.SetByte(CellX(cell) + 1, CellY(cell) + y, beamColour);
                }
            }
            _beamLength = _beamPath.Count;
            return;
        }
        _beamProbePhase = !_beamProbePhase;
        if (_beamProbePhase)
        {
            int cell = ((_w.OldY & 0x7F) / 8) * 32 + _w.XOff / 2;
            ProbeBeam(cell);
            ProbeBeam(cell + 1);
            ProbeBeam(cell + 32);
            ProbeBeam(cell + 33);
            return;
        }

        int index = 0, currentCell = 23, steps = 0;
        bool BeamDraw()
        {
            if (_beamLength == 0) return false;
            _beamLength--;
            int cell = _beamPath[index];
            for (int i = 0; i < 8; i++)
            {
                int x = CellX(cell), y = CellY(cell) + i;
                Screen.SetByte(x, y, Screen.GetByte(x, y) ^ beamColour);
                Screen.SetByte(x + 1, y, Screen.GetByte(x + 1, y) ^ beamColour);
            }
            return true;
        }

        bool BeamStore()
        {
            if (index == _beamPath.Count) _beamPath.Add(currentCell);
            else _beamPath[index] = currentCell;
            index++;
            bool empty = true;
            for (int i = 0; i < 8; i++)
            {
                int x = CellX(currentCell), y = CellY(currentCell) + i;
                for (int j = 0; j < 2; j++)
                {
                    int old = Screen.GetByte(x + j, y);
                    Screen.SetByte(x + j, y, old ^ beamColour);
                    if (old != 0) empty = false;
                }
            }
            return empty;
        }

        bool movingLeft = false;
        bool clipped = false;
        while (true)
        {
            if ((uint)currentCell >= 16 * 32 || index >= 509)
            {
                clipped = true;
                break;
            }
            BeamDraw();
            bool empty = BeamStore();
            if (!empty && !Cell(currentCell).IsEmpty) break;

            if (movingLeft)
            {
                if (!empty) movingLeft = false;
            }
            else if (!empty) movingLeft = true;

            currentCell += movingLeft ? -1 : 32;
            steps++;
        }
        int pathLength = index;
        while (BeamDraw()) index++;
        _beamLength = clipped ? pathLength : (steps & 0x3F) + 1;
    }

    void ProbeBeam(int cell)
    {
        for (int i = 0; i < _beamLength; i++)
        {
            if (_beamPath[i] != cell) continue;
            Play(_sfx.SolarHit);
            UseAir();
            return;
        }
    }

    // Final Barrier
    void FinalBarrier()
    {
        CellType conveyor = CellType.ConveyorLeft;
        if ((_frame & 0x40) == 0) conveyor = CellType.ConveyorRight;
        foreach (int cell in _conveyorCells)
            _map[cell] = new CavernCell(conveyor);
    }
}
