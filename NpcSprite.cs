namespace AsciiRaycaster;

/// <summary>
/// 16x20 ASCII insan silüeti — 3B dünya renderı için.
/// Her hücre 10x12 px; sprW/sprH oranı buna göre düzeltilmiştir.
/// Kırmızı ton katmanları: koyu(boyun/bacak) / orta(gövde) / parlak(omuz).
/// </summary>
internal static class NpcSprite
{
    public const int W = 16;
    public const int H = 20;

    // Tam 16 karakter, boşluk = şeffaf piksel
    private static readonly string[] _art =
    {
        "    ########    ",  //  0  baş üst
        "  ############  ",  //  1  baş
        "  ############  ",  //  2  baş
        "  ## oo  oo ##  ",  //  3  gözler
        "  ##   --   ##  ",  //  4  burun
        "  ##  ----  ##  ",  //  5  ağız
        "  ############  ",  //  6  çene
        "   ##########   ",  //  7  çene dar
        "      ####      ",  //  8  boyun
        "      ####      ",  //  9  boyun
        " ############## ",  // 10  omuzlar
        "################",  // 11  omuzlar tam
        "################",  // 12  göğüs
        "## ########## ##",  // 13  gövde
        "## ########## ##",  // 14  gövde
        "  ############  ",  // 15  bel
        "  ####    ####  ",  // 16  kalça/bacak ayrımı
        "   ###    ###   ",  // 17  uyluk
        "   ###    ###   ",  // 18  bacak
        "  ####    ####  ",  // 19  ayak
    };

    public static char GetChar(int x, int y)
    {
        if ((uint)y >= H || (uint)x >= W) return ' ';
        return _art[y][x];
    }

    public static Color GetColor(int x, int y, double dist)
    {
        char c = GetChar(x, y);
        if (c == ' ') return Color.Black;

        double b = Math.Clamp(1.0 - dist / 10.0, 0.08, 1.0);

        // Yüz detayları
        if (c == 'o') return Color.FromArgb((int)(220 * b), (int)(175 * b), (int)(135 * b));
        if (c == '-') return Color.FromArgb((int)(185 * b), (int)(70  * b), (int)(35  * b));

        return y switch
        {
            <= 7  => Color.FromArgb((int)(150 * b), (int)(18 * b), 0),         // baş: orta kırmızı
            <= 9  => Color.FromArgb((int)(75  * b), (int)(5  * b), 0),         // boyun: koyu
            <= 11 => Color.FromArgb((int)(220 * b), (int)(45 * b), (int)(5*b)),// omuz: parlak
            <= 15 => Color.FromArgb((int)(165 * b), (int)(22 * b), 0),         // gövde: orta
            _     => Color.FromArgb((int)(90  * b), (int)(10 * b), 0),         // bacak: koyu
        };
    }
}
