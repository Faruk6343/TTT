namespace AsciiRaycaster;

/// <summary>
/// GlitchRunner renk paleti.
/// Duvarlar: Kuzey/Güney → Cyan, Doğu/Batı → Magenta
/// Mesafeyle sönümleme (fade) uygulanır.
/// </summary>
internal static class ColorPalette
{
    // --- Temel renkler ---
    public static readonly Color NeonCyan    = Color.FromArgb(0,   255, 220);
    public static readonly Color NeonMagenta = Color.FromArgb(200,   0, 255);
    public static readonly Color NeonGreen   = Color.FromArgb(0,   220,  80);

    // --- Duvar rengi (mesafeyle solar) ---
    public static Color WallNS(double dist) =>
        Fade(NeonCyan,    dist, nearDist: 0.8, farDist: 9.0);

    public static Color WallEW(double dist) =>
        Fade(NeonMagenta, dist, nearDist: 0.8, farDist: 9.0);

    // --- Tavan rengi ---
    public static Color Ceiling(double dist) =>
        Fade(Color.FromArgb(25, 0, 60), dist, nearDist: 0.3, farDist: 5.0);

    // --- Zemin rengi ---
    public static Color Floor(double dist) =>
        Fade(Color.FromArgb(0, 50, 70), dist, nearDist: 0.3, farDist: 5.0);

    // --- Minimap ---
    public static readonly Color MinimapWall   = Color.FromArgb(0,  90,  90);
    public static readonly Color MinimapFloor  = Color.FromArgb(10, 10,  25);
    public static readonly Color MinimapPlayer = Color.Yellow;
    public static readonly Color MinimapDir    = Color.Cyan;

    // --- HUD ---
    public static readonly Color HudGreen = Color.FromArgb(0, 200, 80);

    // -----------------------------------------------------------------
    // Yardımcı: rengi mesafeyle lineer solar
    // -----------------------------------------------------------------
    private static Color Fade(Color c, double dist, double nearDist, double farDist)
    {
        double t = Math.Clamp((dist - nearDist) / (farDist - nearDist), 0.0, 1.0);
        double b = 1.0 - t;   // brightness [0..1]
        return Color.FromArgb(
            (int)(c.R * b),
            (int)(c.G * b),
            (int)(c.B * b));
    }
}
