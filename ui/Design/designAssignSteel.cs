namespace CEF;

// Assigns steel-design parameters to the selected bars (designRec type "steel", stored in SI: lengths in m).
public class designAssignSteel : Form
{
    TextBox txKy, txKz, txLy, txLz, txLb, txLt, txCb, txU, txNet;
    CheckBox ckPD;
    ComboBox cbBase;
    Button btOk, btCancel;
    readonly int[] sel;

    public designAssignSteel()
    {
        sel = Selection.getBarsColection();
        Text = I18n.T("Steel design - assign to selected bars");
        var f = FirstAssigned();
        int y = 12;
        txKy = DsgUi.Field(this, I18n.T("Effective length factor Ky (about local y)"), y, DsgUi.Str(f != null ? f.Ky : 1.0), 280); y += 30;
        txKz = DsgUi.Field(this, I18n.T("Effective length factor Kz (about local z)"), y, DsgUi.Str(f != null ? f.Kz : 1.0), 280); y += 30;
        txLy = DsgUi.Field(this, I18n.T("Unbraced length Ly [m] (0: bar length)"), y, DsgUi.Str(f != null ? f.Ly : 0.0), 280); y += 30;
        txLz = DsgUi.Field(this, I18n.T("Unbraced length Lz [m] (0: bar length)"), y, DsgUi.Str(f != null ? f.Lz : 0.0), 280); y += 30;
        txLb = DsgUi.Field(this, I18n.T("Lateral-torsional length Lb [m] (0: bar length)"), y, DsgUi.Str(f != null ? f.Lb : 0.0), 280); y += 30;
        txLt = DsgUi.Field(this, I18n.T("Torsional length Lt [m] (0: bar length)"), y, DsgUi.Str(f != null ? f.Lt : 0.0), 280); y += 30;
        txCb = DsgUi.Field(this, I18n.T("Moment gradient factor Cb (0: computed)"), y, DsgUi.Str(f != null ? f.Cb : 0.0), 280); y += 30;
        txU = DsgUi.Field(this, I18n.T("Shear lag factor U (0: settings)"), y, DsgUi.Str(f != null ? f.U : 0.0), 280); y += 30;
        txNet = DsgUi.Field(this, I18n.T("Net area / gross area (0: settings)"), y, DsgUi.Str(f != null ? f.NetRatio : 0.0), 280); y += 30;
        cbBase = DsgUi.Combo(this, I18n.T("Base plate on supports"), y, new[] { I18n.T("Settings"), I18n.T("No"), I18n.T("Yes") }, f != null ? f.BasePlate + 1 : 0, 280); y += 32;
        ckPD = new CheckBox { Left = 12, Top = y, Width = 460, Text = I18n.T("The analysis includes second order effects (no B1 amplification)"), Checked = f != null && f.PDelta };
        Controls.Add(ckPD); y += 34;
        var hint = new Label { Left = 12, Top = y, Width = 480, Height = 44, ForeColor = Color.DimGray };
        hint.Text = I18n.T("Each bar is one member. Local y is the strong axis. Only bars with a steel material and a supported profile are designed.");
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

    SteelAsg FirstAssigned()
    {
        var m = Engine.getModel();
        foreach (int i in sel)
        {
            if (i < 0 || i >= m.bars.Count) continue;
            var a = SteelAsg.Get(m, m.bars[i].ID);
            if (a != null) return a;
        }
        return null;
    }

    void OnOk(object sender, EventArgs e)
    {
        var m = Engine.getModel();
        if (sel.Length == 0) { MessageBox.Show(I18n.T("Select bars first.")); return; }
        var a = new SteelAsg
        {
            Ky = DsgUi.Num(txKy, 1.0), Kz = DsgUi.Num(txKz, 1.0), Ly = DsgUi.Num(txLy, 0), Lz = DsgUi.Num(txLz, 0),
            Lb = DsgUi.Num(txLb, 0), Lt = DsgUi.Num(txLt, 0), Cb = DsgUi.Num(txCb, 0), U = DsgUi.Num(txU, 0), NetRatio = DsgUi.Num(txNet, 0),
            PDelta = ckPD.Checked, BasePlate = cbBase.SelectedIndex - 1
        };
        if (a.Ky <= 0 || a.Kz <= 0 || a.Ly < 0 || a.Lz < 0 || a.Lb < 0 || a.Lt < 0 || a.Cb < 0 || a.U < 0 || a.U > 1 || a.NetRatio < 0 || a.NetRatio > 1)
        {
            MessageBox.Show(I18n.T("Invalid value."));
            return;
        }
        designState.Changed();
        var recs = new List<KeyValuePair<int, Kv>>();
        int skipped = 0;
        foreach (int i in sel)
        {
            if (i < 0 || i >= m.bars.Count) continue;
            var bar = m.bars[i];
            Section gs; Material gm;
            if (DesignGate.ForBar(m, bar, DsgKind.SteelMember, out gs, out gm).Length > 0) { skipped++; continue; }
            recs.Add(new KeyValuePair<int, Kv>(bar.ID, a.ToKv()));
        }
        DsgStore.SetMany(m, SteelAsg.RecType, recs);
        string msg = recs.Count + I18n.T(" bar(s) assigned.");
        if (skipped > 0) msg += "\n" + skipped + I18n.T(" skipped (not a steel profile).");
        MessageBox.Show(msg);
        Close();
    }
}
