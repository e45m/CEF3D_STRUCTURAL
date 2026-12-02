using System.Text;
namespace CEF;

// Runs the concrete design with the analysis results and lists the outcome. Selecting a row shows its design report.
public class designResults : Form
{
    DataGridView grid;
    TextBox txReport;
    Label lbHead;
    List<RcElementResult> results = new List<RcElementResult>();
    RcCode code;

    public designResults()
    {
        Text = DT.T("Concrete design results", "Resultados del diseño de concreto");
        dlgStyle.applyForm(this, true);
        FormBorderStyle = FormBorderStyle.Sizable;
        ClientSize = new Size(1000, 680);

        var bar = dlgStyle.actionBar();
        var bRun = dlgStyle.button(DT.T("Recalculate", "Recalcular"), 8, 6, 100);
        var bDet = dlgStyle.button(DT.T("Reinforcement detail", "Despiece"), 116, 6, 130, true);
        var bTxt = dlgStyle.button(DT.T("Save report", "Guardar informe"), 254, 6, 120);
        var bDxf = dlgStyle.button(DT.T("All DXF files", "Todos los DXF"), 382, 6, 120);
        bRun.Click += (_, _) => Run();
        bDet.Click += (_, _) => OpenDetail();
        bTxt.Click += (_, _) => SaveReport();
        bDxf.Click += (_, _) => ExportAllDxf();
        bar.Controls.Add(bRun); bar.Controls.Add(bDet); bar.Controls.Add(bTxt); bar.Controls.Add(bDxf);

        lbHead = new Label { Dock = DockStyle.Top, Height = 38, Padding = new Padding(8, 4, 8, 0) };

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
        grid = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Color.White
        };
        grid.Columns.Add("kind", DT.T("Type", "Tipo"));
        grid.Columns.Add("elem", DT.T("Element", "Elemento"));
        grid.Columns.Add("sec", DT.T("Section", "Sección"));
        grid.Columns.Add("arm", DT.T("Reinforcement", "Armadura"));
        grid.Columns.Add("ratio", DT.T("Ratio", "Relación D/C"));
        grid.Columns.Add("state", DT.T("Status", "Estado"));
        grid.Columns["kind"].FillWeight = 10; grid.Columns["elem"].FillWeight = 12; grid.Columns["sec"].FillWeight = 14;
        grid.Columns["arm"].FillWeight = 40; grid.Columns["ratio"].FillWeight = 10; grid.Columns["state"].FillWeight = 14;
        grid.SelectionChanged += (_, _) => ShowReport();
        grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) OpenDetail(); };
        txReport = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 9f), BackColor = Color.White };
        split.Panel1.Controls.Add(grid);
        split.Panel2.Controls.Add(txReport);

        Controls.Add(split);
        Controls.Add(lbHead);
        Controls.Add(bar);
        Shown += (_, _) => { try { split.SplitterDistance = Math.Max(60, split.Height * 55 / 100); } catch { } Run(); };
    }

    string KindText(int k) { return k == 0 ? DT.T("Beam", "Viga") : (k == 1 ? DT.T("Column", "Columna") : DT.T("Footing", "Zapata")); }

    void Run()
    {
        var msgs = new List<string>();
        var m = Engine.getModel();
        code = RcCode.FromModel(m);
        try { results = RcDesigner.RunAll(m, Engine.getAppData(), msgs); }
        catch (Exception ex) { results = new List<RcElementResult>(); msgs.Add(DT.T("Design error: ", "Error de diseño: ") + ex.Message); }
        if (m.designBars.Count == 0 && m.designFootings.Count == 0)
            msgs.Add(DT.T("Nothing assigned: use the Design menu to assign beams, columns and footings.", "No hay nada asignado: use el menú Diseño para asignar vigas, columnas y zapatas."));
        lbHead.Text = DT.T("Code: ", "Norma: ") + code.Name + "   (kN, m, MPa)" + (msgs.Count > 0 ? "\n" + string.Join(" | ", msgs) : "");
        grid.Rows.Clear();
        foreach (var r in results)
        {
            string st = double.IsNaN(r.Ratio) ? DT.T("Error", "Error") : (r.Ok ? "OK" : DT.T("Does not pass", "No cumple"));
            int i = grid.Rows.Add(KindText(r.KindCode), r.Label, r.Section, r.Summary, double.IsNaN(r.Ratio) ? "-" : RcFmt.N(r.Ratio, 2), st);
            if (!r.Ok) grid.Rows[i].DefaultCellStyle.ForeColor = Color.Firebrick;
        }
        if (grid.Rows.Count > 0) { grid.ClearSelection(); grid.Rows[0].Selected = true; }
        ShowReport();
    }

    RcElementResult Current()
    {
        if (grid.SelectedRows.Count == 0) return null;
        int i = grid.SelectedRows[0].Index;
        return i >= 0 && i < results.Count ? results[i] : null;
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
        if (r.Beam == null && r.Col == null && r.Foot == null) { MessageBox.Show(DT.T("This element has no design to detail.", "Este elemento no tiene diseño para despiezar.")); return; }
        var d = RcDesigner.BuildDetail(r);
        new designViewer(d).Show(this);
    }

    void SaveReport()
    {
        using var dlg = new SaveFileDialog { Filter = "TXT (*.txt)|*.txt", FileName = "diseno_concreto.txt" };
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
            if (r.Beam == null && r.Col == null && r.Foot == null) continue;
            var d = RcDesigner.BuildDetail(r);
            string name = d.Title;
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            name = name.Replace(' ', '_');
            File.WriteAllText(Path.Combine(dlg.SelectedPath, name + ".dxf"), RcDetail.WithSchedule(d).ToDxf(), Encoding.ASCII);
            File.WriteAllText(Path.Combine(dlg.SelectedPath, name + "_hierros.csv"), RcDetail.ScheduleCsv(d), new UTF8Encoding(false));
            n++;
        }
        MessageBox.Show(n + DT.T(" detail(s) exported.", " despiece(s) exportado(s)."));
    }
}
