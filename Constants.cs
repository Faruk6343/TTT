namespace AsciiRaycaster;

/// <summary>
/// Tüm sabit değerler burada toplanır.
/// 800x600 pencere → 80 sütun x 50 satır karakter grid
/// Her hücre: 10x12 piksel
/// </summary>
internal static class Constants
{
    // --- Pencere ---
    public const int WIN_W = 800;
    public const int WIN_H = 600;

    // --- Karakter Grid ---
    public const int COLS   = 80;   // yatay hücre sayısı
    public const int ROWS   = 50;   // dikey  hücre sayısı
    public const int CELL_W = WIN_W / COLS;  // = 10 px
    public const int CELL_H = WIN_H / ROWS;  // = 12 px

    // --- ASCII Yoğunluk Skalası ---
    // Indeks 0 → en yoğun (yakın/parlak)
    // Son  → en seyrek (uzak/karanlık)
    public const string DENSITY = "@#%8&Wo*+=~-:,. ";

    // --- Oyuncu Hızları ---
    public const double MOVE_SPEED = 3.5;   // birim/saniye
    public const double ROT_SPEED  = 2.5;   // radyan/saniye

    // --- Minimap ---
    public const int MM_OX = 2;   // sağ kenardan offset (sütun)
    public const int MM_OY = 1;   // üst kenardan offset (satır)
}
