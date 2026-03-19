using System.Diagnostics;

namespace AsciiRaycaster;

/// <summary>
/// 800x600 konuşma penceresi — iki modda çalışır.
///
/// SCRIPTED MOD (IsConscious=false):
///   Klasik ağaç tabanlı dialog. 1-4 tuşlarıyla seçim yapılır.
///
/// CONSCIOUS MOD (IsConscious=true):
///   Portre sol yarıda, NPC çıktısı sağda.
///   Altta serbest metin prompt kutusu.
///   Oyuncu ne yazarsa NPC'nin şema havuzuna girer ve öğrenir.
/// </summary>
internal sealed class DialogueWindow : Form
{
    private const int PORTRAIT_MAX_ROW = 37;
    private const int SEP_ROW          = 38;
    private const int CHOICE_START_ROW = 39;

    private readonly CharBuffer     _buf;
    private readonly AsciiRenderer  _renderer;
    private readonly Bitmap         _back;
    private readonly SilhouetteData _portrait;
    private readonly string         _npcName;

    // --- Scripted mod ---
    private readonly DialogueTree? _tree;
    private DialogueNode?          _currentNode;

    // --- Conscious mod ---
    private readonly bool     _isConscious;
    private readonly NpcMind? _mind;
    private readonly string?  _mindFile;
    private readonly Random   _rng;
    private string            _currentTypingTarget = "";

    // --- Prompt kutusu ---
    private TextBox? _promptBox;
    private Button?  _sendBtn;

    // Ortak
    private int           _typeIdx;
    private double        _typeTimer;
    private double        _animTime;
    private bool          _choicesVisible;
    private PortraitState _portraitState = PortraitState.Idle;

    private readonly Stopwatch _sw = Stopwatch.StartNew();
    private double _prevTime;
    private System.Windows.Forms.Timer? _timer;
    private bool _fullscreen;

    // =================================================================
    public DialogueWindow(DialogueTree? tree,
                          string        npcName,
                          int           silhouetteSeed = 0,
                          bool          isConscious    = false,
                          string?       mindFile       = null)
    {
        _npcName     = npcName;
        _portrait    = SilhouetteGenerator.Generate(silhouetteSeed);
        _isConscious = isConscious;
        _rng         = new Random(silhouetteSeed ^ Environment.TickCount); // scripted mod için

        Text            = $"[ {npcName.ToUpper()} ]";
        ClientSize      = new Size(Constants.WIN_W, Constants.WIN_H);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox     = false;
        BackColor       = Color.Black;
        // DÜZELTME: form tuşları textbox'tan önce yakalar
        KeyPreview      = true;

        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.Opaque, true);

        _buf      = new CharBuffer(Constants.COLS, Constants.ROWS);
        _renderer = new AsciiRenderer();
        _back     = new Bitmap(Constants.WIN_W, Constants.WIN_H,
                               System.Drawing.Imaging.PixelFormat.Format32bppRgb);

        if (isConscious)
        {
            _mindFile = mindFile;
            _mind     = mindFile != null ? NpcMind.Load(mindFile) : new NpcMind();

            // Seed: interactionCount'a bağlı — aynı seviyede tutarlı ama farklı
            _rng = new Random(silhouetteSeed ^ (_mind.InteractionCount * 1000 + Environment.TickCount % 1000));

            // Pencere açılışı InteractionCount'u artırmaz.
            // Sadece mevcut durumu yansıtan bir ilk çıktı üretilir.
            string firstOutput = ConsciousnessEngine.Generate(_mind, _rng, "");
            StartTyping(firstOutput);
            BuildPromptUI();
        }
        else
        {
            _tree = tree;
        }

        KeyDown += OnKeyDown;

        _timer = new System.Windows.Forms.Timer { Interval = 33 };
        _timer.Tick += Tick;
        _timer.Start();

        if (!isConscious && tree != null)
            SetNode(tree.StartId);
    }

    // =================================================================
    //  Prompt UI (sadece conscious mod)
    // =================================================================
    private void BuildPromptUI()
    {
        _promptBox = new TextBox
        {
            Left        = 5,
            Top         = Constants.WIN_H - 38,
            Width       = Constants.WIN_W - 100,
            Height      = 24,
            BackColor   = Color.FromArgb(8, 8, 18),
            ForeColor   = Color.FromArgb(210, 190, 190),
            Font        = new Font("Consolas", 10f),
            BorderStyle = BorderStyle.FixedSingle,
            MaxLength   = 300,
        };
        _promptBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                SendPrompt();
            }
        };
        Controls.Add(_promptBox);

        _sendBtn = new Button
        {
            Left      = Constants.WIN_W - 90,
            Top       = Constants.WIN_H - 38,
            Width     = 85,
            Height    = 24,
            Text      = "GÖNDER",
            BackColor = Color.FromArgb(0, 45, 35),
            ForeColor = Color.FromArgb(0, 200, 150),
            FlatStyle = FlatStyle.Flat,
            Font      = new Font("Consolas", 8f, FontStyle.Bold),
        };
        _sendBtn.Click += (_, _) => SendPrompt();
        Controls.Add(_sendBtn);
    }

    private void SendPrompt()
    {
        if (_promptBox == null || _mind == null) return;
        string input = _promptBox.Text.Trim();
        _promptBox.Clear();
        if (input.Length == 0) return;

        // İşle ve öğren
        _mind.Process(input);

        // Çıktı üret
        string output = ConsciousnessEngine.Generate(_mind, _rng, input);
        StartTyping(output);

        // Her prompttan sonra anında kaydet — pencere kapanmasa bile veri korunur
        if (_mindFile != null)
            _mind.Save(_mindFile);

        _promptBox.Focus();
    }

    // =================================================================
    //  Scripted mod
    // =================================================================
    private void SetNode(string? nodeId)
    {
        if (nodeId == null) { CloseAndSave(); return; }
        _currentNode = _tree?.GetNode(nodeId);
        if (_currentNode == null) { CloseAndSave(); return; }
        StartTyping(_currentNode.NpcText);
    }

    private void StartTyping(string text)
    {
        _currentTypingTarget = text;
        _typeIdx             = 0;
        _typeTimer           = 0;
        _choicesVisible      = false;
        _portraitState       = PortraitState.Talking;
    }

    // =================================================================
    //  Ana döngü
    // =================================================================
    private void Tick(object? sender, EventArgs e)
    {
        if (IsDisposed) return;

        double now = _sw.Elapsed.TotalSeconds;
        double dt  = Math.Clamp(now - _prevTime, 0.001, 0.1);
        _prevTime  = now;
        _animTime += dt;

        // Daktilo — bilinç modunda acıyla hafifçe hızlanır
        if (_typeIdx < _currentTypingTarget.Length)
        {
            double speed = _isConscious && _mind != null
                ? 18 + _mind.DiscomfortLevel * 25
                : 30;
            _typeTimer += dt;
            int add = (int)(_typeTimer * speed);
            if (add > 0)
            {
                _typeIdx   = Math.Min(_typeIdx + add, _currentTypingTarget.Length);
                _typeTimer -= add / speed;
            }
        }
        else if (!_choicesVisible)
        {
            _choicesVisible = true;
            _portraitState  = PortraitState.Idle;
            // Conscious modda yazı bitince prompt kutusuna fokus
            if (_isConscious)
                BeginInvoke(() => _promptBox?.Focus());
        }

        _buf.Clear();
        CharPortrait.Draw(_buf, _portraitState, _animTime, _portrait, PORTRAIT_MAX_ROW);
        DrawSeparators();
        DrawDialoguePanel();
        if (!_isConscious) DrawChoicePanel();

        using var g = Graphics.FromImage(_back);
        _renderer.Draw(g, _buf);
        DrawHUD(g);
        Invalidate();
    }

    // =================================================================
    private void DrawSeparators()
    {
        Color sep = Color.FromArgb(0, 90, 90);
        for (int x = 0; x < Constants.COLS; x++)
            _buf.Set(x, SEP_ROW, '-', sep);
    }

    // =================================================================
    private void DrawDialoguePanel()
    {
        string shown = _currentTypingTarget.Length > 0
            ? _currentTypingTarget[.._typeIdx]
            : "";

        if (_isConscious)
        {
            Color accent = Color.FromArgb(0, 240, 200);
            Color dim    = Color.FromArgb(0, 80, 65);
            Color text   = Color.FromArgb(210, 190, 190);

            WriteStr(_buf, 37, 4, _npcName.ToUpper(), accent);
            WriteStr(_buf, 37, 5, new string('-', 42), dim);
            DrawWrapped(_buf, 37, 7, 42, shown, text, PORTRAIT_MAX_ROW);
        }
        else
        {
            if (_currentNode == null) return;
            Color accent = Color.FromArgb(0, 240, 200);
            Color dim    = Color.FromArgb(0, 80, 65);
            Color text   = Color.FromArgb(210, 190, 190);

            WriteStr(_buf, 37, 4, _npcName.ToUpper(), accent);
            WriteStr(_buf, 37, 5, new string('-', 42), dim);
            DrawWrapped(_buf, 37, 7, 42, shown, text, PORTRAIT_MAX_ROW);
        }
    }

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
        using var br = new SolidBrush(Color.FromArgb(0, 70, 55));
        string hint = _isConscious
            ? "Enter: gönder  |  F2: Tam Ekran  |  ESC: kapat"
            : "Space/Enter: hızlandır  |  1-4: seç  |  F2: Tam Ekran  |  ESC: kapat";
        g.DrawString(hint, f, br, 5, Constants.WIN_H - 11);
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
        if (e.KeyCode == Keys.Escape) { e.Handled = true; CloseAndSave(); return; }
        if (e.KeyCode == Keys.F2)     { e.Handled = true; ToggleFullscreen(); return; }

        // Conscious modda diğer tuşları prompt kutusuna bırak
        if (_isConscious) return;

        // Scripted: space/enter ile metni tamamla
        if (!_choicesVisible && e.KeyCode is Keys.Space or Keys.Enter)
        {
            _typeIdx = _currentTypingTarget.Length;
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

        // Prompt kutusunu yeniden konumlandır
        if (_promptBox != null)
        {
            _promptBox.Top   = ClientSize.Height - 38;
            _promptBox.Width = ClientSize.Width - 100;
        }
        if (_sendBtn != null)
        {
            _sendBtn.Left = ClientSize.Width - 90;
            _sendBtn.Top  = ClientSize.Height - 38;
        }
    }

    private void CloseAndSave()
    {
        if (_isConscious && _mind != null && _mindFile != null)
        {
            _mind.ApplyReward();  // konuşma bitti → acı azaldı → son ilişkiyi ödüllendir
            _mind.Save(_mindFile);
        }
        Close();
    }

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

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer?.Stop();
        _timer?.Dispose();
        _renderer.Dispose();
        _back.Dispose();
        base.OnFormClosed(e);
    }
}