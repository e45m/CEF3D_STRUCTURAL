namespace CEF;

// Assigns wall / slab design parameters to the selected shell areas (designRec type "area", stored in SI: m, kPa).
public class designAssignAreas : Form
{
    TextBox txCover, txFy, txFc, txAng;
    ComboBox cbKind, cbDuct, cbBar1, cbBar2, cbCur, cbBound;
    Button btOk, btCancel;
    readonly int[] sel;

    public designAssignAreas()
    {
        sel = Selection.getAreasColection();
        Text = I18n.T("Walls and slabs - assign to selected areas");
        var f = FirstAssigned();
        int y = 12;
        cbKind = DsgUi.Combo(this, I18n.T("Element type"), y, new[] { I18n.T("Automatic (by orientation)"), I18n.T("Wall"), I18n.T("Slab") }, f != null ? f.Kind : 0, 280, 160); y += 30;
        txCover = DsgUi.Field(this, I18n.T("Clear cover [mm] (0: settings)"), y, DsgUi.Str(f != null ? f.Cover * 1000.0 : 0.0), 280); y += 30;
        txFy = DsgUi.Field(this, I18n.T("Reinforcement fy [MPa] (0: settings)"), y, DsgUi.Str(f != null ? f.fy / 1000.0 : 0.0), 280); y += 30;
        txFc = DsgUi.Field(this, I18n.T("Concrete fc [MPa] (0: material)"), y, DsgUi.Str(f != null ? f.fc / 1000.0 : 0.0), 280); y += 30;
        cbDuct = DsgUi.Combo(this, I18n.T("Energy dissipation capacity"), y, new[] { "DMI", "DMO", "DES" }, f != null ? f.Ductility : 0, 280, 160); y += 30;
        cbBar1 = DsgUi.Combo(this, I18n.T("Main bar (wall: vertical, slab: direction 1)"), y, DsgUi.BarNames(true, 0, RcBars.Count - 1), f != null ? f.BarIdx + 1 : 0, 280, 160); y += 30;
        cbBar2 = DsgUi.Combo(this, I18n.T("Secondary bar (wall: horizontal, slab: direction 2)"), y, DsgUi.BarNames(true, 0, RcBars.Count - 1), f != null ? f.BarIdx2 + 1 : 0, 280, 160); y += 30;
        cbCur = DsgUi.Combo(this, I18n.T("Wall curtains"), y, new[] { I18n.T("Automatic"), "1", "2" }, f != null ? f.Curtains : 0, 280, 160); y += 30;
        cbBound = DsgUi.Combo(this, I18n.T("Wall boundary elements"), y, new[] { I18n.T("Automatic"), I18n.T("Always"), I18n.T("Never") }, f != null ? f.Boundary : 0, 280, 160); y += 30;
        txAng = DsgUi.Field(this, I18n.T("Slab direction 1 angle from global X [deg]"), y, DsgUi.Str(f != null ? f.Angle : 0.0), 280); y += 36;
        var hint = new Label { Left = 12, Top = y, Width = 480, Height = 44, ForeColor = Color.DimGray };
        hint.Text = I18n.T("Only shell areas with a concrete material are designed. Walls use the plane vertical direction, slabs use the angle above.");
        Controls.Add(hint); y += 50;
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

    AreaAsg FirstAssigned()
    {
        var m = Engine.getModel();
        foreach (int i in sel)
        {
            if (i < 0 || i >= m.areas.Count) continue;
            var a = AreaAsg.Get(m, m.areas[i].ID);
            if (a != null) return a;
        }
        return null;
    }

    void OnOk(object sender, EventArgs e)
    {
        var m = Engine.getModel();
        if (sel.Length == 0) { MessageBox.Show(I18n.T("Select areas first.")); return; }
        var a = new AreaAsg
        {
            Kind = cbKind.SelectedIndex,
            Cover = DsgUi.Num(txCover, 0) / 1000.0,
            fy = DsgUi.Num(txFy, 0) * 1000.0,
            fc = DsgUi.Num(txFc, 0) * 1000.0,
            Ductility = cbDuct.SelectedIndex,
            BarIdx = cbBar1.SelectedIndex - 1,
            BarIdx2 = cbBar2.SelectedIndex - 1,
            Curtains = cbCur.SelectedIndex,
            Boundary = cbBound.SelectedIndex,
            Angle = DsgUi.Num(txAng, 0)
        };
        if (a.Cover < 0 || a.fy < 0 || a.fc < 0)
        {
            MessageBox.Show(I18n.T("Invalid value."));
            return;
        }
        designState.Changed();
        var ids = new List<int>();
        int skipped = 0;
        foreach (int i in sel)
        {
            if (i < 0 || i >= m.areas.Count) continue;
            var ar = m.areas[i];
            areaSection gs; Material gm;
            if (DesignGate.ForArea(m, ar, DsgKind.Wall, out gs, out gm).Length > 0) { skipped++; continue; }
            ids.Add(ar.ID);
        }
        AreaAsg.SetMany(m, ids, a);
        string msg = ids.Count + I18n.T(" area(s) assigned.");
        if (skipped > 0) msg += "\n" + skipped + I18n.T(" skipped (not a concrete shell).");
        MessageBox.Show(msg);
        Close();
    }
}
