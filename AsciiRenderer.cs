using System.Drawing.Text;

namespace AsciiRaycaster;

/// <summary>
/// CharBuffer'ı GDI+ Graphics üzerine çizer.
///
/// Optimizasyonlar:
///  - Tek SolidBrush nesnesi (rengi her seferinde değiştirilir)
///  - ASCII 32-127 için önceden oluşturulmuş string dizisi
///  - SingleBitPerPixelGridFit → en hızlı metin rendering modu
///  - Boşluklar (char == ' ') atlanır
/// </summary>
internal sealed class AsciiRenderer : IDisposable
{
    private readonly Font         _font;
    private readonly SolidBrush   _brush;
    private readonly StringFormat _fmt;

    // Printable ASCII için önceden oluşturulmuş tek karakterli string'ler
    // DrawString her çağrısında yeni string alloc'u engeller
    private readonly string[] _charStr = new string[128];

    public AsciiRenderer()
    {
        // CELL_H = 12px → font height ≈ 10px
        _font  = new Font("Consolas", Constants.CELL_H * 0.92f,
                          FontStyle.Regular, GraphicsUnit.Pixel);
        _brush = new SolidBrush(Color.White);
        _fmt   = new StringFormat(StringFormat.GenericTypographic)
        {
            FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip
        };

        for (int i = 32; i < 128; i++)
            _charStr[i] = ((char)i).ToString();
    }

    /// <summary>
    /// Tüm tamponu Graphics g üzerine çizer.
    /// Her frame çağrılır; arka tampona (Bitmap) çizilir.
    /// </summary>
    public void Draw(Graphics g, CharBuffer buf)
    {
        g.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
        g.Clear(Color.Black);

        float cw = Constants.CELL_W;
        float ch = Constants.CELL_H;

        for (int y = 0; y < buf.Rows; y++)
        for (int x = 0; x < buf.Cols; x++)
        {
            char c = buf.GetChar(x, y);
            if (c <= ' ') continue;  // boşlukları atla

            _brush.Color = buf.GetColor(x, y);

            string s = (c < 128 && _charStr[c] != null)
                ? _charStr[c]
                : c.ToString();

            // -1 offset: DrawString sol/üste 1px iç boşluk ekler
            g.DrawString(s, _font, _brush,
                x * cw - 1f,
                y * ch - 1f,
                _fmt);
        }
    }

    public void Dispose()
    {
        _font.Dispose();
        _brush.Dispose();
        _fmt.Dispose();
    }
}
