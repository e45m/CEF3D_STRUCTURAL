namespace CEF;

// Assigns an isolated footing design to the selected (support) nodes.
public class designAssignFootings : Form
{
    TextBox txQa, txB, txL, txH, txCover, txFy, txCx, txCy, txServ;
    ComboBox cbBar;
    Button btOk, btCancel;
    readonly int[] sel;

    public designAssignFootings()
    {
        sel = Selection.getNodesColection();
        Text = DT.T("Footing design - assign to selected nodes", "Diseño de zapatas - asignar a nodos seleccionados");
        var first = FirstAssigned();
        double cx = first != null ? first.ColX : 0.4, cy = first != null ? first.ColY : 0.4;
        if (first == null) GuessColumn(out cx, out cy);
        int y = 12;
        txQa = DT.Field(this, DT.T("Net allowable bearing pressure qa [kPa]", "Capacidad portante neta admisible qa [kPa]"), y, DT.Str(first != null ? first.Qa : 150.0)); y += 30;
        txB = DT.Field(this, DT.T("Plan dimension B along X [m] (0 = auto)", "Dimensión B en X [m] (0 = auto)"), y, DT.Str(first != null ? first.B : 0.0)); y += 30;
        txL = DT.Field(this, DT.T("Plan dimension L along Y [m] (0 = auto)", "Dimensión L en Y [m] (0 = auto)"), y, DT.Str(first != null ? first.L : 0.0)); y += 30;
        txH = DT.Field(this, DT.T("Thickness h [m] (0 = auto)", "Espesor h [m] (0 = auto)"), y, DT.Str(first != null ? first.H : 0.0)); y += 30;
        txCx = DT.Field(this, DT.T("Column dimension along X [cm]", "Dimensión de la columna en X [cm]"), y, DT.Str(cx * 100)); y += 30;
        txCy = DT.Field(this, DT.T("Column dimension along Y [cm]", "Dimensión de la columna en Y [cm]"), y, DT.Str(cy * 100)); y += 30;
        txCover = DT.Field(this, DT.T("Clear cover to the soil [cm]", "Recubrimiento libre al suelo [cm]"), y, DT.Str(first != null ? first.Cover * 100 : 7.5)); y += 30;
        txFy = DT.Field(this, "fy [MPa]", y, DT.Str(first != null ? first.Fy : 420.0)); y += 30;
        cbBar = DT.Combo(this, DT.T("Bar size", "Diámetro de barra"), y, DT.BarNames(true, 2, 6), first != null && first.BarIdx >= 2 ? first.BarIdx - 1 : 0); y += 30;
        txServ = DT.Field(this, DT.T("Service combination (empty = factored / 1.4)", "Combinación de servicio (vacío = mayorada / 1.4)"), y, first != null ? first.ServiceCombo : "", 250, 110); y += 40;
        btOk = dlgStyle.button(I18n.DlgOKText, 250, y, 80, true);
        btCancel = dlgStyle.button(I18n.DlgCancelText, 340, y, 80);
        btOk.Click += OnOk;
        btCancel.Click += (_, _) => Close();
        AcceptButton = btOk; CancelButton = btCancel;
        Controls.Add(btOk); Controls.Add(btCancel);
        ClientSize = new Size(440, y + 45);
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
        if (sel.Length == 0) { MessageBox.Show(DT.T("Select nodes first.", "Seleccione nodos primero.")); return; }
        App.takeUndoSnapShot();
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
            d.Qa = DT.Num(txQa, 150.0);
            d.B = DT.Num(txB, 0.0); d.L = DT.Num(txL, 0.0); d.H = DT.Num(txH, 0.0);
            d.ColX = DT.Num(txCx, 40.0) / 100.0; d.ColY = DT.Num(txCy, 40.0) / 100.0;
            d.Cover = DT.Num(txCover, 7.5) / 100.0; d.Fy = DT.Num(txFy, 420.0);
            d.BarIdx = cbBar.SelectedIndex == 0 ? -1 : cbBar.SelectedIndex + 1;   // list starts at #5 = index 2
            d.ServiceCombo = (txServ.Text ?? "").Trim().Replace("\t", " ").Replace("=", "");
            if (isNew) m.designFootings.Add(d);
            done++;
        }
        string msg = done + DT.T(" footing(s) assigned.", " zapata(s) asignada(s).");
        if (noSupport > 0) msg += "\n" + noSupport + DT.T(" node(s) have no restraints (no reactions will be available).", " nodo(s) sin restricciones (no habrá reacciones).");
        MessageBox.Show(msg);
        Close();
    }
}
