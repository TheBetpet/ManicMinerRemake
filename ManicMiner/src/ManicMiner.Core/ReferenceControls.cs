namespace ManicMiner.Core;

/// <summary>Maps reference-engine keyboard input to remake actions for parity checks.</summary>
public static class ReferenceControls
{
    static readonly byte[][] Masks =
    {
        new byte[] { 0x00, 0x01, 0x00, 0x04, 0x04, 0x04, 0x08, 0x04, 0x08, 0x04 },
        new byte[] { 0x02, 0x00, 0x02, 0x08, 0x08, 0x08, 0x04, 0x08, 0x00, 0x08 },
        new byte[] { 0x01, 0x02, 0xE0, 0xC0, 0xC0, 0xC0, 0xC0, 0xC0, 0x80, 0x30 },
        new byte[] { 0x00, 0x00, 0x0C, 0x30, 0x30, 0x30, 0x00, 0x00, 0x00, 0x00 },
        new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x30, 0x30, 0x20, 0x00 }
    };

    public static GameControls FromMatrix(byte[] matrix)
    {
        int Group(int group)
        {
            int result = 0;
            for (int i = 0; i < 10; i++) result |= matrix[i] & Masks[group][i];
            return result;
        }

        GameControls controls = GameControls.None;
        if (Group(0) != 0) controls |= GameControls.Left;
        if (Group(1) != 0) controls |= GameControls.Right;
        if (Group(2) != 0) controls |= GameControls.Jump;
        if (Group(4) != 0) controls |= GameControls.Pause;
        int music = Group(3);
        if ((music & 4) != 0) controls |= GameControls.Confirm;
        if ((music & 8) != 0) controls |= GameControls.AlternateConfirm;
        if ((music & 16) != 0) controls |= GameControls.MusicGroupOne;
        if ((music & 32) != 0) controls |= GameControls.MusicGroupTwo;
        return controls;
    }
}
