namespace AsciiRaycaster;

/// <summary>
/// Portre çizicisine iletilen prosedürel silüet parametreleri.
/// Her NPC'ye özgü bir görünüm sağlar.
/// </summary>
internal sealed class SilhouetteData
{
    public int HeadRx = 7;       // baş yatay yarıçap (karakter cinsinden)
    public int HeadRy = 6;       // baş dikey yarıçap
    public int ShoulderHW = 10;  // omuz yarı genişlik
    public int HairStyle = 0;    // 0=kısa  1=uzun  2=mohawk  3=kel
    public int HairRows  = 2;    // saç satır yüksekliği
    public bool HasGlasses = false;
    public bool HasScar    = false;

    // Üç renk tonu — hepsi kırmızı varyasyonu
    public Color Dark;
    public Color Mid;
    public Color Bright;
    public Color Highlight;
}

/// <summary>
/// Seed'den deterministik insan silüeti parametresi üretir.
/// Aynı seed → her zaman aynı silüet.
/// </summary>
internal static class SilhouetteGenerator
{
    public static SilhouetteData Generate(int seed)
    {
        var rng = new Random(seed);
        var d   = new SilhouetteData();

        // Kafa şekli (ince/orta/geniş × kısa/orta/uzun)
        d.HeadRx = rng.Next(5, 10);
        d.HeadRy = rng.Next(5, 8);

        // Omuz
        d.ShoulderHW = rng.Next(8, 14);

        // Saç
        d.HairStyle = rng.Next(0, 4);
        d.HairRows  = rng.Next(1, 4);

        // Aksesuarlar
        d.HasGlasses = rng.Next(0, 5) == 0;
        d.HasScar    = rng.Next(0, 4) == 0;

        // Renk varyasyonu — 5 farklı kırmızı ton grubu
        int scheme = rng.Next(0, 5);
        (d.Dark, d.Mid, d.Bright, d.Highlight) = scheme switch
        {
            0 => (  // standart kırmızı
                Color.FromArgb(70,  4,  0),
                Color.FromArgb(150, 18,  0),
                Color.FromArgb(215, 45,  5),
                Color.FromArgb(240, 80, 15)),
            1 => (  // parlak kırmızı
                Color.FromArgb(90,  8,  2),
                Color.FromArgb(185, 25,  2),
                Color.FromArgb(240, 60,  8),
                Color.FromArgb(255,100, 25)),
            2 => (  // turuncu-kırmızı
                Color.FromArgb(80, 20,  0),
                Color.FromArgb(170, 52,  2),
                Color.FromArgb(230, 90, 12),
                Color.FromArgb(250,130, 30)),
            3 => (  // kahverengi-kırmızı
                Color.FromArgb(55,  8,  5),
                Color.FromArgb(110, 16, 10),
                Color.FromArgb(160, 36, 16),
                Color.FromArgb(190, 60, 25)),
            _ => (  // karanlık kızıl
                Color.FromArgb(60,  5,  8),
                Color.FromArgb(120, 10, 18),
                Color.FromArgb(175, 28, 35),
                Color.FromArgb(210, 55, 55)),
        };

        return d;
    }
}
