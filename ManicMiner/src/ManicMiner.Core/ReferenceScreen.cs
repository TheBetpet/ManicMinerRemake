namespace ManicMiner.Core;

public static class ReferenceScreen
{
    public static int RowAddress(int y) => 0xC000 + (y >> 3) * 64 + (y & 7) * 0x800;
}
