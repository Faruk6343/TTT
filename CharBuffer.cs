namespace AsciiRaycaster;

/// <summary>
/// 2B karakter tamponu.
/// Her hücre bir char + Color çifti tutar.
/// RayCaster bu tampona yazar; AsciiRenderer ekrana çizer.
/// </summary>
internal sealed class CharBuffer
{
    public readonly int Cols;
    public readonly int Rows;

    // Tek boyutlu dizi: index = y * Cols + x
    private readonly char[]  _chars;
    private readonly Color[] _colors;

    public CharBuffer(int cols, int rows)
    {
        Cols    = cols;
        Rows    = rows;
        _chars  = new char [cols * rows];
        _colors = new Color[cols * rows];
        Clear();
    }

    /// <summary>Hücreyi yazar. Sınır dışı erişimde sessizce döner.</summary>
    public void Set(int x, int y, char c, Color col)
    {
        if ((uint)x >= (uint)Cols || (uint)y >= (uint)Rows) return;
        int i     = y * Cols + x;
        _chars [i] = c;
        _colors[i] = col;
    }

    public char  GetChar (int x, int y) => _chars [y * Cols + x];
    public Color GetColor(int x, int y) => _colors[y * Cols + x];

    /// <summary>Tüm tamponu boşluk / siyahla doldurur.</summary>
    public void Clear()
    {
        Array.Fill(_chars,  ' ');
        Array.Fill(_colors, Color.Black);
    }
}
