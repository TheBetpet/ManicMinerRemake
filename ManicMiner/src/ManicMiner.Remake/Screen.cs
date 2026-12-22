using ManicMiner.Shared;

namespace ManicMiner.Remake;

/// <summary>Indexed-colour canvas used for drawing and collision detection.</summary>
public sealed class Screen
{
    public const int Width = Cpc.Width, Height = Cpc.Height;
    readonly byte[] _pixels = new byte[Width * Height];
    readonly byte[] _font;

    public ReadOnlySpan<byte> Pixels => _pixels;

    public Screen(byte[] font) { _font = font; }

    static int PixelIndex(int xByte, int y)
    {
        int rows = Math.DivRem(xByte, Width / 4, out int x);
        if (x < 0) { x += Width / 4; rows--; }
        y += rows * 8;
        return (uint)y < Height ? y * Width + x * 4 : -1;
    }

    public byte GetByte(int xByte, int y)
    {
        int index = PixelIndex(xByte, y), result = 0;
        if (index < 0) return 0;
        for (int p = 0; p < 4; p++)
        {
            int colour = _pixels[index + p];
            result |= (colour & 1) << (7 - p);
            result |= ((colour >> 1) & 1) << (3 - p);
        }
        return (byte)result;
    }

    public void SetByte(int xByte, int y, int value)
    {
        int index = PixelIndex(xByte, y);
        if (index < 0) return;
        for (int p = 0; p < 4; p++)
            _pixels[index + p] = (byte)(((value >> (7 - p)) & 1) | (((value >> (3 - p)) & 1) << 1));
    }

    public void Clear() => Array.Clear(_pixels);

    public void TextAt(ReadOnlySpan<byte> chars, int xByte, int y, int xor)
    {
        foreach (byte ch in chars)
        {
            for (int row = 0; row < 8; row++)
            {
                int glyph = _font[ch * 8 + row];
                SetByte(xByte, y + row, ((glyph >> 4) * 0x11) ^ xor);
                SetByte(xByte + 1, y + row, ((glyph & 15) * 0x11) ^ xor);
            }
            xByte += 2;
        }
    }

    public void TileAt(ReadOnlySpan<byte> gfx, int xByte, int y)
    {
        for (int row = 0; row < 8; row++)
        {
            SetByte(xByte, y + row, gfx[row * 2]);
            SetByte(xByte + 1, y + row, gfx[row * 2 + 1]);
        }
    }

    public void ColumnAt(int xByte, int y, int value)
    {
        for (int row = 0; row < 8; row++) SetByte(xByte, y + row, value);
    }

    static int SpriteRow(int row) => row < 128 ? row : row + 24;

    public void Block(ReadOnlySpan<byte> gfx, int xByte, int y)
    {
        for (int row = 0; row < 16; row++)
            for (int x = 0; x < 4; x++)
                SetByte(xByte + x, SpriteRow(y + row), gfx[row * 4 + x]);
    }

    public bool Xor(ReadOnlySpan<byte> gfx, int xByte, int y, int mask, bool detect)
    {
        bool hit = false;
        y &= 0x7F;
        for (int row = 0; row < 16; row++)
        {
            int screenY = SpriteRow(y + row);
            for (int x = 0; x < 4; x++)
            {
                int index = PixelIndex(xByte + x, screenY);
                if (index < 0) continue;
                byte sprite = gfx[row * 4 + x];
                byte colourMask = unchecked((byte)mask);
                // Collision checks overlap and pen-three presence across the same four-pixel group.
                bool overlap = false, solid = false;
                for (int p = 0; p < 4; p++)
                {
                    int old = _pixels[index + p];
                    int colour = Cpc.Pixel(sprite, p);
                    overlap |= (colour & old) != 0;
                    solid |= old == 3;
                    _pixels[index + p] = (byte)(old ^ (colour & Cpc.Pixel(colourMask, p)));
                }
                if (detect && overlap && solid) hit = true;
            }
        }
        return hit;
    }

    public void XorTileAt(ReadOnlySpan<byte> gfx, int xByte, int y, int mask)
    {
        for (int row = 0; row < 8; row++)
            for (int x = 0; x < 2; x++)
            {
                int index = PixelIndex(xByte + x, y + row);
                if (index < 0) continue;
                byte colour = unchecked((byte)(gfx[row * 2 + x] & mask));
                for (int p = 0; p < 4; p++) _pixels[index + p] ^= (byte)Cpc.Pixel(colour, p);
            }
    }

    public void Render(uint[] argb, int[] gamePens, int[] hudPens)
    {
        for (int y = 0; y < Height; y++)
        {
            var palette = y < 128 ? gamePens : hudPens;
            for (int x = 0; x < Width; x++)
            {
                int index = y * Width + x;
                argb[index] = 0xFF000000u | Cpc.Hw[palette[_pixels[index]] & 31];
            }
        }
    }
}
