using System.Globalization;
namespace CEF;

// Texts of the concrete-design module. Spanish when the program language is "es", English otherwise.
// (Kept separate from I18n so the existing translation files do not need to change.)
internal static class DT
{
    public static string T(string en, string es) { return I18n.Lang == "es" ? es : en; }

    public static double Num(TextBox tb, double def)
    {
        double v;
        string t = (tb.Text ?? "").Trim().Replace(',', '.');
        return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : def;
    }

    public static string Str(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

    public static string[] BarNames(bool withAuto, int from, int to)
    {
        var l = new List<string>();
        if (withAuto) l.Add(T("Automatic", "Automático"));
        for (int i = from; i <= to; i++) l.Add(RcBars.Name(i));
        return l.ToArray();
    }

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
