using System.Globalization;
using System.Text;
namespace CEF;

/// <summary>
/// Asistente de fuerza horizontal equivalente (FHE): peso propio y masas, parametros sismicos del metodo
/// (NSR-10 Titulo A o ASCE 7 ELF), vista previa y generacion de diafragmas rigidos y cargas.
/// </summary>
public class fheWizard : Form
{
    TabControl tabs;
    // pestaña 1
    ComboBox cbSelfW;
    TextBox tbMassCases, tbSelfInfo;
    // pestaña 2
    ComboBox cbMethod, cbSoil, cbGroup, cbTors;
    TextBox tbAa, tbAv, tbFa, tbFv, tbI;
    TextBox tbSDS, tbSD1, tbTL, tbS1, tbIe;
    TextBox tbBaseZ, tbTol;
    CheckBox chMesh;
    readonly DirControls dx = new DirControls(), dy = new DirControls();
    GroupBox gNsr, gAsce;
    // pestaña 3
    DataGridView grid;
    TextBox tbSummary;
    Button btPreview, btGenerate, btCopy, btClose;

    FheResult lastResult;
    List<FheLevel> lastLevels;
    bool loading;

    sealed class DirControls
    {
        public CheckBox On, Manual;
        public ComboBox System;
        public TextBox R, Ct, Alpha, T, Ecc;
    }

    public fheWizard()
    {
        InitializeComponent();
        Load += (_, _) => LoadValues();
    }

    // ------------------------------------------------------------------ interfaz

    void InitializeComponent()
    {
        Text = I18n.T("Equivalent Lateral Force (ELF)");
        ClientSize = new Size(760, 640);
        ShowIcon = false;
        tabs = new TabControl { Left = 8, Top = 8, Width = 744, Height = 580 };
        var t1 = new TabPage(I18n.T("Weight and masses"));
        var t2 = new TabPage(I18n.T("Seismic parameters"));
        var t3 = new TabPage(I18n.T("Results"));
        tabs.TabPages.AddRange(new[] { t1, t2, t3 });
        BuildWeightTab(t1);
        BuildParamsTab(t2);
        BuildResultsTab(t3);
        btClose = dlgStyle.button(I18n.T("Close"), 650, 596, 90);
        btClose.Click += (_, _) => Close();
        Controls.Add(tabs);
        Controls.Add(btClose);
        dlgStyle.applyForm(this);
        CancelButton = btClose;
    }

    void BuildWeightTab(TabPage t)
    {
        int y = 20;
        cbSelfW = dlgStyle.combo(t, I18n.T("Self weight is added to case"), 15, y, 230, 260, Array.Empty<string>());
        cbSelfW.Enabled = true;
        y += 40;
        dlgStyle.label(t, I18n.T("Masses are derived from the cases (ids)"), 15, y, 330);
        tbMassCases = dlgStyle.editableTextBox(t, 350, y, 200);
        dlgStyle.label(t, "{id1,id2,...}", 560, y, 150);
        y += 40;
        var bt = dlgStyle.button(I18n.T("Save and calculate totals"), 15, y, 220);
        bt.Click += (_, _) => { SaveWeightParams(); UpdateWeightInfo(); };
        t.Controls.Add(bt);
        y += 45;
        tbSelfInfo = new TextBox { Left = 15, Top = y, Width = 700, Height = 260, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
        t.Controls.Add(tbSelfInfo);
        dlgStyle.label(t, I18n.T("The self weight is computed at calculation time and is never stored in the load tables."), 15, y + 270, 700);
    }

    void BuildParamsTab(TabPage t)
    {
        cbMethod = dlgStyle.combo(t, I18n.T("Method"), 15, 15, 80, 330, new[] { "NSR-10 Title A (A.4)", "ASCE 7 Equivalent Lateral Force (12.8)" });
        cbMethod.Enabled = true;
        cbMethod.SelectedIndexChanged += (_, _) => { if (!loading) ShowMethodGroup(); };

        gNsr = dlgStyle.group("NSR-10", 15, 45, 350, 205);
        gAsce = dlgStyle.group("ASCE 7", 15, 45, 350, 205);
        t.Controls.Add(gNsr);
        t.Controls.Add(gAsce);

        tbAa = dlgStyle.editableField(gNsr, "Aa", 10, 20, 150, 80);
        tbAv = dlgStyle.editableField(gNsr, "Av", 10, 45, 150, 80);
        cbSoil = dlgStyle.combo(gNsr, I18n.T("Soil profile"), 10, 70, 150, 80, FheNsr10.SoilNames);
        cbSoil.Enabled = true;
        var bt = dlgStyle.button(I18n.T("Fa, Fv from table"), 250, 70, 95);
        bt.Click += (_, _) => FromSoilTable();
        gNsr.Controls.Add(bt);
        tbFa = dlgStyle.editableField(gNsr, "Fa", 10, 95, 150, 80);
        tbFv = dlgStyle.editableField(gNsr, "Fv", 10, 120, 150, 80);
        cbGroup = dlgStyle.combo(gNsr, I18n.T("Use group (I = 1.0, II = 1.1, III = 1.25, IV = 1.5)"), 10, 145, 150, 80,
            new[] { "I", "II", "III", "IV" });
        cbGroup.Enabled = true;
        cbGroup.SelectedIndexChanged += (_, _) => { if (!loading) tbI.Text = Fmt(new[] { 1.0, 1.1, 1.25, 1.5 }[Math.Max(cbGroup.SelectedIndex, 0)]); };
        tbI = dlgStyle.editableField(gNsr, "I", 10, 170, 150, 80);

        tbSDS = dlgStyle.editableField(gAsce, "SDS (g)", 10, 20, 150, 80);
        tbSD1 = dlgStyle.editableField(gAsce, "SD1 (g)", 10, 45, 150, 80);
        tbTL = dlgStyle.editableField(gAsce, "TL (s)", 10, 70, 150, 80);
        tbS1 = dlgStyle.editableField(gAsce, "S1 (g)", 10, 95, 150, 80);
        tbIe = dlgStyle.editableField(gAsce, "Ie", 10, 120, 150, 80);

        BuildDir(t, dx, "X", 380, 45);
        BuildDir(t, dy, "Y", 380, 250);

        int y = 262;
        tbBaseZ = dlgStyle.editableField(t, I18n.T("Base elevation Z (empty = auto)"), 15, y, 220, 100);
        tbTol = dlgStyle.editableField(t, I18n.T("Level tolerance (m)"), 15, y + 25, 220, 100);
        cbTors = dlgStyle.combo(t, I18n.T("Accidental torsion"), 15, y + 50, 140, 200,
            new[] { I18n.T("None"), I18n.T("One case (+e)"), I18n.T("Two cases (+e, -e)") });
        cbTors.Enabled = true;
        chMesh = dlgStyle.checkBox(t, I18n.T("Mesh the model before creating the diaphragms (as the analysis does)"), 15, y + 80, 340, true);
        chMesh.Height = 36;

        var info = new TextBox
        {
            Left = 15, Top = 400, Width = 710, Height = 140, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
            Text = I18n.T("R is the final value used for the design forces (NSR-10: R = R0 x phia x phip x phir). " +
                "Ct and alpha are editable; the presets are listed in the system selector. " +
                "The force of each direction is applied at the master node of every diaphragm, at the center of mass of the block. " +
                "Cases FHE_X and FHE_Y (suffix + or - for the accidental torsion) are created as Quake cases. " +
                "Coefficients of the tables must be checked against the current text of the code.")
        };
        t.Controls.Add(info);
    }

    void BuildDir(TabPage t, DirControls d, string name, int x, int y)
    {
        var g = dlgStyle.group(I18n.T("Direction") + " " + name, x, y, 345, 200);
        t.Controls.Add(g);
        d.On = dlgStyle.checkBox(g, I18n.T("Enabled"), 10, 18, 100, true);
        d.R = dlgStyle.editableField(g, "R", 10, 42, 110, 70);
        d.System = dlgStyle.combo(g, I18n.T("System (Ct, alpha)"), 10, 67, 110, 215, Array.Empty<string>());
        d.System.Enabled = true;
        d.System.SelectedIndexChanged += (_, _) => { if (!loading) ApplySystemPreset(d); };
        d.Ct = dlgStyle.editableField(g, "Ct", 10, 92, 110, 70);
        d.Alpha = dlgStyle.editableField(g, "alpha", 180, 92, 60, 70);
        d.Manual = dlgStyle.checkBox(g, I18n.T("Manual T (s)"), 10, 120, 110, false);
        d.T = dlgStyle.editableTextBox(g, 125, 120, 70);
        d.Ecc = dlgStyle.editableField(g, I18n.T("Eccentricity e"), 10, 148, 110, 70);
    }

    void BuildResultsTab(TabPage t)
    {
        btPreview = dlgStyle.button(I18n.T("Preview"), 15, 12, 100);
        btPreview.Click += (_, _) => Run(false);
        btGenerate = dlgStyle.button(I18n.T("Generate diaphragms and loads"), 125, 12, 230, true);
        btGenerate.Click += (_, _) => Run(true);
        btCopy = dlgStyle.button(I18n.T("Copy CSV"), 365, 12, 100);
        btCopy.Click += (_, _) => CopyCsv();
        t.Controls.Add(btPreview);
        t.Controls.Add(btGenerate);
        t.Controls.Add(btCopy);
        grid = new DataGridView
        {
            Left = 15, Top = 50, Width = 710, Height = 330, ReadOnly = true, AllowUserToAddRows = false,
            RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells
        };
        t.Controls.Add(grid);
        tbSummary = new TextBox { Left = 15, Top = 390, Width = 710, Height = 150, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
        t.Controls.Add(tbSummary);
    }

    // ------------------------------------------------------------------ valores

    static string Fmt(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);

    static bool TryNum(TextBox tb, out double v)
    {
        var s = tb.Text.Trim().Replace(',', '.');
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }

    double Num(TextBox tb, string name)
    {
        if (!TryNum(tb, out double v)) throw new FormatException($"{I18n.T("Invalid value")}: {name}");
        return v;
    }

    string[] SystemNames() =>
        (cbMethod.SelectedIndex == 1 ? FheAsce7.PeriodSystems.Select(s => s.name) : FheNsr10.PeriodSystems.Select(s => s.name))
        .Select(n => I18n.T(n)).ToArray();

    void FillSystems(DirControls d)
    {
        d.System.Items.Clear();
        d.System.Items.AddRange(SystemNames());
        d.System.Items.Add(I18n.T("Custom"));
        d.System.SelectedIndex = d.System.Items.Count - 1;
    }

    void ApplySystemPreset(DirControls d)
    {
        int i = d.System.SelectedIndex;
        if (cbMethod.SelectedIndex == 1)
        {
            if (i < 0 || i >= FheAsce7.PeriodSystems.Length) return;
            d.Ct.Text = Fmt(FheAsce7.PeriodSystems[i].ct);
            d.Alpha.Text = Fmt(FheAsce7.PeriodSystems[i].x);
        }
        else
        {
            if (i < 0 || i >= FheNsr10.PeriodSystems.Length) return;
            d.Ct.Text = Fmt(FheNsr10.PeriodSystems[i].ct);
            d.Alpha.Text = Fmt(FheNsr10.PeriodSystems[i].alpha);
        }
    }

    void FromSoilTable()
    {
        if (!TryNum(tbAa, out double aa) || !TryNum(tbAv, out double av) || cbSoil.SelectedIndex < 0) return;
        tbFa.Text = Fmt(FheNsr10.Fa(cbSoil.SelectedIndex, aa));
        tbFv.Text = Fmt(FheNsr10.Fv(cbSoil.SelectedIndex, av));
    }

    void ShowMethodGroup()
    {
        bool nsr = cbMethod.SelectedIndex != 1;
        gNsr.Visible = nsr;
        gAsce.Visible = !nsr;
        FillSystems(dx);
        FillSystems(dy);
    }

    void LoadValues()
    {
        loading = true;
        var m = Engine.getModel();

        cbSelfW.Items.Clear();
        cbSelfW.Items.Add(I18n.T("None") + " (-1)");
        foreach (var c in m.loadCases) cbSelfW.Items.Add($"{c.ID} - {c.Name}");
        int sw = SelfWeight.CaseId(m);
        cbSelfW.SelectedIndex = sw < 0 ? 0 : Math.Max(0, m.loadCases.FindIndexByID(sw) + 1);
        tbMassCases.Text = m.getParamText(paramDefaults.massSourceCases);
        UpdateWeightInfo();

        var p = FheSeismic.Load(m);
        cbMethod.SelectedIndex = (int)p.Method;
        tbAa.Text = Fmt(p.Aa); tbAv.Text = Fmt(p.Av); tbFa.Text = Fmt(p.Fa); tbFv.Text = Fmt(p.Fv); tbI.Text = Fmt(p.I);
        cbSoil.SelectedIndex = 3;
        cbGroup.SelectedIndex = 0;
        tbSDS.Text = Fmt(p.SDS); tbSD1.Text = Fmt(p.SD1); tbTL.Text = Fmt(p.TL); tbS1.Text = Fmt(p.S1); tbIe.Text = Fmt(p.Ie);
        tbBaseZ.Text = double.IsNaN(p.BaseZ) ? "" : Fmt(p.BaseZ);
        tbTol.Text = Fmt(p.LevelTol);
        cbTors.SelectedIndex = (int)p.Torsion;
        chMesh.Checked = true;
        ShowMethodGroup();
        DirToUi(dx, p.X);
        DirToUi(dy, p.Y);
        loading = false;
    }

    void DirToUi(DirControls d, FheDirection s)
    {
        d.On.Checked = s.Enabled;
        d.R.Text = Fmt(s.R);
        d.Ct.Text = Fmt(s.Ct);
        d.Alpha.Text = Fmt(s.Alpha);
        d.Manual.Checked = s.UseManualT;
        d.T.Text = Fmt(s.ManualT);
        d.Ecc.Text = Fmt(s.Ecc);
    }

    FheDirection DirFromUi(DirControls d, string name) => new FheDirection
    {
        Enabled = d.On.Checked,
        R = Num(d.R, "R " + name),
        Ct = Num(d.Ct, "Ct " + name),
        Alpha = Num(d.Alpha, "alpha " + name),
        UseManualT = d.Manual.Checked,
        ManualT = d.Manual.Checked ? Num(d.T, "T " + name) : 0.0,
        Ecc = Num(d.Ecc, "e " + name)
    };

    FheSeismic ReadParams()
    {
        var p = new FheSeismic { Method = cbMethod.SelectedIndex == 1 ? FheMethod.Asce7 : FheMethod.Nsr10 };
        if (p.Method == FheMethod.Nsr10)
        {
            p.Aa = Num(tbAa, "Aa"); p.Av = Num(tbAv, "Av"); p.Fa = Num(tbFa, "Fa"); p.Fv = Num(tbFv, "Fv"); p.I = Num(tbI, "I");
        }
        else
        {
            p.SDS = Num(tbSDS, "SDS"); p.SD1 = Num(tbSD1, "SD1"); p.TL = Num(tbTL, "TL"); p.S1 = Num(tbS1, "S1"); p.Ie = Num(tbIe, "Ie");
        }
        p.BaseZ = string.IsNullOrWhiteSpace(tbBaseZ.Text) ? double.NaN : Num(tbBaseZ, "Z");
        p.LevelTol = Num(tbTol, "tol");
        p.Torsion = (FheTorsion)Math.Max(cbTors.SelectedIndex, 0);
        p.X = DirFromUi(dx, "X");
        p.Y = DirFromUi(dy, "Y");
        return p;
    }

    // ------------------------------------------------------------------ pesos

    void SaveWeightParams()
    {
        var m = Engine.getModel();
        App.takeUndoSnapShot();
        int sel = cbSelfW.SelectedIndex;
        int id = -1;
        if (sel > 0) id = m.loadCases[sel - 1].ID;
        SelfWeight.SetCase(m, id);
        var ids = new List<int>();
        foreach (var tok in tbMassCases.Text.Split(new[] { '{', '}', ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            if (int.TryParse(tok, out int v) && m.loadCases.FindIndexByID(v) >= 0 && !ids.Contains(v)) ids.Add(v);
        MassTable.SetSourceCases(m, ids);
        tbMassCases.Text = m.getParamText(paramDefaults.massSourceCases);
    }

    void UpdateWeightInfo()
    {
        var m = Engine.getModel();
        SelfWeight.Totals(m, out double wb, out double wa);
        var sb = new StringBuilder();
        int sw = SelfWeight.CaseId(m);
        sb.AppendLine($"{I18n.T("Self weight case")}: {(sw < 0 ? I18n.T("None") : sw.ToString())}");
        sb.AppendLine($"{I18n.T("Bars weight")}: {wb:F2} kN");
        sb.AppendLine($"{I18n.T("Areas weight")}: {wa:F2} kN");
        sb.AppendLine($"{I18n.T("Total self weight")}: {wb + wa:F2} kN");
        var cases = MassTable.SourceCases(m);
        var W = MassTable.NodalWeights(m, cases);
        double sumW = W.Values.Where(v => v > 0).Sum();
        sb.AppendLine();
        sb.AppendLine($"{I18n.T("Mass source cases")}: {string.Join(", ", cases)}");
        sb.AppendLine($"{I18n.T("Seismic weight")}: {sumW:F2} kN");
        sb.AppendLine($"{I18n.T("Seismic mass")}: {sumW / SelfWeight.G:F4} kN.s2/m");
        if (sw >= 0 && !cases.Contains(sw))
            sb.AppendLine(I18n.T("The self weight case is not in the mass source cases: the self weight does not count as mass."));
        tbSelfInfo.Text = sb.ToString();
    }

    // ------------------------------------------------------------------ calculo

    void Run(bool generate)
    {
        try
        {
            SaveWeightParams();
            var p = ReadParams();
            var m = Engine.getModel();
            FheResult r;
            List<FheLevel> levels;
            if (generate)
            {
                App.takeUndoSnapShot();
                r = FheEngine.Generate(m, p, chMesh.Checked, out levels);
                App.mainWindow.refreshAfterFhe();
            }
            else
                r = FheEngine.Preview(m, p, out levels);
            lastResult = r;
            lastLevels = levels;
            ShowResult(p, r, levels, generate);
        }
        catch (FormatException ex)
        {
            MessageBox.Show(ex.Message);
        }
    }

    void ShowResult(FheSeismic p, FheResult r, List<FheLevel> levels, bool generated)
    {
        grid.Columns.Clear();
        string[] heads = { I18n.T("Level"), "Z (m)", "H (m)", I18n.T("Mass") + " (kN.s2/m)", I18n.T("Weight") + " (kN)", "Xcm", "Ycm",
            "Fx (kN)", "Vx (kN)", "Mx (kN.m)", "Fy (kN)", "Vy (kN)", "My (kN.m)" };
        foreach (var h in heads) grid.Columns.Add(h, h);
        for (int i = 0; i < levels.Count; i++)
        {
            var L = levels[i];
            grid.Rows.Add(L.Number, L.Z.ToString("F3"), L.H.ToString("F3"), L.Mass.ToString("F4"), L.Weight.ToString("F2"),
                L.Xcm.ToString("F3"), L.Ycm.ToString("F3"),
                r.X.Enabled ? r.X.F[i].ToString("F2") : "", r.X.Enabled ? r.X.Shear[i].ToString("F2") : "", r.X.Enabled ? r.X.Overturn[i].ToString("F1") : "",
                r.Y.Enabled ? r.Y.F[i].ToString("F2") : "", r.Y.Enabled ? r.Y.Shear[i].ToString("F2") : "", r.Y.Enabled ? r.Y.Overturn[i].ToString("F1") : "");
        }
        var sb = new StringBuilder();
        sb.AppendLine($"{I18n.T("Levels")}: {levels.Count}   {I18n.T("Seismic weight")}: {r.TotalWeight:F2} kN   hn = {r.Hn:F3} m");
        void Dir(string n, FheDirResult d)
        {
            if (!d.Enabled) return;
            string spec = p.Method == FheMethod.Nsr10 ? $"Sa = {d.Spectral:F4} g" : $"Cs = {d.Spectral:F4}";
            sb.AppendLine($"{n}: Ta = {d.Ta:F3} s, Cu = {d.Cu:F3}, T = {d.T:F3} s, k = {d.K:F3}, {spec}, V = {d.Vunreduced:F2} kN, " +
                $"R = {d.R:F2}, V{(p.Method == FheMethod.Nsr10 ? "/R" : "")} = {d.Vbase:F2} kN");
        }
        Dir("X", r.X);
        Dir("Y", r.Y);
        foreach (var w in r.Warnings) sb.AppendLine("! " + w);
        sb.AppendLine(generated
            ? I18n.T("Diaphragms (FHE_D*), master nodes (FHE_M*) and cases FHE_X / FHE_Y were generated.")
            : I18n.T("Preview only: the model was not modified."));
        tbSummary.Text = sb.ToString();
        tabs.SelectedIndex = 2;
    }

    void CopyCsv()
    {
        if (lastResult == null || lastLevels == null) return;
        Clipboard.SetText(lastResult.ToCsv(lastLevels));
    }
}
