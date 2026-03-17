namespace AsciiRaycaster;

/// <summary>
/// Oyuncu konumu, yön vektörü ve kamera düzlemi.
///
/// Raycast matematiği için üç vektör:
///   Pos   = (X, Y)         → haritadaki pozisyon
///   Dir   = (DX, DY)       → baktığı yön (birim vektör)
///   Plane = (PX, PY)       → kamera düzlemi (Dir'e dik)
///
/// FOV (Görüş Açısı) = 2 * atan(|Plane| / |Dir|)
/// Varsayılan |Plane| = 0.66 → FOV ≈ 66°
/// </summary>
internal sealed class Player
{
    // Pozisyon
    public double X = 2.5, Y = 2.5;

    // Yön vektörü (normalize edilmiş)
    public double DX = 1.0, DY = 0.0;

    // Kamera düzlemi (yön vektörüne dik)
    public double PX = 0.0, PY = 0.66;

    private readonly Map _map;

    public Player(Map map) => _map = map;

    /// <summary>Her frame çağrılır. dt = saniye cinsinden geçen süre.</summary>
    public void Update(double dt, bool[] keys)
    {
        double ms = Constants.MOVE_SPEED * dt;
        double rs = Constants.ROT_SPEED  * dt;

        // İleri / Geri
        if (keys[(int)Keys.W] || keys[(int)Keys.Up])   Move( ms);
        if (keys[(int)Keys.S] || keys[(int)Keys.Down]) Move(-ms);

        // Yön Dönüşü
        if (keys[(int)Keys.A] || keys[(int)Keys.Left])  Rotate(-rs);
        if (keys[(int)Keys.D] || keys[(int)Keys.Right]) Rotate( rs);

        // Yan Kayma (strafe)
        if (keys[(int)Keys.Q]) Strafe(-ms * 0.75);
        if (keys[(int)Keys.E]) Strafe( ms * 0.75);
    }

    // -----------------------------------------------------------------
    // İleri / Geri hareket — duvara girişi engeller (sliding collision)
    // -----------------------------------------------------------------
    private void Move(double amount)
    {
        double nx = X + DX * amount;
        double ny = Y + DY * amount;
        if (!_map.IsWall((int)nx, (int)Y))  X = nx;
        if (!_map.IsWall((int)X,  (int)ny)) Y = ny;
    }

    // -----------------------------------------------------------------
    // Yan kayma — Dir'e dik vektör kullanır
    // -----------------------------------------------------------------
    private void Strafe(double amount)
    {
        // Dir'e dik: (-DY, DX)
        double nx = X + (-DY) * amount;
        double ny = Y + DX    * amount;
        if (!_map.IsWall((int)nx, (int)Y))  X = nx;
        if (!_map.IsWall((int)X,  (int)ny)) Y = ny;
    }

    // -----------------------------------------------------------------
    // Dönüş — 2B rotasyon matrisi uygulanır
    // [cos θ  -sin θ] [DX]   [DX cos θ - DY sin θ]
    // [sin θ   cos θ] [DY] = [DX sin θ + DY cos θ]
    // -----------------------------------------------------------------
    private void Rotate(double angle)
    {
        double cos = Math.Cos(angle), sin = Math.Sin(angle);
        (DX, DY) = (DX * cos - DY * sin,  DX * sin + DY * cos);
        (PX, PY) = (PX * cos - PY * sin,  PX * sin + PY * cos);
    }
}
