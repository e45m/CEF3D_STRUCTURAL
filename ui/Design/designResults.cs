using System.Text;
namespace CEF;

// Runs the design with the analysis results (or shows the stored one) and lists the outcome. Selecting a row shows its report.
public class designResults : Form
{
    DataGridView grid;
    TextBox txReport;
    TextBox lbHead;
    ComboBox cbKind, cbState;
    List<RcElementResult> results = new List<RcElementResult>();
    readonly List<RcElementResult> shown = new List<RcElementResult>();
    RcCode code;
    readonly bool runNow;

    public designResults(bool run = true)
    {
        runNow = run;
        Text = I18n.T("Design results");
        dlgStyle.applyForm(this, true);
        FormBorderStyle = FormBorderStyle.Sizable;
        ClientSize = new Size(1000, 680);

        var bar = dlgStyle.actionBar();
        var bRun = dlgStyle.button(I18n.T("Recalculate"), 8, 6, 100);
        var bDet = dlgStyle.button(I18n.T("Reinforcement detail"), 116, 6, 130, true);
        var bTxt = dlgStyle.button(I18n.T("Save report"), 254, 6, 120);
        var bDxf = dlgStyle.button(I18n.T("All DXF files"), 382, 6, 120);
        var bInt = dlgStyle.button(I18n.T("Interaction diagram"), 510, 6, 140);
        bInt.Click += (_, _) => OpenInteraction();
        var bCon = dlgStyle.button(I18n.T("Connection design"), 658, 6, 130);
        bCon.Click += (_, _) => OpenConnection();
        bRun.Enabled = designState.Calculated;
        bRun.Click += (_, _) => Run();
        bDet.Click += (_, _) => OpenDetail();
        bTxt.Click += (_, _) => SaveReport();
        bDxf.Click += (_, _) => ExportAllDxf();
        bar.Controls.Add(bRun); bar.Controls.Add(bDet); bar.Controls.Add(bTxt); bar.Controls.Add(bDxf); bar.Controls.Add(bInt); bar.Controls.Add(bCon);

        dlgStyle.label(bar, I18n.T("Type"), 8, 46, 50);
        var kinds = new List<string> { I18n.T("All") };
        for (int k = 0; k <= DsgKind.BasePlate; k++) kinds.Add(DsgKind.Name(k));
        cbKind = new ComboBox { Left = 62, Top = 44, Width = 140, DropDownStyle = ComboBoxStyle.DropDownList };
        cbKind.Items.AddRange(kinds.ToArray()); cbKind.SelectedIndex = 0;
        dlgStyle.label(bar, I18n.T("Status"), 220, 46, 55);
        cbState = new ComboBox { Left = 280, Top = 44, Width = 160, DropDownStyle = ComboBoxStyle.DropDownList };
        cbState.Items.AddRange(new[] { I18n.T("All"), I18n.T("Does not pass"), "OK", I18n.T("Omitted") }); cbState.SelectedIndex = 0;
        cbKind.SelectedIndexChanged += (_, _) => Refill();
        cbState.SelectedIndexChanged += (_, _) => Refill();
        bar.Controls.Add(cbKind); bar.Controls.Add(cbState);

        lbHead = new TextBox { Dock = DockStyle.Top, Height = 72, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, BackColor = Color.FromArgb(250, 250, 250) };

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
        grid = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Color.White
        };
        grid.Columns.Add("kind", I18n.T("Type"));
        grid.Columns.Add("elem", I18n.T("Element"));
        grid.Columns.Add("sec", I18n.T("Section"));
        grid.Columns.Add("arm", I18n.T("Reinforcement"));
        grid.Columns.Add("ratio", I18n.T("Ratio"));
        grid.Columns.Add("state", I18n.T("Status"));
        grid.Columns.Add("fail", I18n.T("What fails (check [combination])"));
        grid.Columns["kind"].FillWeight = 8; grid.Columns["elem"].FillWeight = 19; grid.Columns["sec"].FillWeight = 9;
        grid.Columns["arm"].FillWeight = 25; grid.Columns["ratio"].FillWeight = 7; grid.Columns["state"].FillWeight = 9; grid.Columns["fail"].FillWeight = 33;
        grid.SelectionChanged += (_, _) => ShowReport();
        grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) OpenDetail(); };
        txReport = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 9f), BackColor = Color.White };
        split.Panel1.Controls.Add(grid);
        split.Panel2.Controls.Add(txReport);

        Controls.Add(split);
        Controls.Add(lbHead);
        Controls.Add(bar);
        Shown += (_, _) =>
        {
            try { split.SplitterDistance = Math.Max(60, split.Height * 55 / 100); } catch { }
            if (runNow && designState.Calculated) Run(); else LoadStored();
        };
    }

    List<string> msgs = new List<string>();

    void Run()
    {
        msgs = new List<string>();
        var m = Engine.getModel();
        code = RcCode.FromModel(m);
        try { results = DesignRunner.RunAll(m, Engine.getAppData(), msgs); }
        catch (Exception ex) { results = new List<RcElementResult>(); msgs.Add(I18n.T("Design error: ") + ex.Message); }
        if (m.designBars.Count == 0 && m.designFootings.Count == 0 && AreaAsg.All(m).Count == 0)
            msgs.Add(I18n.T("Nothing assigned: use the Design menu to assign beams, columns, footings, walls and slabs."));
        try { designState.Set(m, results, code, msgs); }
        catch (Exception ex) { msgs.Add(I18n.T("The results could not be stored: ") + ex.Message); }
        Refill();
    }

    // Shows the stored design without recalculating
    void LoadStored()
    {
        results = designState.Results ?? new List<RcElementResult>();
        code = designState.Code ?? RcCode.FromModel(Engine.getModel());
        msgs = new List<string>(designState.Msgs);
        if (designState.Stale) msgs.Insert(0, I18n.T("OUTDATED: the model or the design parameters changed after this run. Use Recalculate."));
        Refill();
    }

    static string StateText(RcElementResult r)
    {
        if (r.Skipped) return I18n.T("Omitted");
        if (double.IsNaN(r.Ratio)) return I18n.T("Error");
        return r.Ok ? "OK" : I18n.T("Does not pass");
    }

    bool Passes(RcElementResult r)
    {
        int k = cbKind.SelectedIndex - 1;
        if (k >= 0 && r.KindCode != k) return false;
        switch (cbState.SelectedIndex)
        {
            case 1: return !r.Skipped && !r.Ok;
            case 2: return !r.Skipped && r.Ok;
            case 3: return r.Skipped;
        }
        return true;
    }

    void Refill()
    {
        string date = string.IsNullOrEmpty(designState.Date) ? "" : "   " + designState.Date;
        lbHead.Text = (code != null ? I18n.T("Code: ") + code.Name : "") + "   (kN, m, MPa)" + date + (msgs.Count > 0 ? "\r\n" + string.Join("\r\n", msgs) : "");
        grid.Rows.Clear();
        shown.Clear();
        foreach (var r in results)
        {
            if (!Passes(r)) continue;
            shown.Add(r);
            int i = grid.Rows.Add(DsgKind.Name(r.KindCode), r.Label, r.Section, r.Summary, double.IsNaN(r.Ratio) ? "-" : RcFmt.N(r.Ratio, 2), StateText(r), r.Skipped ? r.SkipReason : r.FailText);
            if (r.Skipped) grid.Rows[i].DefaultCellStyle.ForeColor = Color.Gray;
            else if (!r.Ok) grid.Rows[i].DefaultCellStyle.ForeColor = Color.Firebrick;
        }
        if (grid.Rows.Count > 0) { grid.ClearSelection(); grid.Rows[0].Selected = true; }
        ShowReport();
    }

    RcElementResult Current()
    {
        if (grid.SelectedRows.Count == 0) return null;
        int i = grid.SelectedRows[0].Index;
        return i >= 0 && i < shown.Count ? shown[i] : null;
    }

    void ShowReport()
    {
        var r = Current();
        txReport.Text = r == null ? "" : r.Report.Replace("\r\n", "\n").Replace("\n", "\r\n");
    }

    void OpenDetail()
    {
        var r = Current();
        if (r == null) return;
        var d = RcDetail.CanBuild(r) ? RcDetail.Build(r) : null;
        if (d == null) { MessageBox.Show(I18n.T("This element has no design to detail.")); return; }
        new designViewer(d).Show(this);
    }

    void OpenInteraction()
    {
        var r = Current();
        if (r == null || r.KindCode != DsgKind.Column || r.Skipped || r.DetailTag != "column") { MessageBox.Show(I18n.T("Select a designed column.")); return; }
        new designColumnInteraction(r).Show(this);
    }

    void OpenConnection()
    {
        var r = Current();
        if (r != null && r.Skipped) r = null;
        new designConnections(r != null && (r.DetailTag == "steel" || r.DetailTag == "baseplate") ? r : null).Show(this);
    }

    void SaveReport()
    {
        using var dlg = new SaveFileDialog { Filter = "TXT (*.txt)|*.txt", FileName = "design.txt" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        File.WriteAllText(dlg.FileName, RcDesigner.FullReport(results, code ?? RcCode.FromModel(Engine.getModel())), new UTF8Encoding(true));
    }

    void ExportAllDxf()
    {
        if (results.Count == 0) return;
        using var dlg = new FolderBrowserDialog();
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        int n = 0;
        foreach (var r in results)
        {
            if (!RcDetail.CanBuild(r)) continue;
            var d = RcDetail.Build(r);
            if (d == null) continue;
            string name = d.Title;
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            name = name.Replace(' ', '_');
            File.WriteAllText(Path.Combine(dlg.SelectedPath, name + ".dxf"), RcDetail.WithSchedule(d).ToDxf(), Encoding.ASCII);
            File.WriteAllText(Path.Combine(dlg.SelectedPath, name + "_bars.csv"), RcDetail.ScheduleCsv(d), new UTF8Encoding(false));
            n++;
        }
        MessageBox.Show(n + I18n.T(" detail(s) exported."));
    }
}
