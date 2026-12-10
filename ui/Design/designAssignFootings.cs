namespace CEF;

// Assigns an isolated footing design to the selected (support) nodes.
public class designAssignFootings : Form
{
    TextBox txQa, txB, txL, txH, txCover, txFy, txCx, txCy, txFric;
    ComboBox cbBar, cbServ;
    Button btOk, btCancel;
    readonly int[] sel;

    public designAssignFootings()
    {
        sel = Selection.getNodesColection();
        Text = I18n.T("Footing design - assign to selected nodes");
        var first = FirstAssigned();
        double cx = first != null ? first.ColX : 0.4, cy = first != null ? first.ColY : 0.4;
        if (first == null) GuessColumn(out cx, out cy);
        int y = 12;
        txQa = DsgUi.Field(this, I18n.T("Net allowable bearing pressure qa [kPa]"), y, DsgUi.Str(first != null ? first.Qa : DsgCfg.Get("SoilQa"))); y += 30;
        txB = DsgUi.Field(this, I18n.T("Plan dimension B along X [m] (0: auto)"), y, DsgUi.Str(first != null ? first.B : 0.0)); y += 30;
        txL = DsgUi.Field(this, I18n.T("Plan dimension L along Y [m] (0: auto)"), y, DsgUi.Str(first != null ? first.L : 0.0)); y += 30;
        txH = DsgUi.Field(this, I18n.T("Thickness h [m] (0: auto)"), y, DsgUi.Str(first != null ? first.H : 0.0)); y += 30;
        txCx = DsgUi.Field(this, I18n.T("Column / support dimension along X [cm]"), y, DsgUi.Str(cx * 100)); y += 30;
        txCy = DsgUi.Field(this, I18n.T("Column / support dimension along Y [cm]"), y, DsgUi.Str(cy * 100)); y += 28;
        var hint = new Label { Left = 12, Top = y, Width = 540, Height = 34, ForeColor = Color.DimGray };
        hint.Text = I18n.T("If a beam (not a column) bears on the footing, enter the dimensions of the support (pedestal or bearing width). The footing is designed with the node reactions.");
        Controls.Add(hint); y += 38;
        txCover = DsgUi.Field(this, I18n.T("Clear cover to the soil [cm]"), y, DsgUi.Str(first != null ? first.Cover * 100 : DsgCfg.Get("CoverFooting") * 100)); y += 30;
        txFy = DsgUi.Field(this, "fy [MPa]", y, DsgUi.Str(first != null ? first.fy / 1000.0 : DsgCfg.Get("FyDefault"))); y += 30;
        cbBar = DsgUi.Combo(this, I18n.T("Bar size"), y, DsgUi.BarNames(true, 2, RcBars.Count - 1), first != null && first.BarIdx >= 2 ? first.BarIdx - 1 : 0); y += 30;
        var names = new List<string> { I18n.T("(automatic: service cases of Design combinations, or factored / 1.4)") };
        foreach (var lc in Engine.getModel().loadCases) names.Add(lc.Name);
        int selIdx = 0;
        if (first != null && !string.IsNullOrEmpty(first.ServiceCombo))
        {
            int kk = names.IndexOf(first.ServiceCombo);
            if (kk > 0) selIdx = kk;
        }
        cbServ = DsgUi.Combo(this, I18n.T("Service case / combination"), y, names.ToArray(), selIdx, 210, 330); y += 30;
        if (names.Count == 1)
        {
            var warnL = new Label { Left = 12, Top = y, Width = 540, Height = 34, ForeColor = Color.Firebrick };
            warnL.Text = I18n.T("The model has no load cases or combinations: create them first (the footing design uses the node reactions).");
            Controls.Add(warnL); y += 38;
        }
        txFric = DsgUi.Field(this, I18n.T("Soil-concrete friction coefficient (0: no sliding check)"), y, DsgUi.Str(first != null ? first.Fric : DsgCfg.Get("SoilFric")), 360, 60); y += 40;
        btOk = dlgStyle.button(I18n.T("OK"), 380, y, 80, true);
        btCancel = dlgStyle.button(I18n.T("Cancel"), 470, y, 80);
        btOk.Click += OnOk;
        btCancel.Click += (_, _) => Close();
        AcceptButton = btOk; CancelButton = btCancel;
        Controls.Add(btOk); Controls.Add(btCancel);
        ClientSize = new Size(570, y + 45);
        dlgStyle.applyForm(this);
        FormBorderStyle = FormBorderStyle.FixedDialog;
    }

    designFooting FirstAssigned()
    {
        var m = Engine.getModel();
        foreach (int i in sel)
        {
            if (i < 0 || i >= m.nodes.Count) continue;
            foreach (var d in m.designFootings) if (d.NodeID == m.nodes[i].ID) return d;
        }
        return null;
    }

    // Column section of a bar that ends at the first selected node (guess for the column dimensions)
    void GuessColumn(out double cx, out double cy)
    {
        cx = 0.4; cy = 0.4;
        var m = Engine.getModel();
        if (sel.Length == 0 || sel[0] < 0 || sel[0] >= m.nodes.Count) return;
        int nid = m.nodes[sel[0]].ID;
        foreach (var b in m.bars)
        {
            if (b.startNode != nid && b.endNode != nid) continue;
            var s = m.sections.FindByID(b.SectionID);
            if (s != null && s.Type == (int)sectType.Rect) { cx = s.b; cy = s.h; return; }
        }
    }

    void OnOk(object sender, EventArgs e)
    {
        var m = Engine.getModel();
        if (sel.Length == 0) { MessageBox.Show(I18n.T("Select nodes first.")); return; }
        designState.Changed();
        int done = 0, noSupport = 0;
        foreach (int i in sel)
        {
            if (i < 0 || i >= m.nodes.Count) continue;
            int nid = m.nodes[i].ID;
            if (m.nodalRestraints.FindIndexByID(nid) < 0) noSupport++;
            designFooting d = null;
            foreach (var x in m.designFootings) if (x.NodeID == nid) { d = x; break; }
            bool isNew = d == null;
            if (isNew) d = new designFooting { ID = m.designFootings.NextID(), NodeID = nid };
            d.Qa = DsgUi.Num(txQa, DsgCfg.Get("SoilQa"));
            d.B = DsgUi.Num(txB, 0.0); d.L = DsgUi.Num(txL, 0.0); d.H = DsgUi.Num(txH, 0.0);
            d.ColX = DsgUi.Num(txCx, 40.0) / 100.0; d.ColY = DsgUi.Num(txCy, 40.0) / 100.0;
            d.Cover = DsgUi.Num(txCover, DsgCfg.Get("CoverFooting") * 100) / 100.0; d.fy = DsgUi.Num(txFy, DsgCfg.Get("FyDefault")) * 1000.0;
            d.BarIdx = cbBar.SelectedIndex == 0 ? -1 : cbBar.SelectedIndex + 1;   // list starts at #5 = index 2
            d.ServiceCombo = cbServ.SelectedIndex <= 0 ? "" : ((string)cbServ.SelectedItem).Replace("\t", " ").Replace("=", "");
            d.Fric = Math.Max(0.0, DsgUi.Num(txFric, DsgCfg.Get("SoilFric")));
            if (isNew) m.designFootings.Add(d);
            done++;
        }
        string msg = done + I18n.T(" footing(s) assigned.");
        if (noSupport > 0) msg += "\n" + noSupport + I18n.T(" node(s) have no restraints (no reactions will be available).");
        MessageBox.Show(msg);
        Close();
    }
}
