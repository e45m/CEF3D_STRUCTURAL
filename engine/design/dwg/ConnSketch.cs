namespace CEF;

// Sketches (croquis) of the connections: bolted plate, weld group and base plate. Drawn in meters at 1:5 on layers ACERO, APOYOS, COTAS and TEXTO.
public static class ConnSketch
{
    const double S = 0.001;                       // mm to m

    static DwgDoc NewDoc()
    {
        var d = new DwgDoc { Scale = 5.0 };
        d.TextH = 2.5 * 5.0 / 1000.0; d.LabelTextH = d.TextH; d.LabelWrap = 60;
        return d;
    }

    static void Head(DwgDoc d, double x, double y, string id, params string[] more)
    {
        double h = d.TextH;
        var l = new List<string>();
        foreach (var s in (id ?? "").Replace("\r", "").Split('\n')) if (s.Trim().Length > 0) l.Add(s.Trim());
        foreach (var s in more) if (!string.IsNullOrEmpty(s)) l.Add(s);
        for (int i = 0; i < l.Count; i++) d.Text("TEXTO", x, y - i * h * 1.5, l[i], i == 0 ? h * 1.4 : h, 0, 'l');
    }

    public static DwgDoc Bolted(BoltInput b, string id)
    {
        var d = NewDoc();
        double w = 2 * b.Leh + (b.Nc - 1) * b.Sx, h = 2 * b.Lev + (b.Nr - 1) * b.Sy;
        double bd = SteelCfg.BoltD(b.DiaIdx), hole = bd + 2;
        d.Poly("ACERO", new[] { 0, 0, w * S, 0, w * S, h * S, 0, h * S }, true);
        for (int i = 0; i < b.Nc; i++)
            for (int j = 0; j < b.Nr; j++)
            {
                double x = (b.Leh + i * b.Sx) * S, y = (b.Lev + j * b.Sy) * S;
                d.Circle("ACERO", x, y, hole / 2 * S);
                d.Line("APOYOS", x - bd * S, y, x + bd * S, y); d.Line("APOYOS", x, y - bd * S, x, y + bd * S);
            }
        double o = d.TextH * 3;
        d.DimH(0, b.Leh * S, -o, 0, RcFmt.N(b.Leh, 0));
        for (int i = 1; i < b.Nc; i++) d.DimH((b.Leh + (i - 1) * b.Sx) * S, (b.Leh + i * b.Sx) * S, -o, 0, RcFmt.N(b.Sx, 0));
        d.DimH((b.Leh + (b.Nc - 1) * b.Sx) * S, w * S, -o, 0, RcFmt.N(b.Leh, 0));
        d.DimV(0, b.Lev * S, w * S + o, w * S, RcFmt.N(b.Lev, 0));
        for (int j = 1; j < b.Nr; j++) d.DimV((b.Lev + (j - 1) * b.Sy) * S, (b.Lev + j * b.Sy) * S, w * S + o, w * S, RcFmt.N(b.Sy, 0));
        d.DimV((b.Lev + (b.Nr - 1) * b.Sy) * S, h * S, w * S + o, w * S, RcFmt.N(b.Lev, 0));
        Head(d, 0, h * S + d.TextH * 7, id, Tx.F("{0} bolts d{1} mm ({2}), plate t={3} mm", b.Nc * b.Nr, RcFmt.N(bd, 0), SteelCfg.BoltGrades[Math.Max(0, Math.Min(SteelCfg.BoltGrades.Length - 1, b.Grade))], RcFmt.N(b.Tp, 0)),
            Tx.F("Forces: Vx {0}, Vy {1}, N {2} kN, M {3} kN-m", RcFmt.N(b.V1, 1), RcFmt.N(b.V2, 1), RcFmt.N(b.Nt, 1), RcFmt.N(b.M, 1)));
        return d;
    }

    public static DwgDoc Welded(WeldInput w, string id)
    {
        var d = NewDoc();
        double L = w.L * S, B = (w.Shape == 0 ? 0 : w.B) * S;
        void Weld(double x0, double y0, double x1, double y1)
        {
            double dx = x1 - x0, dy = y1 - y0, len = Math.Sqrt(dx * dx + dy * dy); if (len < 1e-9) return;
            double nx = -dy / len, ny = dx / len, t = Math.Max(w.W * S, 0.003);
            d.Line("ACERO", x0, y0, x1, y1);
            d.Line("ACERO", x0 + nx * t, y0 + ny * t, x1 + nx * t, y1 + ny * t);
        }
        Weld(0, 0, 0, L);
        if (w.Shape >= 1) Weld(B, 0, B, L);
        if (w.Shape == 2) { Weld(0, L, B, L); Weld(0, 0, B, 0); }
        if (w.Shape == 3) { Weld(0, L, B, L); Weld(0, 0, B, 0); }
        double o = d.TextH * 3;
        d.DimV(0, L, -o, 0, RcFmt.N(w.L, 0));
        if (w.Shape > 0) d.DimH(0, B, -o, 0, RcFmt.N(w.B, 0));
        Head(d, 0, L + d.TextH * 7, id, Tx.F("Weld: {0}, fillet w={1} mm, thinner part t={2} mm", SteelConn.ShapeNames[Math.Max(0, Math.Min(3, w.Shape))], RcFmt.N(w.W, 0), RcFmt.N(w.Tp, 0)),
            Tx.F("Forces: Vx {0}, Vy {1}, N {2} kN, M {3} kN-m", RcFmt.N(w.V1, 1), RcFmt.N(w.V2, 1), RcFmt.N(w.Nt, 1), RcFmt.N(w.M, 1)));
        return d;
    }

    // Base plate in plan and in elevation. All dimensions in mm.
    public static DwgDoc BasePlate(double N, double B, double Tp, double D, double Bf, double Tf, int Na, double Da, double Hef, double Edge, string id, string note)
    {
        var d = NewDoc();
        double cx = N * S / 2, cy = B * S / 2;
        d.Poly("ACERO", new[] { 0, 0, N * S, 0, N * S, B * S, 0, B * S }, true);
        // I profile: flanges parallel to the B direction at both ends of D, web along N
        double x0 = cx - D * S / 2, x1 = cx + D * S / 2, tw = Math.Max(Tf * 0.6, 4) * S;
        d.Poly("COLUMNAS", new[] { x0, cy - Bf * S / 2, x0 + Tf * S, cy - Bf * S / 2, x0 + Tf * S, cy + Bf * S / 2, x0, cy + Bf * S / 2 }, true);
        d.Poly("COLUMNAS", new[] { x1 - Tf * S, cy - Bf * S / 2, x1, cy - Bf * S / 2, x1, cy + Bf * S / 2, x1 - Tf * S, cy + Bf * S / 2 }, true);
        d.Poly("COLUMNAS", new[] { x0 + Tf * S, cy - tw / 2, x1 - Tf * S, cy - tw / 2, x1 - Tf * S, cy + tw / 2, x0 + Tf * S, cy + tw / 2 }, true);
        int per = Math.Max(1, Na / 2);
        double ax0 = Edge * S, ax1 = (N - Edge) * S, ay0 = Edge * S, ay1 = (B - Edge) * S;
        for (int k = 0; k < per; k++)
        {
            double y = per == 1 ? cy : ay0 + (ay1 - ay0) * k / (per - 1);
            foreach (double x in new[] { ax0, ax1 })
            {
                d.Circle("ACERO", x, y, (Da + 3) / 2 * S);
                d.Line("APOYOS", x - Da * S, y, x + Da * S, y); d.Line("APOYOS", x, y - Da * S, x, y + Da * S);
            }
        }
        double o = d.TextH * 3;
        d.DimH(0, N * S, -o, 0, RcFmt.N(N, 0));
        d.DimV(0, B * S, N * S + o, N * S, RcFmt.N(B, 0));
        d.DimH(0, Edge * S, -o * 2, 0, RcFmt.N(Edge, 0));
        // Elevation (to the right): plate, column stub, rods embedded Hef
        double ex = N * S + o * 5, hc = Math.Max(D, 150) * S * 1.2, pedW = (N + 2 * Edge) * S;
        d.Poly("ACERO", new[] { ex, 0, ex + N * S, 0, ex + N * S, Tp * S, ex, Tp * S }, true);
        d.Poly("COLUMNAS", new[] { ex + (N - D) * S / 2, Tp * S, ex + (N + D) * S / 2, Tp * S, ex + (N + D) * S / 2, Tp * S + hc, ex + (N - D) * S / 2, Tp * S + hc }, true);
        d.Poly("CONCRETO", new[] { ex - Edge * S, -Hef * S, ex + N * S + Edge * S, -Hef * S, ex + N * S + Edge * S, 0, ex - Edge * S, 0 }, true);
        foreach (double x in new[] { ex + Edge * S, ex + (N - Edge) * S })
        {
            d.Line("APOYOS", x - Da * S / 2, -Hef * S, x - Da * S / 2, Tp * S + Da * S);
            d.Line("APOYOS", x + Da * S / 2, -Hef * S, x + Da * S / 2, Tp * S + Da * S);
        }
        d.DimV(0, Tp * S, ex + N * S + Edge * S + o, ex + N * S, RcFmt.N(Tp, 0));
        d.DimV(-Hef * S, 0, ex + N * S + Edge * S + o, ex + N * S, RcFmt.N(Hef, 0));
        Head(d, 0, B * S + d.TextH * 7, id, Tx.F("Plate {0} x {1} x {2} mm, {3} anchor rods d{4} mm, hef {5} mm", RcFmt.N(N, 0), RcFmt.N(B, 0), RcFmt.N(Tp, 0), Na, RcFmt.N(Da, 0), RcFmt.N(Hef, 0)), note);
        return d;
    }
}
