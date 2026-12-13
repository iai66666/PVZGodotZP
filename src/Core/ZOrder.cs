namespace PVZGodotZP.Core;

/// <summary>
/// Single z-value render ordering. The original builds one item list and sorts by
/// row * 10000 + layer + offset; there is no per-frame Y-sort.
/// </summary>
public static class ZOrder
{
    public const int RowOffset = 10_000;

    public const int UiBottom = 100_000;
    public const int Ground = 200_000;
    public const int Lawn = 300_000;
    public const int GraveStone = 301_000;
    public const int Plant = 302_000;
    public const int Zombie = 303_000;
    public const int Boss = 304_000;
    public const int Projectile = 305_000;
    public const int LawnMower = 306_000;
    public const int Particle = 307_000;
    public const int Top = 400_000;
    public const int Fog = 500_000;
    public const int CoinBank = 600_000;
    public const int UiTop = 700_000;
    public const int AboveUi = 800_000;
    public const int ScreenFade = 900_000;

    public static int Make(int layer, int row, int offset = 0) => row * RowOffset + layer + offset;
}
