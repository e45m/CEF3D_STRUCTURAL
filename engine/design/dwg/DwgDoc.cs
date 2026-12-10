using System.Globalization;
using System.Text;
namespace CEF;

// Simple drawing in model units (meters, Y up) with named layers. Writes DXF R12 with plain editable entities.
public sealed class DwgDoc
{
    sealed class Ent
    {
        public char K; public string Layer = ""; public double X0, Y0, X1, Y1, R, Ang; public List<double> Pts; public bool Closed; public string S = ""; public char Ha = 'l';
    }
    readonly List<Ent> ents = new List<Ent>();
    public double Scale = 100.0;      // 1 to Scale
    public double TextH = 0.25;       // m

    public double LabelTextH = 0;     // m; 0: TextH
    public int LabelWrap = 22;        // characters per line
    readonly List<double[]> boxes = new List<double[]>();   // placed label boxes (minx, miny, maxx, maxy)

    static void Wrap(string s, int max, List<string> o)
    {
        s = (s ?? "").Trim();
        while (s.Length > max)
        {
            int k = -1;
            for (int i = Math.Min(max, s.Length - 1); i > max / 2; i--) if (s[i] == ' ' || s[i] == ',' || s[i] == 'x' && i + 1 < s.Length && s[i + 1] == ' ') { k = s[i] == ' ' ? i : i + 1; break; }
            if (k < 0) k = max;
            o.Add(s.Substring(0, k).TrimEnd()); s = s.Substring(k).TrimStart();
        }
        if (s.Length > 0) o.Add(s);
    }

    static bool Hit(double[] a, double[] b, double g)
    {
        return a[0] < b[2] + g && a[2] > b[0] - g && a[1] < b[3] + g && a[3] > b[1] - g;
    }

    // Label of several lines (the first one is the farthest along the text normal). Lines wrap at LabelWrap characters and the block
    // is shifted when it would cover another label placed before.
    public void Label(string layer, double x, double y, IList<string> src, double ang = 0, char ha = 'c')
    {
        double h = LabelTextH > 0 ? LabelTextH : TextH;
        var lines = new List<string>();
        foreach (var l in src) Wrap(l, LabelWrap, lines);
        if (lines.Count == 0) return;
        int n = lines.Count;
        double wd = 0; foreach (var l in lines) wd = Math.Max(wd, l.Length * h * 0.62);
        double ht = (n - 1) * h * 1.4 + h * 1.2;
        double ar = ang * Math.PI / 180.0, cu = Math.Cos(ar), su = Math.Sin(ar);
        double lx0 = ha == 'l' ? 0 : ha == 'r' ? -wd : -wd / 2;
        double sx = wd + h, sy = ht + h * 0.4;
        double[][] cand = { new[] { 0.0, 0 }, new[] { 0.0, sy }, new[] { 0.0, -sy }, new[] { sx, 0 }, new[] { -sx, 0 }, new[] { 0.0, 2 * sy }, new[] { 0.0, -2 * sy }, new[] { sx, sy }, new[] { -sx, sy }, new[] { sx, -sy }, new[] { -sx, -sy }, new[] { 0.0, 3 * sy }, new[] { 0.0, -3 * sy } };
        double[] best = null; double bu = 0, bv = 0; double bestHit = double.MaxValue;
        foreach (var c in cand)
        {
            var lc = new[] { lx0 + c[0], lx0 + c[0] + wd }; double ly0 = c[1] - h * 0.3, ly1 = c[1] + ht - h * 0.3;
            double minx = double.MaxValue, miny = double.MaxValue, maxx = double.MinValue, maxy = double.MinValue;
            foreach (double u in lc) foreach (double v in new[] { ly0, ly1 })
            {
                double px = x + u * cu - v * su, py = y + u * su + v * cu;
                minx = Math.Min(minx, px); maxx = Math.Max(maxx, px); miny = Math.Min(miny, py); maxy = Math.Max(maxy, py);
            }
            var bx = new[] { minx, miny, maxx, maxy };
            int hits = 0; foreach (var b in boxes) if (Hit(bx, b, h * 0.2)) hits++;
            if (hits < bestHit) { bestHit = hits; best = bx; bu = c[0]; bv = c[1]; }
            if (hits == 0) break;
        }
        boxes.Add(best);
        for (int i = 0; i < n; i++)
        {
            double v = bv + (n - 1 - i) * h * 1.4;
            Text(layer, x + bu * cu - v * su, y + bu * su + v * cu, lines[i], h, ang, ha);
        }
    }

    public int Count { get { return ents.Count; } }

    public void Line(string layer, double x0, double y0, double x1, double y1)
    {
        ents.Add(new Ent { K = 'l', Layer = layer, X0 = x0, Y0 = y0, X1 = x1, Y1 = y1 });
    }
    public void Poly(string layer, IList<double> xy, bool closed)
    {
        ents.Add(new Ent { K = 'p', Layer = layer, Pts = new List<double>(xy), Closed = closed });
    }
    public void Circle(string layer, double x, double y, double r)
    {
        ents.Add(new Ent { K = 'c', Layer = layer, X0 = x, Y0 = y, R = r });
    }
    // Text: ha l, c or r; ang in degrees
    public void Text(string layer, double x, double y, string s, double h, double ang = 0, char ha = 'l')
    {
        if (string.IsNullOrEmpty(s)) return;
        ents.Add(new Ent { K = 't', Layer = layer, X0 = x, Y0 = y, R = h, Ang = ang, S = s, Ha = ha });
    }
    // Rectangle of w x h centered at (cx, cy) rotated by ang degrees
    public void Rect(string layer, double cx, double cy, double w, double h, double ang = 0)
    {
        double c = Math.Cos(ang * Math.PI / 180.0), s = Math.Sin(ang * Math.PI / 180.0);
        double[] u = { -w / 2, w / 2, w / 2, -w / 2 }, v = { -h / 2, -h / 2, h / 2, h / 2 };
        var p = new List<double>();
        for (int i = 0; i < 4; i++) { p.Add(cx + u[i] * c - v[i] * s); p.Add(cy + u[i] * s + v[i] * c); }
        Poly(layer, p, true);
    }

    // Horizontal dimension from x0 to x1 with the dimension line at y
    public void DimH(double x0, double x1, double y, double yFrom, string label)
    {
        double t = TextH * 0.5, ext = TextH * 0.4, dir = y >= yFrom ? 1 : -1;
        Line("COTAS", x0, yFrom + dir * TextH * 0.3, x0, y + dir * ext);
        Line("COTAS", x1, yFrom + dir * TextH * 0.3, x1, y + dir * ext);
        Line("COTAS", x0, y, x1, y);
        Line("COTAS", x0 - t, y - t, x0 + t, y + t);
        Line("COTAS", x1 - t, y - t, x1 + t, y + t);
        Text("COTAS", (x0 + x1) / 2, y + TextH * 0.25, label, TextH, 0, 'c');
    }
    // Vertical dimension from y0 to y1 with the dimension line at x
    public void DimV(double y0, double y1, double x, double xFrom, string label)
    {
        double t = TextH * 0.5, ext = TextH * 0.4, dir = x >= xFrom ? 1 : -1;
        Line("COTAS", xFrom + dir * TextH * 0.3, y0, x + dir * ext, y0);
        Line("COTAS", xFrom + dir * TextH * 0.3, y1, x + dir * ext, y1);
        Line("COTAS", x, y0, x, y1);
        Line("COTAS", x - t, y0 - t, x + t, y0 + t);
        Line("COTAS", x - t, y1 - t, x + t, y1 + t);
        Text("COTAS", x - TextH * 0.25, (y0 + y1) / 2, label, TextH, 90, 'c');
    }

    public bool Bounds(out double x0, out double y0, out double x1, out double y1)
    {
        x0 = y0 = 1e300; x1 = y1 = -1e300;
        if (ents.Count == 0) { x0 = y0 = 0; x1 = y1 = 1; return false; }
        foreach (var e in ents)
        {
            if (e.K == 'l') { Ext(ref x0, ref y0, ref x1, ref y1, e.X0, e.Y0); Ext(ref x0, ref y0, ref x1, ref y1, e.X1, e.Y1); }
            else if (e.K == 'c') { Ext(ref x0, ref y0, ref x1, ref y1, e.X0 - e.R, e.Y0 - e.R); Ext(ref x0, ref y0, ref x1, ref y1, e.X0 + e.R, e.Y0 + e.R); }
            else if (e.K == 'p') { for (int i = 0; i + 1 < e.Pts.Count; i += 2) Ext(ref x0, ref y0, ref x1, ref y1, e.Pts[i], e.Pts[i + 1]); }
            else Ext(ref x0, ref y0, ref x1, ref y1, e.X0, e.Y0);
        }
        return true;
    }
    static void Ext(ref double x0, ref double y0, ref double x1, ref double y1, double x, double y)
    {
        if (x < x0) x0 = x; if (y < y0) y0 = y; if (x > x1) x1 = x; if (y > y1) y1 = y;
    }

    public string ToDxf()
    {
        var o = new StringBuilder();
        var inv = CultureInfo.InvariantCulture;
        Action<int, string> code = (c, v) => { o.Append(c.ToString(inv).PadLeft(3)).Append('\n').Append(v).Append('\n'); };
        Func<double, string> num = v => v.ToString("F4", inv);
        double x0, y0, x1, y1;
        Bounds(out x0, out y0, out x1, out y1);
        var used = new HashSet<string>();
        foreach (var e in ents) used.Add(e.Layer);
        double k = Scale / 100.0;
        code(0, "SECTION"); code(2, "HEADER"); code(9, "$ACADVER"); code(1, "AC1009"); code(9, "$LTSCALE"); code(40, num(k));
        code(9, "$EXTMIN"); code(10, num(x0)); code(20, num(y0)); code(30, "0.0");
        code(9, "$EXTMAX"); code(10, num(x1)); code(20, num(y1)); code(30, "0.0"); code(0, "ENDSEC");
        code(0, "SECTION"); code(2, "TABLES"); code(0, "TABLE"); code(2, "LTYPE"); code(70, "3");
        code(0, "LTYPE"); code(2, "CONTINUOUS"); code(70, "0"); code(3, "Solid line"); code(72, "65"); code(73, "0"); code(40, "0.0");
        code(0, "LTYPE"); code(2, "DASHED"); code(70, "0"); code(3, "Dashed"); code(72, "65"); code(73, "2"); code(40, "0.45"); code(49, "0.3"); code(49, "-0.15");
        code(0, "LTYPE"); code(2, "CENTER"); code(70, "0"); code(3, "Center"); code(72, "65"); code(73, "4"); code(40, "0.9"); code(49, "0.6"); code(49, "-0.1"); code(49, "0.1"); code(49, "-0.1");
        code(0, "ENDTAB");
        code(0, "TABLE"); code(2, "LAYER"); code(70, Math.Max(1, used.Count).ToString(inv));
        foreach (string ln in DwgCfg.Layers)
        {
            if (!used.Contains(ln)) continue;
            int lt = DwgCfg.LineOf(ln);
            code(0, "LAYER"); code(2, ln); code(70, "0"); code(62, DwgCfg.Color(ln).ToString(inv)); code(6, lt == 1 ? "DASHED" : (lt == 2 ? "CENTER" : "CONTINUOUS"));
        }
        code(0, "ENDTAB"); code(0, "ENDSEC");
        code(0, "SECTION"); code(2, "ENTITIES");
        foreach (var e in ents)
        {
            if (e.K == 'l')
            { code(0, "LINE"); code(8, e.Layer); code(10, num(e.X0)); code(20, num(e.Y0)); code(30, "0.0"); code(11, num(e.X1)); code(21, num(e.Y1)); code(31, "0.0"); }
            else if (e.K == 'c')
            { code(0, "CIRCLE"); code(8, e.Layer); code(10, num(e.X0)); code(20, num(e.Y0)); code(30, "0.0"); code(40, num(e.R)); }
            else if (e.K == 'p')
            {
                code(0, "POLYLINE"); code(8, e.Layer); code(66, "1"); code(10, "0.0"); code(20, "0.0"); code(30, "0.0"); code(70, e.Closed ? "1" : "0");
                for (int i = 0; i + 1 < e.Pts.Count; i += 2) { code(0, "VERTEX"); code(8, e.Layer); code(10, num(e.Pts[i])); code(20, num(e.Pts[i + 1])); code(30, "0.0"); }
                code(0, "SEQEND"); code(8, e.Layer);
            }
            else
            {
                code(0, "TEXT"); code(8, e.Layer); code(10, num(e.X0)); code(20, num(e.Y0)); code(30, "0.0"); code(40, num(e.R)); code(1, RcDrawing.DxfText(e.S));
                if (Math.Abs(e.Ang) > 1e-9) code(50, num(e.Ang));
                code(72, e.Ha == 'l' ? "0" : (e.Ha == 'c' ? "1" : "2")); code(11, num(e.X0)); code(21, num(e.Y0)); code(31, "0.0"); code(73, e.Ha == 'l' ? "0" : "2");
            }
        }
        code(0, "ENDSEC"); code(0, "EOF");
        return o.ToString();
    }
}
