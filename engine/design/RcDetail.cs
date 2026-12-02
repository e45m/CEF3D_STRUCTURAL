using System.Globalization;
using System.Text;
namespace CEF;

// Reinforcement detailing ("despiece"): bar marks with cutting lengths, elevation/section drawings and the bar schedule.
// All dimensions in mm; bar sizes as RcBars indices (0 = #3 ... 7 = #10).

public sealed class RcMark
{
    public int Mark;
    public string Desc = "";
    public int Qty;
    public double Db;
    public List<RcPt> Path = new List<RcPt>();
    public bool Stirrup;
    public double Cut;                                         // mm, developed length rounded up to 10 mm
    public double TotalM { get { return Qty * Cut / 1000.0; } }
    public double MassKg { get { return TotalM * RcBars.MassKgM(Db); } }
    public string Dims()
    {
        var l = new List<string>();
        for (int i = 0; i + 1 < Path.Count; i++)
        {
            double dx = Path[i + 1].X - Path[i].X, dy = Path[i + 1].Y - Path[i].Y;
            l.Add(RcDetail.Tn(Math.Sqrt(dx * dx + dy * dy) / 1000.0, 2));
        }
        return string.Join("+", l);
    }
}

public sealed class RcDetailResult
{
    public string Title = "";
    public List<RcMark> Marks = new List<RcMark>();
    public RcDrawing Dwg = new RcDrawing();
    public List<string> Warn = new List<string>();
    public double Th = 20;
    public double TotalLengthM { get { double s = 0; foreach (var m in Marks) s += m.TotalM; return s; } }
    public double TotalMassKg { get { double s = 0; foreach (var m in Marks) s += m.MassKg; return s; } }
}

public sealed class RcBeamDetailParams
{
    public double L = 4000, Ap = 400, Bw = 300, H = 500, Rec = 40;
    public int N1 = 3, I1 = 2, N2 = 2, I2 = 1, N3 = 2, I3 = 2;
    public double Lb = 1000;
    public int Is = 0;
    public double S1 = 100, S2 = 200, Zs = 1000;
}

public sealed class RcColumnDetailParams
{
    public double H = 3000, B = 400, Hh = 400, Rec = 40;
    public int Nb = 3, Nh = 3, Ib = 3;
    public double Lap = 600, Emb = 400;
    public int Is = 0;
    public double S1 = 100, S2 = 150, Lo = 600;
}

public sealed class RcFootingDetailParams
{
    public double B = 1100, L = 1100, H = 400, Rec = 75, Cx = 400, Cy = 400;
    public double Dbx = 15.9, Sbx = 150, Dby = 15.9, Sby = 150;
    public int Nd = 4;
    public double Dbd = 15.9, Lap = 600;
    public double DX = 300, DY = 320;
}

public static class RcDetail
{
    static RcPt P(double x, double y) { return new RcPt(x, y); }

    public static string Tn(double v, int dec)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return "-";
        string f = "0." + new string('#', Math.Max(dec, 0));
        string s = Math.Round(v, dec).ToString(dec > 0 ? f : "0", CultureInfo.InvariantCulture);
        return s == "-0" ? "0" : s;
    }

    // Bend radius to the bar axis [mm]: inner 2db (stirrups <= #5), 3db (#3-#8), 4db (#9-#10)
    public static double BendRadius(double db, bool stirrup)
    {
        double rin = stirrup && db <= 16 ? 2 * db : (db <= 25.5 ? 3 * db : 4 * db);
        return rin + db / 2;
    }

    public static double DevelopedLength(List<RcPt> v, double rc)
    {
        double len = 0;
        for (int i = 0; i + 1 < v.Count; i++) len += Dist(v[i], v[i + 1]);
        for (int i = 1; i + 1 < v.Count; i++)
        {
            RcPt a = v[i - 1], b = v[i], c = v[i + 1];
            double l1 = Dist(a, b), l2 = Dist(b, c);
            if (l1 < 1e-9 || l2 < 1e-9) continue;
            double dot = ((b.X - a.X) * (c.X - b.X) + (b.Y - a.Y) * (c.Y - b.Y)) / (l1 * l2);
            double th = Math.Acos(Math.Max(-1, Math.Min(1, dot)));
            len -= 2 * rc * Math.Tan(th / 2) - th * rc;
        }
        return len;
    }
    static double Dist(RcPt a, RcPt b) { double dx = b.X - a.X, dy = b.Y - a.Y; return Math.Sqrt(dx * dx + dy * dy); }

    public static RcMark MakeMark(int mk, string desc, int qty, double db, List<RcPt> path, bool stirrup)
    {
        var m = new RcMark { Mark = mk, Desc = desc, Qty = qty, Db = db, Path = path, Stirrup = stirrup };
        m.Cut = Math.Ceiling(DevelopedLength(path, BendRadius(db, stirrup)) / 10.0 - 1e-9) * 10.0;
        return m;
    }

    // Rounded corners (radius to the axis) with quadratic Bezier curves
    public static List<RcPt> RoundedPolyline(List<RcPt> v, double rc, int seg = 6)
    {
        var o = new List<RcPt>();
        if (v.Count < 3) { o.AddRange(v); return o; }
        o.Add(v[0]);
        for (int i = 1; i + 1 < v.Count; i++)
        {
            RcPt a = v[i - 1], b = v[i], c = v[i + 1];
            double l1 = Dist(a, b), l2 = Dist(b, c);
            if (l1 < 1e-9 || l2 < 1e-9) { o.Add(b); continue; }
            double d1x = (b.X - a.X) / l1, d1y = (b.Y - a.Y) / l1, d2x = (c.X - b.X) / l2, d2y = (c.Y - b.Y) / l2;
            double th = Math.Acos(Math.Max(-1, Math.Min(1, d1x * d2x + d1y * d2y)));
            double t = Math.Min(rc * Math.Tan(th / 2), Math.Min(l1, l2) * 0.999);
            RcPt p1 = P(b.X - d1x * t, b.Y - d1y * t), p2 = P(b.X + d2x * t, b.Y + d2y * t);
            for (int k = 0; k <= seg; k++)
            {
                double u = (double)k / seg, w = 1 - u;
                o.Add(P(w * w * p1.X + 2 * w * u * b.X + u * u * p2.X, w * w * p1.Y + 2 * w * u * b.Y + u * u * p2.Y));
            }
        }
        o.Add(v[v.Count - 1]);
        return o;
    }

    // Closed stirrup with 135-degree hooks (axis path) of bc x hc [mm], hook corner at the top left
    public static List<RcPt> StirrupPath(double bc, double hc, double db, double x0, double y0)
    {
        double rc = BendRadius(db, true), ext = Math.Max(6 * db, 75), t = rc * Math.Tan(67.5 * Math.PI / 180), k = 0.70710678;
        RcPt V = P(x0, y0 + hc), q = P(V.X + k * (t + ext), V.Y - k * (t + ext));
        return new List<RcPt> { q, V, P(x0 + bc, y0 + hc), P(x0 + bc, y0), P(x0, y0), V, q };
    }

    static List<double> ZonePositions(double len, double s1, double s2, double zone, double first)
    {
        var p = new List<double>();
        for (double x = first; x < len / 2 - 1e-6; x += x < zone ? s1 : s2) p.Add(x);
        return p;
    }

    // ---- cross sections
    static void ColSection(RcDrawing d, double b, double h, double rec, double ds, int nb, int nh, double db, RcPt o, double th, bool dims)
    {
        d.Rect(o, P(o.X + b, o.Y + h), RcLayer.Concrete, true);
        double s0 = rec + ds / 2;
        d.Polyline(new List<RcPt> { P(o.X + s0, o.Y + s0), P(o.X + b - s0, o.Y + s0), P(o.X + b - s0, o.Y + h - s0), P(o.X + s0, o.Y + h - s0) }, RcLayer.Stirrup, true);
        double h135 = Math.Max(6 * ds, 75) * 0.7;
        d.Line(P(o.X + s0, o.Y + h - s0), P(o.X + s0 + h135, o.Y + h - s0 - h135), RcLayer.Stirrup);
        double xa = o.X + rec + ds + db / 2, xb = o.X + b - rec - ds - db / 2;
        double ya = o.Y + rec + ds + db / 2, yb = o.Y + h - rec - ds - db / 2;
        nb = Math.Max(2, nb); nh = Math.Max(2, nh);
        for (int i = 0; i < nb; i++)
        {
            double x = xa + (xb - xa) * i / (nb - 1);
            d.Circle(P(x, ya), db / 2, RcLayer.Rebar, true); d.Circle(P(x, yb), db / 2, RcLayer.Rebar, true);
        }
        for (int j = 1; j < nh - 1; j++)
        {
            double y = ya + (yb - ya) * j / (nh - 1);
            d.Circle(P(xa, y), db / 2, RcLayer.Rebar, true); d.Circle(P(xb, y), db / 2, RcLayer.Rebar, true);
        }
        if (dims)
        {
            d.DimH(o.X, o.X + b, o.Y, -1.6 * th, "b = " + Tn(b / 1000, 3), th);
            d.DimV(o.Y, o.Y + h, o.X, -1.6 * th, "h = " + Tn(h / 1000, 3), th);
            int n = 2 * nb + 2 * nh - 4;
            d.Text(P(o.X + b / 2, o.Y - 4.2 * th), n + " " + RcBars.NameOfDb(db) + "  (" + nb + " en b, " + nh + " en h)", th, RcLayer.Rebar);
            d.Text(P(o.X + b / 2, o.Y - 5.6 * th), "Estribo " + RcBars.NameOfDb(ds) + ", recubrimiento libre " + Tn(rec, 1) + " mm", th, RcLayer.Stirrup);
        }
    }

    static void BeamRow(RcDrawing d, RcPt o, double bw, double h, double rec, double ds, int n, double db, bool bottom)
    {
        double xa = o.X + rec + ds + db / 2, xb = o.X + bw - rec - ds - db / 2, pitch = db + Math.Max(25, db);
        int perLayer = Math.Max(1, (int)Math.Floor((xb - xa) / pitch) + 1);
        int left = n, layer = 0;
        while (left > 0)
        {
            int m = Math.Min(left, perLayer);
            double y = bottom ? o.Y + rec + ds + db / 2 + layer * pitch : o.Y + h - rec - ds - db / 2 - layer * pitch;
            for (int i = 0; i < m; i++)
                d.Circle(P(m == 1 ? (xa + xb) / 2 : xa + (xb - xa) * i / (m - 1), y), db / 2, RcLayer.Rebar, true);
            left -= m; layer++;
        }
    }

    static void BeamSection(RcDrawing d, double bw, double h, double rec, double ds, int nBot, double dbBot, int nTop, double dbTop, RcPt o, double th, bool dims)
    {
        d.Rect(o, P(o.X + bw, o.Y + h), RcLayer.Concrete, true);
        double s0 = rec + ds / 2;
        d.Polyline(new List<RcPt> { P(o.X + s0, o.Y + s0), P(o.X + bw - s0, o.Y + s0), P(o.X + bw - s0, o.Y + h - s0), P(o.X + s0, o.Y + h - s0) }, RcLayer.Stirrup, true);
        double h135 = Math.Max(6 * ds, 75) * 0.7;
        d.Line(P(o.X + s0, o.Y + h - s0), P(o.X + s0 + h135, o.Y + h - s0 - h135), RcLayer.Stirrup);
        BeamRow(d, o, bw, h, rec, ds, nBot, dbBot, true);
        BeamRow(d, o, bw, h, rec, ds, nTop, dbTop, false);
        if (dims)
        {
            d.DimH(o.X, o.X + bw, o.Y, -1.6 * th, "bw = " + Tn(bw / 1000, 3), th);
            d.DimV(o.Y, o.Y + h, o.X, -1.6 * th, "h = " + Tn(h / 1000, 3), th);
            d.Text(P(o.X + bw / 2, o.Y - 4.2 * th), "Inf.: " + nBot + " " + RcBars.NameOfDb(dbBot) + "   Sup.: " + nTop + " " + RcBars.NameOfDb(dbTop), th, RcLayer.Rebar);
            d.Text(P(o.X + bw / 2, o.Y - 5.6 * th), "Estribo " + RcBars.NameOfDb(ds) + ", rec. libre " + Tn(rec, 1) + " mm", th, RcLayer.Stirrup);
        }
    }

    static RcDetailResult NewResult(string title) { return new RcDetailResult { Title = title }; }

    // ============================================================ Beam
    public static RcDetailResult Beam(RcBeamDetailParams a)
    {
        var r = NewResult("Viga");
        double Lt = a.L + 2 * a.Ap, h = a.H, th = Math.Max(14, Lt / 75);
        r.Th = th;
        double ds = RcBars.D(a.Is), d1 = RcBars.D(a.I1), d2 = RcBars.D(a.I2), d3 = RcBars.D(a.I3);
        double yb = a.Rec + ds + d1 / 2, yt = h - (a.Rec + ds + d2 / 2), yt3 = h - (a.Rec + ds + d3 / 2);
        double rc1 = BendRadius(d1, false), rc2 = BendRadius(d2, false), rc3 = BendRadius(d3, false);
        double e1 = 12 * d1, e2 = 12 * d2, e3 = 12 * d3;
        if (yb + rc1 + e1 > h - a.Rec - ds) r.Warn.Add("El gancho de las barras inferiores (12db) no cabe en la altura h.");
        if (h - yt + rc2 + e2 > h - a.Rec - ds) r.Warn.Add("El gancho de las barras superiores (12db) no cabe en la altura h.");
        if (a.N3 > 0 && h - yt3 + rc3 + e3 > h - a.Rec - ds) r.Warn.Add("El gancho de los bastones (12db) no cabe en la altura h.");
        double xe1 = a.Rec + d1 / 2, xe2 = a.Rec + d2 / 2, xe3 = a.Rec + d3 / 2;
        r.Marks.Add(MakeMark(1, "Inferior recta con ganchos 90° a ambos lados", a.N1, d1,
            new List<RcPt> { P(xe1, yb + rc1 + e1), P(xe1, yb), P(Lt - xe1, yb), P(Lt - xe1, yb + rc1 + e1) }, false));
        r.Marks.Add(MakeMark(2, "Superior corrida con ganchos 90° a ambos lados", a.N2, d2,
            new List<RcPt> { P(xe2, yt - rc2 - e2), P(xe2, yt), P(Lt - xe2, yt), P(Lt - xe2, yt - rc2 - e2) }, false));
        if (a.N3 > 0)
            r.Marks.Add(MakeMark(3, "Bastón en apoyo, gancho 90° y extremo recto", 2 * a.N3, d3,
                new List<RcPt> { P(xe3, yt3 - rc3 - e3), P(xe3, yt3), P(a.Ap + a.Lb, yt3) }, false));
        double bc = a.Bw - 2 * a.Rec - ds, hc = h - 2 * a.Rec - ds;
        List<double> pos = ZonePositions(a.L, a.S1, a.S2, a.Zs, 50);
        int mkS = a.N3 > 0 ? 4 : 3;
        r.Marks.Add(MakeMark(mkS, "Estribo cerrado con ganchos 135°", 2 * pos.Count, ds, StirrupPath(bc, hc, ds, 0, 0), true));
        if (a.Bw - 2 * a.Rec - 2 * ds - d1 < 0) r.Warn.Add("El ancho bw es insuficiente para el recubrimiento y el estribo.");
        {
            double xa = a.Rec + ds + d1 / 2, xb = a.Bw - a.Rec - ds - d1 / 2;
            double clear = a.N1 > 1 ? (xb - xa) / (a.N1 - 1) - d1 : 1e9;
            if (clear < Math.Max(25, d1)) r.Warn.Add("Separación libre entre barras inferiores menor que max(db, 25 mm): se requieren dos capas.");
            int topN = a.N2 + a.N3;
            double dm = Math.Max(d2, d3);
            double clearT = topN > 1 ? (xb - xa) / (topN - 1) - dm : 1e9;
            if (clearT < Math.Max(25, dm)) r.Warn.Add("Separación libre entre barras superiores en el apoyo menor que max(db, 25 mm): se requieren dos capas.");
        }
        RcDrawing d = r.Dwg;
        d.Rect(P(0, -0.7 * h), P(a.Ap, 1.7 * h), RcLayer.Concrete, true);
        d.Rect(P(Lt - a.Ap, -0.7 * h), P(Lt, 1.7 * h), RcLayer.Concrete, true);
        d.Rect(P(a.Ap, 0), P(Lt - a.Ap, h), RcLayer.Concrete, true);
        foreach (var m in r.Marks)
        {
            if (m.Stirrup) continue;
            d.Polyline(RoundedPolyline(m.Path, BendRadius(m.Db, false)), RcLayer.Rebar);
            if (m.Mark == 3)
            {
                var mir = new List<RcPt>();
                foreach (var p in m.Path) mir.Add(P(Lt - p.X, p.Y));
                d.Polyline(RoundedPolyline(mir, BendRadius(m.Db, false)), RcLayer.Rebar);
            }
        }
        foreach (double p in pos)
        {
            d.Line(P(a.Ap + p, a.Rec), P(a.Ap + p, h - a.Rec), RcLayer.Stirrup);
            d.Line(P(Lt - a.Ap - p, a.Rec), P(Lt - a.Ap - p, h - a.Rec), RcLayer.Stirrup);
        }
        d.Text(P(Lt / 2, yb - 2 * th), "Mk1: " + a.N1 + " " + RcBars.NameOfDb(d1), th, RcLayer.Rebar);
        d.Text(P(Lt / 2, yt + 2 * th), "Mk2: " + a.N2 + " " + RcBars.NameOfDb(d2), th, RcLayer.Rebar);
        if (a.N3 > 0) d.Text(P(a.Ap + a.Lb / 2, yt3 + 4 * th), "Mk3: " + a.N3 + " " + RcBars.NameOfDb(d3) + " por apoyo", th, RcLayer.Rebar);
        d.Text(P(Lt / 2, h / 2), "Mk" + mkS + ": " + RcBars.NameOfDb(ds) + " c/" + Tn(a.S1 / 1000, 2) + " (apoyos) · c/" + Tn(a.S2 / 1000, 2) + " (centro)", th, RcLayer.Stirrup);
        d.DimH(0, Lt, 1.7 * h, 2 * th, "Longitud total = " + Tn(Lt / 1000, 2) + " m", th);
        d.DimH(a.Ap, Lt - a.Ap, 0, -2.2 * th, "Luz libre = " + Tn(a.L / 1000, 2) + " m", th);
        d.DimH(a.Ap, a.Ap + Math.Min(a.Zs, a.L / 2), -0.7 * h - th, 0, "zona de apoyo " + Tn(a.Zs / 1000, 2) + " m", th * 0.9);
        d.DimV(0, h, 0, -2 * th, "h = " + Tn(h / 1000, 2), th);
        if (a.N3 > 0) d.DimH(a.Ap, a.Ap + a.Lb, h, 1.6 * th, "Lb = " + Tn(a.Lb / 1000, 2) + " m", th * 0.9);
        double secW = a.Bw, gapY = -0.7 * h - 6 * th, ks = Math.Max(1, 0.11 * Lt / a.Bw), secY = gapY - h * ks - 8 * th;
        double x1 = Lt * 0.5 - secW * ks - 6 * th, x2 = Lt * 0.5 + 6 * th;
        {
            var A = new RcDrawing(); var B = new RcDrawing();
            BeamSection(A, a.Bw, h, a.Rec, ds, a.N1, d1, a.N2 + a.N3, Math.Max(d2, d3), P(0, 0), th / ks, true);
            BeamSection(B, a.Bw, h, a.Rec, ds, a.N1, d1, a.N2, d2, P(0, 0), th / ks, true);
            d.Append(A, x1, secY, ks); d.Append(B, x2, secY, ks);
        }
        d.Text(P(x1 + secW * ks / 2, secY + h * ks + 2 * th), "SECCIÓN 1-1 (apoyo)", th, RcLayer.Text);
        d.Text(P(x2 + secW * ks / 2, secY + h * ks + 2 * th), "SECCIÓN 2-2 (centro)", th, RcLayer.Text);
        for (int k = 0; k < 2; k++)
        {
            double x = k == 0 ? a.Ap + 0.5 * a.Zs * 0.3 : Lt / 2;
            d.Line(P(x, -0.2 * h), P(x, 1.25 * h), RcLayer.Dim);
            d.Text(P(x, 1.25 * h + th), k == 0 ? "1" : "2", th, RcLayer.Dim);
        }
        d.Text(P(Lt / 2, 1.7 * h + 6 * th), "DESPIECE DE VIGA - ELEVACIÓN", th * 1.25, RcLayer.Text);
        return r;
    }

    // ============================================================ Column
    public static RcDetailResult Column(RcColumnDetailParams a)
    {
        var r = NewResult("Columna");
        double H = a.H, th = Math.Max(14, H / 55);
        r.Th = th;
        double ds = RcBars.D(a.Is), db = RcBars.D(a.Ib), rc = BendRadius(db, false);
        double xa = a.Rec + ds + db / 2, xb = a.B - xa, ext = 12 * db;
        int n = 2 * a.Nb + 2 * a.Nh - 4;
        double foot = rc + ext;
        r.Marks.Add(MakeMark(1, "Longitudinal con pie 90° en la cimentación y empalme", n, db,
            new List<RcPt> { P(xa + foot, -a.Emb), P(xa, -a.Emb), P(xa, H + a.Lap) }, false));
        double bc = a.B - 2 * a.Rec - ds, hc = a.Hh - 2 * a.Rec - ds;
        List<double> pos = ZonePositions(H, a.S1, a.S2, a.Lo, 50);
        r.Marks.Add(MakeMark(2, "Estribo cerrado con ganchos 135°", 2 * pos.Count, ds, StirrupPath(bc, hc, ds, 0, 0), true));
        if (foot - rc > a.B / 2 - xa) r.Warn.Add("El pie del gancho (12db) invade el eje de la columna; verifique la cimentación.");
        if (a.Nb < 2 || a.Nh < 2) r.Warn.Add("Se requieren al menos 2 barras por cara.");
        {
            double clear = a.Nb > 1 ? (xb - xa) / (a.Nb - 1) - db : 1e9;
            double clearH = a.Nh > 1 ? (a.Hh - 2 * xa) / (a.Nh - 1) - db : 1e9;
            if (Math.Min(clear, clearH) < Math.Max(40, 1.5 * db)) r.Warn.Add("Separación libre entre barras menor que max(40 mm, 1.5db).");
            if (Math.Max(clear, clearH) > 150) r.Warn.Add("Barras separadas más de 150 mm: se requieren ganchos suplementarios (no dibujados).");
        }
        RcDrawing d = r.Dwg;
        double fh = Math.Max(0.9 * a.B, a.Emb + 4 * th);
        d.Rect(P(-0.6 * a.B, -fh), P(1.6 * a.B, 0), RcLayer.Concrete, true);
        d.Rect(P(0, 0), P(a.B, H), RcLayer.Concrete, true);
        for (int s = 0; s < 2; s++)
        {
            double dir = s == 0 ? 1 : -1, x0 = s == 0 ? xa : a.B - xa;
            d.Polyline(RoundedPolyline(new List<RcPt> { P(x0 + dir * foot, -a.Emb), P(x0, -a.Emb), P(x0, H + a.Lap) }, rc), RcLayer.Rebar);
        }
        foreach (double p in pos)
        {
            d.Line(P(a.Rec, p), P(a.B - a.Rec, p), RcLayer.Stirrup);
            d.Line(P(a.Rec, H - p), P(a.B - a.Rec, H - p), RcLayer.Stirrup);
        }
        d.Text(P(a.B + 1.2 * th, H * 0.5), "Mk1: " + n + " " + RcBars.NameOfDb(db), th, RcLayer.Rebar, 'l');
        d.Text(P(a.B + 1.2 * th, H * 0.5 - 1.6 * th), "Mk2: " + RcBars.NameOfDb(ds) + " c/" + Tn(a.S1 / 1000, 2) + " (zonas)", th, RcLayer.Stirrup, 'l');
        d.Text(P(a.B + 1.2 * th, H * 0.5 - 3.2 * th), "c/" + Tn(a.S2 / 1000, 2) + " (centro)", th, RcLayer.Stirrup, 'l');
        d.DimV(0, H, 0, -3 * th, "H = " + Tn(H / 1000, 2) + " m", th);
        d.DimV(H, H + a.Lap, a.B, 3 * th, "empalme " + Tn(a.Lap / 1000, 2), th);
        d.DimV(-a.Emb, 0, a.B, 3 * th, "embebido " + Tn(a.Emb / 1000, 2), th);
        d.DimV(0, Math.Min(a.Lo, H / 2), 0, -9 * th, "zona confinada " + Tn(a.Lo / 1000, 2), th * 0.9);
        d.DimH(0, a.B, H + a.Lap, 2 * th, "b = " + Tn(a.B / 1000, 2), th);
        d.Text(P(a.B / 2, -fh + 1.5 * th), "cimentación", th, RcLayer.Text);
        double kc = Math.Max(1, 0.22 * H / a.B), sx = a.B + 26 * th;
        {
            var A = new RcDrawing();
            ColSection(A, a.B, a.Hh, a.Rec, ds, a.Nb, a.Nh, db, P(0, 0), th / kc, true);
            d.Append(A, sx, H * 0.4, kc);
        }
        d.Text(P(sx + a.B * kc / 2, H * 0.4 + a.Hh * kc + 2 * th), "SECCIÓN", th, RcLayer.Text);
        d.Text(P(a.B / 2, H + a.Lap + 6.5 * th), "DESPIECE DE COLUMNA - ELEVACIÓN", th * 1.25, RcLayer.Text);
        return r;
    }

    // ============================================================ Isolated footing
    static int FootBarCount(double len, double rec, double s) { return Math.Max(1, (int)Math.Floor((len - 2 * rec) / Math.Max(s, 1) + 1e-9) + 1); }

    static void FootingPlan(RcDrawing d, RcFootingDetailParams g, RcPt o, double th)
    {
        d.Rect(o, P(o.X + g.B, o.Y + g.L), RcLayer.Concrete);
        int nx = FootBarCount(g.L, g.Rec, g.Sbx), ny = FootBarCount(g.B, g.Rec, g.Sby);
        double offY = (g.L - 2 * g.Rec - (nx - 1) * g.Sbx) / 2, offX = (g.B - 2 * g.Rec - (ny - 1) * g.Sby) / 2;
        int stepX = Math.Max(1, nx / 40), stepY = Math.Max(1, ny / 40);
        for (int i = 0; i < nx; i += stepX) { double y = o.Y + g.Rec + Math.Max(0, offY) + i * g.Sbx; d.Line(P(o.X + g.Rec, y), P(o.X + g.B - g.Rec, y), RcLayer.Rebar); }
        for (int i = 0; i < ny; i += stepY) { double x = o.X + g.Rec + Math.Max(0, offX) + i * g.Sby; d.Line(P(x, o.Y + g.Rec), P(x, o.Y + g.L - g.Rec), RcLayer.Stirrup); }
        double cx0 = o.X + (g.B - g.Cx) / 2, cy0 = o.Y + (g.L - g.Cy) / 2;
        d.Rect(P(cx0, cy0), P(cx0 + g.Cx, cy0 + g.Cy), RcLayer.Concrete, true);
        d.Text(P(cx0 + g.Cx / 2, cy0 + g.Cy * 0.22), "col. " + Tn(g.Cx / 1000, 2) + "×" + Tn(g.Cy / 1000, 2), th * 0.8, RcLayer.Text);
        double dm = (g.DX + g.DY) / 2;
        d.Rect(P(cx0 - dm / 2, cy0 - dm / 2), P(cx0 + g.Cx + dm / 2, cy0 + g.Cy + dm / 2), RcLayer.Axis);
        double xs0 = cx0 - g.DX, xs1 = cx0 + g.Cx + g.DX, ys0 = cy0 - g.DY, ys1 = cy0 + g.Cy + g.DY;
        if (xs0 > o.X) d.Line(P(xs0, o.Y), P(xs0, o.Y + g.L), RcLayer.Axis);
        if (xs1 < o.X + g.B) d.Line(P(xs1, o.Y), P(xs1, o.Y + g.L), RcLayer.Axis);
        if (ys0 > o.Y) d.Line(P(o.X, ys0), P(o.X + g.B, ys0), RcLayer.Axis);
        if (ys1 < o.Y + g.L) d.Line(P(o.X, ys1), P(o.X + g.B, ys1), RcLayer.Axis);
        double my = o.Y + g.L / 2, mx = o.X + g.B / 2;
        d.Line(P(o.X - 1.2 * th, my), P(o.X + g.B + 1.2 * th, my), RcLayer.Dim);
        d.Line(P(mx, o.Y - 1.2 * th), P(mx, o.Y + g.L + 1.2 * th), RcLayer.Dim);
        d.Text(P(o.X - 2 * th, my), "X", th, RcLayer.Dim); d.Text(P(o.X + g.B + 2 * th, my), "X", th, RcLayer.Dim);
        d.Text(P(mx, o.Y - 2 * th), "Y", th, RcLayer.Dim); d.Text(P(mx, o.Y + g.L + 2 * th), "Y", th, RcLayer.Dim);
        d.DimH(o.X, o.X + g.B, o.Y, -4 * th, "B = " + Tn(g.B / 1000, 3) + " m", th);
        d.DimV(o.Y, o.Y + g.L, o.X, -4.2 * th, "L = " + Tn(g.L / 1000, 3) + " m", th);
        double tx = o.X + g.B + 3.4 * th, ty = o.Y + g.L * 0.72;
        d.Text(P(tx, ty), "Barras X:", th, RcLayer.Rebar, 'l');
        d.Text(P(tx, ty - 1.4 * th), nx + " " + RcBars.NameOfDb(g.Dbx) + " c/" + Tn(g.Sbx / 1000, 3) + " m", th, RcLayer.Rebar, 'l');
        d.Text(P(tx, ty - 3.2 * th), "Barras Y:", th, RcLayer.Stirrup, 'l');
        d.Text(P(tx, ty - 4.6 * th), ny + " " + RcBars.NameOfDb(g.Dby) + " c/" + Tn(g.Sby / 1000, 3) + " m", th, RcLayer.Stirrup, 'l');
        d.Text(P(tx, ty - 6.6 * th), "- - cortante (d de la cara)", th * 0.9, RcLayer.Axis, 'l');
        d.Text(P(tx, ty - 8 * th), "- - punzonamiento (d/2)", th * 0.9, RcLayer.Axis, 'l');
    }

    static void FootingSection(RcDrawing d, RcFootingDetailParams g, bool dirX, RcPt o, double th, double dd)
    {
        double len = dirX ? g.B : g.L, col = dirX ? g.Cx : g.Cy, c0 = (len - col) / 2;
        double lineDb = dirX ? g.Dbx : g.Dby, dotDb = dirX ? g.Dby : g.Dbx, dotS = dirX ? g.Sby : g.Sbx;
        double yLine = dirX ? g.Rec + g.Dby + g.Dbx / 2 : g.Rec + g.Dby / 2, yDot = dirX ? g.Rec + g.Dby / 2 : g.Rec + g.Dby + g.Dbx / 2;
        double stub = Math.Max(1 * g.H, 4 * th);
        d.Rect(o, P(o.X + len, o.Y + g.H), RcLayer.Concrete, true);
        d.Rect(P(o.X + c0, o.Y + g.H), P(o.X + c0 + col, o.Y + g.H + stub), RcLayer.Concrete, true);
        double leg = Math.Max(0, Math.Min(12 * lineDb, g.H - g.Rec - yLine - lineDb / 2)), xe = g.Rec + lineDb / 2;
        d.Polyline(new List<RcPt> { P(o.X + xe, o.Y + yLine + leg), P(o.X + xe, o.Y + yLine), P(o.X + len - xe, o.Y + yLine), P(o.X + len - xe, o.Y + yLine + leg) }, RcLayer.Rebar);
        int n = FootBarCount(len, g.Rec, dotS);
        double off = Math.Max(0, (len - 2 * g.Rec - (n - 1) * dotS) / 2);
        int step = Math.Max(1, n / 30);
        for (int i = 0; i < n; i += step) d.Circle(P(o.X + g.Rec + off + i * dotS, o.Y + yDot), dotDb / 2, RcLayer.Stirrup, true);
        if (g.Nd > 0)
        {
            double xi = 50 + g.Dbd / 2, top = g.H + g.Lap;
            double bas = Math.Max(g.Rec + g.Dbd / 2, Math.Max(yLine, yDot) + Math.Max(lineDb, dotDb) / 2 + g.Dbd / 2);
            double foot = Math.Max(0, Math.Min(12 * g.Dbd, col / 2 - xi));
            for (int s = 0; s < 2; s++)
            {
                double x = s == 0 ? c0 + xi : c0 + col - xi, dir = s == 0 ? 1 : -1;
                d.Polyline(new List<RcPt> { P(o.X + x + dir * foot, o.Y + bas), P(o.X + x, o.Y + bas), P(o.X + x, o.Y + Math.Min(top, g.H + stub * 0.95)) }, RcLayer.Rebar);
            }
            d.Text(P(o.X + c0 + col + 0.9 * th, o.Y + g.H + stub * 0.5), g.Nd + " " + RcBars.NameOfDb(g.Dbd) + " arranque", th * 0.85, RcLayer.Rebar, 'l');
        }
        d.Line(P(o.X + c0 - dd, o.Y - 0.5 * th), P(o.X + c0 - dd, o.Y + g.H + 0.5 * th), RcLayer.Axis);
        d.Line(P(o.X + c0 + col + dd, o.Y - 0.5 * th), P(o.X + c0 + col + dd, o.Y + g.H + 0.5 * th), RcLayer.Axis);
        d.Text(P(o.X + c0 - dd, o.Y + g.H + 1.5 * th), "Vu", th * 0.9, RcLayer.Axis);
        d.Text(P(o.X + c0 + col + dd, o.Y + g.H + 1.5 * th), "Vu", th * 0.9, RcLayer.Axis);
        d.Line(P(o.X + c0, o.Y - 0.5 * th), P(o.X + c0, o.Y + g.H), RcLayer.Axis);
        d.Line(P(o.X + c0 + col, o.Y - 0.5 * th), P(o.X + c0 + col, o.Y + g.H), RcLayer.Axis);
        d.Text(P(o.X + c0, o.Y - 1.5 * th), "Mu", th * 0.9, RcLayer.Axis);
        d.Text(P(o.X + c0 + col, o.Y - 1.5 * th), "Mu", th * 0.9, RcLayer.Axis);
        double topY = g.H + stub;
        d.DimH(o.X, o.X + len, o.Y + topY, 0, (dirX ? "B = " : "L = ") + Tn(len / 1000, 3) + " m", th);
        d.DimH(o.X + c0, o.X + c0 + col, o.Y + topY, 3.6 * th, (dirX ? "x = " : "y = ") + Tn(col / 1000, 2) + " m", th);
        d.DimV(o.Y, o.Y + g.H, o.X + len, 2 * th, "h = " + Tn(g.H / 1000, 2) + " m", th);
        d.DimV(o.Y + g.H - dd, o.Y + g.H, o.X, -2 * th, "d = " + Tn(dd / 1000, 3), th);
        d.Text(P(o.X + len / 2, o.Y + g.H + stub + 7.8 * th), dirX ? "CORTE X-X" : "CORTE Y-Y", th * 1.2, RcLayer.Text);
        d.Line(P(o.X - 2 * th, o.Y), P(o.X + len + 2 * th, o.Y), RcLayer.Soil);
    }

    public static RcDetailResult Footing(RcFootingDetailParams g)
    {
        var r = NewResult("Zapata");
        double th = Math.Max(14, Math.Sqrt(g.B * g.L) / 20);
        r.Th = th;
        double rcx = BendRadius(g.Dbx, false), rcy = BendRadius(g.Dby, false), rcd = BendRadius(g.Dbd, false);
        double yX = g.Rec + g.Dby + g.Dbx / 2, yY = g.Rec + g.Dby / 2;
        double availX = g.H - g.Rec - yX - rcx - g.Dbx / 2, availY = g.H - g.Rec - yY - rcy - g.Dby / 2;
        if (availX < 12 * g.Dbx) r.Warn.Add("El gancho de las barras X se recorta a " + Tn(Math.Max(availX, 0), 0) + " mm (12db no cabe en h).");
        if (availY < 12 * g.Dby) r.Warn.Add("El gancho de las barras Y se recorta a " + Tn(Math.Max(availY, 0), 0) + " mm (12db no cabe en h).");
        double lx = Math.Max(0, Math.Min(12 * g.Dbx, availX)), ly = Math.Max(0, Math.Min(12 * g.Dby, availY));
        double xeX = g.Rec + g.Dbx / 2, xeY = g.Rec + g.Dby / 2;
        int nx = FootBarCount(g.L, g.Rec, g.Sbx), ny = FootBarCount(g.B, g.Rec, g.Sby);
        r.Marks.Add(MakeMark(1, "Paralela a X, gancho 90° arriba en ambos extremos", nx, g.Dbx,
            new List<RcPt> { P(xeX, yX + rcx + lx), P(xeX, yX), P(g.B - xeX, yX), P(g.B - xeX, yX + rcx + lx) }, false));
        r.Marks.Add(MakeMark(2, "Paralela a Y, gancho 90° arriba en ambos extremos", ny, g.Dby,
            new List<RcPt> { P(xeY, yY + rcy + ly), P(xeY, yY), P(g.L - xeY, yY), P(g.L - xeY, yY + rcy + ly) }, false));
        if (g.Nd > 0)
        {
            double bas = g.Rec + g.Dbd / 2 + Math.Max(g.Dbx, g.Dby), foot = rcd + 12 * g.Dbd;
            r.Marks.Add(MakeMark(3, "Arranque de columna con pie 90°", g.Nd, g.Dbd,
                new List<RcPt> { P(foot, bas), P(0, bas), P(0, g.H + g.Lap) }, false));
        }
        if (g.Sbx > 300 || g.Sby > 300) r.Warn.Add("Separación de barras mayor que 300 mm.");
        if (g.Rec < 70) r.Warn.Add("Recubrimiento menor que 70 mm (concreto vaciado contra el suelo).");

        var plan = new RcDrawing(); var sx = new RcDrawing(); var sy = new RcDrawing(); var all = new RcDrawing();
        FootingPlan(plan, g, P(0, 0), th);
        FootingSection(sx, g, true, P(0, 0), th, g.DX);
        FootingSection(sy, g, false, P(0, 0), th, g.DY);
        plan.Text(P(g.B / 2, g.L + 6.5 * th), "PLANTA", th * 1.25, RcLayer.Text);
        all.Append(plan, 0, 0);
        double px0, py0, px1, py1; plan.Bounds(out px0, out py0, out px1, out py1);
        double sxx0, sxy0, sxx1, sxy1; sx.Bounds(out sxx0, out sxy0, out sxx1, out sxy1);
        double gap = 3 * th, dy1 = py0 - gap - sxy1;
        all.Append(sx, 0, dy1);
        double syx0, syy0, syx1, syy1; sy.Bounds(out syx0, out syy0, out syx1, out syy1);
        double xbY0 = sxy0 + dy1;
        if (g.B > 1.7 * g.L) all.Append(sy, 0, xbY0 - gap - syy1);
        else all.Append(sy, px1 + gap - syx0, py1 - syy1);
        r.Dwg = all;
        return r;
    }

    // ============================================================ Bar schedule
    public static RcDrawing ScheduleDrawing(RcDetailResult r, RcPt tl, double th)
    {
        var d = new RcDrawing();
        double[] colW = { 7, 7, 6, 46, 26, 11, 11, 11 };
        string[] hdr = { "Marca", "Cant.", "Barra", "Descripción", "Tramos (m)", "L corte", "L total", "Masa kg" };
        double rowH = 2 * th;
        double[] x = new double[9];
        x[0] = tl.X;
        for (int i = 0; i < 8; i++) x[i + 1] = x[i] + colW[i] * th;
        double y = tl.Y;
        d.Text(P(tl.X, y + 1.6 * th), "CUADRO DE DESPIECE", th * 1.2, RcLayer.Text, 'l');
        Action<string[], bool> row = (cells, bold) =>
        {
            for (int i = 0; i < 9; i++) d.Line(P(x[i], y), P(x[i], y - rowH), RcLayer.Concrete);
            d.Line(P(x[0], y), P(x[8], y), RcLayer.Concrete);
            d.Line(P(x[0], y - rowH), P(x[8], y - rowH), RcLayer.Concrete);
            for (int i = 0; i < 8; i++)
            {
                bool left = i == 3 || i == 4;
                d.Text(P(left ? x[i] + 0.4 * th : (x[i] + x[i + 1]) / 2, y - rowH / 2), cells[i], th * 0.9, bold ? RcLayer.Dim : RcLayer.Text, left ? 'l' : 'c');
            }
            y -= rowH;
        };
        row(hdr, true);
        foreach (var m in r.Marks)
            row(new[] { m.Mark.ToString(), m.Qty.ToString(), RcBars.NameOfDb(m.Db), m.Desc, m.Dims(), Tn(m.Cut / 1000, 2), Tn(m.TotalM, 1), Tn(m.MassKg, 1) }, false);
        row(new[] { "", "", "", "TOTAL", "", "", Tn(r.TotalLengthM, 1), Tn(r.TotalMassKg, 1) }, true);
        return d;
    }

    // Drawing + schedule + warnings in one sheet
    public static RcDrawing WithSchedule(RcDetailResult r)
    {
        var d = new RcDrawing();
        d.Append(r.Dwg, 0, 0);
        double x0, y0, x1, y1;
        if (!d.Bounds(out x0, out y0, out x1, out y1)) return d;
        d.Append(ScheduleDrawing(r, P(x0, y0 - 5 * r.Th), r.Th), 0, 0);
        foreach (string w in r.Warn)
        {
            double bx0, by0, bx1, by1;
            d.Bounds(out bx0, out by0, out bx1, out by1);
            d.Text(P(x0, by0 - 1.8 * r.Th), "AVISO: " + w, r.Th * 0.9, RcLayer.Rebar, 'l');
        }
        return d;
    }

    public static string ScheduleCsv(RcDetailResult r)
    {
        var o = new StringBuilder();
        o.Append('﻿');
        o.Append("Marca;Cantidad;Barra;Descripción;Tramos (m);L corte (m);L total (m);Masa (kg)\n");
        foreach (var m in r.Marks)
            o.Append(m.Mark + ";" + m.Qty + ";" + RcBars.NameOfDb(m.Db) + ";" + m.Desc + ";" + m.Dims() + ";" + Tn(m.Cut / 1000, 2) + ";" + Tn(m.TotalM, 2) + ";" + Tn(m.MassKg, 2) + "\n");
        o.Append(";;;TOTAL;;;" + Tn(r.TotalLengthM, 2) + ";" + Tn(r.TotalMassKg, 2) + "\n");
        return o.ToString();
    }
}
