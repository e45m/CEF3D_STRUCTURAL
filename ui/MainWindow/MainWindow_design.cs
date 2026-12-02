namespace CEF;

// Concrete design (beams, columns, footings, detailing). Engine in engine/design, dialogs in ui/Design.
public partial class MainWindow
{
    internal void designAssignBarsDlg(object sender, EventArgs e)
    {
        using var dlg = new designAssignBars();
        dlg.ShowDialog(this);
    }

    internal void designAssignFootingsDlg(object sender, EventArgs e)
    {
        using var dlg = new designAssignFootings();
        dlg.ShowDialog(this);
    }

    // Removes the design assignments of the selected bars and nodes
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
        if (delBars.Count + delFoot.Count == 0)
        {
            MessageBox.Show(DT.T("The selection has no design assignments.", "La selección no tiene asignaciones de diseño."));
            return;
        }
        App.takeUndoSnapShot();
        foreach (int id in delBars) m.designBars.Remove(id);
        foreach (int id in delFoot) m.designFootings.Remove(id);
    }

    // Menu item Tag: int = design code (0 NSR-10, 1 ACI 318-19)
    internal void designSetCode(object sender, EventArgs e)
    {
        var it = sender as ToolStripMenuItem;
        if (it == null || !(it.Tag is int)) return;
        App.takeUndoSnapShot();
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
        App.takeUndoSnapShot();
        m.setParamValue(name, now, true);
    }

    internal void designRunDlg(object sender, EventArgs e)
    {
        var dlg = new designResults();
        dlg.Show(this);
    }
}
