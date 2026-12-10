namespace CEF;

// Assigns concrete-design parameters (beam / column) to the selected bars.
public class designAssignBars : Form
{
    ComboBox cbKind, cbStir, cbLong, cbDuct, cbGroup;
    TextBox txCover, txFy, txSup, txK;
    Button btOk, btCancel;
    readonly int[] sel;

    public designAssignBars()
    {
        sel = Selection.getBarsColection();
        Text = I18n.T("Concrete design - assign to selected bars");
        int y = 12;
        var first = FirstAssigned();
        cbKind = DsgUi.Combo(this, I18n.T("Member type"), y, new[] { I18n.T("Automatic (by slope)"), I18n.T("Beam"), I18n.T("Column") }, 0); y += 30;
        txCover = DsgUi.Field(this, I18n.T("Clear cover to the stirrup [cm]"), y, DsgUi.Str(first != null ? first.Cover * 100 : DsgCfg.Get("CoverBeam") * 100)); y += 30;
        txFy = DsgUi.Field(this, "fy [MPa]", y, DsgUi.Str(first != null ? first.fy / 1000.0 : DsgCfg.Get("FyDefault"))); y += 30;
        cbStir = DsgUi.Combo(this, I18n.T("Stirrup / tie bar"), y, DsgUi.BarNames(false, 0, 3), first != null ? first.StirrupIdx : DsgCfg.GetInt("StirrupIdxBeam")); y += 30;
        cbLong = DsgUi.Combo(this, I18n.T("Longitudinal bar"), y, DsgUi.BarNames(true, 1, RcBars.Count - 1), first != null && first.LongIdx > 0 ? first.LongIdx : 0); y += 30;
        cbDuct = DsgUi.Combo(this, I18n.T("Energy dissipation capacity"), y, new[] { "DMI", "DMO", "DES" }, first != null ? first.Ductility : 0); y += 30;
        txSup = DsgUi.Field(this, I18n.T("Beams: support width if no column arrives [cm]"), y, DsgUi.Str(first != null ? first.SupportW * 100 : 40.0)); y += 30;
        txK = DsgUi.Field(this, I18n.T("Columns: effective length factor K"), y, DsgUi.Str(first != null ? first.K : 1.0)); y += 30;
        cbGroup = DsgUi.Combo(this, I18n.T("Complete member (support to support)"), y,
            new[] { I18n.T("Detect automatically"), I18n.T("Group the selected bars as ONE member"), I18n.T("Each bar on its own") },
            first == null ? 0 : (first.Group > 0 ? 1 : (first.Group < 0 ? 2 : 0)), 210, 270); y += 30;
        var hint = new Label { Left = 12, Top = y, Width = 480, Height = 56, ForeColor = Color.DimGray };
        hint.Text = I18n.T("Automatic: collinear bars of the same section are joined; a beam stops at columns and supports, a column stops at beams and supports. Use the group option to force the bars of a member.");
        Controls.Add(hint); y += 62;
        btOk = dlgStyle.button(I18n.T("OK"), 320, y, 80, true);
        btCancel = dlgStyle.button(I18n.T("Cancel"), 410, y, 80);
        btOk.Click += OnOk;
        btCancel.Click += (_, _) => Close();
        AcceptButton = btOk; CancelButton = btCancel;
        Controls.Add(btOk); Controls.Add(btCancel);
        ClientSize = new Size(510, y + 45);
        dlgStyle.applyForm(this);
        FormBorderStyle = FormBorderStyle.FixedDialog;
    }

    designBar FirstAssigned()
    {
        var m = Engine.getModel();
        foreach (int i in sel)
        {
            if (i < 0 || i >= m.bars.Count) continue;
            foreach (var d in m.designBars) if (d.BarID == m.bars[i].ID) return d;
        }
        return null;
    }

    void OnOk(object sender, EventArgs e)
    {
        var m = Engine.getModel();
        if (sel.Length == 0) { MessageBox.Show(I18n.T("Select bars first.")); return; }
        int grp = 0;
        if (cbGroup.SelectedIndex == 1)
        {
            int rect = 0;
            foreach (int i in sel)
            {
                if (i < 0 || i >= m.bars.Count) continue;
                var s0 = m.sections.FindByID(m.bars[i].SectionID);
                if (s0 != null && s0.Type == (int)sectType.Rect) rect++;
            }
            if (rect < 2) { MessageBox.Show(I18n.T("Select at least two bars to group them.")); return; }
            int mx = 0;
            foreach (var x in m.designBars) mx = Math.Max(mx, x.Group);
            grp = mx + 1;
        }
        else if (cbGroup.SelectedIndex == 2) grp = -1;
        designState.Changed();
        int skipped = 0, done = 0;
        double cover = DsgUi.Num(txCover, 4.0) / 100.0, fy = DsgUi.Num(txFy, DsgCfg.Get("FyDefault")), sup = DsgUi.Num(txSup, 40.0) / 100.0, k = DsgUi.Num(txK, 1.0);
        int stir = cbStir.SelectedIndex;
        int lng = cbLong.SelectedIndex == 0 ? -1 : cbLong.SelectedIndex;   // list starts at #4 = index 1
        foreach (int i in sel)
        {
            if (i < 0 || i >= m.bars.Count) continue;
            var bar = m.bars[i];
            var s = m.sections.FindByID(bar.SectionID);
            Section gs; Material gm;
            int kind0 = cbKind.SelectedIndex == 2 ? DsgKind.Column : DsgKind.Beam;
            if (DesignGate.ForBar(m, bar, kind0, out gs, out gm).Length > 0) { skipped++; continue; }
            int kind = cbKind.SelectedIndex - 1;
            if (kind < 0)
            {
                var a = m.nodes.FindByID(bar.startNode); var b = m.nodes.FindByID(bar.endNode);
                if (a == null || b == null) { skipped++; continue; }
                double dx = b.X - a.X, dy = b.Y - a.Y, dz = b.Z - a.Z, len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                kind = len > 1e-9 && Math.Abs(dz) / len > 0.7 ? 1 : 0;
            }
            designBar d = null;
            foreach (var x in m.designBars) if (x.BarID == bar.ID) { d = x; break; }
            bool isNew = d == null;
            if (isNew) d = new designBar { ID = m.designBars.NextID(), BarID = bar.ID };
            d.Kind = kind; d.Cover = cover; d.fy = fy * 1000.0; d.StirrupIdx = stir; d.LongIdx = lng;
            d.Ductility = cbDuct.SelectedIndex; d.SupportW = sup; d.K = k; d.Group = grp;
            if (isNew) m.designBars.Add(d);
            done++;
        }
        string msg = done + I18n.T(" bar(s) assigned.");
        if (skipped > 0) msg += "\n" + skipped + I18n.T(" skipped (not a rectangular concrete section).");
        var warn = new List<string>();
        try { RcMembers.Build(m, warn); } catch { }
        if (warn.Count > 0) msg += "\n\n" + string.Join("\n", warn.GetRange(0, Math.Min(6, warn.Count)));
        MessageBox.Show(msg);
        Close();
    }
}
