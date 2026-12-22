using ManicMiner.Shared;
using ManicMiner.Input;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace ManicMiner.Tests;

public class InputTests
{
    [Fact]
    public void MapsSimultaneousKeysToGameActions()
    {
        var keyboard = new KeyboardState(Keys.Left, Keys.Z, Keys.A, Keys.Enter);
        Assert.Equal(GameControls.Left | GameControls.Jump | GameControls.Pause | GameControls.Confirm,
            GameKeyboard.Read(keyboard));
    }

    [Fact]
    public void KeyAliasesAndUnboundKeysBehaveConsistently()
    {
        Assert.Equal(GameControls.Right, GameKeyboard.Read(new KeyboardState(Keys.W, Keys.Right)));
        Assert.Equal(GameControls.MusicGroupOne, GameKeyboard.Read(new KeyboardState(Keys.H, Keys.L)));
        Assert.Equal(GameControls.None, GameKeyboard.Read(new KeyboardState(Keys.D1)));
    }
}
