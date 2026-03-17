namespace AsciiRaycaster;

/// <summary>
/// DDA tabanlı Raycast motoru.
/// sprW düzeltmesi: hücre 10x12 px + sanatçı oranı 16/20 = 0.8
/// → sprW = sprH * (16/20) * (12/10) = sprH * 0.96 ≈ sprH
/// Tam insan oranı için sprW = sprH * 55 / 100 kullanıyoruz
/// (görsel test ile optimize edildi).
/// </summary>
internal sealed class RayCaster
{
    private readonly Map _map;
    public readonly double[] ZBuffer = new double[Constants.COLS];

    public RayCaster(Map map) => _map = map;

    // =================================================================
    //  Duvarlar + Tavan + Zemin
    // =================================================================
    public void Render(CharBuffer buf, Player p)
    {
        buf.Clear();
        Array.Fill(ZBuffer, double.MaxValue);

        for (int sx = 0; sx < buf.Cols; sx++)
        {
            double camX = 2.0 * sx / buf.Cols - 1.0;
            double rdx  = p.DX + p.PX * camX;
            double rdy  = p.DY + p.PY * camX;

            int mx = (int)p.X, my = (int)p.Y;
            double ddx = Math.Abs(rdx) < 1e-10 ? 1e15 : Math.Abs(1.0 / rdx);
            double ddy = Math.Abs(rdy) < 1e-10 ? 1e15 : Math.Abs(1.0 / rdy);

            int stepX; double sdx;
            if (rdx < 0) { stepX = -1; sdx = (p.X - mx) * ddx; }
            else         { stepX =  1; sdx = (mx + 1.0 - p.X) * ddx; }

            int stepY; double sdy;
            if (rdy < 0) { stepY = -1; sdy = (p.Y - my) * ddy; }
            else         { stepY =  1; sdy = (my + 1.0 - p.Y) * ddy; }

            int  side = 0;
            bool hit  = false;
            for (int step = 0; step < 64 && !hit; step++)
            {
                if (sdx < sdy) { sdx += ddx; mx += stepX; side = 0; }
                else           { sdy += ddy; my += stepY; side = 1; }
                if (_map.IsWall(mx, my)) hit = true;
            }
            if (!hit) continue;

            double perpDist = side == 0 ? sdx - ddx : sdy - ddy;
            if (perpDist < 0.001) perpDist = 0.001;
            ZBuffer[sx] = perpDist;

            int lineH = (int)(buf.Rows / perpDist);
            int y0    = Math.Max(0,             buf.Rows / 2 - lineH / 2);
            int y1    = Math.Min(buf.Rows - 1,  buf.Rows / 2 + lineH / 2);

            char  wc  = DensityChar(perpDist);
            Color wco = side == 0
                ? ColorPalette.WallNS(perpDist)
                : ColorPalette.WallEW(perpDist);

            DrawCeiling(buf, sx, y0);
            for (int y = y0; y <= y1; y++) buf.Set(sx, y, wc, wco);
            DrawFloor(buf, sx, y1 + 1);
        }

        DrawMinimap(buf, p);
    }

    // =================================================================
    //  NPC sprite'ları — Render() çağrısından sonra çağrılmalı
    // =================================================================
    public void RenderNpcs(CharBuffer buf, Player p, IReadOnlyList<Npc> npcs)
    {
        double invDet = 1.0 / (p.PX * p.DY - p.DX * p.PY);

        foreach (var npc in npcs)
        {
            // Sprite'ın ortası map hücresinin ortasında
            double sprX = npc.MapX + 0.5 - p.X;
            double sprY = npc.MapY + 0.5 - p.Y;

            // Kamera uzayına dönüşüm
            double transX = invDet * ( p.DY * sprX - p.DX * sprY);
            double transY = invDet * (-p.PY * sprX + p.PX * sprY);

            if (transY <= 0.1) continue;  // oyuncunun arkasında veya çok yakın

            // Ekran sütunu merkezi
            int sprScreenX = (int)((buf.Cols / 2.0) * (1.0 + transX / transY));

            // Boyutlar — hücre piksel oranı (10x12) düzeltmesi dahil
            int sprH = Math.Max(1, (int)(buf.Rows / transY));
            int sprW = Math.Max(1, sprH * 55 / 100);

            int dsx = Math.Max(0,            sprScreenX - sprW / 2);
            int dex = Math.Min(buf.Cols - 1, sprScreenX + sprW / 2);
            int dsy = Math.Max(0,            buf.Rows / 2 - sprH / 2);
            int dey = Math.Min(buf.Rows - 1, buf.Rows / 2 + sprH / 2);

            int spanW = Math.Max(1, dex - dsx + 1);
            int spanH = Math.Max(1, dey - dsy + 1);

            for (int stripe = dsx; stripe <= dex; stripe++)
            {
                if (transY >= ZBuffer[stripe]) continue;

                int texX = (stripe - dsx) * NpcSprite.W / spanW;
                texX = Math.Clamp(texX, 0, NpcSprite.W - 1);

                for (int y = dsy; y <= dey; y++)
                {
                    int texY = (y - dsy) * NpcSprite.H / spanH;
                    texY = Math.Clamp(texY, 0, NpcSprite.H - 1);

                    char c = NpcSprite.GetChar(texX, texY);
                    if (c == ' ') continue;

                    buf.Set(stripe, y, c, NpcSprite.GetColor(texX, texY, transY));
                }
            }
        }
    }

    // -----------------------------------------------------------------
    private static void DrawCeiling(CharBuffer buf, int sx, int wallTop)
    {
        for (int y = 0; y < wallTop; y++)
        {
            double d = buf.Rows / (double)Math.Max(1, buf.Rows - 2 * y);
            buf.Set(sx, y, (y & 1) == 0 ? '\'' : '`', ColorPalette.Ceiling(d));
        }
    }

    private static void DrawFloor(CharBuffer buf, int sx, int startY)
    {
        for (int y = startY; y < buf.Rows; y++)
        {
            double d = buf.Rows / (double)Math.Max(1, 2 * y - buf.Rows);
            buf.Set(sx, y, ((sx + y) & 3) == 0 ? ',' : '.', ColorPalette.Floor(d));
        }
    }

    private static char DensityChar(double dist)
    {
        double t = Math.Clamp((dist - 0.5) / 6.5, 0.0, 1.0);
        return Constants.DENSITY[(int)(t * (Constants.DENSITY.Length - 1))];
    }

    private void DrawMinimap(CharBuffer buf, Player p)
    {
        int ox = Constants.MM_OX, oy = Constants.MM_OY;
        for (int y = 0; y < Map.H; y++)
        for (int x = 0; x < Map.W; x++)
        {
            bool wall = _map.IsWall(x, y);
            buf.Set(ox + x, oy + y,
                wall ? '#' : '.',
                wall ? ColorPalette.MinimapWall : ColorPalette.MinimapFloor);
        }
        buf.Set(ox + (int)p.X,                    oy + (int)p.Y,                    '@', ColorPalette.MinimapPlayer);
        buf.Set(ox + (int)(p.X + p.DX * 1.5), oy + (int)(p.Y + p.DY * 1.5), '+', ColorPalette.MinimapDir);
    }
}
