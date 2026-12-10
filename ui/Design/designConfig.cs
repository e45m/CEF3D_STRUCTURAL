namespace CEF;

// Design settings: reinforcement catalog and numeric parameters. Every value is shown in the unit written next to it
// (the model file stores them in SI).
public class designConfig : Form
{
    DataGridView gridP, gridB;
    readonly List<DsgParam> prm = new List<DsgParam>();

    public designConfig()
    {
        Text = I18n.T("Design settings");
        dlgStyle.applyForm(this, true);
        ClientSize = new Size(760, 600);
        DsgCfg.Load(Engine.getModel());

        var bar = dlgStyle.actionBar();
        var bOk = dlgStyle.button(I18n.T("OK"), 8, 6, 90, true);
        var bCancel = dlgStyle.button(I18n.T("Cancel"), 106, 6, 90);
        var bReset = dlgStyle.button(I18n.T("Defaults"), 204, 6, 100);
        bOk.Click += OnOk;
        bCancel.Click += (_, _) => Close();
        bReset.Click += (_, _) => { DsgCfg.Reset(); Fill(); };
        AcceptButton = bOk; CancelButton = bCancel;
        bar.Controls.Add(bOk); bar.Controls.Add(bCancel); bar.Controls.Add(bReset);

        var tabs = new TabControl { Dock = DockStyle.Fill };
        var tp = new TabPage(I18n.T("Parameters"));
        var tb = new TabPage(I18n.T("Reinforcement bars"));
        gridP = NewGrid();
        gridP.Columns.Add("grp", I18n.T("Group"));
        gridP.Columns.Add("desc", I18n.T("Description"));
        gridP.Columns.Add("val", I18n.T("Value"));
        gridP.Columns.Add("unit", I18n.T("Unit"));
        gridP.Columns["grp"].ReadOnly = true; gridP.Columns["desc"].ReadOnly = true; gridP.Columns["unit"].ReadOnly = true;
        gridP.Columns["grp"].FillWeight = 14; gridP.Columns["desc"].FillWeight = 56; gridP.Columns["val"].FillWeight = 18; gridP.Columns["unit"].FillWeight = 12;
        tp.Controls.Add(gridP);

        gridB = NewGrid();
        gridB.AllowUserToAddRows = true; gridB.AllowUserToDeleteRows = true;
        gridB.Columns.Add("name", I18n.T("Name"));
        gridB.Columns.Add("db", I18n.T("Diameter") + " [mm]");
        gridB.Columns.Add("area", I18n.T("Area") + " [mm2]");
        tb.Controls.Add(gridB);
        tabs.TabPages.Add(tp); tabs.TabPages.Add(tb);
        Controls.Add(tabs);
        Controls.Add(bar);
        Fill();
    }

    static DataGridView NewGrid()
    {
        return new DataGridView
        {
            Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Color.White,
            SelectionMode = DataGridViewSelectionMode.CellSelect
        };
    }

    void Fill()
    {
        gridP.Rows.Clear(); prm.Clear();
        foreach (var p in DsgCfg.Defs)
        {
            prm.Add(p);
            gridP.Rows.Add(I18n.T(p.Group), I18n.T(p.Desc), DsgUi.Str(DsgCfg.Get(p.Key)), p.Unit);
        }
        gridB.Rows.Clear();
        foreach (var b in DsgCfg.Bars) gridB.Rows.Add(b.Name, DsgUi.Str(b.Db), DsgUi.Str(b.Area));
    }

    static bool Parse(object o, out double v)
    {
        string t = Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture) ?? "";
        return double.TryParse(t.Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v);
    }

    void OnOk(object sender, EventArgs e)
    {
        gridP.EndEdit(); gridB.EndEdit();
        var vals = new double[prm.Count];
        for (int i = 0; i < prm.Count; i++)
        {
            if (!Parse(gridP.Rows[i].Cells["val"].Value, out vals[i]) || vals[i] < 0)
            {
                MessageBox.Show(I18n.T("Invalid value: ") + I18n.T(prm[i].Desc));
                return;
            }
        }
        var bars = new List<DsgBar>();
        foreach (DataGridViewRow r in gridB.Rows)
        {
            if (r.IsNewRow) continue;
            double db, a;
            string name = Convert.ToString(r.Cells["name"].Value) ?? "";
            if (name.Trim().Length == 0 || !Parse(r.Cells["db"].Value, out db) || !Parse(r.Cells["area"].Value, out a) || db <= 0 || a <= 0)
            {
                MessageBox.Show(I18n.T("Invalid reinforcement bar: name, diameter and area are required."));
                return;
            }
            bars.Add(new DsgBar { Name = name.Trim(), Db = db, Area = a });
        }
        if (bars.Count < 2)
        {
            MessageBox.Show(I18n.T("The catalog needs at least two bars."));
            return;
        }
        for (int i = 1; i < bars.Count; i++)
            if (bars[i].Db < bars[i - 1].Db)
            {
                MessageBox.Show(I18n.T("Bars must be sorted by increasing diameter."));
                return;
            }
        designState.Changed();
        for (int i = 0; i < prm.Count; i++) DsgCfg.Set(prm[i].Key, vals[i]);
        DsgCfg.Bars = bars;
        DsgCfg.Save(Engine.getModel());
        Close();
    }
}
