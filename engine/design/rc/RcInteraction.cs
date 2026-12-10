namespace CEF;

// One demand point of a column: P [kN] (compression +), moments about local y and z [kN-m]
public sealed class RcPmPoint
{
    public double P, My, Mz;
    public string Combo = "";
    public double Ratio;
}

// Interaction diagram data of a design column, rebuilt only from the persisted detail data (Dkv).
public sealed class RcInteractionData
{
    public RcPmCurve CY, CZ;                 // bending about local y (depth h) / about local z (depth b)
    public List<RcPmPoint> Points = new List<RcPmPoint>();
    public double B, H;                      // mm
    public string CodeName = "";
    public double Alpha = 1.0;               // load contour exponent
    public double Fc, Fy;                    // MPa
    public int Nb, Nh, Idx;
    public RcPmPoint Governing;              // largest ratio

    public static RcInteractionData Build(RcElementResult r)
    {
        if (r == null || r.Skipped || r.DetailTag != "column" || r.Dkv == null || !r.Dkv.Has("cb") || !r.Dkv.Has("cnb")) return null;
        var kv = r.Dkv;
        var d = new RcInteractionData();
        var code = new RcCode(kv.Int("ccode") == 1 ? RcCodeKind.ACI318 : RcCodeKind.NSR10);
        d.CodeName = code.Name;
        d.B = kv.Num("cb") * 1000.0; d.H = kv.Num("ch") * 1000.0;
        d.Nb = kv.Int("cnb"); d.Nh = kv.Int("cnh"); d.Idx = kv.Int("cidx");
        d.Fc = kv.Num("fc") / 1000.0; d.Fy = kv.Num("fy") / 1000.0;
        double db = kv.Has("cdb") ? kv.Num("cdb") * 1000.0 : RcBars.D(d.Idx);
        double dp = kv.Has("cdp") ? kv.Num("cdp") * 1000.0 : kv.Num("ccover") * 1000.0 + RcBars.D(kv.Int("cstir")) + db / 2.0;
        if (d.B <= 0 || d.H <= 0 || d.Nb < 2 || d.Nh < 2 || d.Fc <= 0 || d.Fy <= 0) return null;
        d.CY = RcColumnDesign.BuildCurve(code, d.B, d.H, d.Nb, d.Nh, db, dp, d.Fc, d.Fy);
        d.CZ = RcColumnDesign.BuildCurve(code, d.H, d.B, d.Nh, d.Nb, db, dp, d.Fc, d.Fy);
        d.Alpha = RcColumnDesign.ContourAlpha;
        foreach (var s in kv.StrList("dem"))
        {
            var p = s.Split('|');
            if (p.Length < 4) continue;
            double a, b, c;
            if (!double.TryParse(p[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out a)) continue;
            if (!double.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out b)) continue;
            if (!double.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out c)) continue;
            var pt = new RcPmPoint { P = a, My = b, Mz = c, Combo = p[3] };
            pt.Ratio = RcColumnDesign.Ratio(d.CY, d.CZ, pt.P, pt.My, pt.Mz);
            d.Points.Add(pt);
            if (d.Governing == null || pt.Ratio > d.Governing.Ratio) d.Governing = pt;
        }
        return d;
    }

    // Biaxial contour at axial load p: moment capacities about y and z and the (|My|, |Mz|) points of the contour. Empty if p is out of range.
    public List<double[]> Contour(double p, out double capY, out double capZ)
    {
        capY = CY.MomentAt(p); capZ = CZ.MomentAt(p);
        var l = new List<double[]>();
        if (capY < 0 || capZ < 0) return l;
        int n = 40;
        for (int i = 0; i <= n; i++)
        {
            double t = Math.PI / 2.0 * i / n;
            double c = Math.Cos(t), s = Math.Sin(t);
            double x = Math.Pow(c, 2.0 / Alpha), y = Math.Pow(s, 2.0 / Alpha);
            l.Add(new[] { capY * x, capZ * y });
        }
        return l;
    }
}
