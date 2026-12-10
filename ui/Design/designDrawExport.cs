namespace CEF;

// Export of the axes and the plans by level to DXF (one file per plan). Dimensions in meters (model coordinates).
public class designDrawExport : Form
{
    ComboBox cbSys, cbLab;
    TextBox txFolder, txScale, txText;
    CheckBox ckAxes, ckPlans, ckSec, ckDet;
    CheckedListBox lbLevels;
    Button btOk, btCancel, btBrowse;
    readonly List<string> systems = new List<string>();
    readonly List<double> levels = new List<double>();
    readonly ModelDB m;

    public designDrawExport()
    {
        m = Engine.getModel();
        Text = I18n.T("Design drawings (DXF)");
        designState.EnsureLoaded();
        int y = 12;
        var items = new List<string> { I18n.T("Active system") };
        systems.Add("");
        foreach (var s in DwgAxes.Systems(m)) { items.Add(s); systems.Add(s); }
        items.Add(I18n.T("Automatic (columns, walls and supports)")); systems.Add(DwgAxes.Auto);
        int sel = 0;
        cbSys = DsgUi.Combo(this, I18n.T("Axes from the coordinate system"), y, items.ToArray(), sel, 260, 230); y += 30;
        txFolder = DsgUi.Field(this, I18n.T("Folder"), y, "", 260, 230);
        btBrowse = dlgStyle.button("...", 12 + 260 + 236, y - 2, 32);
        btBrowse.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog();
            if (dlg.ShowDialog(this) == DialogResult.OK) txFolder.Text = dlg.SelectedPath;
        };
        Controls.Add(btBrowse); y += 30;
        txScale = DsgUi.Field(this, I18n.T("Scale: 1 to"), y, DsgUi.Str(DsgCfg.Get("DwgScale")), 260); y += 30;
        txText = DsgUi.Field(this, I18n.T("Text height on paper [mm]"), y, DsgUi.Str(DsgCfg.Get("DwgTextMm")), 260); y += 30;
        cbLab = DsgUi.Combo(this, I18n.T("Labels"), y, new[] { I18n.T("None"), I18n.T("Names and sections"), I18n.T("Names, sections and reinforcement") }, 2, 260, 230); y += 32;
        ckAxes = new CheckBox { Left = 12, Top = y, Width = 300, Text = I18n.T("Axes drawing"), Checked = true };
        ckPlans = new CheckBox { Left = 12, Top = y + 24, Width = 300, Text = I18n.T("Plans by level"), Checked = true };
        ckSec = new CheckBox { Left = 12, Top = y + 48, Width = 300, Text = I18n.T("Elevations by axis"), Checked = true };
        ckDet = new CheckBox { Left = 12, Top = y + 72, Width = 300, Text = I18n.T("Reinforcement details of all the elements (batch)"), Checked = true };
        Controls.Add(ckAxes); Controls.Add(ckPlans); Controls.Add(ckSec); Controls.Add(ckDet); y += 102;
        dlgStyle.label(this, I18n.T("Levels"), 12, y, 200); y += 22;
        lbLevels = new CheckedListBox { Left = 12, Top = y, Width = 300, Height = 140, CheckOnClick = true };
        levels.AddRange(DwgPlans.Levels(m, designState.Results ?? new List<RcElementResult>(), DsgCfg.Get("AreaLevelTol")));
        foreach (double z in levels) lbLevels.Items.Add(DwgExport.LevelName(z) + " m", true);
        Controls.Add(lbLevels); y += 150;
        var hint = new Label { Left = 12, Top = y, Width = 520, Height = 34, ForeColor = Color.DimGray };
        hint.Text = I18n.T("The reinforcement labels come from the last design run. Layer colors and sizes: Design settings.");
        Controls.Add(hint); y += 40;
        btOk = dlgStyle.button(I18n.T("Export"), 350, y, 90, true);
        btCancel = dlgStyle.button(I18n.T("Cancel"), 450, y, 80);
        btOk.Click += OnOk;
        btCancel.Click += (_, _) => Close();
        AcceptButton = btOk; CancelButton = btCancel;
        Controls.Add(btOk); Controls.Add(btCancel);
        ClientSize = new Size(550, y + 45);
        dlgStyle.applyForm(this);
        FormBorderStyle = FormBorderStyle.FixedDialog;
    }

    void OnOk(object sender, EventArgs e)
    {
        string folder = txFolder.Text.Trim();
        if (folder.Length == 0) { MessageBox.Show(I18n.T("Choose a folder.")); return; }
        var opt = new DwgOptions
        {
            CoordSystem = systems[cbSys.SelectedIndex],
            Axes = ckAxes.Checked, Plans = ckPlans.Checked, Sections = ckSec.Checked, Details = ckDet.Checked,
            Scale = DsgUi.Num(txScale, 0), TextMm = DsgUi.Num(txText, 0), Labels = cbLab.SelectedIndex
        };
        if (opt.CoordSystem.Length == 0) opt.CoordSystem = App.currCoordSist ?? "";
        opt.Levels = new List<double>();
        for (int i = 0; i < levels.Count; i++) if (lbLevels.GetItemChecked(i)) opt.Levels.Add(levels[i]);
        var msgs = new List<string>();
        try { DwgExport.ExportAll(m, designState.Results ?? new List<RcElementResult>(), opt, folder, msgs); }
        catch (Exception ex) { msgs.Add(ex.Message); }
        MessageBox.Show(string.Join("\n", msgs));
    }
}
