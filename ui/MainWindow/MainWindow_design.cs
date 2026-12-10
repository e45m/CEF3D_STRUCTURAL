namespace CEF;

// Concrete design (beams, columns, footings, detailing). Engine in engine/design, dialogs in ui/Design.
public partial class MainWindow
{
    internal void designAssignBarsDlg(object sender, EventArgs e)
    {
        using var dlg = new designAssignBars();
        dlg.ShowDialog(this);
    }

    internal void designAssignSteelDlg(object sender, EventArgs e)
    {
        using var dlg = new designAssignSteel();
        dlg.ShowDialog(this);
    }

    internal void designAssignAreasDlg(object sender, EventArgs e)
    {
        using var dlg = new designAssignAreas();
        dlg.ShowDialog(this);
    }

    internal void designShellForcesDlg(object sender, EventArgs e)
    {
        new designShellForces().Show(this);
    }

    internal void designDrawExportDlg(object sender, EventArgs e)
    {
        using var dlg = new designDrawExport();
        dlg.ShowDialog(this);
    }

    internal void designConnectionsDlg(object sender, EventArgs e)
    {
        new designConnections().Show(this);
    }

    internal void designAssignFootingsDlg(object sender, EventArgs e)
    {
        using var dlg = new designAssignFootings();
        dlg.ShowDialog(this);
    }

    // Removes the design assignments of the selected bars, nodes and areas
    internal void designClearAssign(object sender, EventArgs e)
    {
        var m = Engine.getModel();
        var barIds = new HashSet<int>();
        foreach (int i in Selection.getBarsColection()) if (i >= 0 && i < m.bars.Count) barIds.Add(m.bars[i].ID);
        var nodeIds = new HashSet<int>();
        foreach (int i in Selection.getNodesColection()) if (i >= 0 && i < m.nodes.Count) nodeIds.Add(m.nodes[i].ID);
        var delBars = new List<int>();
        foreach (var d in m.designBars) if (barIds.Contains(d.BarID)) delBars.Add(d.ID);
        var delFoot = new List<int>();
        foreach (var d in m.designFootings) if (nodeIds.Contains(d.NodeID)) delFoot.Add(d.ID);
        var areaIds = new HashSet<int>();
        foreach (int i in Selection.getAreasColection()) if (i >= 0 && i < m.areas.Count) areaIds.Add(m.areas[i].ID);
        var delAreas = new List<int>();
        foreach (var rec in DsgStore.Of(m, AreaAsg.RecType)) if (areaIds.Contains(rec.Ref)) delAreas.Add(rec.Ref);
        var delSteel = new List<int>();
        foreach (var rec in DsgStore.Of(m, SteelAsg.RecType)) if (barIds.Contains(rec.Ref)) delSteel.Add(rec.Ref);
        if (delBars.Count + delFoot.Count + delSteel.Count + delAreas.Count == 0)
        {
            MessageBox.Show(I18n.T("The selection has no design assignments."));
            return;
        }
        designState.Changed();
        foreach (int id in delBars) m.designBars.Remove(id);
        foreach (int id in delFoot) m.designFootings.Remove(id);
        if (delSteel.Count > 0) DsgStore.Remove(m, SteelAsg.RecType, delSteel);
        if (delAreas.Count > 0) DsgStore.Remove(m, AreaAsg.RecType, delAreas);
    }

    // Menu item Tag: int = design code (0 NSR-10, 1 ACI 318-19)
    internal void designSetCode(object sender, EventArgs e)
    {
        var it = sender as ToolStripMenuItem;
        if (it == null || !(it.Tag is int)) return;
        designState.Changed();
        Engine.getModel().setParamValue(RcParams.Code, (int)it.Tag, true);
    }

    // Menu item Tag: string = name of a 0/1 program parameter
    internal void designToggleFlag(object sender, EventArgs e)
    {
        var it = sender as ToolStripMenuItem;
        if (it == null || !(it.Tag is string)) return;
        var m = Engine.getModel();
        string name = (string)it.Tag;
        int cur = m.getParamValue(name);
        int now = cur == 0 ? 1 : 0;   // missing (-1) or 1 means "on" -> off
        designState.Changed();
        m.setParamValue(name, now, true);
    }

    internal void designConfigDlg(object sender, EventArgs e)
    {
        using var dlg = new designConfig();
        dlg.ShowDialog(this);
    }

    internal void designCombosDlg(object sender, EventArgs e)
    {
        using var dlg = new designCombos();
        dlg.ShowDialog(this);
    }

    // Runs the design with the current analysis results
    internal void designRunDlg(object sender, EventArgs e)
    {
        if (!designState.Calculated)
        {
            MessageBox.Show(I18n.T("The model has not been analysed. Run the analysis first; the design needs its results."));
            return;
        }
        new designResults(true).Show(this);
    }

    // Shows the last design without recalculating
    internal void designViewDlg(object sender, EventArgs e)
    {
        if (!designState.HasDesign) { MessageBox.Show(I18n.T("There is no design yet. Use Run design first.")); return; }
        new designResults(false).Show(this);
    }

    internal void refreshDesignMenus()
    {
        foreach (var f in OwnedForms)
            if (f is modelView mv) mv.refreshDesignMenu();
    }
}
