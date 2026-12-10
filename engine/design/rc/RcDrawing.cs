using System.Globalization;
using System.Text;
namespace CEF;

// 2D vector drawing model (model units = mm, Y up) used by the reinforcement details. Exports DXF R12; the GDI+ viewer draws it on screen.
public enum RcLayer { Concrete = 0, Rebar = 1, Stirrup = 2, Dim = 3, Text = 4, Axis = 5, Soil = 6, Lap = 7 }

public struct RcPt
{
    public double X, Y;
    public RcPt(double x, double y) { X = x; Y = y; }
}

public sealed class RcEnt
{
    public char K;                 // 'l' line, 'p' polyline, 'c' circle, 't' text
    public RcLayer Layer;
    public RcPt A, B;              // line ends / circle centre / text anchor
    public double R;               // circle radius / text height
    public List<RcPt> Pts;         // polyline vertices
    public bool Closed, Fill;
    public string S = "";
    public char Ha = 'c';          // text alignment: l, c, r
}

public static class RcLayers
{
    public static readonly string[] Names = { "CONCRETO", "ACERO", "ESTRIBOS", "COTAS", "TEXTO", "EJES", "SUELO", "TRASLAPO" };
    public static readonly int[] Aci = { 7, 1, 3, 4, 2, 6, 8, 4 };
    public static readonly bool[] Dashed = { false, false, false, false, false, true, true, false };
    public static Color ColorOf(RcLayer l, bool dark)
    {
        switch (l)
        {
            case RcLayer.Concrete: return dark ? Color.FromArgb(160, 170, 185) : Color.FromArgb(110, 120, 135);
            case RcLayer.Rebar: return Color.FromArgb(229, 72, 77);
            case RcLayer.Stirrup: return Color.FromArgb(48, 164, 108);
            case RcLayer.Dim: return Color.FromArgb(59, 158, 222);
            case RcLayer.Text: return dark ? Color.FromArgb(230, 190, 90) : Color.FromArgb(160, 100, 20);
            case RcLayer.Axis: return Color.FromArgb(196, 113, 237);
            case RcLayer.Lap: return Color.FromArgb(240, 140, 30);
            default: return Color.FromArgb(139, 141, 152);
        }
    }
}

public sealed class RcDrawing
{
    public List<RcEnt> Ents = new List<RcEnt>();

    public static double TextWidth(string s, double h) { return 0.62 * h * s.Length; }
    static RcPt P(double x, double y) { return new RcPt(x, y); }

    public void Line(RcPt a, RcPt b, RcLayer layer)
    {
        Ents.Add(new RcEnt { K = 'l', Layer = layer, A = a, B = b });
    }
    public void Polyline(IList<RcPt> pts, RcLayer layer, bool closed = false)
    {
        Ents.Add(new RcEnt { K = 'p', Layer = layer, Pts = new List<RcPt>(pts), Closed = closed });
    }
    public void Rect(RcPt a, RcPt b, RcLayer layer, bool shade = false)
    {
        var pts = new List<RcPt> { P(a.X, a.Y), P(b.X, a.Y), P(b.X, b.Y), P(a.X, b.Y) };
        Ents.Add(new RcEnt { K = 'p', Layer = layer, Pts = pts, Closed = true, Fill = shade });
    }
    public void Circle(RcPt c, double r, RcLayer layer, bool fill = false)
    {
        Ents.Add(new RcEnt { K = 'c', Layer = layer, A = c, R = r, Fill = fill });
    }
    public void Text(RcPt at, string s, double h, RcLayer layer = RcLayer.Text, char ha = 'c')
    {
        Ents.Add(new RcEnt { K = 't', Layer = layer, A = at, R = h, S = s, Ha = ha });
    }
    public void DimH(double x0, double x1, double y, double off, string label, double h, RcLayer layer = RcLayer.Dim)
    {
        double yl = y + off, t = h * 0.45, ext = off >= 0 ? h * 0.4 : -h * 0.4, s = off >= 0 ? h * 0.25 : -h * 0.25;
        Line(P(x0, y + s), P(x0, yl + ext), layer);
        Line(P(x1, y + s), P(x1, yl + ext), layer);
        Line(P(x0, yl), P(x1, yl), layer);
        Line(P(x0 - t, yl - t), P(x0 + t, yl + t), layer);
        Line(P(x1 - t, yl - t), P(x1 + t, yl + t), layer);
        Text(P((x0 + x1) / 2, yl + (off >= 0 ? h * 0.9 : -h * 0.9)), label, h, layer, 'c');
    }
    public void DimV(double y0, double y1, double x, double off, string label, double h, RcLayer layer = RcLayer.Dim)
    {
        double xl = x + off, t = h * 0.45, ext = off >= 0 ? h * 0.4 : -h * 0.4, s = off >= 0 ? h * 0.25 : -h * 0.25;
        Line(P(x + s, y0), P(xl + ext, y0), layer);
        Line(P(x + s, y1), P(xl + ext, y1), layer);
        Line(P(xl, y0), P(xl, y1), layer);
        Line(P(xl - t, y0 - t), P(xl + t, y0 + t), layer);
        Line(P(xl - t, y1 - t), P(xl + t, y1 + t), layer);
        Text(P(xl + (off >= 0 ? h * 0.6 : -h * 0.6), (y0 + y1) / 2), label, h, layer, off >= 0 ? 'l' : 'r');
    }

    // Copies another drawing scaled by k and shifted by (dx, dy)
    public void Append(RcDrawing d, double dx, double dy, double k = 1.0)
    {
        foreach (var e in d.Ents)
        {
            var c = new RcEnt { K = e.K, Layer = e.Layer, R = e.R * (e.K == 'l' || e.K == 'p' ? 1.0 : k), Closed = e.Closed, Fill = e.Fill, S = e.S, Ha = e.Ha };
            c.A = P(e.A.X * k + dx, e.A.Y * k + dy);
            c.B = P(e.B.X * k + dx, e.B.Y * k + dy);
            if (e.Pts != null)
            {
                c.Pts = new List<RcPt>();
                foreach (var p in e.Pts) c.Pts.Add(P(p.X * k + dx, p.Y * k + dy));
            }
            Ents.Add(c);
        }
    }

    public bool Bounds(out double x0, out double y0, out double x1, out double y1)
    {
        x0 = 1e300; y0 = 1e300; x1 = -1e300; y1 = -1e300;
        if (Ents.Count == 0) { x0 = y0 = 0; x1 = y1 = 1; return false; }
        double ax0 = 1e300, ay0 = 1e300, ax1 = -1e300, ay1 = -1e300;
        Action<double, double> ext = (x, y) =>
        {
            if (x < ax0) ax0 = x; if (y < ay0) ay0 = y; if (x > ax1) ax1 = x; if (y > ay1) ay1 = y;
        };
        foreach (var e in Ents)
        {
            if (e.K == 'l') { ext(e.A.X, e.A.Y); ext(e.B.X, e.B.Y); }
            else if (e.K == 'c') { ext(e.A.X - e.R, e.A.Y - e.R); ext(e.A.X + e.R, e.A.Y + e.R); }
            else if (e.K == 'p') { foreach (var p in e.Pts) ext(p.X, p.Y); }
            else
            {
                double w = TextWidth(e.S, e.R);
                double xs = e.Ha == 'l' ? e.A.X : (e.Ha == 'c' ? e.A.X - w / 2 : e.A.X - w);
                ext(xs, e.A.Y - e.R * 0.6); ext(xs + w, e.A.Y + e.R * 0.6);
            }
        }
        x0 = ax0; y0 = ay0; x1 = ax1; y1 = ay1;
        return true;
    }

    // ------------------------------------------------------------------ DXF R12
    static readonly string[][] Map =
    {
        new[]{"ø","%%c"}, new[]{"Ø","%%c"}, new[]{"°","%%d"}, new[]{"±","%%p"}, new[]{"á","a"}, new[]{"é","e"}, new[]{"í","i"}, new[]{"ó","o"}, new[]{"ú","u"},
        new[]{"ü","u"}, new[]{"ñ","n"}, new[]{"Á","A"}, new[]{"É","E"}, new[]{"Í","I"}, new[]{"Ó","O"}, new[]{"Ú","U"}, new[]{"Ñ","N"}, new[]{"Ü","U"},
        new[]{"Φ","Phi"}, new[]{"φ","phi"}, new[]{"ρ","rho"}, new[]{"β","beta"}, new[]{"ε","eps"}, new[]{"Δ","Delta"}, new[]{"σ","sigma"}, new[]{"λ","lambda"},
        new[]{"·","."}, new[]{"×","x"}, new[]{"−","-"}, new[]{"–","-"}, new[]{"≤","<="}, new[]{"≥",">="}, new[]{"²","2"}, new[]{"³","3"}, new[]{"√","sqrt"},
        new[]{"’","'"}, new[]{"«","\""}, new[]{"»","\""}, new[]{"→","->"}
    };
    public static string DxfText(string s)
    {
        var sb = new StringBuilder();
        foreach (char ch in s)
        {
            int c = ch;
            if (c < 128)
            {
                if (ch == '%') sb.Append("%%%");
                else if (c >= 32) sb.Append(ch);
                continue;
            }
            string rep = "?";
            foreach (var m in Map) if (m[0][0] == ch) { rep = m[1]; break; }
            sb.Append(rep);
        }
        return sb.ToString();
    }

    public string ToDxf()
    {
        var o = new StringBuilder();
        var inv = CultureInfo.InvariantCulture;
        Action<int, string> code = (c, v) => { o.Append(c.ToString(inv).PadLeft(3)).Append('\n').Append(v).Append('\n'); };
        Func<double, string> num = v => v.ToString("F4", inv);
        double x0, y0, x1, y1;
        Bounds(out x0, out y0, out x1, out y1);
        double ext = Math.Max(x1 - x0, y1 - y0);
        bool[] used = new bool[RcLayers.Names.Length];
        foreach (var e in Ents) used[(int)e.Layer] = true;
        int nUsed = 0; foreach (bool u in used) if (u) nUsed++;
        code(0, "SECTION"); code(2, "HEADER"); code(9, "$ACADVER"); code(1, "AC1009"); code(9, "$LTSCALE"); code(40, num(Math.Max(1.0, ext / 250.0)));
        code(9, "$EXTMIN"); code(10, num(x0)); code(20, num(y0)); code(30, "0.0");
        code(9, "$EXTMAX"); code(10, num(x1)); code(20, num(y1)); code(30, "0.0"); code(0, "ENDSEC");
        code(0, "SECTION"); code(2, "TABLES"); code(0, "TABLE"); code(2, "LTYPE"); code(70, "2");
        code(0, "LTYPE"); code(2, "CONTINUOUS"); code(70, "0"); code(3, "Solid line"); code(72, "65"); code(73, "0"); code(40, "0.0");
        code(0, "LTYPE"); code(2, "DASHED"); code(70, "0"); code(3, "Dashed"); code(72, "65"); code(73, "2"); code(40, "15.0"); code(49, "10.0"); code(49, "-5.0"); code(0, "ENDTAB");
        code(0, "TABLE"); code(2, "LAYER"); code(70, Math.Max(1, nUsed).ToString(inv));
        for (int i = 0; i < used.Length; i++)
            if (used[i]) { code(0, "LAYER"); code(2, RcLayers.Names[i]); code(70, "0"); code(62, DwgCfg.Color(RcLayers.Names[i]).ToString(inv)); code(6, DwgCfg.LineOf(RcLayers.Names[i]) != 0 || RcLayers.Dashed[i] ? "DASHED" : "CONTINUOUS"); }
        code(0, "ENDTAB"); code(0, "ENDSEC");
        code(0, "SECTION"); code(2, "ENTITIES");
        foreach (var e in Ents)
        {
            string ln = RcLayers.Names[(int)e.Layer];
            if (e.K == 'l')
            {
                code(0, "LINE"); code(8, ln); code(10, num(e.A.X)); code(20, num(e.A.Y)); code(30, "0.0"); code(11, num(e.B.X)); code(21, num(e.B.Y)); code(31, "0.0");
            }
            else if (e.K == 'c')
            {
                if (e.Fill)
                {
                    var v = new RcPt[8];
                    for (int k = 0; k < 8; k++)
                    {
                        double a = Math.PI / 8 + k * Math.PI / 4;
                        v[k] = P(e.A.X + e.R * Math.Cos(a), e.A.Y + e.R * Math.Sin(a));
                    }
                    int[][] quads = { new[] { 0, 1, 2, 3 }, new[] { 0, 3, 4, 5 }, new[] { 0, 5, 6, 7 } };
                    foreach (var q in quads)
                    {
                        code(0, "SOLID"); code(8, ln);
                        int[] ord = { q[0], q[1], q[3], q[2] };
                        for (int j = 0; j < 4; j++) { code(10 + j, num(v[ord[j]].X)); code(20 + j, num(v[ord[j]].Y)); code(30 + j, "0.0"); }
                    }
                }
                else { code(0, "CIRCLE"); code(8, ln); code(10, num(e.A.X)); code(20, num(e.A.Y)); code(30, "0.0"); code(40, num(e.R)); }
            }
            else if (e.K == 'p')
            {
                code(0, "POLYLINE"); code(8, ln); code(66, "1"); code(10, "0.0"); code(20, "0.0"); code(30, "0.0"); code(70, e.Closed ? "1" : "0");
                foreach (var p in e.Pts) { code(0, "VERTEX"); code(8, ln); code(10, num(p.X)); code(20, num(p.Y)); code(30, "0.0"); }
                code(0, "SEQEND"); code(8, ln);
            }
            else
            {
                code(0, "TEXT"); code(8, ln); code(10, num(e.A.X)); code(20, num(e.A.Y)); code(30, "0.0"); code(40, num(e.R)); code(1, DxfText(e.S));
                code(72, e.Ha == 'l' ? "0" : (e.Ha == 'c' ? "1" : "2")); code(11, num(e.A.X)); code(21, num(e.A.Y)); code(31, "0.0"); code(73, "2");
            }
        }
        code(0, "ENDSEC"); code(0, "EOF");
        return o.ToString();
    }
}
