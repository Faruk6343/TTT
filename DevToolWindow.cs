namespace AsciiRaycaster;

/// <summary>
/// F1 + parola ile açılan geliştirici aracı.
///
/// Sol panel   → Karakter listesi + yönetim
/// Orta panel  → Dialog ağacı (scripted modda aktif, bilinç modunda gizli)
/// Sağ panel   → NPC metin + seçenek editörü (scripted modda aktif)
///
/// "Bilinç Modu" CheckBox'ı seçilince:
///   - Orta ve sağ panel gizlenir / devre dışı bırakılır
///   - NPC data/npcs.json'da IsConscious=true olarak kaydedilir
/// </summary>
internal sealed class DevToolWindow : Form
{
    private readonly NpcManager _npcs;

    private ListBox   _npcList    = null!;
    private TreeView  _treeView   = null!;
    private TextBox   _nodeText   = null!;
    private ListBox   _choiceList = null!;
    private TextBox   _choiceText = null!;
    private ComboBox  _nextCombo  = null!;
    private Label     _statusLbl  = null!;
    private CheckBox  _consciousCheck = null!;

    // Sol panel
    private TextBox _renameBox  = null!;
    private TextBox _newNpcName = null!;

    // Orta + sağ panel konteyner (bilinç modunda disable)
    private Panel _editorPanel = null!;

    private DialogueTree? _currentTree;
    private DialogueNode? _selectedNode;
    private int           _selChoiceIdx = -1;
    private bool          _syncing;

    // =================================================================
    public DevToolWindow(NpcManager npcs)
    {
        _npcs = npcs;
        BuildUI();
        PopulateNpcList();
        KeyPreview = true;
        KeyDown   += (_, e) =>
        {
            if (e.KeyCode != Keys.F2) return;
            if (WindowState == FormWindowState.Maximized)
            {
                WindowState     = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.Sizable;
            }
            else
            {
                FormBorderStyle = FormBorderStyle.None;
                WindowState     = FormWindowState.Maximized;
            }
        };
    }

    // =================================================================
    //  UI inşası
    // =================================================================
    private void BuildUI()
    {
        Text        = "[ DEV TOOL :: Dialogue Editor ]";
        Size        = new Size(980, 720);
        MinimumSize = Size;
        BackColor   = Color.FromArgb(14, 14, 22);
        ForeColor   = Color.FromArgb(0, 215, 175);
        Font        = new Font("Consolas", 9f);

        // ====== Sol: NPC listesi ======
        AddLabel("KARAKTERLER", 8, 8, 160);

        _npcList = new ListBox
        {
            Left        = 8, Top = 28, Width = 160, Height = 340,
            BackColor   = Color.FromArgb(8, 8, 18),
            ForeColor   = Color.FromArgb(0, 200, 160),
            BorderStyle = BorderStyle.FixedSingle,
        };
        _npcList.SelectedIndexChanged += OnNpcSelected;
        Controls.Add(_npcList);

        // Bilinç modu toggle
        _consciousCheck = new CheckBox
        {
            Text      = "Bilinç Modu",
            Left      = 8, Top = 375, Width = 160, Height = 22,
            ForeColor = Color.FromArgb(220, 80, 80),
            BackColor = Color.Transparent,
            Enabled   = false,
        };
        _consciousCheck.CheckedChanged += OnConsciousToggle;
        Controls.Add(_consciousCheck);

        AddLabel("Yeniden adlandır:", 8, 404, 160);
        _renameBox = new TextBox
        {
            Left        = 8, Top = 422, Width = 118, Height = 22,
            BackColor   = Color.FromArgb(8, 8, 18),
            ForeColor   = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
        };
        Controls.Add(_renameBox);
        AddButton("✓", 132, 422, 36, OnRenameNpc,
            Color.FromArgb(0, 60, 45), Color.Cyan);

        AddLabel("Yeni karakter:", 8, 452, 160);
        _newNpcName = new TextBox
        {
            Left        = 8, Top = 470, Width = 118, Height = 22,
            BackColor   = Color.FromArgb(8, 8, 18),
            ForeColor   = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
        };
        Controls.Add(_newNpcName);
        AddButton("+", 132, 470, 36, OnAddCharacter,
            Color.FromArgb(0, 60, 45), Color.Cyan);

        AddButton("Sil", 8, 504, 160, OnDeleteCharacter,
            Color.FromArgb(55, 0, 0), Color.FromArgb(200, 80, 80));

        // ====== Orta + Sağ editör paneli ======
        _editorPanel = new Panel
        {
            Left      = 185, Top = 0,
            Width     = 780, Height = 680,
            BackColor = Color.Transparent,
        };
        Controls.Add(_editorPanel);

        // --- Orta: Dialog ağacı ---
        AddLabelTo(_editorPanel, "DİYALOG AĞACI", 0, 8, 235);

        _treeView = new TreeView
        {
            Left        = 0, Top = 28, Width = 235, Height = 570,
            BackColor   = Color.FromArgb(8, 8, 18),
            ForeColor   = Color.FromArgb(0, 200, 160),
            BorderStyle = BorderStyle.FixedSingle,
            LineColor   = Color.FromArgb(0, 80, 70),
        };
        _treeView.AfterSelect += OnTreeNodeSelected;
        _editorPanel.Controls.Add(_treeView);

        AddButtonTo(_editorPanel, "+ Node",  0,   606, 112, OnAddNode);
        AddButtonTo(_editorPanel, "Node sil", 118, 606, 112, OnDeleteNode,
            Color.FromArgb(55, 0, 0), Color.FromArgb(200, 80, 80));

        // --- Sağ: Editör ---
        AddLabelTo(_editorPanel, "NPC METNİ", 255, 8, 520);

        _nodeText = new TextBox
        {
            Left        = 255, Top = 28, Width = 515, Height = 80,
            Multiline   = true, ScrollBars = ScrollBars.Vertical,
            BackColor   = Color.FromArgb(8, 8, 18),
            ForeColor   = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Anchor      = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };
        _nodeText.TextChanged += OnNodeTextChanged;
        _editorPanel.Controls.Add(_nodeText);

        AddLabelTo(_editorPanel, "SEÇENEKLER", 255, 120, 515);

        _choiceList = new ListBox
        {
            Left        = 255, Top = 140, Width = 515, Height = 130,
            BackColor   = Color.FromArgb(8, 8, 18),
            ForeColor   = Color.FromArgb(0, 200, 160),
            BorderStyle = BorderStyle.FixedSingle,
        };
        _choiceList.SelectedIndexChanged += OnChoiceSelected;
        _editorPanel.Controls.Add(_choiceList);

        AddLabelTo(_editorPanel, "Seçenek metni", 255, 282, 515);
        _choiceText = new TextBox
        {
            Left        = 255, Top = 300, Width = 370, Height = 22,
            BackColor   = Color.FromArgb(8, 8, 18),
            ForeColor   = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
        };
        _choiceText.TextChanged += OnChoiceTextChanged;
        _editorPanel.Controls.Add(_choiceText);

        AddLabelTo(_editorPanel, "Sonraki node", 255, 334, 515);
        _nextCombo = new ComboBox
        {
            Left          = 255, Top = 352, Width = 250,
            BackColor     = Color.FromArgb(8, 8, 18),
            ForeColor     = Color.White,
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle     = FlatStyle.Flat,
        };
        _nextCombo.SelectedIndexChanged += OnNextNodeChanged;
        _editorPanel.Controls.Add(_nextCombo);

        AddButtonTo(_editorPanel, "+ Seçenek", 255, 390, 128, OnAddChoice);
        AddButtonTo(_editorPanel, "- Sil",     389, 390, 128, OnDeleteChoice,
            Color.FromArgb(55, 0, 0), Color.FromArgb(200, 80, 80));

        AddButtonTo(_editorPanel, "KAYDET (JSON)", 255, 450, 210, OnSave,
            Color.FromArgb(0, 65, 50), Color.Cyan, 10f, bold: true);

        _statusLbl = new Label
        {
            Left      = 255, Top = 492, Width = 515, Height = 20,
            ForeColor = Color.Yellow,
            BackColor = Color.Transparent,
        };
        _editorPanel.Controls.Add(_statusLbl);
    }

    // =================================================================
    //  NPC listesi
    // =================================================================
    private void PopulateNpcList()
    {
        _npcList.Items.Clear();
        foreach (var npc in _npcs.All)
            _npcList.Items.Add(npc.Name);
    }

    private void OnNpcSelected(object? sender, EventArgs e)
    {
        int idx = _npcList.SelectedIndex;
        if (idx < 0) return;

        var npc = _npcs.All[idx];
        _renameBox.Text = npc.Name;

        // Bilinç checkbox — event tetiklememek için syncing
        _syncing = true;
        _consciousCheck.Enabled = true;
        _consciousCheck.Checked = npc.IsConscious;
        _syncing = false;

        SetEditorEnabled(!npc.IsConscious);

        if (!npc.IsConscious)
        {
            _currentTree  = DialogueTree.Load(npc.TreeFile);
            _selectedNode = null;
            _selChoiceIdx = -1;
            RefreshTree();
            RefreshNodeCombo();
        }
        else
        {
            _treeView.Nodes.Clear();
            _nodeText.Text = "";
        }
    }

    // =================================================================
    //  Bilinç modu toggle
    // =================================================================
    private void OnConsciousToggle(object? sender, EventArgs e)
    {
        if (_syncing) return;
        int idx = _npcList.SelectedIndex;
        if (idx < 0) return;

        var npc = _npcs.All[idx];
        npc.IsConscious = _consciousCheck.Checked;
        _npcs.Save();

        SetEditorEnabled(!npc.IsConscious);

        if (!npc.IsConscious)
        {
            // Scripted moda geçince ağacı yükle/oluştur
            if (!File.Exists(npc.TreeFile))
                DialogueTree.CreateDefault(npc.Id, npc.Name).Save(npc.TreeFile);
            _currentTree = DialogueTree.Load(npc.TreeFile);
            RefreshTree();
            RefreshNodeCombo();
            SetStatus(npc.IsConscious ? "Bilinç modu aktif." : "Scripted moda geçildi.");
        }
        else
        {
            _treeView.Nodes.Clear();
            _nodeText.Text = "";
            SetStatus("Bilinç modu aktif — dialog editörü devre dışı.");
        }
    }

    private void SetEditorEnabled(bool enabled)
    {
        _treeView.Enabled   = enabled;
        _nodeText.Enabled   = enabled;
        _choiceList.Enabled = enabled;
        _choiceText.Enabled = enabled;
        _nextCombo.Enabled  = enabled;

        // Panel içindeki butonları bul ve aynısını uygula
        foreach (Control c in _editorPanel.Controls)
            if (c is Button btn && btn.Text != "KAYDET (JSON)")
                btn.Enabled = enabled;

        // Kaydet butonu her zaman enabled (scripted moddaysa çalışır)
        foreach (Control c in _editorPanel.Controls)
            if (c is Button b && b.Text == "KAYDET (JSON)")
                b.Enabled = enabled;

        // Görsel ipucu
        Color overlay = enabled
            ? Color.FromArgb(8, 8, 18)
            : Color.FromArgb(20, 8, 8);
        _treeView.BackColor   = overlay;
        _nodeText.BackColor   = overlay;
        _choiceList.BackColor = overlay;
        _choiceText.BackColor = overlay;
    }

    // =================================================================
    //  TreeView
    // =================================================================
    private void RefreshTree()
    {
        _treeView.Nodes.Clear();
        if (_currentTree == null) return;

        foreach (var node in _currentTree.Nodes)
        {
            string preview = node.NpcText.Length > 30
                ? node.NpcText[..30] + "…"
                : node.NpcText;
            string star = node.Id == _currentTree.StartId ? " ★" : "";
            var tn = new TreeNode($"[{node.Id}]{star}  {preview}") { Tag = node.Id };

            foreach (var ch in node.Choices)
            {
                string next = ch.NextId ?? "(kapat)";
                tn.Nodes.Add(new TreeNode($"→ \"{ch.Text}\"  ⇒  {next}") { Tag = ch });
            }
            _treeView.Nodes.Add(tn);
        }
        _treeView.ExpandAll();
    }

    private void RefreshNodeCombo()
    {
        _syncing = true;
        _nextCombo.Items.Clear();
        _nextCombo.Items.Add("(kapat)");
        if (_currentTree != null)
            foreach (var n in _currentTree.Nodes)
                _nextCombo.Items.Add(n.Id);
        _syncing = false;
    }

    private void OnTreeNodeSelected(object? sender, TreeViewEventArgs e)
    {
        if (e.Node == null) return;

        if (e.Node.Tag is string nodeId && _currentTree != null)
        {
            _selectedNode = _currentTree.GetNode(nodeId);
            _selChoiceIdx = -1;
            _syncing      = true;
            _nodeText.Text = _selectedNode?.NpcText ?? "";
            _syncing       = false;
            RefreshChoiceList();
        }
        else if (e.Node.Tag is DialogueChoice ch)
        {
            if (e.Node.Parent?.Tag is string pid && _currentTree != null)
                _selectedNode = _currentTree.GetNode(pid);

            _syncing = true;
            _choiceText.Text = ch.Text;
            int i = _nextCombo.Items.IndexOf(ch.NextId ?? "(kapat)");
            if (i >= 0) _nextCombo.SelectedIndex = i;
            _syncing = false;
        }
    }

    private void RefreshChoiceList()
    {
        _choiceList.Items.Clear();
        if (_selectedNode == null) return;
        foreach (var ch in _selectedNode.Choices)
            _choiceList.Items.Add($"{ch.Text}  →  {ch.NextId ?? "(kapat)"}");
    }

    private void OnChoiceSelected(object? sender, EventArgs e)
    {
        if (_syncing || _selectedNode == null) return;
        _selChoiceIdx = _choiceList.SelectedIndex;
        if (_selChoiceIdx < 0 || _selChoiceIdx >= _selectedNode.Choices.Count) return;
        var ch = _selectedNode.Choices[_selChoiceIdx];
        _syncing = true;
        _choiceText.Text = ch.Text;
        int i = _nextCombo.Items.IndexOf(ch.NextId ?? "(kapat)");
        if (i >= 0) _nextCombo.SelectedIndex = i;
        _syncing = false;
    }

    private void OnNodeTextChanged(object? sender, EventArgs e)
    {
        if (_syncing || _selectedNode == null) return;
        _selectedNode.NpcText = _nodeText.Text;
    }

    private void OnChoiceTextChanged(object? sender, EventArgs e)
    {
        if (_syncing || _selectedNode == null || _selChoiceIdx < 0) return;
        _selectedNode.Choices[_selChoiceIdx].Text = _choiceText.Text;
        int prev = _selChoiceIdx;
        RefreshChoiceList();
        _choiceList.SelectedIndex = prev;
    }

    private void OnNextNodeChanged(object? sender, EventArgs e)
    {
        if (_syncing || _selectedNode == null || _selChoiceIdx < 0) return;
        string? sel = _nextCombo.SelectedItem?.ToString();
        _selectedNode.Choices[_selChoiceIdx].NextId =
            sel == "(kapat)" ? null : sel;
        int prev = _selChoiceIdx;
        RefreshChoiceList();
        _choiceList.SelectedIndex = prev;
        RefreshTree();
    }

    private void OnAddNode(object? sender, EventArgs e)
    {
        if (_currentTree == null) return;
        string newId = $"node_{_currentTree.Nodes.Count + 1}";
        _currentTree.Nodes.Add(new DialogueNode
        {
            Id      = newId,
            NpcText = "Yeni diyalog metni.",
            Choices = new List<DialogueChoice>()
        });
        RefreshTree();
        RefreshNodeCombo();
        SetStatus($"+ Node eklendi: {newId}");
    }

    private void OnDeleteNode(object? sender, EventArgs e)
    {
        if (_currentTree == null || _selectedNode == null) return;
        if (_selectedNode.Id == _currentTree.StartId)
        { SetStatus("Başlangıç node'u silinemez."); return; }
        _currentTree.Nodes.Remove(_selectedNode);
        _selectedNode = null;
        RefreshTree();
        RefreshNodeCombo();
        SetStatus("Node silindi.");
    }

    private void OnAddChoice(object? sender, EventArgs e)
    {
        if (_selectedNode == null) return;
        _selectedNode.Choices.Add(new DialogueChoice { Text = "Yeni seçenek", NextId = null });
        RefreshChoiceList();
        RefreshTree();
    }

    private void OnDeleteChoice(object? sender, EventArgs e)
    {
        if (_selectedNode == null || _selChoiceIdx < 0) return;
        _selectedNode.Choices.RemoveAt(_selChoiceIdx);
        _selChoiceIdx = -1;
        RefreshChoiceList();
        RefreshTree();
    }

    private void OnSave(object? sender, EventArgs e)
    {
        if (_currentTree == null || _npcList.SelectedIndex < 0) return;
        var npc = _npcs.All[_npcList.SelectedIndex];
        _currentTree.Save(npc.TreeFile);
        RefreshTree();
        SetStatus($"✓  Kaydedildi → {npc.TreeFile}");
    }

    // =================================================================
    //  NPC sol panel işlemleri
    // =================================================================
    private void OnRenameNpc(object? sender, EventArgs e)
    {
        int idx = _npcList.SelectedIndex;
        if (idx < 0 || string.IsNullOrWhiteSpace(_renameBox.Text)) return;
        var npc = _npcs.All[idx];
        _npcs.RenameNpc(npc, _renameBox.Text.Trim());
        PopulateNpcList();
        _npcList.SelectedIndex = idx;
        SetStatus($"✓ Yeniden adlandırıldı: {npc.Name}");
    }

    private void OnAddCharacter(object? sender, EventArgs e)
    {
        string name = _newNpcName.Text.Trim();
        if (string.IsNullOrWhiteSpace(name)) { SetStatus("Lütfen bir isim girin."); return; }
        int seed = new Random().Next();
        var npc  = _npcs.AddNpc(name, seed, conscious: true);
        _newNpcName.Text = "";
        PopulateNpcList();
        _npcList.SelectedIndex = _npcList.Items.Count - 1;
        SetStatus($"+ {npc.Name} eklendi → ({npc.MapX:F1}, {npc.MapY:F1})");
    }

    private void OnDeleteCharacter(object? sender, EventArgs e)
    {
        int idx = _npcList.SelectedIndex;
        if (idx < 0) return;
        var npc = _npcs.All[idx];
        var confirm = MessageBox.Show(
            $"\"{npc.Name}\" karakterini silmek istediğinizden emin misiniz?\nBu işlem geri alınamaz.",
            "Karakter Sil",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);
        if (confirm != DialogResult.Yes) return;
        _npcs.DeleteNpc(npc);
        _currentTree  = null;
        _selectedNode = null;
        _treeView.Nodes.Clear();
        PopulateNpcList();
        SetStatus($"✓ {npc.Name} silindi.");
    }

    private void SetStatus(string msg) => _statusLbl.Text = msg;

    // =================================================================
    //  Yardımcılar
    // =================================================================
    private void AddLabel(string text, int l, int t, int w) =>
        Controls.Add(new Label
        {
            Text = text, Left = l, Top = t, Width = w, Height = 18,
            ForeColor = Color.Cyan, BackColor = Color.Transparent,
        });

    private static void AddLabelTo(Panel p, string text, int l, int t, int w) =>
        p.Controls.Add(new Label
        {
            Text = text, Left = l, Top = t, Width = w, Height = 18,
            ForeColor = Color.Cyan, BackColor = Color.Transparent,
        });

    private void AddButton(string text, int l, int t, int w,
        EventHandler onClick, Color? bg = null, Color? fg = null,
        float fontSize = 9f, bool bold = false)
    {
        var btn = new Button
        {
            Text      = text, Left = l, Top = t, Width = w, Height = 28,
            BackColor = bg ?? Color.FromArgb(0, 50, 40),
            ForeColor = fg ?? Color.Cyan,
            FlatStyle = FlatStyle.Flat,
            Font      = new Font("Consolas", fontSize, bold ? FontStyle.Bold : FontStyle.Regular),
        };
        btn.Click += onClick;
        Controls.Add(btn);
    }

    private static void AddButtonTo(Panel p, string text, int l, int t, int w,
        EventHandler onClick, Color? bg = null, Color? fg = null,
        float fontSize = 9f, bool bold = false)
    {
        var btn = new Button
        {
            Text      = text, Left = l, Top = t, Width = w, Height = 28,
            BackColor = bg ?? Color.FromArgb(0, 50, 40),
            ForeColor = fg ?? Color.Cyan,
            FlatStyle = FlatStyle.Flat,
            Font      = new Font("Consolas", fontSize, bold ? FontStyle.Bold : FontStyle.Regular),
        };
        btn.Click += onClick;
        p.Controls.Add(btn);
    }
}
