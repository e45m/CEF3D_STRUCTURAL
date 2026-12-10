using System.Text;
namespace CEF;

// Options of the drawing export (drawing units: meters)
public sealed class DwgOptions
{
    public string CoordSystem = "";            // coordinate system name, "" none, DwgAxes.Auto grouping
    public List<double> Levels = null;         // null: all the levels
    public bool Axes = true, Plans = true;
    public bool Sections = true, Details = true;   // used by the section / detail drawings (H09)
    public double Scale = 0, TextMm = 0;       // 0: settings
    public int Labels = 2;                     // 0 none, 1 names and sections, 2 names, sections and reinforcement

    public double ScaleOrCfg { get { return Scale > 0 ? Scale : DsgCfg.Get("DwgScale"); } }
    public double TextMmOrCfg { get { return TextMm > 0 ? TextMm : DsgCfg.Get("DwgTextMm"); } }
}

public static class DwgExport
{
    public static string Safe(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in s) sb.Append(char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_' ? c : '_');
        return sb.ToString();
    }

    public static DwgDoc NewDoc(DwgOptions opt)
    {
        var d = new DwgDoc { Scale = opt.ScaleOrCfg };
        d.TextH = opt.TextMmOrCfg / 1000.0 * d.Scale;
        d.LabelTextH = Math.Min(d.TextH, DsgCfg.Get("DwgLabelMm") / 1000.0 * d.Scale);
        d.LabelWrap = Math.Max(8, DsgCfg.GetInt("DwgLabelWrap"));
        return d;
    }

    public static string LevelName(double z)
    {
        return (z >= 0 ? "+" : "-") + RcFmt.N(Math.Abs(z), 2);
    }

    // Writes the drawings in folder; msgs receives one line per file and the problems found
    public static void ExportAll(ModelDB m, List<RcElementResult> res, DwgOptions opt, string folder, List<string> msgs)
    {
        if (m == null || opt == null) return;
        if (msgs == null) msgs = new List<string>();
        if (res == null) res = new List<RcElementResult>();
        Directory.CreateDirectory(folder);
        double tol = DsgCfg.Get("DwgAxisTol");
        var axes = DwgAxes.Build(m, opt.CoordSystem, tol);
        msgs.Add(I18n.T("Axes") + ": " + axes.X.Count + " x " + axes.Y.Count + "  (" + axes.Source + ")");
        double ext = DsgCfg.Get("DwgAxisExtend");
        if (opt.Axes)
        {
            var d = NewDoc(opt);
            axes.Draw(d, ext);
            Save(d, Path.Combine(folder, I18n.T("Axes") + ".dxf"), msgs);
        }
        if (opt.Sections)
        {
            for (int i = 0; i < axes.X.Count; i++)
            {
                var d = NewDoc(opt);
                DwgSections.Elevation(d, m, res, axes, true, i, opt);
                Save(d, Path.Combine(folder, Safe(I18n.T("Elevation") + " " + I18n.T("axis") + " " + axes.LabX[i]) + ".dxf"), msgs);
            }
            for (int i = 0; i < axes.Y.Count; i++)
            {
                var d = NewDoc(opt);
                DwgSections.Elevation(d, m, res, axes, false, i, opt);
                Save(d, Path.Combine(folder, Safe(I18n.T("Elevation") + " " + I18n.T("axis") + " " + axes.LabY[i]) + ".dxf"), msgs);
            }
        }
        if (opt.Details) ExportDetails(res, folder, msgs);
        if (!opt.Plans) return;
        var levels = DwgPlans.Levels(m, res, DsgCfg.Get("AreaLevelTol"));
        foreach (double z in levels)
        {
            if (opt.Levels != null && !opt.Levels.Exists(v => Math.Abs(v - z) <= DsgCfg.Get("AreaLevelTol"))) continue;
            var d = NewDoc(opt);
            axes.Draw(d, ext);
            DwgPlans.Plan(d, m, res, z, axes, opt);
            Save(d, Path.Combine(folder, Safe(I18n.T("Plan") + " " + LevelName(z)) + ".dxf"), msgs);
        }
    }

    // One DXF with the drawing and the bar schedule (and a CSV) for each result that has a despiece
    public static void ExportDetails(List<RcElementResult> res, string folder, List<string> msgs)
    {
        string sub = Path.Combine(folder, I18n.T("Details"));
        Directory.CreateDirectory(sub);
        int n = 0;
        foreach (var r in res)
        {
            if (!r.Skipped && r.DetailTag == "baseplate")
            {
                try
                {
                    var k = r.Dkv;
                    var sk = ConnSketch.BasePlate(k.Num("N") * 1000, k.Num("B") * 1000, k.Num("tp") * 1000, k.Num("d") * 1000, k.Num("bf") * 1000, k.Num("tf") * 1000,
                        k.Int("na"), k.Num("da") * 1000, k.Num("hef") * 1000, k.Num("ae") * 1000,
                        r.Label + "\n" + I18n.T("Section") + " " + k.Str("sec") + "\n" + I18n.T("Node") + " " + k.Int("n0") + " (" + RcFmt.N(k.Num("x0"), 2) + ", " + RcFmt.N(k.Num("y0"), 2) + ", " + RcFmt.N(k.Num("z0"), 2) + ")",
                        Tx.F("Pu {0} kN, M {1} / {2} kN-m, Vu {3} kN [{4}]", RcFmt.N(k.Num("Pu"), 1), RcFmt.N(k.Num("M1"), 1), RcFmt.N(k.Num("M2"), 1), RcFmt.N(k.Num("Vu"), 1), k.Str("gc")));
                    File.WriteAllText(Path.Combine(sub, Safe(r.Kind + " " + r.Label + " " + r.Id) + ".dxf"), sk.ToDxf(), Encoding.ASCII);
                    n++;
                }
                catch (Exception ex) { msgs.Add(r.Label + ": " + ex.Message); }
                continue;
            }
            if (!RcDetail.CanBuild(r)) continue;
            try
            {
                var det = RcDetail.Build(r);
                if (det == null) continue;
                string name = Safe(r.Kind + " " + r.Label + " " + r.Id);
                File.WriteAllText(Path.Combine(sub, name + ".dxf"), RcDetail.WithSchedule(det).ToDxf(), Encoding.ASCII);
                File.WriteAllText(Path.Combine(sub, name + ".csv"), RcDetail.ScheduleCsv(det), new UTF8Encoding(true));
                n++;
            }
            catch (Exception ex) { msgs.Add(r.Label + ": " + ex.Message); }
        }
        msgs.Add(I18n.T("Details") + ": " + n);
    }

    static void Save(DwgDoc d, string path, List<string> msgs)
    {
        try
        {
            File.WriteAllText(path, d.ToDxf(), Encoding.ASCII);
            msgs.Add(Path.GetFileName(path));
        }
        catch (Exception ex) { msgs.Add(Path.GetFileName(path) + ": " + ex.Message); }
    }
}
