using System.Text;
namespace CEF;

// Shows the recovered shell resultants of the selected areas for one load case: local axes, wall / slab classification,
// element mean, Gauss points and the consistency between displacement recovery and nodal forces. Units: kN, m.
public class designShellForces : Form
{
    readonly ComboBox cbCase = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
    readonly ComboBox cbWhat = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
    readonly TextBox tx = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, Font = new Font("Consolas", 9f) };
    readonly List<loadCase> cases = new List<loadCase>();
    readonly int[] sel;

    public designShellForces()
    {
        sel = Selection.getAreasColection();
        Text = I18n.T("Shell forces of the selected areas");
        dlgStyle.applyForm(this, true);
        FormBorderStyle = FormBorderStyle.Sizable;
        ClientSize = new Size(900, 600);
        var m = Engine.getModel();
        foreach (var c in m.loadCases) { cases.Add(c); cbCase.Items.Add(c.Name); }
        if (cases.Count > 0) cbCase.SelectedIndex = 0;
        cbWhat.Items.AddRange(new object[] { I18n.T("Element mean"), I18n.T("Gauss points"), I18n.T("Nodes") });
        cbWhat.SelectedIndex = 0;
        var bar = dlgStyle.actionBar();
        cbCase.Left = 8; cbCase.Top = 8; cbWhat.Left = 300; cbWhat.Top = 8;
        bar.Controls.Add(cbCase); bar.Controls.Add(cbWhat);
        cbCase.SelectedIndexChanged += (_, _) => Fill();
        cbWhat.SelectedIndexChanged += (_, _) => Fill();
        Controls.Add(tx);
        Controls.Add(bar);
        Fill();
    }

    static string Row(string name, double[] v)
    {
        var sb = new StringBuilder(name.PadRight(8));
        for (int q = 0; q < 8; q++) sb.Append(v[q].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).PadLeft(10));
        return sb.ToString();
    }

    void Fill()
    {
        var m = Engine.getModel();
        var sb = new StringBuilder();
        if (sel.Length == 0) { tx.Text = I18n.T("Select areas first."); return; }
        if (cbCase.SelectedIndex < 0) { tx.Text = I18n.T("The model has no load cases."); return; }
        int cid = cases[cbCase.SelectedIndex].ID;
        int method = DsgCfg.GetInt("AreaRecovery");
        var src = new ShellSource(m);
        var asg = AreaAsg.All(m);
        sb.AppendLine("      " + "N11".PadLeft(10) + "N22".PadLeft(10) + "N12".PadLeft(10) + "M11".PadLeft(10) + "M22".PadLeft(10) + "M12".PadLeft(10) + "V13".PadLeft(10) + "V23".PadLeft(10) + "   [kN/m, kN-m/m]");
        foreach (int i in sel)
        {
            if (i < 0 || i >= m.areas.Count) continue;
            var a = m.areas[i];
            AreaAsg g; asg.TryGetValue(a.ID, out g);
            var ai = AreaInfo.Build(m, a, g);
            string kind = ai.Omit.Length > 0 ? I18n.T("Omitted") + ": " + ai.Omit : (ai.Kind == DsgKind.Wall ? I18n.T("Wall") : I18n.T("Slab"));
            sb.AppendLine();
            sb.AppendLine(I18n.T("Area") + " " + a.ID + "  " + kind);
            if (ai.Omit.Length > 0 && ai.Kind == 0 && ai.T <= 0) continue;
            sb.AppendLine("  ex = (" + V(ai.Ex) + ")  ey = (" + V(ai.Ey) + ")  ez = (" + V(ai.Ez) + ")");
            var f = src.Get(ai, cid, method);
            if (f == null) { sb.AppendLine("  " + I18n.T("No results for this case.")); continue; }
            if (f.Approx) sb.AppendLine("  " + I18n.T("Element mean from nodal forces."));
            if (cbWhat.SelectedIndex == 0) sb.AppendLine("  " + Row("mean", f.Mean));
            else if (cbWhat.SelectedIndex == 1)
            {
                if (f.Approx) sb.AppendLine("  " + Row("mean", f.Mean));
                else for (int k = 0; k < 4; k++) sb.AppendLine("  " + Row("G" + (k + 1), f.Gauss[k]));
            }
            else for (int k = 0; k < 4; k++) sb.AppendLine("  " + Row("N" + (k + 1), f.Node[k]));
            double c = src.Consistency(ai, cid);
            if (!double.IsNaN(c)) sb.AppendLine("  " + I18n.T("Consistency displacements / nodal forces") + ": " + (c * 100.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " %");
        }
        tx.Text = sb.ToString();
    }

    static string V(double[] v)
    {
        return v[0].ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + ", " + v[1].ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + ", " + v[2].ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
    }
}
