using System.Diagnostics;

namespace AsciiRaycaster;

/// <summary>
/// 800x600 konuşma penceresi.
///
/// Layout (80 sütun × 50 satır):
///   Sütun  0-34  → CharPortrait (0-37. satır arası)
///   Sütun 35     → dikey ayraç  (0-37. satır)
///   Sütun 36-79  → diyalog metni (satır 4-37)
///   Satır 38     → yatay ayraç (tam genişlik)
///   Satır 39-49  → cevap seçenekleri
/// </summary>
internal sealed class DialogueWindow : Form
{
    private const int PORTRAIT_MAX_ROW = 37;
    private const int SEP_ROW          = 38;
    private const int CHOICE_START_ROW = 39;

    private readonly CharBuffer    _buf;
    private readonly AsciiRenderer _renderer;
    private readonly Bitmap        _back;
    private readonly SilhouetteData _portrait;

    private readonly DialogueTree _tree;
    private readonly string       _npcName;

    private DialogueNode? _currentNode;
    private int    _typeIdx;
    private double _typeTimer;
    private double _animTime;
    private bool   _choicesVisible;
    private PortraitState _portraitState = PortraitState.Idle;

    private readonly Stopwatch _sw = Stopwatch.StartNew();
    private double _prevTime;
    private System.Windows.Forms.Timer? _timer;
    private bool _fullscreen;

    // =================================================================
    public DialogueWindow(DialogueTree tree, string npcName, int silhouetteSeed = 0)
    {
        _tree    = tree;
        _npcName = npcName;
        _portrait = SilhouetteGenerator.Generate(silhouetteSeed);

        Text            = $"[ {npcName.ToUpper()} ]";
        ClientSize      = new Size(Constants.WIN_W, Constants.WIN_H);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox     = false;
        BackColor       = Color.Black;

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.Opaque, true);

        _buf      = new CharBuffer(Constants.COLS, Constants.ROWS);
        _renderer = new AsciiRenderer();
        _back     = new Bitmap(Constants.WIN_W, Constants.WIN_H,
                               System.Drawing.Imaging.PixelFormat.Format32bppRgb);

        KeyDown += OnKeyDown;

        _timer = new System.Windows.Forms.Timer { Interval = 33 };
        _timer.Tick += Tick;
        _timer.Start();

        SetNode(_tree.StartId);
    }

    // =================================================================
    private void SetNode(string? nodeId)
    {
        if (nodeId == null) { Close(); return; }
        _currentNode = _tree.GetNode(nodeId);
        if (_currentNode == null) { Close(); return; }

        _typeIdx        = 0;
        _typeTimer      = 0;
        _choicesVisible = false;
        _portraitState  = PortraitState.Talking;
    }

    // =================================================================
    private void Tick(object? sender, EventArgs e)
    {
        if (IsDisposed) return;

        double now = _sw.Elapsed.TotalSeconds;
        double dt  = Math.Clamp(now - _prevTime, 0.001, 0.1);
        _prevTime  = now;
        _animTime += dt;

        // Daktilo efekti
        if (_currentNode != null && _typeIdx < _currentNode.NpcText.Length)
        {
            _typeTimer += dt;
            int add = (int)(_typeTimer * 30);
            if (add > 0)
            {
                _typeIdx   = Math.Min(_typeIdx + add, _currentNode.NpcText.Length);
                _typeTimer -= add / 30.0;
            }
        }
        else if (!_choicesVisible)
        {
            _choicesVisible = true;
            _portraitState  = PortraitState.Idle;
        }

        _buf.Clear();
        CharPortrait.Draw(_buf, _portraitState, _animTime, _portrait, PORTRAIT_MAX_ROW);
        DrawSeparators();
        DrawDialoguePanel();
        DrawChoicePanel();

        using var g = Graphics.FromImage(_back);
        _renderer.Draw(g, _buf);
        DrawHUD(g);
        Invalidate();
    }

    // =================================================================
    //  Ayraçlar
    // =================================================================
    private void DrawSeparators()
    {
        Color sep = Color.FromArgb(0, 90, 90);

        // Yatay ayraç — satır 38, tam genişlik
        for (int x = 0; x < Constants.COLS; x++)
            _buf.Set(x, SEP_ROW, '-', sep);
    }

    // =================================================================
    //  Diyalog metni (sağ panel, satır 4-37)
    // =================================================================
    private void DrawDialoguePanel()
    {
        if (_currentNode == null) return;

        Color accent = Color.FromArgb(0, 240, 200);
        Color dim    = Color.FromArgb(0, 80,  65);
        Color text   = Color.FromArgb(210, 190, 190);

        // NPC adı — satır 4 (biraz aşağıda)
        WriteStr(_buf, 37, 4, _npcName.ToUpper(), accent);
        WriteStr(_buf, 37, 5, new string('-', 42), dim);

        // Diyalog metni — satır 7'den başlıyor
        string shown = _currentNode.NpcText[.._typeIdx];
        DrawWrapped(_buf, 37, 7, 42, shown, text, PORTRAIT_MAX_ROW);
    }

    // =================================================================
    //  Cevap seçenekleri (satır 39-49)
    // =================================================================
    private void DrawChoicePanel()
    {
        Color label = Color.FromArgb(0, 240, 200);
        Color ch    = Color.FromArgb(175, 215, 175);

        WriteStr(_buf, 2, CHOICE_START_ROW, "[ CEVAP ]", label);

        if (!_choicesVisible || _currentNode == null) return;

        for (int i = 0; i < _currentNode.Choices.Count && i < 4; i++)
        {
            int row = CHOICE_START_ROW + 2 + i * 2;
            if (row >= Constants.ROWS) break;
            WriteStr(_buf, 4, row, $"[{i + 1}]  {_currentNode.Choices[i].Text}", ch);
        }
    }

    // =================================================================
    private void DrawHUD(Graphics g)
    {
        using var f  = new Font("Consolas", 9f, FontStyle.Regular, GraphicsUnit.Pixel);
        using var br = new SolidBrush(Color.FromArgb(0, 80, 65));
        g.DrawString("Space/Enter: hızlandır  |  1-4: seç  |  F2: Tam Ekran  |  ESC: kapat",
            f, br, 5, Constants.WIN_H - 11);
    }

    // =================================================================
    protected override void OnPaint(PaintEventArgs e)
    {
        if (_fullscreen)
            e.Graphics.DrawImage(_back, 0, 0, ClientSize.Width, ClientSize.Height);
        else
            e.Graphics.DrawImageUnscaled(_back, 0, 0);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) { Close(); return; }
        if (e.KeyCode == Keys.F2)     { ToggleFullscreen(); return; }

        if (!_choicesVisible && _currentNode != null &&
            e.KeyCode is Keys.Space or Keys.Enter)
        {
            _typeIdx = _currentNode.NpcText.Length;
            return;
        }

        if (!_choicesVisible || _currentNode == null) return;

        int idx = e.KeyCode switch
        {
            Keys.D1 or Keys.NumPad1 => 0,
            Keys.D2 or Keys.NumPad2 => 1,
            Keys.D3 or Keys.NumPad3 => 2,
            Keys.D4 or Keys.NumPad4 => 3,
            _ => -1
        };

        if (idx >= 0 && idx < _currentNode.Choices.Count)
            SetNode(_currentNode.Choices[idx].NextId);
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

    // =================================================================
    //  Yardımcılar
    // =================================================================
    private static void WriteStr(CharBuffer buf, int x, int y, string text, Color col)
    {
        for (int i = 0; i < text.Length; i++)
            buf.Set(x + i, y, text[i], col);
    }

    private static void DrawWrapped(CharBuffer buf,
        int ox, int oy, int maxW, string text, Color col, int maxRow)
    {
        int cx = ox, cy = oy;
        foreach (string word in text.Split(' '))
        {
            if (word.Length == 0) continue;
            if (cx + word.Length > ox + maxW) { cx = ox; cy++; }
            if (cy > maxRow) break;
            foreach (char c in word) { buf.Set(cx++, cy, c, col); }
            if (cx < ox + maxW) buf.Set(cx++, cy, ' ', col);
        }
    }

    // =================================================================
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer?.Stop();
        _timer?.Dispose();
        _renderer.Dispose();
        _back.Dispose();
        base.OnFormClosed(e);
    }
}
