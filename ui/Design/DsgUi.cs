using System.Globalization;
namespace CEF;

// Helpers shared by the design dialogs (no texts here: every text goes through I18n.T).
internal static class DsgUi
{
    public static double Num(TextBox tb, double def)
    {
        double v;
        string t = (tb.Text ?? "").Trim().Replace(',', '.');
        return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : def;
    }

    public static string Str(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

    // Bar names of the reinforcement catalog from index "from" to "to" (inclusive). withAuto adds "Automatic" first.
    public static string[] BarNames(bool withAuto, int from, int to)
    {
        var l = new List<string>();
        if (withAuto) l.Add(I18n.T("Automatic"));
        to = Math.Min(to, RcBars.Count - 1);
        for (int i = Math.Max(0, from); i <= to; i++) l.Add(RcBars.Name(i));
        return l.ToArray();
    }

    // Label + text box. The unit of the field must appear in the label, e.g. "Cover [cm]".
    public static TextBox Field(Control parent, string label, int y, string value, int lblW = 210, int tbW = 90)
    {
        dlgStyle.label(parent, label, 12, y, lblW);
        var tb = dlgStyle.editableTextBox(parent, 12 + lblW, y, tbW);
        tb.Text = value;
        return tb;
    }

    public static ComboBox Combo(Control parent, string label, int y, string[] items, int sel, int lblW = 210, int w = 120)
    {
        dlgStyle.label(parent, label, 12, y, lblW);
        var cb = new ComboBox { Left = 12 + lblW, Top = y, Width = w, DropDownStyle = ComboBoxStyle.DropDownList };
        cb.Items.AddRange(items);
        cb.SelectedIndex = Math.Max(0, Math.Min(items.Length - 1, sel));
        parent.Controls.Add(cb);
        return cb;
    }
}
