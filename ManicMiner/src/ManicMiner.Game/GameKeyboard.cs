using ManicMiner.Shared;
using Microsoft.Xna.Framework.Input;

namespace ManicMiner.Input;

public static class GameKeyboard
{
    static readonly Dictionary<Keys, GameControls> Bindings = new()
    {
        [Keys.Left] = GameControls.Left, [Keys.Q] = GameControls.Left, [Keys.E] = GameControls.Left,
        [Keys.T] = GameControls.Left, [Keys.U] = GameControls.Left, [Keys.O] = GameControls.Left,
        [Keys.Right] = GameControls.Right, [Keys.W] = GameControls.Right, [Keys.R] = GameControls.Right,
        [Keys.Y] = GameControls.Right, [Keys.I] = GameControls.Right, [Keys.P] = GameControls.Right,
        [Keys.OemOpenBrackets] = GameControls.Right,
        [Keys.Up] = GameControls.Jump, [Keys.Insert] = GameControls.Jump,
        [Keys.LeftShift] = GameControls.Jump, [Keys.RightShift] = GameControls.Jump,
        [Keys.LeftControl] = GameControls.Jump, [Keys.RightControl] = GameControls.Jump,
        [Keys.OemPipe] = GameControls.Jump, [Keys.OemQuestion] = GameControls.Jump,
        [Keys.OemPeriod] = GameControls.Jump, [Keys.OemComma] = GameControls.Jump,
        [Keys.Space] = GameControls.Jump, [Keys.M] = GameControls.Jump, [Keys.N] = GameControls.Jump,
        [Keys.B] = GameControls.Jump, [Keys.V] = GameControls.Jump, [Keys.C] = GameControls.Jump,
        [Keys.X] = GameControls.Jump, [Keys.Z] = GameControls.Jump,
        [Keys.A] = GameControls.Pause, [Keys.S] = GameControls.Pause, [Keys.D] = GameControls.Pause,
        [Keys.F] = GameControls.Pause, [Keys.G] = GameControls.Pause,
        [Keys.Enter] = GameControls.Confirm, [Keys.OemCloseBrackets] = GameControls.AlternateConfirm,
        [Keys.OemSemicolon] = GameControls.MusicGroupOne, [Keys.L] = GameControls.MusicGroupOne,
        [Keys.H] = GameControls.MusicGroupOne, [Keys.OemQuotes] = GameControls.MusicGroupTwo,
        [Keys.K] = GameControls.MusicGroupTwo, [Keys.J] = GameControls.MusicGroupTwo
    };

    public static GameControls Read(KeyboardState keyboard)
    {
        GameControls controls = GameControls.None;
        foreach (var key in keyboard.GetPressedKeys())
            if (Bindings.TryGetValue(key, out var action)) controls |= action;
        return controls;
    }
}
