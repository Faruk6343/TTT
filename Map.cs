namespace AsciiRaycaster;

/// <summary>
/// 16x16 ızgara tabanlı harita.
/// 1 = duvar, 0 = boş alan.
/// Data[satır, sütun] düzeninde.
/// </summary>
internal sealed class Map
{
    private static readonly byte[,] Data = new byte[16, 16]
    {
        { 1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1 },
        { 1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,1 },
        { 1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,1 },
        { 1,0,0,1,1,1,0,0,0,0,0,0,0,0,0,1 },
        { 1,0,0,1,0,0,0,0,0,1,0,0,0,0,0,1 },
        { 1,0,0,1,0,0,0,0,0,1,0,0,1,1,0,1 },
        { 1,0,0,0,0,0,0,0,0,1,0,0,0,0,0,1 },
        { 1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,1 },
        { 1,0,0,0,1,1,0,0,0,0,0,0,0,0,0,1 },
        { 1,0,0,0,0,0,0,0,0,0,1,1,1,0,0,1 },
        { 1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,1 },
        { 1,0,1,0,0,0,0,0,0,0,0,0,0,0,0,1 },
        { 1,0,1,0,0,0,0,0,0,0,0,0,0,0,0,1 },
        { 1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,1 },
        { 1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,1 },
        { 1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1 },
    };

    public const int W = 16;
    public const int H = 16;

    /// <summary>Koordinat duvar mı? Harita dışı da duvar sayılır.</summary>
    public bool IsWall(int x, int y)
    {
        if ((uint)x >= W || (uint)y >= H) return true;
        return Data[y, x] != 0;
    }
}
