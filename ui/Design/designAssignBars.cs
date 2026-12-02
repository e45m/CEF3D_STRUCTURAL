namespace CEF;

// Assigns concrete-design parameters (beam / column) to the selected bars.
public class designAssignBars : Form
{
    ComboBox cbKind, cbStir, cbLong, cbDuct;
    TextBox txCover, txFy, txSup, txK;
    Button btOk, btCancel;
    readonly int[] sel;

    public designAssignBars()
    {
        sel = Selection.getBarsColection();
        Text = DT.T("Concrete design - assign to selected bars", "Diseño de concreto - asignar a barras seleccionadas");
        int y = 12;
        var first = FirstAssigned();
        cbKind = DT.Combo(this, DT.T("Member type", "Tipo de elemento"), y, new[] { DT.T("Automatic (by slope)", "Automático (por inclinación)"), DT.T("Beam", "Viga"), DT.T("Column", "Columna") }, 0); y += 30;
        txCover = DT.Field(this, DT.T("Clear cover to the stirrup [cm]", "Recubrimiento libre al estribo [cm]"), y, DT.Str(first != null ? first.Cover * 100 : 4.0)); y += 30;
        txFy = DT.Field(this, "fy [MPa]", y, DT.Str(first != null ? first.Fy : 420.0)); y += 30;
        cbStir = DT.Combo(this, DT.T("Stirrup / tie bar", "Barra de estribo / fleje"), y, DT.BarNames(false, 0, 3), first != null ? first.StirrupIdx : 0); y += 30;
        cbLong = DT.Combo(this, DT.T("Longitudinal bar", "Barra longitudinal"), y, DT.BarNames(true, 1, 6), first != null && first.LongIdx > 0 ? first.LongIdx : 0); y += 30;
        cbDuct = DT.Combo(this, DT.T("Energy dissipation capacity", "Capacidad de disipación de energía"), y, new[] { "DMI", "DMO", "DES" }, first != null ? first.Ductility : 0); y += 30;
        txSup = DT.Field(this, DT.T("Beams: support width in drawings [cm]", "Vigas: ancho de apoyo en planos [cm]"), y, DT.Str(first != null ? first.SupportW * 100 : 40.0)); y += 30;
        txK = DT.Field(this, DT.T("Columns: effective length factor K", "Columnas: factor de longitud efectiva K"), y, DT.Str(first != null ? first.K : 1.0)); y += 40;
        btOk = dlgStyle.button(I18n.DlgOKText, 190, y, 80, true);
        btCancel = dlgStyle.button(I18n.DlgCancelText, 280, y, 80);
        btOk.Click += OnOk;
        btCancel.Click += (_, _) => Close();
        AcceptButton = btOk; CancelButton = btCancel;
        Controls.Add(btOk); Controls.Add(btCancel);
        ClientSize = new Size(380, y + 45);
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
        if (sel.Length == 0) { MessageBox.Show(DT.T("Select bars first.", "Seleccione barras primero.")); return; }
        App.takeUndoSnapShot();
        int skipped = 0, done = 0;
        double cover = DT.Num(txCover, 4.0) / 100.0, fy = DT.Num(txFy, 420.0), sup = DT.Num(txSup, 40.0) / 100.0, k = DT.Num(txK, 1.0);
        int stir = cbStir.SelectedIndex;
        int lng = cbLong.SelectedIndex == 0 ? -1 : cbLong.SelectedIndex;   // list starts at #4 = index 1
        foreach (int i in sel)
        {
            if (i < 0 || i >= m.bars.Count) continue;
            var bar = m.bars[i];
            var s = m.sections.FindByID(bar.SectionID);
            if (s == null || s.Type != (int)sectType.Rect) { skipped++; continue; }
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
            d.Kind = kind; d.Cover = cover; d.Fy = fy; d.StirrupIdx = stir; d.LongIdx = lng;
            d.Ductility = cbDuct.SelectedIndex; d.SupportW = sup; d.K = k;
            if (isNew) m.designBars.Add(d);
            done++;
        }
        string msg = done + DT.T(" bar(s) assigned.", " barra(s) asignada(s).");
        if (skipped > 0) msg += "\n" + skipped + DT.T(" skipped (non-rectangular section).", " omitida(s) (sección no rectangular).");
        MessageBox.Show(msg);
        Close();
    }
}
