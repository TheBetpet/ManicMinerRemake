namespace ManicMiner.Core;

internal static class ReferenceSound
{
    static EnvelopeSection[] ReadEnvelope(byte[] memory, int address)
    {
        var sections = new EnvelopeSection[memory[address]];
        for (int i = 0; i < sections.Length; i++)
        {
            int start = address + 1 + i * 3;
            sections[i] = new EnvelopeSection(memory[start], (sbyte)memory[start + 1], memory[start + 2]);
        }
        return sections;
    }

    public static void DefineAmpEnvelope(this CpcSound sound, int number, byte[] memory, int address) =>
        sound.DefineAmpEnvelope(number, ReadEnvelope(memory, address));

    public static void DefineToneEnvelope(this CpcSound sound, int number, byte[] memory, int address) =>
        sound.DefineToneEnvelope(number, ReadEnvelope(memory, address));

    public static void Queue(this CpcSound sound, byte[] memory, int address)
    {
        int status = memory[address];
        sound.Queue((SoundChannels)(status & 7), (status & 128) != 0,
            memory[address + 1], memory[address + 2], memory[address + 3] | (memory[address + 4] << 8),
            memory[address + 5], memory[address + 6],
            unchecked((short)(memory[address + 7] | (memory[address + 8] << 8))));
    }

    public static int Check(this CpcSound sound, int channel)
    {
        SoundChannels selected = channel == 1 ? SoundChannels.A : channel == 2 ? SoundChannels.B : SoundChannels.C;
        return sound.FreeSlots(selected) | (sound.IsPlaying(selected) ? 128 : 0);
    }
}
