using ManicMiner.Remake;
using Xunit;

namespace ManicMiner.Tests;

public class ScreenTests
{
    static Screen New() => new(TestAssets.Data.Font);

    [Fact]
    public void DrawingUsesIndependentPixelRows()
    {
        var s = New();
        s.SetByte(0, 0, 0xFF);
        s.SetByte(0, 8, 0x5A);
        Assert.Equal(0xFF, s.GetByte(0, 0));
        Assert.Equal(0, s.GetByte(0, 1));
        Assert.Equal(0x5A, s.GetByte(0, 8));
    }

    [Fact]
    public void SpriteRowsBeyondTheCavernSpillIntoTheHud()
    {
        var s = New();
        var sprite = new byte[64];
        sprite[4] = 0xFF;
        s.Block(sprite, 0, 127);
        Assert.Equal(0, s.GetByte(0, 128));
        Assert.Equal(0xFF, s.GetByte(0, 152));
    }

    [Fact]
    public void XorTwiceRestoresTheScreen()
    {
        var s = New();
        var gfx = TestAssets.Data.Sprite(GameData.WillyFrame(1)).ToArray();
        s.Xor(gfx, 10, 40, 0xFF, false);
        Assert.Contains(s.Pixels.ToArray(), b => b != 0);
        s.Xor(gfx, 10, 40, 0xFF, false);
        Assert.All(s.Pixels.ToArray(), b => Assert.Equal(0, b));
    }

    [Fact]
    public void XorDetectsOverlapOnlyOnPenThreePixels()
    {
        var s = New();
        var gfx = new byte[64];
        gfx[0] = 0xFF;
        Assert.False(s.Xor(gfx, 4, 8, 0xFF, true));    // empty screen: nothing to hit
        Assert.True(s.Xor(gfx, 4, 8, 0xFF, true));     // same pixels now set (pen 3): collision
    }

    [Fact]
    public void CollisionChecksTheWholeFourPixelGroup()
    {
        var s = New();
        s.SetByte(4, 8, 0xC8);
        var gfx = new byte[64];
        gfx[0] = 0x40;
        Assert.True(s.Xor(gfx, 4, 8, 0xFF, true));
    }

    [Fact]
    public void XorOfBlankSpriteChangesNothing()
    {
        var s = New();
        s.Xor(TestAssets.Data.Sprite(GameData.Blank), 0, 0, 0xFF, true);
        Assert.All(s.Pixels.ToArray(), b => Assert.Equal(0, b));
    }

    [Fact]
    public void TextDrawsGlyphsAndClearWipesThem()
    {
        var s = New();
        s.TextAt(new[] { (byte)'A' }, 0, 0, 0);
        Assert.Contains(s.Pixels.ToArray(), b => b != 0);
        s.Clear();
        Assert.All(s.Pixels.ToArray(), b => Assert.Equal(0, b));
    }

    [Fact]
    public void TileColumnsWrapToTheNextTileRow()
    {
        var s = New();
        s.SetByte(64, 0, 0x5A);
        Assert.Equal(0x5A, s.GetByte(0, 8));
    }

    [Fact]
    public void DrawingOutsideTheCanvasIsClipped()
    {
        var s = New();
        s.SetByte(0, -1, 0xFF);
        s.SetByte(0, Screen.Height, 0xFF);
        Assert.All(s.Pixels.ToArray(), pixel => Assert.Equal(0, pixel));
        Assert.Equal(0, s.GetByte(0, Screen.Height));
    }

    [Fact]
    public void RenderProducesOpaquePixelsOfThePaletteColours()
    {
        var s = New();
        s.SetByte(0, 0, 0xFF);
        var argb = new uint[Screen.Width * Screen.Height];
        s.Render(argb, new[] { 0, 1, 2, 3 }, new[] { 0, 1, 2, 3 });
        Assert.All(argb, p => Assert.Equal(0xFFu, p >> 24));
    }

    [Fact]
    public void MenuKeepsTheLastSelectedItemVisibleAboveTheFooter()
    {
        var pixels = new uint[Screen.Width * Screen.Height];
        var items = Enumerable.Range(0, 20).Select(i => $"Cavern {i + 1}").ToArray();
        MenuScreen.Render(TestAssets.Data, pixels, "SELECT GAME", items, 19, "Enter=play");

        var lastRow = pixels.AsSpan(160 * Screen.Width, 8 * Screen.Width).ToArray();
        Assert.Contains(0xFFFFFFFFu, lastRow);
    }
}
