namespace AsciiRaycaster;

/// <summary>
/// F1 ile açılan developer aracı.
///
/// Layout (980 x 700):
///   Sol   (x=8,   w=160): Karakter listesi + yeniden adlandır + yeni ekle
///   Orta  (x=185, w=235): Dialog ağacı (TreeView)
///   Sağ   (x=440, w=525): NPC metin + seçenek editörü + kaydet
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

    // Sol panel ekstraları
    private TextBox _renameBox  = null!;
    private TextBox _newNpcName = null!;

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
        Size        = new Size(980, 700);
        MinimumSize = Size;
        BackColor   = Color.FromArgb(14, 14, 22);
        ForeColor   = Color.FromArgb(0, 215, 175);
        Font        = new Font("Consolas", 9f);

        // ====== Sol: NPC listesi ======
        AddLabel("KARAKTERLER", 8, 8, 160);

        _npcList = new ListBox
        {
            Left = 8, Top = 28, Width = 160, Height = 390,
            BackColor   = Color.FromArgb(8, 8, 18),
            ForeColor   = Color.FromArgb(0, 200, 160),
            BorderStyle = BorderStyle.FixedSingle,
        };
        _npcList.SelectedIndexChanged += OnNpcSelected;
        Controls.Add(_npcList);

        // Yeniden adlandır
        AddLabel("Yeniden adlandır:", 8, 428, 160);
        _renameBox = new TextBox
        {
            Left = 8, Top = 446, Width = 118, Height = 22,
            BackColor = Color.FromArgb(8, 8, 18),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
        };
        Controls.Add(_renameBox);
        AddButton("✓", 132, 446, 36, OnRenameNpc,
            Color.FromArgb(0, 60, 45), Color.Cyan);

        // Yeni karakter
        AddLabel("Yeni karakter:", 8, 478, 160);
        _newNpcName = new TextBox
        {
            Left = 8, Top = 496, Width = 118, Height = 22,
            BackColor = Color.FromArgb(8, 8, 18),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
        };
        Controls.Add(_newNpcName);
        AddButton("+", 132, 496, 36, OnAddCharacter,
            Color.FromArgb(0, 60, 45), Color.Cyan);

        // Karakter sil
        AddButton("Sil", 8, 530, 160, OnDeleteCharacter,
            Color.FromArgb(55, 0, 0), Color.FromArgb(200, 80, 80));

        // ====== Orta: Dialog ağacı ======
        AddLabel("DİYALOG AĞACI", 185, 8, 235);

        _treeView = new TreeView
        {
            Left = 185, Top = 28, Width = 235, Height = 570,
            BackColor   = Color.FromArgb(8, 8, 18),
            ForeColor   = Color.FromArgb(0, 200, 160),
            BorderStyle = BorderStyle.FixedSingle,
            LineColor   = Color.FromArgb(0, 80, 70),
        };
        _treeView.AfterSelect += OnTreeNodeSelected;
        Controls.Add(_treeView);

        AddButton("+ Node",  185, 606, 112, OnAddNode);
        AddButton("Node sil", 303, 606, 112, OnDeleteNode,
            Color.FromArgb(55, 0, 0), Color.FromArgb(200, 80, 80));

        // ====== Sağ: Editör ======
        AddLabel("NPC METNİ", 440, 8, 520);

        _nodeText = new TextBox
        {
            Left = 440, Top = 28, Width = 515, Height = 80,
            Multiline = true, ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(8, 8, 18),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };
        _nodeText.TextChanged += OnNodeTextChanged;
        Controls.Add(_nodeText);

        AddLabel("SEÇENEKLER", 440, 120, 515);

        _choiceList = new ListBox
        {
            Left = 440, Top = 140, Width = 515, Height = 130,
            BackColor   = Color.FromArgb(8, 8, 18),
            ForeColor   = Color.FromArgb(0, 200, 160),
            BorderStyle = BorderStyle.FixedSingle,
        };
        _choiceList.SelectedIndexChanged += OnChoiceSelected;
        Controls.Add(_choiceList);

        AddLabel("Seçenek metni", 440, 282, 515);
        _choiceText = new TextBox
        {
            Left = 440, Top = 300, Width = 370, Height = 22,
            BackColor = Color.FromArgb(8, 8, 18),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
        };
        _choiceText.TextChanged += OnChoiceTextChanged;
        Controls.Add(_choiceText);

        AddLabel("Sonraki node", 440, 334, 515);
        _nextCombo = new ComboBox
        {
            Left = 440, Top = 352, Width = 250,
            BackColor     = Color.FromArgb(8, 8, 18),
            ForeColor     = Color.White,
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle     = FlatStyle.Flat,
        };
        _nextCombo.SelectedIndexChanged += OnNextNodeChanged;
        Controls.Add(_nextCombo);

        AddButton("+ Seçenek", 440, 390, 128, OnAddChoice);
        AddButton("- Sil",     574, 390, 128, OnDeleteChoice,
            Color.FromArgb(55, 0, 0), Color.FromArgb(200, 80, 80));

        AddButton("KAYDET (JSON)", 440, 450, 210, OnSave,
            Color.FromArgb(0, 65, 50), Color.Cyan, 10f, bold: true);

        _statusLbl = new Label
        {
            Left = 440, Top = 492, Width = 515, Height = 20,
            ForeColor   = Color.Yellow,
            BackColor   = Color.Transparent,
        };
        Controls.Add(_statusLbl);
    }

    // =================================================================
    //  NPC İşlemleri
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
        _renameBox.Text    = npc.Name;
        _currentTree       = DialogueTree.Load(npc.TreeFile);
        _selectedNode      = null;
        _selChoiceIdx      = -1;
        RefreshTree();
        RefreshNodeCombo();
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
        _statusLbl.Text = $"✓ {npc.Name} silindi.";
    }

    private void OnRenameNpc(object? sender, EventArgs e)
    {
        int idx = _npcList.SelectedIndex;
        if (idx < 0 || string.IsNullOrWhiteSpace(_renameBox.Text)) return;

        var npc = _npcs.All[idx];
        _npcs.RenameNpc(npc, _renameBox.Text.Trim());
        PopulateNpcList();
        _npcList.SelectedIndex = idx;
        _statusLbl.Text = $"✓ Yeniden adlandırıldı: {npc.Name}";
    }

    private void OnAddCharacter(object? sender, EventArgs e)
    {
        string name = _newNpcName.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            _statusLbl.Text = "Lütfen bir isim girin.";
            return;
        }

        int seed = new Random().Next();
        var npc  = _npcs.AddNpc(name, seed);
        _newNpcName.Text = "";
        PopulateNpcList();
        _npcList.SelectedIndex = _npcList.Items.Count - 1;
        _statusLbl.Text = $"+ {npc.Name} eklendi → ({npc.MapX:F1}, {npc.MapY:F1})";
    }

    // =================================================================
    //  TreeView ve Dialog İşlemleri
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
        _statusLbl.Text = $"+ Node eklendi: {newId}";
    }

    private void OnDeleteNode(object? sender, EventArgs e)
    {
        if (_currentTree == null || _selectedNode == null) return;
        if (_selectedNode.Id == _currentTree.StartId)
        {
            _statusLbl.Text = "Başlangıç node'u silinemez.";
            return;
        }
        _currentTree.Nodes.Remove(_selectedNode);
        _selectedNode = null;
        RefreshTree();
        RefreshNodeCombo();
        _statusLbl.Text = "Node silindi.";
    }

    private void OnAddChoice(object? sender, EventArgs e)
    {
        if (_selectedNode == null) return;
        _selectedNode.Choices.Add(new DialogueChoice
            { Text = "Yeni seçenek", NextId = null });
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
        _statusLbl.Text = $"✓  Kaydedildi → {npc.TreeFile}";
    }

    // =================================================================
    //  Yardımcılar
    // =================================================================
    private void AddLabel(string text, int l, int t, int w)
    {
        Controls.Add(new Label
        {
            Text = text, Left = l, Top = t, Width = w, Height = 18,
            ForeColor = Color.Cyan, BackColor = Color.Transparent,
        });
    }

    private void AddButton(string text, int l, int t, int w,
        EventHandler onClick,
        Color? bg = null, Color? fg = null,
        float fontSize = 9f, bool bold = false)
    {
        var btn = new Button
        {
            Text      = text,
            Left      = l, Top = t, Width = w, Height = 28,
            BackColor = bg ?? Color.FromArgb(0, 50, 40),
            ForeColor = fg ?? Color.Cyan,
            FlatStyle = FlatStyle.Flat,
            Font      = new Font("Consolas", fontSize,
                            bold ? FontStyle.Bold : FontStyle.Regular),
        };
        btn.Click += onClick;
        Controls.Add(btn);
    }
}