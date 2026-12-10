using System.Text;
namespace CEF;

// Generic connection designer: bolted group, fillet weld group and column base plate.
// Opens blank or preloaded with a steel member / base plate result. Fixed units: kN, kN-m, mm, MPa.
public class designConnections : Form
{
    readonly TabControl tabs = new TabControl();
    TextBox txReport;
    // bolted
    ComboBox cbGrade, cbDia, cbThr;
    CheckBox ckSlip;
    TextBox bNc, bNr, bSx, bSy, bLev, bLeh, bT, bFy, bFu, bUbs, bV1, bV2, bNt, bM;
    // welded
    ComboBox cbShape;
    TextBox wL, wB, wW, wT, wFy, wFu, wV1, wV2, wNt, wM;
    // base plate
    TextBox pD, pBf, pTf, pN, pB, pTp, pFy, pFc, pNa, pDa, pHef, pEdge, pPu, pM1, pM2, pVu;
    string lastReport = "";
    TextBox tbId;
    DwgDoc lastSketch;

    public designConnections(RcElementResult prefill = null)
    {
        Text = I18n.T("Connections and base plates");
        dlgStyle.applyForm(this, true);
        FormBorderStyle = FormBorderStyle.Sizable;
        ClientSize = new Size(1100, 700);

        var bar = dlgStyle.actionBar();
        var bCalc = dlgStyle.button(I18n.T("Calculate"), 8, 6, 100, true);
        var bSave = dlgStyle.button(I18n.T("Save report"), 116, 6, 120);
        bCalc.Click += (_, _) => Calc();
        bSave.Click += (_, _) => Save();
        var bSk = dlgStyle.button(I18n.T("Sketch DXF"), 244, 6, 110);
        bSk.Click += (_, _) => SaveSketch();
        dlgStyle.label(bar, I18n.T("Connection"), 366, 10, 80);
        tbId = new TextBox { Left = 450, Top = 8, Width = 620 };
        bar.Controls.Add(bCalc); bar.Controls.Add(bSave); bar.Controls.Add(bSk); bar.Controls.Add(tbId);
        AcceptButton = bCalc;

        tabs.Dock = DockStyle.Left; tabs.Width = 470;
        var tb = new TabPage(I18n.T("Bolted")) { AutoScroll = true };
        var tw = new TabPage(I18n.T("Welded")) { AutoScroll = true };
        var tp = new TabPage(I18n.T("Base plate")) { AutoScroll = true };
        BuildBolted(tb); BuildWelded(tw); BuildPlate(tp);
        tabs.TabPages.Add(tb); tabs.TabPages.Add(tw); tabs.TabPages.Add(tp);
        txReport = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 9f), BackColor = Color.White };
        Controls.Add(txReport);
        Controls.Add(tabs);
        Controls.Add(bar);
        if (prefill != null) Prefill(prefill);
    }

    static string[] BoltDias()
    {
        var l = new List<string>();
        for (int i = 0; i < 6; i++) l.Add(RcFmt.N(SteelCfg.BoltD(i), 0) + " mm");
        return l.ToArray();
    }

    void BuildBolted(TabPage p)
    {
        int y = 10;
        cbGrade = DsgUi.Combo(p, I18n.T("Bolt grade"), y, SteelCfg.BoltGrades, 1, 230); y += 28;
        cbDia = DsgUi.Combo(p, I18n.T("Bolt diameter"), y, BoltDias(), 1, 230); y += 28;
        cbThr = DsgUi.Combo(p, I18n.T("Shear plane"), y, new[] { I18n.T("Threads included"), I18n.T("Threads excluded") }, 0, 230); y += 28;
        ckSlip = new CheckBox { Left = 12, Top = y, Width = 400, Text = I18n.T("Slip-critical connection") };
        p.Controls.Add(ckSlip); y += 28;
        bNc = DsgUi.Field(p, I18n.T("Bolts along x"), y, "2", 230); y += 28;
        bNr = DsgUi.Field(p, I18n.T("Bolts along y"), y, "3", 230); y += 28;
        bSx = DsgUi.Field(p, I18n.T("Spacing along x [mm]"), y, "70", 230); y += 28;
        bSy = DsgUi.Field(p, I18n.T("Spacing along y [mm]"), y, "70", 230); y += 28;
        bLev = DsgUi.Field(p, I18n.T("Edge distance along y [mm]"), y, "40", 230); y += 28;
        bLeh = DsgUi.Field(p, I18n.T("Edge distance along x [mm]"), y, "40", 230); y += 28;
        bT = DsgUi.Field(p, I18n.T("Plate thickness [mm]"), y, "10", 230); y += 28;
        bFy = DsgUi.Field(p, I18n.T("Plate fy [MPa]"), y, DsgUi.Str(DsgCfg.Get("Platefy")), 230); y += 28;
        bFu = DsgUi.Field(p, I18n.T("Plate fu [MPa]"), y, DsgUi.Str(DsgCfg.Get("Platefu")), 230); y += 28;
        bUbs = DsgUi.Field(p, I18n.T("Block shear factor Ubs"), y, "1", 230); y += 28;
        bV1 = DsgUi.Field(p, I18n.T("Force along x [kN]"), y, "0", 230); y += 28;
        bV2 = DsgUi.Field(p, I18n.T("Force along y [kN]"), y, "0", 230); y += 28;
        bNt = DsgUi.Field(p, I18n.T("Tension normal to the plane [kN]"), y, "0", 230); y += 28;
        bM = DsgUi.Field(p, I18n.T("Moment in the plane [kN-m]"), y, "0", 230);
    }

    void BuildWelded(TabPage p)
    {
        int y = 10;
        cbShape = DsgUi.Combo(p, I18n.T("Weld group"), y, SteelConn.ShapeNames, 1, 230); y += 28;
        wL = DsgUi.Field(p, I18n.T("Length of the lines [mm]"), y, "200", 230); y += 28;
        wB = DsgUi.Field(p, I18n.T("Width of the group [mm]"), y, "100", 230); y += 28;
        wW = DsgUi.Field(p, I18n.T("Fillet leg size [mm]"), y, "6", 230); y += 28;
        wT = DsgUi.Field(p, I18n.T("Thinner part thickness [mm]"), y, "10", 230); y += 28;
        wFy = DsgUi.Field(p, I18n.T("Plate fy [MPa]"), y, DsgUi.Str(DsgCfg.Get("Platefy")), 230); y += 28;
        wFu = DsgUi.Field(p, I18n.T("Plate fu [MPa]"), y, DsgUi.Str(DsgCfg.Get("Platefu")), 230); y += 28;
        wV1 = DsgUi.Field(p, I18n.T("Force along x [kN]"), y, "0", 230); y += 28;
        wV2 = DsgUi.Field(p, I18n.T("Force along y [kN]"), y, "0", 230); y += 28;
        wNt = DsgUi.Field(p, I18n.T("Force normal to the plane [kN]"), y, "0", 230); y += 28;
        wM = DsgUi.Field(p, I18n.T("Moment in the plane [kN-m]"), y, "0", 230); y += 34;
        var h = new Label { Left = 12, Top = y, Width = 430, Height = 60, ForeColor = Color.DimGray };
        h.Text = I18n.T("The lines are vertical (along y); x is the horizontal axis of the group.");
        p.Controls.Add(h);
    }

    void BuildPlate(TabPage p)
    {
        var d = BpInput.Defaults();
        int y = 10;
        pD = DsgUi.Field(p, I18n.T("Column depth d [mm]"), y, "300", 230); y += 28;
        pBf = DsgUi.Field(p, I18n.T("Column width bf [mm]"), y, "300", 230); y += 28;
        pTf = DsgUi.Field(p, I18n.T("Flange thickness tf [mm]"), y, "15", 230); y += 28;
        pN = DsgUi.Field(p, I18n.T("Plate N along d [mm] (0: automatic)"), y, "0", 230); y += 28;
        pB = DsgUi.Field(p, I18n.T("Plate B along bf [mm] (0: automatic)"), y, "0", 230); y += 28;
        pTp = DsgUi.Field(p, I18n.T("Plate thickness [mm] (0: automatic)"), y, "0", 230); y += 28;
        pFy = DsgUi.Field(p, I18n.T("Plate fy [MPa]"), y, DsgUi.Str(d.fyPl), 230); y += 28;
        pFc = DsgUi.Field(p, I18n.T("Pedestal f'c [MPa]"), y, DsgUi.Str(d.fcPed), 230); y += 28;
        pNa = DsgUi.Field(p, I18n.T("Anchor rods (even number)"), y, DsgUi.Str(d.Na), 230); y += 28;
        pDa = DsgUi.Field(p, I18n.T("Anchor rod diameter [mm]"), y, DsgUi.Str(d.Da), 230); y += 28;
        pHef = DsgUi.Field(p, I18n.T("Anchor embedment depth [mm]"), y, DsgUi.Str(d.Hef), 230); y += 28;
        pEdge = DsgUi.Field(p, I18n.T("Anchor distance to the plate edge [mm]"), y, DsgUi.Str(d.Edge), 230); y += 28;
        pPu = DsgUi.Field(p, I18n.T("Axial force Pu [kN] (compression +)"), y, "0", 230); y += 28;
        pM1 = DsgUi.Field(p, I18n.T("Moment about the strong axis [kN-m]"), y, "0", 230); y += 28;
        pM2 = DsgUi.Field(p, I18n.T("Moment about the weak axis [kN-m]"), y, "0", 230); y += 28;
        pVu = DsgUi.Field(p, I18n.T("Shear Vu [kN]"), y, "0", 230);
    }

    void Prefill(RcElementResult r)
    {
        var kv = r.Dkv;
        if (kv == null) return;
        if (r.DetailTag == "steel")
        {
            double v1 = Math.Abs(kv.Num("gP")), v2 = Math.Abs(kv.Num("gVz")), mm = Math.Abs(kv.Num("gMy"));
            bV1.Text = wV1.Text = DsgUi.Str(v1); bV2.Text = wV2.Text = DsgUi.Str(v2); bM.Text = wM.Text = DsgUi.Str(mm);
            pPu.Text = DsgUi.Str(kv.Num("gP")); pM1.Text = DsgUi.Str(Math.Abs(kv.Num("gMy"))); pM2.Text = DsgUi.Str(Math.Abs(kv.Num("gMz")));
            pVu.Text = DsgUi.Str(Math.Sqrt(kv.Num("gVy") * kv.Num("gVy") + kv.Num("gVz") * kv.Num("gVz")));
            tbId.Text = r.Label + " | " + I18n.T("Section") + " " + kv.Str("sec") + " | " + I18n.T("Nodes") + " " + kv.Int("n0") + "-" + kv.Int("n1") + " | " + kv.Str("gc");
            var m = Engine.getModel();
            string name = kv.Str("sec");
            foreach (var s in m.sections)
                if (s.Name == name)
                {
                    SteelProps sp;
                    if (SteelProps.Build(s, out sp).Length == 0) { pD.Text = DsgUi.Str(Math.Round(sp.d, 1)); pBf.Text = DsgUi.Str(Math.Round(sp.bf, 1)); pTf.Text = DsgUi.Str(Math.Round(sp.tf, 1)); }
                    break;
                }
            tabs.SelectedIndex = 0;
        }
        else if (r.DetailTag == "baseplate")
        {
            tbId.Text = r.Label + " | " + I18n.T("Section") + " " + kv.Str("sec") + " | " + I18n.T("Node") + " " + kv.Int("n0") + " (" + RcFmt.N(kv.Num("x0"), 2) + ", " + RcFmt.N(kv.Num("y0"), 2) + ", " + RcFmt.N(kv.Num("z0"), 2) + ") | " + kv.Str("gc");
            pD.Text = DsgUi.Str(kv.Num("d") * 1000); pBf.Text = DsgUi.Str(kv.Num("bf") * 1000); pTf.Text = DsgUi.Str(kv.Num("tf") * 1000);
            pN.Text = DsgUi.Str(kv.Num("N") * 1000); pB.Text = DsgUi.Str(kv.Num("B") * 1000); pTp.Text = DsgUi.Str(kv.Num("tp") * 1000);
            pFy.Text = DsgUi.Str(kv.Num("fy") / 1000); pFc.Text = DsgUi.Str(kv.Num("fc") / 1000);
            pNa.Text = DsgUi.Str(kv.Int("na")); pDa.Text = DsgUi.Str(kv.Num("da") * 1000); pHef.Text = DsgUi.Str(kv.Num("hef") * 1000); pEdge.Text = DsgUi.Str(kv.Num("ae") * 1000);
            pPu.Text = DsgUi.Str(kv.Num("Pu")); pM1.Text = DsgUi.Str(kv.Num("M1")); pM2.Text = DsgUi.Str(kv.Num("M2")); pVu.Text = DsgUi.Str(kv.Num("Vu"));
            tabs.SelectedIndex = 2;
        }
    }

    static double N(TextBox t, double def = 0) { return DsgUi.Num(t, def); }

    void Calc()
    {
        try
        {
            ConnResult r;
            if (tabs.SelectedIndex == 0)
            {
                var b = new BoltInput
                {
                    Grade = cbGrade.SelectedIndex, DiaIdx = cbDia.SelectedIndex, ThreadsExcl = cbThr.SelectedIndex == 1, SlipCritical = ckSlip.Checked,
                    Nc = (int)Math.Round(N(bNc, 1)), Nr = (int)Math.Round(N(bNr, 1)), Sx = N(bSx), Sy = N(bSy), Lev = N(bLev), Leh = N(bLeh),
                    Tp = N(bT), fyPl = N(bFy), fuPl = N(bFu), Ubs = N(bUbs, 1), V1 = N(bV1), V2 = N(bV2), Nt = N(bNt), M = N(bM)
                };
                if (b.Nc < 1 || b.Nr < 1 || b.Tp <= 0 || b.fyPl <= 0 || b.fuPl <= 0 || b.Sx <= 0 || b.Sy <= 0) { MessageBox.Show(I18n.T("Invalid value.")); return; }
                r = SteelConn.Bolted(b);
                lastSketch = ConnSketch.Bolted(b, tbId.Text);
            }
            else if (tabs.SelectedIndex == 1)
            {
                var w = new WeldInput
                {
                    Shape = cbShape.SelectedIndex, L = N(wL), B = N(wB), W = N(wW), Tp = N(wT), fyPl = N(wFy), fuPl = N(wFu),
                    V1 = N(wV1), V2 = N(wV2), Nt = N(wNt), M = N(wM)
                };
                if (w.L <= 0 || w.W <= 0 || w.Tp <= 0 || w.fuPl <= 0 || (w.Shape > 0 && w.B <= 0)) { MessageBox.Show(I18n.T("Invalid value.")); return; }
                r = SteelConn.Welded(w);
                lastSketch = ConnSketch.Welded(w, tbId.Text);
            }
            else
            {
                var p = BpInput.Defaults();
                p.D = N(pD); p.Bf = N(pBf); p.Tf = N(pTf); p.N = N(pN); p.B = N(pB); p.Tp = N(pTp); p.fyPl = N(pFy); p.fcPed = N(pFc);
                p.Na = (int)Math.Round(N(pNa, 4)); p.Da = N(pDa); p.Hef = N(pHef); p.Edge = N(pEdge);
                if (p.D <= 0 || p.Bf <= 0 || p.Tf <= 0 || p.fyPl <= 0 || p.fcPed <= 0 || p.Da <= 0 || p.Hef <= 0) { MessageBox.Show(I18n.T("Invalid value.")); return; }
                if (p.Na % 2 != 0) p.Na++;
                p.Cases.Add(new BpCase { Name = I18n.T("Input"), Pu = N(pPu), M1 = Math.Abs(N(pM1)), M2 = Math.Abs(N(pM2)), Vu = Math.Abs(N(pVu)) });
                var bpr = BasePlate.Design(p);
                r = bpr.Conn;
                lastSketch = ConnSketch.BasePlate(bpr.N, bpr.B, bpr.Tp, p.D, p.Bf, p.Tf, p.Na, p.Da, p.Hef, p.Edge, tbId.Text, Tx.F("Pu {0} kN, M {1} / {2} kN-m, Vu {3} kN", RcFmt.N(N(pPu), 1), RcFmt.N(N(pM1), 1), RcFmt.N(N(pM2), 1), RcFmt.N(N(pVu), 1)));
            }
            string head = tbId.Text.Trim().Length > 0 ? I18n.T("Connection") + ": " + tbId.Text.Trim() + "\r\n" + new string('-', 60) + "\r\n" : "";
            lastReport = head + r.Report;
            txReport.Text = lastReport.Replace("\r\n", "\n").Replace("\n", "\r\n");
        }
        catch (Exception ex) { MessageBox.Show(I18n.T("Design error: ") + ex.Message); }
    }

    void SaveSketch()
    {
        if (lastSketch == null) { MessageBox.Show(I18n.T("Calculate first.")); return; }
        using var dlg = new SaveFileDialog { Filter = "DXF (*.dxf)|*.dxf", FileName = "connection-sketch.dxf" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        File.WriteAllText(dlg.FileName, lastSketch.ToDxf(), Encoding.ASCII);
    }

    void Save()
    {
        if (lastReport.Length == 0) return;
        using var dlg = new SaveFileDialog { Filter = "TXT (*.txt)|*.txt", FileName = "connection.txt" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        File.WriteAllText(dlg.FileName, lastReport, new UTF8Encoding(true));
    }
}
