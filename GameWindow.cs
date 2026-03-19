using System.Diagnostics;
using System.Drawing.Imaging;

namespace AsciiRaycaster;

internal sealed class GameWindow : Form
{
    private readonly CharBuffer    _buf;
    private readonly AsciiRenderer _renderer;
    private readonly Map           _map;
    private readonly Player        _player;
    private readonly RayCaster     _caster;
    private readonly NpcManager    _npcs;
    private readonly Bitmap        _back;
    private readonly bool[]        _keys = new bool[256];

    private bool  _inDialogue;
    private bool  _devToolOpen;
    private Npc?  _nearbyNpc;
    private bool  _fullscreen;

    private readonly Stopwatch _sw = Stopwatch.StartNew();
    private double _prevTime;
    private int    _fps, _frameCount;
    private double _fpsTimer;

    // =================================================================
    public GameWindow()
    {
        Text            = "[ GLITCH_RUNNER :: ASCII RAYCASTER v0.3 ]";
        ClientSize      = new Size(Constants.WIN_W, Constants.WIN_H);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox     = false;
        BackColor       = Color.Black;

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint            |
            ControlStyles.Opaque, true);

        _buf      = new CharBuffer(Constants.COLS, Constants.ROWS);
        _renderer = new AsciiRenderer();
        _map      = new Map();
        _player   = new Player(_map);
        _caster   = new RayCaster(_map);
        _npcs     = new NpcManager(_map);
        _back     = new Bitmap(Constants.WIN_W, Constants.WIN_H,
                               PixelFormat.Format32bppRgb);

        KeyDown += OnKeyDown;
        KeyUp   += OnKeyUp;
        Application.Idle += OnIdle;
    }

    // =================================================================
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool PeekMessage(out NativeMsg msg, IntPtr hWnd,
        uint min, uint max, uint remove);

    [System.Runtime.InteropServices.StructLayout(
        System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct NativeMsg
    {
        public IntPtr hWnd; public uint msg;
        public IntPtr wp;   public IntPtr lp;
        public uint time;   public int x; public int y;
    }

    private static bool IsIdle() =>
        !PeekMessage(out _, IntPtr.Zero, 0, 0, 0);

    private void OnIdle(object? sender, EventArgs e)
    {
        while (IsIdle() && !IsDisposed && !_inDialogue)
            Tick();
    }

    // =================================================================
    private void Tick()
    {
        double now = _sw.Elapsed.TotalSeconds;
        double dt  = Math.Clamp(now - _prevTime, 0.0001, 0.1);
        _prevTime  = now;

        _frameCount++;
        _fpsTimer += dt;
        if (_fpsTimer >= 1.0) { _fps = _frameCount; _frameCount = 0; _fpsTimer -= 1.0; }

        _player.Update(dt, _keys);
        _nearbyNpc = _npcs.CheckProximity(_player);

        _caster.Render(_buf, _player);
        _caster.RenderNpcs(_buf, _player, _npcs.All);

        using var g = Graphics.FromImage(_back);
        _renderer.Draw(g, _buf);
        DrawHUD(g);
        if (_nearbyNpc != null) DrawInteractHint(g, _nearbyNpc.Name);
        Invalidate();
    }

    // =================================================================
    private void OpenDialogue(Npc npc)
    {
        _inDialogue = true;
        DialogueTree? tree = npc.IsConscious ? null : DialogueTree.Load(npc.TreeFile);
        var dlg = new DialogueWindow(
            tree:           tree,
            npcName:        npc.Name,
            silhouetteSeed: npc.SilhouetteSeed,
            isConscious:    npc.IsConscious,
            mindFile:       npc.IsConscious ? npc.MindFile : null);
        dlg.FormClosed += (_, _) => _inDialogue = false;
        dlg.Show();
    }

    // =================================================================
    protected override void OnPaint(PaintEventArgs e)
    {
        if (_fullscreen)
            e.Graphics.DrawImage(_back, 0, 0, ClientSize.Width, ClientSize.Height);
        else
            e.Graphics.DrawImageUnscaled(_back, 0, 0);
    }

    private void DrawHUD(Graphics g)
    {
        const string CTRL = "W/S: ileri-geri  |  A/D: dön  |  Q/E: yan  |  F: konuş  |  F1: DevTool  |  F2: Tam Ekran  |  ESC: çıkış";
        using var f  = new Font("Consolas", 9f, FontStyle.Regular, GraphicsUnit.Pixel);
        using var br = new SolidBrush(ColorPalette.HudGreen);
        g.DrawString($"FPS: {_fps:D3}   POS: ({_player.X:F2}, {_player.Y:F2})",
            f, br, 5, Constants.WIN_H - 22);
        g.DrawString(CTRL, f, br, 5, Constants.WIN_H - 11);
    }

    private void DrawInteractHint(Graphics g, string npcName)
    {
        string hint = $"[ F ]  {npcName} ile konuş";
        using var f  = new Font("Consolas", 11f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var br = new SolidBrush(Color.FromArgb(0, 230, 180));
        SizeF sz = g.MeasureString(hint, f);
        g.DrawString(hint, f, br,
            (Constants.WIN_W - sz.Width) / 2f,
            Constants.WIN_H / 2f + 60f);
    }

    // =================================================================
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) { Close(); return; }
        if (e.KeyCode == Keys.F2)     { ToggleFullscreen(); return; }
        if (e.KeyCode == Keys.F1)     { OpenDevTool(); return; }
        if (e.KeyCode == Keys.F && _nearbyNpc != null && !_inDialogue)
        {
            OpenDialogue(_nearbyNpc);
            return;
        }
        if ((int)e.KeyCode < 256) _keys[(int)e.KeyCode] = true;
    }

    private void ToggleFullscreen()
    {
        _fullscreen = !_fullscreen;
        if (_fullscreen)
        {
            FormBorderStyle = FormBorderStyle.None;
            WindowState     = FormWindowState.Maximized;
        }
        else
        {
            WindowState     = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            ClientSize      = new Size(Constants.WIN_W, Constants.WIN_H);
        }
    }

    private void OnKeyUp(object? sender, KeyEventArgs e)
    {
        if ((int)e.KeyCode < 256) _keys[(int)e.KeyCode] = false;
    }

    private void OpenDevTool()
    {
        if (_devToolOpen) return;

        // Parola doğrulama
        using var dlg = new PasswordPrompt();
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        _devToolOpen = true;
        var dt = new DevToolWindow(_npcs);
        dt.FormClosed += (_, _) => _devToolOpen = false;
        dt.Show();
    }

    // =================================================================
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _renderer.Dispose();
        _back.Dispose();
        base.OnFormClosed(e);
    }
}
