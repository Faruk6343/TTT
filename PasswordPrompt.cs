namespace AsciiRaycaster;

/// <summary>
/// DevTool'u açmadan önce gösterilen parola ekranı.
///
/// ╔══════════════════════════════════════╗
/// ║  Parolayı değiştirmek için aşağıdaki ║
/// ║  sabiti düzenleyin:                  ║
/// ╚══════════════════════════════════════╝
/// </summary>
internal sealed class PasswordPrompt : Form
{
    // ┌─────────────────────────────────────────┐
    // │  DEV TOOL PAROLASI — buradan değiştirin  │
    // └─────────────────────────────────────────┘
    private const string DEV_PASSWORD = "593764";

    private readonly TextBox _input;

    public PasswordPrompt()
    {
        Text            = "[ DEV TOOL :: Erişim ]";
        ClientSize      = new Size(300, 120);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox     = false;
        MinimizeBox     = false;
        StartPosition   = FormStartPosition.CenterParent;
        BackColor       = Color.FromArgb(14, 14, 22);
        ForeColor       = Color.Cyan;
        Font            = new Font("Consolas", 10f);

        Controls.Add(new Label
        {
            Text      = "Geliştirici parolası:",
            Left      = 10, Top = 12, Width = 280,
            ForeColor = Color.FromArgb(0, 200, 160),
            BackColor = Color.Transparent,
        });

        _input = new TextBox
        {
            Left         = 10, Top = 35, Width = 280, Height = 24,
            PasswordChar = '●',
            BackColor    = Color.FromArgb(8, 8, 18),
            ForeColor    = Color.White,
            BorderStyle  = BorderStyle.FixedSingle,
            MaxLength    = 6,
        };
        _input.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) TryAccept();
            if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
        };
        Controls.Add(_input);

        var btn = new Button
        {
            Text      = "Giriş",
            Left      = 10, Top = 72, Width = 90, Height = 28,
            BackColor = Color.FromArgb(0, 55, 40),
            ForeColor = Color.Cyan,
            FlatStyle = FlatStyle.Flat,
        };
        btn.Click += (_, _) => TryAccept();
        Controls.Add(btn);

        var cancel = new Button
        {
            Text      = "İptal",
            Left      = 110, Top = 72, Width = 80, Height = 28,
            BackColor = Color.FromArgb(40, 8, 8),
            ForeColor = Color.FromArgb(200, 80, 80),
            FlatStyle = FlatStyle.Flat,
        };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(cancel);

        ActiveControl = _input;
    }

    private void TryAccept()
    {
        if (_input.Text == DEV_PASSWORD)
        {
            DialogResult = DialogResult.OK;
            Close();
        }
        else
        {
            _input.Clear();
            _input.BackColor = Color.FromArgb(40, 5, 5);
            // Rengi 500ms sonra sıfırla
            var t = new System.Windows.Forms.Timer { Interval = 500 };
            t.Tick += (_, _) =>
            {
                _input.BackColor = Color.FromArgb(8, 8, 18);
                t.Stop(); t.Dispose();
            };
            t.Start();
        }
    }
}
