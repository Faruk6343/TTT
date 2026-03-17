namespace AsciiRaycaster;

internal enum PortraitState { Idle, Talking }

/// <summary>
/// NPC büst portresini CharBuffer'ın sol 34 sütununa çizer.
/// maxRow parametresi alt panelin (cevap alanı) üstünde çizimi keser.
///
/// SilhouetteData: kafa boyutu, saç stili, renk şeması.
/// PortraitState: Idle → nefes + göz kırpma / Talking → 3 fazlı ağız.
/// </summary>
internal static class CharPortrait
{
    private const int CX = 17;  // portre merkezi X
    private const int BY = 11;  // baş merkezi Y (temel)

    // =================================================================
    public static void Draw(CharBuffer buf,
                            PortraitState state,
                            double t,
                            SilhouetteData d,
                            int maxRow = Constants.ROWS - 1)
    {
        // Sol 34 sütun + ayraç temizle
        for (int y = 0; y <= maxRow; y++)
        for (int x = 0; x < 36; x++)
            buf.Set(x, y, ' ', Color.Black);

        // Nefes ofseti
        int breathY = (state == PortraitState.Idle && Math.Sin(t * 1.4) > 0.4) ? -1 : 0;
        int hy = BY + breathY;

        // --- Saç ---
        DrawHair(buf, d, hy, maxRow);

        // --- Baş ---
        FillEllipse(buf, CX, hy, d.HeadRx, d.HeadRy, '#', d.Mid, maxRow);
        OutlineEllipse(buf, CX, hy, d.HeadRx, d.HeadRy, '%', d.Dark, maxRow);
        // Aydınlatma: sağ üst çeyrek
        FillEllipseQuadrant(buf, CX + 2, hy - 2,
            Math.Max(1, d.HeadRx / 2), Math.Max(1, d.HeadRy / 2),
            '#', d.Highlight, maxRow);

        // --- Gözler / Gözlük ---
        DrawEyes(buf, hy, state, t, d, maxRow);

        // --- Burun ---
        SafeSet(buf, CX,     hy + 2, '^', d.Mid,  maxRow);
        SafeSet(buf, CX - 1, hy + 3, '/', d.Dark, maxRow);
        SafeSet(buf, CX + 1, hy + 3, '\\', d.Dark, maxRow);

        // --- Ağız ---
        DrawMouth(buf, CX, hy + 5, state, t, d, maxRow);

        // --- Yara izi ---
        if (d.HasScar)
            VLine(buf, CX + 3, hy - 1, hy + 4, '/', d.Bright, maxRow);

        // --- Çene çizgisi ---
        HLine(buf, CX - d.HeadRx + 1, CX + d.HeadRx - 1,
              hy + d.HeadRy, '_', d.Dark, maxRow);

        // --- Boyun ---
        int neckY = hy + d.HeadRy + 1;
        FillRect(buf, CX - 3, neckY, 7, 3, '#', d.Dark, maxRow);

        // --- Omuzlar / Gövde ---
        DrawShoulders(buf, neckY + 3, d, maxRow);

        // --- Dikey ayraç çizgisi (sütun 35) ---
        for (int y = 0; y <= maxRow; y++)
            buf.Set(35, y, '|', Color.FromArgb(0, 160, 160));
    }

    // -----------------------------------------------------------------
    //  Saç
    // -----------------------------------------------------------------
    private static void DrawHair(CharBuffer buf, SilhouetteData d,
                                 int hy, int maxRow)
    {
        if (d.HairStyle == 3) return;  // kel

        Color hc = d.Dark;

        switch (d.HairStyle)
        {
            case 0:  // kısa
                FillEllipseHalf(buf, CX, hy - 1, d.HeadRx, d.HairRows,
                    top: true, '#', hc, maxRow);
                break;

            case 1:  // uzun (yanlardan da sarkar)
                FillEllipseHalf(buf, CX, hy - 1, d.HeadRx, d.HairRows + 1,
                    top: true, '#', hc, maxRow);
                // Yanlara sarkan saç
                for (int row = 0; row < 6; row++)
                {
                    SafeSet(buf, CX - d.HeadRx,     hy + row, '#', hc, maxRow);
                    SafeSet(buf, CX - d.HeadRx - 1, hy + row, '|', hc, maxRow);
                    SafeSet(buf, CX + d.HeadRx,     hy + row, '#', hc, maxRow);
                    SafeSet(buf, CX + d.HeadRx + 1, hy + row, '|', hc, maxRow);
                }
                break;

            case 2:  // mohawk
                for (int row = 0; row < d.HairRows + 2; row++)
                    HLine(buf, CX - 1, CX + 1,
                          hy - d.HeadRy - row, '|', hc, maxRow);
                break;
        }
    }

    // -----------------------------------------------------------------
    //  Gözler + Gözlük
    // -----------------------------------------------------------------
    private static void DrawEyes(CharBuffer buf, int hy, PortraitState state,
                                 double t, SilhouetteData d, int maxRow)
    {
        bool blink = state == PortraitState.Idle && (t % 4.5 < 0.14);
        int  ey    = hy - 1;
        int  lx = CX - 4, rx = CX + 4;

        Color white = Color.FromArgb(225, 205, 185);
        Color pupil = d.Dark;

        if (blink)
        {
            SafeSet(buf, lx, ey, '-', pupil, maxRow);
            SafeSet(buf, rx, ey, '-', pupil, maxRow);
            return;
        }

        // Beyazlar
        SafeSet(buf, lx - 1, ey, '(', white, maxRow);
        SafeSet(buf, lx,     ey, 'o', pupil, maxRow);
        SafeSet(buf, lx + 1, ey, ')', white, maxRow);
        SafeSet(buf, rx - 1, ey, '(', white, maxRow);
        SafeSet(buf, rx,     ey, 'o', pupil, maxRow);
        SafeSet(buf, rx + 1, ey, ')', white, maxRow);

        // Kaşlar
        HLine(buf, lx - 1, lx + 1, ey - 1, '-', d.Mid,  maxRow);
        HLine(buf, rx - 1, rx + 1, ey - 1, '-', d.Mid,  maxRow);

        // Gözlük
        if (d.HasGlasses)
        {
            Color gc = Color.FromArgb(0, 180, 180);
            SafeSet(buf, lx - 2, ey, '[', gc, maxRow);
            SafeSet(buf, lx + 2, ey, ']', gc, maxRow);
            SafeSet(buf, rx - 2, ey, '[', gc, maxRow);
            SafeSet(buf, rx + 2, ey, ']', gc, maxRow);
            SafeSet(buf, CX,     ey, '-', gc, maxRow);
        }
    }

    // -----------------------------------------------------------------
    //  Ağız (3 faz konuşma animasyonu)
    // -----------------------------------------------------------------
    private static void DrawMouth(CharBuffer buf, int mx, int my,
                                  PortraitState state, double t,
                                  SilhouetteData d, int maxRow)
    {
        Color lip   = d.Bright;
        Color inner = d.Dark;
        Color tooth = Color.FromArgb(235, 220, 200);

        if (state == PortraitState.Idle)
        {
            HLine(buf, mx - 3, mx + 3, my, '-', lip, maxRow);
            return;
        }

        int phase = (int)(t * 2.8) % 3;
        switch (phase)
        {
            case 0:
                HLine(buf, mx - 3, mx + 3, my, '-', lip, maxRow);
                break;
            case 1:
                SafeSet(buf, mx - 3, my, '(', lip, maxRow);
                HLine(buf, mx - 2, mx + 2, my, '_', inner, maxRow);
                SafeSet(buf, mx + 3, my, ')', lip, maxRow);
                break;
            case 2:
                SafeSet(buf, mx - 3, my - 1, '(', lip, maxRow);
                SafeSet(buf, mx + 3, my - 1, ')', lip, maxRow);
                HLine(buf, mx - 2, mx + 2, my, '#', tooth, maxRow);
                HLine(buf, mx - 3, mx + 3, my + 1, '~', lip, maxRow);
                break;
        }
    }

    // -----------------------------------------------------------------
    //  Omuzlar ve gövde
    // -----------------------------------------------------------------
    private static void DrawShoulders(CharBuffer buf, int y0,
                                      SilhouetteData d, int maxRow)
    {
        for (int row = 0; row < 18; row++)
        {
            int y = y0 + row;
            if (y > maxRow) break;
            int hw = Math.Min(d.ShoulderHW + row / 2, 17);
            double b = Math.Max(0.3, 0.9 - row * 0.025);
            Color col = row < 4
                ? Color.FromArgb((int)(d.Bright.R * b), (int)(d.Bright.G * b), (int)(d.Bright.B * b))
                : Color.FromArgb((int)(d.Mid.R * b),    (int)(d.Mid.G * b),    (int)(d.Mid.B * b));
            HLine(buf, CX - hw, CX + hw, y, '#', col, maxRow);
            // Kenar gölgesi
            SafeSet(buf, CX - hw, y, '@', d.Dark, maxRow);
            SafeSet(buf, CX + hw, y, '@', d.Dark, maxRow);
        }
    }

    // =================================================================
    //  Primitifler
    // =================================================================
    private static void SafeSet(CharBuffer buf, int x, int y, char c, Color col, int maxRow)
    {
        if (y <= maxRow) buf.Set(x, y, c, col);
    }

    private static void FillEllipse(CharBuffer buf,
        int cx, int cy, int rx, int ry, char c, Color col, int maxRow)
    {
        for (int y = cy - ry; y <= cy + ry; y++)
        {
            if (y > maxRow) break;
            double dy  = (double)(y - cy) / ry;
            double dxd = Math.Sqrt(Math.Max(0, 1 - dy * dy)) * rx;
            for (int x = cx - (int)dxd; x <= cx + (int)dxd; x++)
                buf.Set(x, y, c, col);
        }
    }

    private static void FillEllipseHalf(CharBuffer buf,
        int cx, int cy, int rx, int ry, bool top, char c, Color col, int maxRow)
    {
        for (int y = cy - ry; y <= cy + ry; y++)
        {
            if (top  && y > cy) continue;
            if (!top && y < cy) continue;
            if (y > maxRow) break;
            double dy  = (double)(y - cy) / ry;
            double dxd = Math.Sqrt(Math.Max(0, 1 - dy * dy)) * rx;
            for (int x = cx - (int)dxd; x <= cx + (int)dxd; x++)
                buf.Set(x, y, c, col);
        }
    }

    private static void FillEllipseQuadrant(CharBuffer buf,
        int cx, int cy, int rx, int ry, char c, Color col, int maxRow)
    {
        for (int y = cy - ry; y <= cy; y++)
        {
            if (y > maxRow) break;
            double dy  = (double)(y - cy) / ry;
            double dxd = Math.Sqrt(Math.Max(0, 1 - dy * dy)) * rx;
            for (int x = cx; x <= cx + (int)dxd; x++)
                buf.Set(x, y, c, col);
        }
    }

    private static void OutlineEllipse(CharBuffer buf,
        int cx, int cy, int rx, int ry, char c, Color col, int maxRow)
    {
        for (int y = cy - ry; y <= cy + ry; y++)
        {
            if (y > maxRow) break;
            double dy  = (double)(y - cy) / ry;
            double dxd = Math.Sqrt(Math.Max(0, 1 - dy * dy)) * rx;
            buf.Set(cx - (int)dxd, y, c, col);
            buf.Set(cx + (int)dxd, y, c, col);
        }
    }

    private static void FillRect(CharBuffer buf,
        int x, int y, int w, int h, char c, Color col, int maxRow)
    {
        for (int dy = 0; dy < h; dy++)
        {
            if (y + dy > maxRow) break;
            for (int dx = 0; dx < w; dx++)
                buf.Set(x + dx, y + dy, c, col);
        }
    }

    private static void HLine(CharBuffer buf,
        int x1, int x2, int y, char c, Color col, int maxRow)
    {
        if (y > maxRow) return;
        for (int x = x1; x <= x2; x++)
            buf.Set(x, y, c, col);
    }

    private static void VLine(CharBuffer buf,
        int x, int y1, int y2, char c, Color col, int maxRow)
    {
        for (int y = y1; y <= y2; y++)
            SafeSet(buf, x, y, c, col, maxRow);
    }
}
