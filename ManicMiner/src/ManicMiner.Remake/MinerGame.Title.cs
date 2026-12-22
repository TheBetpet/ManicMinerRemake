using System.Text;
using ManicMiner.Shared;

namespace ManicMiner.Remake;

// Title screen, attract mode, HUD backdrop and the game-over sequence.
public sealed partial class MinerGame
{
    const int HudTop = 128, HudBackdrop = 144, PianoRow = 152;
    static readonly byte[] GameOverText = Encoding.ASCII.GetBytes("GAME      OVER");

    int _pianoA = -1, _pianoB = -1;
    int _dance = 1;                 // title Willy's animation counter
    int _cycleStep, _cycleIndex;    // title colour cycling

    /// <summary>fill the 8 pixel rows of one byte column, then step to the next column.</summary>
    void FillColumn(ref int x, int y, int value) { Screen.ColumnAt(x, y, value); x++; }

    /// <summary>B pairs of white/grey columns (the piano keyboard).</summary>
    void PianoClear(int x, int y, int pairs = 1)
    {
        for (; pairs > 0; pairs--) { FillColumn(ref x, y, 0xFF); FillColumn(ref x, y, 0xEE); }
    }

    /// <summary>the HUD backdrop.</summary>
    void DrawHudBackground()
    {
        _dance = 1;
        int x = 0, p = 0;
        var colours = Data.Visuals.HudColours;
        for (int b = 0x40; b > 0;)
        {
            FillColumn(ref x, HudBackdrop, colours[p]);
            p = (p + 1) % colours.Length;
            b--;
        }
        PianoClear(x, HudBackdrop, 0x20);
    }

    /// <summary>blank the display and clear the lower HUD rows.</summary>
    void BlankHud()
    {
        ScreenOn = false;
        int x = 0;
        for (int i = 0; i < 0x80; i++) FillColumn(ref x, HudBackdrop, 0);
    }

    void DrawTileList(int[] tiles, int x, int y)
    {
        foreach (int tile in tiles)
        {
            Screen.TileAt(Data.TileGfx(tile), x, y);
            x += 2;
        }
    }

    /// <summary>the title screen.</summary>
    void DrawTitleScreen()
    {
        DrawTileList(Data.Visuals.TitleTiles, 35, 24);
        Screen.TextAt("press"u8, 49, 96, 0);
        Screen.TextAt("ENTER"u8, 49, 105, 0);
        Screen.TextAt("to"u8, 52, 113, 0);
        Screen.TextAt("START"u8, 49, 121, 0);
        Screen.TextAt(Data.Visuals.ScrollGlyphs.AsSpan(0, 0x20), 0, 169, 0);
        for (int i = 0; i < 12; i++)
        {
            var strip = Data.TitleStripRow(i);
            for (int k = 0; k < 0x40; k++) Screen.SetByte(k, 4 + i, strip[k]);
        }
        for (int i = 0; i < 16; i++)      // the 4x4 block logo
            Screen.Block(i == 12 ? Data.Sprite(GameData.Blank) : Data.TitleArt(i < 12 ? i : i - 1),
                0x2F + 4 * (i & 3), 32 + 16 * (i >> 2));
        for (int i = 0; i < 4; i++)       // the 2x2 block picture
            Screen.Block(Data.TitleArt(15 + i), 4 * (i & 1), 88 + 16 * (i >> 1));
        Screen.Block(Data.TitleArt(19), 0x0C, 104);
        _pal[2] = 0x12;
        _pal[1] = 0x0C;
    }

    /// <summary>piano key position for a note.</summary>
    static int PianoKey(int note)
    {
        int rr = ((note >> 2) | ((note & 3) << 6)) & 0x3E;
        return (0x40 - rr) & 0x3F;
    }

    /// <summary>light the piano keys for a title-tune note and animate the dancing Willy.</summary>
    void ShowNote(int noteA, int noteB)
    {
        if (_pianoA >= 0) { PianoClear(_pianoA, PianoRow); PianoClear(_pianoB, PianoRow); }
        _pianoA = PianoKey(noteA);
        int p = _pianoA;
        FillColumn(ref p, PianoRow, 0xF0); FillColumn(ref p, PianoRow, 0xF0);
        _pianoB = PianoKey(noteB);
        p = _pianoB;
        FillColumn(ref p, PianoRow, 0x0F); FillColumn(ref p, PianoRow, 0x0F);
        _dance = (_dance + 2) & 0xFF;
        Screen.Block(Data.Sprite(GameData.WillyFrame((_dance & 7) + 1)), 0x3A, 2);
    }

    /// <summary>the title tune. Sets _flag when a key was pressed.</summary>
    IEnumerator<object?> TitleTune()
    {
        int noteIndex = 0;
        while (true)
        {
            while (!Sound.IsIdle(SoundChannels.A)) yield return null;
            if (noteIndex == Data.Music.Title.Length) { _flag = false; yield break; }
            var note = Data.Music.Title[noteIndex++];
            _sfx.TitleA.Duration = note.Duration;
            _sfx.TitleB.Duration = note.Duration;
            _sfx.TitleA.Period = note.FirstPeriod;
            _sfx.TitleB.Period = note.SecondPeriod;
            ShowNote(note.FirstPeriod >> 1, note.SecondPeriod >> 1);
            Play(_sfx.TitleA);
            Play(_sfx.TitleB);
            ScanKeys();
            if (_kAny != 0) { _flag = true; yield break; }
        }
    }

    /// <summary>the scrolling message. Sets _flag when a key started the game.</summary>
    IEnumerator<object?> Scroller()
    {
        for (int i = 0; i < Data.Visuals.ScrollGlyphs.Length - 0x20; i++)
        {
            yield return WaitFlyback();
            Screen.TextAt(Data.Visuals.ScrollGlyphs.AsSpan(i, 0x1F), 1, 169, 0);
            CycleTitleColours();
            yield return WaitFlyback();
            Screen.TextAt(Data.Visuals.ScrollGlyphs.AsSpan(i, 0x20), 0, 169, 0);
            ScanKeys();
            if (_kAny != 0) { _flag = true; yield break; }
        }
        _flag = false;
    }

    /// <summary>title colour cycling.</summary>
    void CycleTitleColours()
    {
        _cycleStep = (_cycleStep + 1) & 0x0F;
        if (_cycleStep != 0) return;
        var palette = Data.Visuals.TitlePalette;
        _cycleIndex = (_cycleIndex + 1) % palette.Length;
        for (int i = 0; i < 3; i++)
            _pal[i] = (byte)palette[(_cycleIndex + i) % palette.Length];
    }

    /// <summary>fade-in used between demo caverns.</summary>
    IEnumerator<object?> FadeIn()
    {
        PixelMerge(0x0F);
        for (int b = 0; b < 15; b++)
        {
            int a = (_pal[1] + 1) & 0x1F;
            _pal[1] = (byte)a;
            _pal[3] = (byte)(a + 1);
            yield return Wait(9);
        }
    }

    /// <summary>collapse each pixel pair in the cavern area to a single pen (the "dissolve" effect).</summary>
    void PixelMerge(int mask)
    {
        for (int y = 0; y < 128; y++)
            for (int x = 0; x < 64; x++)
            {
                int t = Screen.GetByte(x, y);
                Screen.SetByte(x, y, (((t >> 4) * 0x11) | ((t & 15) * 0x11)) & mask);
            }
    }

    /// <summary>the game-over sequence (Willy squashed by the Foot) and high-score update.</summary>
    IEnumerator<object?> GameOverSequence()
    {
        yield return WaitFlyback();
        ScreenOn = false;
        _pal[1] = _pal[2] = _pal[3] = 0x14;
        PixelMerge(0);
        Screen.TextAt(GameOverText, 17, 56, 0x0F);
        ScreenOn = true;
        Play(_sfx.GameOver);
        Screen.Block(Data.Sprite(GameData.FootA), 0x1E, 112);
        Screen.Block(Data.Sprite(GameData.FootB), 0x1E, 96);
        for (int i = 0, y = 0; i < 0x31; i++, y += 2)
        {
            Screen.Block(Data.Sprite(GameData.FootC), 0x1E, y);
            yield return Wait(13);
        }
        Sound.Reset();
        for (int n = 0; n < 256; n++)
        {
            _pal[2] = (byte)((_pal[2] + 1) & 0x1F);
            // The recorded palette cycle advances at 120 Hz, between 300 Hz ticks.
            yield return Wait((n & 1) == 0 ? 2 : 3);
        }
        for (int i = 0; i < 6; i++)
        {
            if (_hiScore[i] == _score[i]) continue;
            if (_hiScore[i] < _score[i]) Array.Copy(_score, _hiScore, 6);
            break;
        }
        ResetScore();
    }

    void ResetScore() => Array.Fill(_score, (byte)'0');
}
