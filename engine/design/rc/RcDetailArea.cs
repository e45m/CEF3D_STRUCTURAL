namespace CEF;

// Despiece of walls and slab panels from the stored Dkv (SI, meters) of the area designs.
public static partial class RcDetail
{
    // Splits a straight bar longer than the commercial length into equal pieces with splices; records the splices
    static void SplitStraight(RcDetailResult r, RcMark m, double lap, string kind, string where)
    {
        double lcom = DsgCfg.Get("DwgBarLength") * 1000.0, len = m.Cut;
        if (len <= lcom + 1e-6 || lcom <= lap + 1.0) return;
        int n = (int)Math.Ceiling((len - lap) / (lcom - lap));
        int q0 = m.Qty;
        m.Qty = q0 * n;
        m.Cut = Math.Ceiling((len + (n - 1) * lap) / n / 10.0) * 10.0;
        m.DimsText = Tn(m.Cut / 1000, 2);
        m.Desc += " (" + n + I18n.T(" pieces, splice ") + Tn(lap / 1000, 2) + " m)";
        r.Laps.Add(new RcLapInfo { Mark = m.Mark, Db = m.Db, Lap = lap, Count = (n - 1) * q0, Kind = kind, Where = where });
    }

    static List<RcPt> Closed(params RcPt[] p) { var l = new List<RcPt>(p); l.Add(p[0]); return l; }

    // ============================================================ Wall
    public static RcDetailResult Wall(Kv k)
    {
        var r = NewResult(I18n.T("Wall"));
        double lw = k.Num("lw") * 1000, hw = k.Num("hw") * 1000, t = k.Num("t") * 1000, cov = k.Num("cover") * 1000;
        double fc = k.Num("fc", 25000) / 1000.0, fy = k.Num("fy", 420000) / 1000.0;
        int vIdx = k.Int("vIdx"), hIdx = k.Int("hIdx"), cur = Math.Max(1, k.Int("vLay")), bN = k.Int("bN"), bIdx = k.Int("bIdx"), sIdx = k.Int("bStirIdx");
        double vS = k.Num("vS") * 1000, hS = k.Num("hS") * 1000, bLen = k.Num("bLen") * 1000, bS = k.Num("bStirS") * 1000;
        double dv = RcBars.D(vIdx), dh = RcBars.D(hIdx), db = RcBars.D(bIdx), ds = RcBars.D(sIdx);
        double th = Math.Max(14, Math.Max(lw, hw) / 60);
        r.Th = th;
        double lapV = RcLap.Compression(dv, fc, fy), lapB = bN > 0 ? RcLap.Compression(db, fc, fy) : 0;
        double eV = cov + dh + dv / 2;
        int nV = Math.Max(2, (int)Math.Floor((lw - 2 * eV) / Math.Max(vS, 1) + 1e-9) + 1);
        int nH = Math.Max(1, (int)Math.Floor((hw - 2 * cov) / Math.Max(hS, 1) + 1e-9) + 1);
        double rcH = BendRadius(dh, false), leg = 12 * dh;
        var m1 = MakeMark(1, "Vertical mesh bar, straight with splice at the top", nV * cur, dv, new List<RcPt> { P(eV, 0), P(eV, hw + lapV) }, false);
        r.Marks.Add(m1);
        var m2 = MakeMark(2, "Horizontal mesh bar with 90° hooks", nH * cur, dh,
            new List<RcPt> { P(cov + dh / 2, leg + rcH), P(cov + dh / 2, 0), P(lw - cov - dh / 2, 0), P(lw - cov - dh / 2, leg + rcH) }, false);
        r.Marks.Add(m2);
        if (bN > 0)
        {
            var m3 = MakeMark(3, "Boundary element bar, straight with splice at the top", 2 * bN, db, new List<RcPt> { P(cov + ds + db / 2, 0), P(cov + ds + db / 2, hw + lapB) }, false);
            r.Marks.Add(m3);
            int nT = Math.Max(1, (int)Math.Floor(hw / Math.Max(bS, 1)) + 1);
            double bc = Math.Max(bLen - 2 * cov - ds, 1), hc = Math.Max(t - 2 * cov - ds, 1);
            r.Marks.Add(MakeMark(4, "Closed tie with 135° hooks", 2 * nT, ds, StirrupPath(bc, hc, ds, 0, 0), true));
            SplitStraight(r, m3, lapB, I18n.T("Compression"), I18n.T("at the top of the wall"));
            r.Laps.Add(new RcLapInfo { Mark = 3, Db = db, Lap = lapB, Count = 2 * bN, Kind = I18n.T("Compression"), Where = I18n.T("at the top of the wall") });
        }
        SplitStraight(r, m1, lapV, I18n.T("Compression"), I18n.T("along the height"));
        r.Laps.Add(new RcLapInfo { Mark = 1, Db = dv, Lap = lapV, Count = nV * cur, Kind = I18n.T("Compression"), Where = I18n.T("at the top of the wall") });
        if (k.Int("duct") == 2) r.Warn.Add(I18n.T("DES: the splices of the vertical bars must be staggered; verify them in the construction drawings."));
        if (lw < 2 * t) r.Warn.Add(I18n.T("The pier is short: it behaves as a column."));

        RcDrawing d = r.Dwg;
        d.Rect(P(0, 0), P(lw, hw), RcLayer.Concrete, false);
        int stepV = Math.Max(1, nV / 40), stepH = Math.Max(1, nH / 40);
        double offV = Math.Max(0, (lw - 2 * eV - (nV - 1) * vS) / 2);
        for (int i = 0; i < nV; i += stepV) { double x = eV + offV + i * vS; if (x > lw - eV + 1) x = lw - eV; d.Line(P(x, 0), P(x, hw + lapV * 0.0), RcLayer.Rebar); }
        for (int i = 0; i < nH; i += stepH) { double y = cov + i * hS; d.Line(P(cov, y), P(lw - cov, y), RcLayer.Stirrup); }
        d.Line(P(lw / 2 + 1.6 * dv, hw), P(lw / 2 + 1.6 * dv, hw + lapV), RcLayer.Lap);
        d.DimV(hw, hw + lapV, lw, 3 * th, I18n.T("lap") + " " + Tn(lapV / 1000, 2), th, RcLayer.Lap);
        if (bN > 0)
        {
            d.Rect(P(0, 0), P(bLen, hw), RcLayer.Axis, false);
            d.Rect(P(lw - bLen, 0), P(lw, hw), RcLayer.Axis, false);
            int nT = Math.Max(1, (int)Math.Floor(hw / Math.Max(bS, 1)) + 1), stT = Math.Max(1, nT / 40);
            for (int i = 0; i < nT; i += stT)
            {
                double y = i * bS;
                d.Line(P(cov, y), P(bLen - cov, y), RcLayer.Stirrup); d.Line(P(lw - bLen + cov, y), P(lw - cov, y), RcLayer.Stirrup);
            }
            d.DimH(0, bLen, 0, -3.5 * th, I18n.T("boundary") + " " + Tn(bLen / 1000, 2), th * 0.9);
            d.DimH(lw - bLen, lw, 0, -3.5 * th, I18n.T("boundary") + " " + Tn(bLen / 1000, 2), th * 0.9);
        }
        d.DimH(0, lw, hw, 2 * th + lapV * 0 , "lw = " + Tn(lw / 1000, 2) + " m", th);
        d.DimV(0, hw, 0, -3 * th, "hw = " + Tn(hw / 1000, 2) + " m", th);
        d.Text(P(lw + 1.2 * th, hw * 0.6), "Mk1: " + nV * cur + " " + RcBars.NameOfDb(dv) + " c/" + Tn(vS / 1000, 2), th, RcLayer.Rebar, 'l');
        d.Text(P(lw + 1.2 * th, hw * 0.6 - 1.6 * th), "Mk2: " + RcBars.NameOfDb(dh) + " c/" + Tn(hS / 1000, 2) + " x" + cur, th, RcLayer.Stirrup, 'l');
        if (bN > 0)
        {
            d.Text(P(lw + 1.2 * th, hw * 0.6 - 3.2 * th), "Mk3: " + 2 * bN + " " + RcBars.NameOfDb(db), th, RcLayer.Rebar, 'l');
            d.Text(P(lw + 1.2 * th, hw * 0.6 - 4.8 * th), "Mk4: " + RcBars.NameOfDb(ds) + " c/" + Tn(bS / 1000, 2), th, RcLayer.Stirrup, 'l');
        }
        // section A-A (plan of the wall), scaled up
        double ks = Math.Max(1, Math.Min(3.0, 0.25 * hw / Math.Max(t, 1)));
        var A = new RcDrawing();
        A.Rect(P(0, 0), P(lw, t), RcLayer.Concrete, false);
        double yf1 = cov + dh + dv / 2, yf2 = t - yf1;
        for (int i = 0; i < nV; i += stepV)
        {
            double x = eV + offV + i * vS;
            A.Circle(P(x, yf1), dv / 2, RcLayer.Rebar, true);
            if (cur == 2) A.Circle(P(x, yf2), dv / 2, RcLayer.Rebar, true);
        }
        A.Line(P(cov + dh / 2, cov + dh / 2), P(lw - cov - dh / 2, cov + dh / 2), RcLayer.Stirrup);
        if (cur == 2) A.Line(P(cov + dh / 2, t - cov - dh / 2), P(lw - cov - dh / 2, t - cov - dh / 2), RcLayer.Stirrup);
        if (bN > 0)
        {
            int cols = (bN + 1) / 2, rem = bN;
            for (int e = 0; e < 2; e++)
                for (int c = 0; c < cols; c++)
                {
                    double xc = cols > 1 ? cov + ds + db / 2 + (bLen - 2 * (cov + ds + db / 2)) * c / (cols - 1) : cov + ds + db / 2;
                    double x = e == 0 ? xc : lw - xc;
                    int cnt = c == cols - 1 && bN % 2 == 1 ? 1 : 2;
                    A.Circle(P(x, yf1 + dv), db / 2, RcLayer.Rebar, true);
                    if (cnt == 2) A.Circle(P(x, t - yf1 - dv), db / 2, RcLayer.Rebar, true);
                }
            A.Rect(P(cov, cov), P(bLen - cov, t - cov), RcLayer.Stirrup, false);
            A.Rect(P(lw - bLen + cov, cov), P(lw - cov, t - cov), RcLayer.Stirrup, false);
        }
        A.DimH(0, lw, 0, -2 * th / ks, "lw = " + Tn(lw / 1000, 2), th / ks);
        A.DimV(0, t, lw, 2 * th / ks, "t = " + Tn(t / 1000, 2), th / ks);
        double sx = lw + 30 * th;
        d.Append(A, sx, hw * 0.1, ks);
        d.Text(P(sx + lw * ks / 2, hw * 0.1 + t * ks + 2 * th), I18n.T("SECTION A-A"), th, RcLayer.Text);
        d.Text(P(lw / 2, hw + lapV + 6.5 * th), I18n.T("WALL DETAIL - ELEVATION"), th * 1.25, RcLayer.Text);
        return r;
    }

    // ============================================================ Slab panel
    public static RcDetailResult Slab(Kv k)
    {
        var r = NewResult(I18n.T("Slab"));
        var pts = k.NumList("pts");
        double t = k.Num("t") * 1000, cov = k.Num("cover") * 1000, ang = k.Num("ang") * Math.PI / 180.0;
        double fc = k.Num("fc", 25000) / 1000.0, fy = k.Num("fy", 420000) / 1000.0;
        int bx = k.Int("bxIdx"), by = k.Int("byIdx"), tx = k.Int("txIdx"), ty = k.Int("tyIdx");
        double sbx = k.Num("bxS") * 1000, sby = k.Num("byS") * 1000, stx = k.Num("txS") * 1000, sty = k.Num("tyS") * 1000;
        double ca = Math.Cos(ang), sa = Math.Sin(ang);
        double u0 = 1e300, u1 = -1e300, v0 = 1e300, v1 = -1e300, x0 = 1e300, y0 = 1e300, x1 = -1e300, y1 = -1e300;
        for (int i = 0; i + 1 < pts.Count; i += 2)
        {
            double x = pts[i] * 1000, y = pts[i + 1] * 1000, u = x * ca + y * sa, v = -x * sa + y * ca;
            u0 = Math.Min(u0, u); u1 = Math.Max(u1, u); v0 = Math.Min(v0, v); v1 = Math.Max(v1, v);
            x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
        }
        if (pts.Count < 6) { u0 = 0; u1 = 1000; v0 = 0; v1 = 1000; x0 = 0; x1 = 1000; y0 = 0; y1 = 1000; }
        double e1 = u1 - u0, e2 = v1 - v0, th = Math.Max(14, Math.Max(e1, e2) / 70);
        r.Th = th;
        double d1 = RcBars.D(bx), d2 = RcBars.D(by), td1 = RcBars.D(tx), td2 = RcBars.D(ty);
        int n1 = Math.Max(1, (int)Math.Floor((e2 - 2 * cov) / Math.Max(sbx, 1) + 1e-9) + 1);       // bars along direction 1 (distributed across direction 2)
        int n2 = Math.Max(1, (int)Math.Floor((e1 - 2 * cov) / Math.Max(sby, 1) + 1e-9) + 1);
        int n3 = Math.Max(1, (int)Math.Floor((e2 - 2 * cov) / Math.Max(stx, 1) + 1e-9) + 1);
        int n4 = Math.Max(1, (int)Math.Floor((e1 - 2 * cov) / Math.Max(sty, 1) + 1e-9) + 1);
        double lapT = RcLap.Tension(d1, fc, fy, false, (int)DsgCfg.Get("DwgLapClass"));
        var m1 = MakeMark(1, "Bottom bars, direction 1", n1, d1, new List<RcPt> { P(cov, 0), P(e1 - cov, 0) }, false);
        var m2 = MakeMark(2, "Bottom bars, direction 2", n2, d2, new List<RcPt> { P(cov, 0), P(e2 - cov, 0) }, false);
        var m3 = MakeMark(3, "Top bars, direction 1 (mesh)", n3, td1, new List<RcPt> { P(cov, 0), P(e1 - cov, 0) }, false);
        var m4 = MakeMark(4, "Top bars, direction 2 (mesh)", n4, td2, new List<RcPt> { P(cov, 0), P(e2 - cov, 0) }, false);
        r.Marks.Add(m1); r.Marks.Add(m2); r.Marks.Add(m3); r.Marks.Add(m4);
        SplitStraight(r, m1, RcLap.Tension(d1, fc, fy, false, (int)DsgCfg.Get("DwgLapClass")), I18n.T("Tension"), I18n.T("in the span"));
        SplitStraight(r, m2, RcLap.Tension(d2, fc, fy, false, (int)DsgCfg.Get("DwgLapClass")), I18n.T("Tension"), I18n.T("in the span"));
        SplitStraight(r, m3, RcLap.Tension(td1, fc, fy, true, (int)DsgCfg.Get("DwgLapClass")), I18n.T("Tension"), I18n.T("at midspan"));
        SplitStraight(r, m4, RcLap.Tension(td2, fc, fy, true, (int)DsgCfg.Get("DwgLapClass")), I18n.T("Tension"), I18n.T("at midspan"));
        // additional top bars of the zones, grouped by bar, spacing, direction and length
        var z = k.NumList("tsup");
        var groups = new List<double[]>();      // dir, idx, s, length, qty
        for (int i = 0; i + 6 < z.Count; i += 7)
        {
            int dir = (int)z[i + 6], idx = (int)z[i + 4];
            double s = z[i + 5] * 1000, w = z[i + 2] * 1000, h = z[i + 3] * 1000;
            double ld = RcLap.Development(RcBars.D(idx), fc, fy, true);
            double len = (dir == 0 ? w : h) + 2 * ld, across = dir == 0 ? h : w;
            int q = Math.Max(1, (int)Math.Floor(across / Math.Max(s, 1) + 1e-9) + 1);
            double[] g = groups.Find(a => (int)a[0] == dir && (int)a[1] == idx && Math.Abs(a[2] - s) < 1 && Math.Abs(a[3] - len) < 50);
            if (g != null) g[4] += q; else groups.Add(new[] { dir, idx, s, len, q });
        }
        if (groups.Count > 12)
        {
            r.Warn.Add(I18n.T("The additional top bars have many groups; the schedule lists the first 12."));
            groups = groups.GetRange(0, 12);
        }
        int mk = 5;
        foreach (var g in groups)
            r.Marks.Add(MakeMark(mk++, "Additional top bar over supports, direction " + ((int)g[0] + 1), (int)g[4], RcBars.D((int)g[1]), new List<RcPt> { P(0, 0), P(g[3], 0) }, false));
        r.Warn.Add(I18n.T("Bar quantities are for the panel bounding box; adjust them at the openings and the edges."));

        RcDrawing d = r.Dwg;
        // plan of the panel (global axes)
        var plan = new RcDrawing();
        if (pts.Count >= 6)
        {
            var o = new List<RcPt>();
            for (int i = 0; i + 1 < pts.Count; i += 2) o.Add(P(pts[i] * 1000 - x0, pts[i + 1] * 1000 - y0));
            o.Add(o[0]);
            plan.Polyline(o, RcLayer.Concrete);
        }
        else plan.Rect(P(0, 0), P(x1 - x0, y1 - y0), RcLayer.Concrete, false);
        for (int i = 0; i + 6 < z.Count; i += 7)
        {
            plan.Rect(P(z[i] * 1000 - x0, z[i + 1] * 1000 - y0), P((z[i] + z[i + 2]) * 1000 - x0, (z[i + 1] + z[i + 3]) * 1000 - y0), RcLayer.Rebar, false);
            plan.Text(P((z[i] + z[i + 2] / 2) * 1000 - x0, (z[i + 1] + z[i + 3] / 2) * 1000 - y0), RcBars.Name((int)z[i + 4]) + " c/" + Tn(z[i + 5], 2) + ((int)z[i + 6] == 0 ? " 1" : " 2"), th * 0.8, RcLayer.Rebar);
        }
        double cx = (x1 - x0) / 2, cy = (y1 - y0) / 2, ln = Math.Min(e1, e2) * 0.3;
        plan.Line(P(cx - ca * ln, cy - sa * ln), P(cx + ca * ln, cy + sa * ln), RcLayer.Stirrup);
        plan.Line(P(cx + sa * ln, cy - ca * ln), P(cx - sa * ln, cy + ca * ln), RcLayer.Stirrup);
        plan.Text(P(cx + ca * (ln + th), cy + sa * (ln + th)), "1", th, RcLayer.Stirrup);
        plan.Text(P(cx - sa * (ln + th), cy + ca * (ln + th)), "2", th, RcLayer.Stirrup);
        plan.DimH(0, x1 - x0, 0, -3 * th, Tn((x1 - x0) / 1000, 2) + " m", th);
        plan.DimV(0, y1 - y0, 0, -3 * th, Tn((y1 - y0) / 1000, 2) + " m", th);
        d.Append(plan, 0, 0);
        double bx0, by0, bx1, by1; d.Bounds(out bx0, out by0, out bx1, out by1);
        d.Text(P((x1 - x0) / 2, by1 + 3 * th), I18n.T("SLAB PANEL - PLAN"), th * 1.25, RcLayer.Text);
        d.Text(P(0, by0 - 3 * th), I18n.T("Direction 1 at ") + Tn(k.Num("ang"), 0) + I18n.T(" deg from the global X axis"), th, RcLayer.Text, 'l');
        // typical section along direction 1, vertical scale exaggerated
        double kv = Math.Max(1, Math.Min(8.0, 0.08 * e1 / Math.Max(t, 1)));
        var S = new RcDrawing();
        S.Rect(P(0, 0), P(e1, t), RcLayer.Concrete, false);
        double yb1 = cov + d2 / 2 + d1 / 2 * 0, yBot1 = cov + d1 / 2, yBot2 = cov + d1 + d2 / 2, yTop1 = t - cov - td1 / 2, yTop2 = t - cov - td1 - td2 / 2;
        S.Line(P(cov, yBot1), P(e1 - cov, yBot1), RcLayer.Rebar);
        S.Line(P(cov, yTop1), P(e1 - cov, yTop1), RcLayer.Rebar);
        int step2 = Math.Max(1, n2 / 40);
        for (int i = 0; i < n2; i += step2) S.Circle(P(cov + i * sby, yBot2), d2 / 2, RcLayer.Stirrup, true);
        for (int i = 0; i < n4; i += Math.Max(1, n4 / 40)) S.Circle(P(cov + i * sty, yTop2), td2 / 2, RcLayer.Stirrup, true);
        foreach (var g in groups)
            if ((int)g[0] == 0) { double yy = yTop1 - RcBars.D((int)g[1]) * 1.2; S.Line(P(e1 * 0.05, yy), P(e1 * 0.05 + g[3], yy), RcLayer.Lap); }
        S.DimH(0, e1, 0, -2 * th / kv, "L1 = " + Tn(e1 / 1000, 2) + " m", th / kv);
        S.DimV(0, t, e1, 2 * th / kv, "h = " + Tn(t / 1000, 2) + " m", th / kv);
        double sy0 = by0 - 14 * th;
        d.Append(S, 0, sy0, 1);
        d.Text(P(e1 / 2, sy0 + t + 6 * th), I18n.T("TYPICAL SECTION (vertical scale exaggerated)"), th, RcLayer.Text);
        d.Text(P(0, sy0 - 6 * th), "Mk1: " + RcBars.NameOfDb(d1) + " c/" + Tn(sbx / 1000, 2) + "   Mk2: " + RcBars.NameOfDb(d2) + " c/" + Tn(sby / 1000, 2), th, RcLayer.Rebar, 'l');
        d.Text(P(0, sy0 - 8 * th), "Mk3: " + RcBars.NameOfDb(td1) + " c/" + Tn(stx / 1000, 2) + "   Mk4: " + RcBars.NameOfDb(td2) + " c/" + Tn(sty / 1000, 2), th, RcLayer.Rebar, 'l');
        return r;
    }
}
