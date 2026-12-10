namespace CEF;

// Elevations (cuts) along each axis: levels, columns, beams, walls, slabs and footings on the axis, with the reinforcement of the results
public static class DwgSections
{
    // along = true: the axis is the line x = c and the horizontal coordinate of the drawing is Y; false: axis y = c, horizontal coordinate X
    public static void Elevation(DwgDoc d, ModelDB m, List<RcElementResult> res, DwgAxes axes, bool alongX, int axisIndex, DwgOptions opt)
    {
        double tol = DsgCfg.Get("DwgAxisTol"), ltol = DsgCfg.Get("AreaLevelTol"), ext = DsgCfg.Get("DwgAxisExtend"), h = d.TextH;
        double c = alongX ? axes.X[axisIndex] : axes.Y[axisIndex];
        string axLabel = alongX ? axes.LabX[axisIndex] : axes.LabY[axisIndex];
        var cross = alongX ? axes.Y : axes.X;
        var crossLab = alongX ? axes.LabY : axes.LabX;
        double hmin = cross.Count > 0 ? cross[0] : 0, hmax = cross.Count > 0 ? cross[cross.Count - 1] : 1;
        var levels = DwgPlans.Levels(m, res, ltol);
        double zmin = levels.Count > 0 ? levels[0] : 0, zmax = levels.Count > 0 ? levels[levels.Count - 1] : 3;
        double phi = alongX ? Math.PI / 2 : 0;         // direction of the horizontal drawing axis in plan
        var summary = new List<string[]>();
        var done = new HashSet<RcElementResult>();

        Func<Node, double> Hc = n => alongX ? n.Y : n.X;
        Func<Node, double> Ac = n => alongX ? n.X : n.Y;

        // ---- bars
        foreach (var b in m.bars)
        {
            var n1 = m.nodes.FindByID(b.startNode); var n2 = m.nodes.FindByID(b.endNode);
            if (n1 == null || n2 == null) continue;
            var sec = m.sections.FindByID(b.SectionID);
            double bb = sec != null && sec.b > 0 ? sec.b : 0.3, hh = sec != null && sec.h > 0 ? sec.h : 0.3;
            double dx = n2.X - n1.X, dy = n2.Y - n1.Y, dz = n2.Z - n1.Z, len = Math.Sqrt(dx * dx + dy * dy);
            double a1 = Ac(n1), a2 = Ac(n2), h1 = Hc(n1), h2 = Hc(n2);
            if (Math.Abs(dz) > len)
            {
                // column on the axis
                if (Math.Abs(a1 - c) > tol) continue;
                double rot = 0; RcElementResult cr = FindCol(res, n1, n2, tol);
                if (cr != null) { rot = cr.Dkv.Num("rot") * Math.PI / 180.0; if (cr.Dkv.Num("cb") > 0) { bb = cr.Dkv.Num("cb"); hh = cr.Dkv.Num("ch"); } }
                double w = Math.Abs(bb * Math.Cos(rot - phi)) + Math.Abs(hh * Math.Sin(rot - phi));
                double za = Math.Min(n1.Z, n2.Z), zb = Math.Max(n1.Z, n2.Z);
                d.Rect("COLUMNAS", h1, (za + zb) / 2, w, zb - za);
                d.Line("COLUMNAS", h1 - w / 2, za, h1 + w / 2, zb); d.Line("COLUMNAS", h1 - w / 2, zb, h1 + w / 2, za);
                if (cr != null && done.Add(cr)) { LabelV(d, opt, cr, h1 + w / 2 + h * 0.4, (za + zb) / 2); summary.Add(new[] { cr.Label, cr.Section, cr.Summary }); }
            }
            else if (len > 1e-6)
            {
                bool onAxis = Math.Abs(a1 - c) <= tol && Math.Abs(a2 - c) <= tol;
                if (onAxis)
                {
                    double ha = Math.Min(h1, h2), hb = Math.Max(h1, h2), zt = (n1.Z + n2.Z) / 2;
                    d.Rect("VIGAS", (ha + hb) / 2, zt - hh / 2, hb - ha, hh);
                    var br = FindBeam(res, n1, n2, tol);
                    if (br != null && done.Add(br)) { LabelH(d, opt, br, (ha + hb) / 2, zt + h * 0.4); summary.Add(new[] { br.Label, br.Section, br.Summary }); }
                }
                else if ((a1 - c) * (a2 - c) < 0)
                {
                    double tt = (c - a1) / (a2 - a1), hc = h1 + tt * (h2 - h1), zt = n1.Z;
                    d.Rect("VIGAS", hc, zt - hh / 2, bb, hh);
                    d.Line("VIGAS", hc - bb / 2, zt - hh, hc + bb / 2, zt); d.Line("VIGAS", hc - bb / 2, zt, hc + bb / 2, zt - hh);
                }
            }
        }

        // ---- areas: walls and slabs
        foreach (var a in m.areas)
        {
            var n = new[] { m.nodes.FindByID(a.Node1), m.nodes.FindByID(a.Node2), m.nodes.FindByID(a.Node3), m.nodes.FindByID(a.Node4) };
            if (n[0] == null || n[1] == null || n[2] == null || n[3] == null) continue;
            var sec = m.areaSections.FindByID(a.SectionID);
            double t = sec != null && sec.Thickness > 0 ? sec.Thickness : 0.2;
            double za = Math.Min(Math.Min(n[0].Z, n[1].Z), Math.Min(n[2].Z, n[3].Z)), zb = Math.Max(Math.Max(n[0].Z, n[1].Z), Math.Max(n[2].Z, n[3].Z));
            double ha = 1e300, hb = -1e300, aa = 1e300, ab = -1e300;
            foreach (var nd in n) { ha = Math.Min(ha, Hc(nd)); hb = Math.Max(hb, Hc(nd)); aa = Math.Min(aa, Ac(nd)); ab = Math.Max(ab, Ac(nd)); }
            if (zb - za <= ltol)
            {
                if (c >= aa - tol && c <= ab + tol) d.Rect("LOSAS", (ha + hb) / 2, zb - t / 2, hb - ha, t);
            }
            else if (ab - aa <= tol * 2 && Math.Abs((aa + ab) / 2 - c) <= tol)
            {
                d.Rect("MUROS", (ha + hb) / 2, (za + zb) / 2, hb - ha, zb - za);
            }
            else if (hb - ha <= tol * 2 && c >= aa - t / 2 && c <= ab + t / 2)
            {
                double hc = (ha + hb) / 2;
                d.Rect("MUROS", hc, (za + zb) / 2, t, zb - za);
            }
        }

        // ---- results: walls, slabs, footings on the axis
        foreach (var r in res)
        {
            if (r.Skipped || r.Dkv == null) continue;
            var k = r.Dkv;
            if (r.DetailTag == "wall")
            {
                double xa = k.Num("x0"), ya = k.Num("y0"), xb = k.Num("x1"), yb = k.Num("y1");
                double aA = alongX ? xa : ya, aB = alongX ? xb : yb, hA = alongX ? ya : xa, hB = alongX ? yb : xb;
                if (Math.Abs(aA - c) <= tol && Math.Abs(aB - c) <= tol && done.Add(r))
                {
                    LabelH(d, opt, r, (hA + hB) / 2, (k.Num("z0") + k.Num("z1")) / 2); summary.Add(new[] { r.Label, r.Section, r.Summary });
                }
            }
            else if (r.DetailTag == "footing")
            {
                double px = k.Num("x0"), py = k.Num("y0"), fb = k.Num("B"), fl = k.Num("L"), fh = k.Num("H"), z0 = k.Num("z0");
                double aC = alongX ? px : py, hC = alongX ? py : px, half = (alongX ? fb : fl) / 2, along = (alongX ? fl : fb);
                if (Math.Abs(aC - c) <= half + 1e-6 && done.Add(r))
                {
                    d.Rect("ZAPATAS", hC, z0 - fh / 2, along, fh);
                    LabelH(d, opt, r, hC, z0 - fh - h * 2.6); summary.Add(new[] { r.Label, r.Section, r.Summary });
                }
            }
            else if (r.DetailTag == "slab")
            {
                double zz = k.Num("z", r.Z);
                var pts = k.NumList("pts");
                double a0 = 1e300, a1 = -1e300, hh0 = 1e300, hh1 = -1e300;
                for (int i = 0; i + 1 < pts.Count; i += 2)
                {
                    double av = alongX ? pts[i] : pts[i + 1], hv = alongX ? pts[i + 1] : pts[i];
                    a0 = Math.Min(a0, av); a1 = Math.Max(a1, av); hh0 = Math.Min(hh0, hv); hh1 = Math.Max(hh1, hv);
                }
                if (pts.Count >= 6 && c >= a0 - tol && c <= a1 + tol && done.Add(r))
                {
                    LabelH(d, opt, r, (hh0 + hh1) / 2, zz + h * 0.4); summary.Add(new[] { r.Label, r.Section, r.Summary });
                }
            }
        }

        // ---- supports
        double sz = DsgCfg.Get("DwgSupportMm") / 1000.0 * d.Scale;
        foreach (var rr in m.nodalRestraints)
        {
            if (rr.ux + rr.uy + rr.uz == 0) continue;
            var nd = m.nodes.FindByID(rr.ID);
            if (nd == null || Math.Abs(Ac(nd) - c) > tol) continue;
            d.Poly("APOYOS", new[] { Hc(nd), nd.Z, Hc(nd) - sz / 2, nd.Z - sz, Hc(nd) + sz / 2, nd.Z - sz }, true);
        }

        // ---- levels, crossing axes and story heights
        double xl = hmin - ext, xr = hmax + ext;
        double[] lv = levels.ToArray();
        foreach (double z in lv)
        {
            d.Line("NIVELES", xl, z, xr, z);
            d.Text("NIVELES", xl - h * 0.5, z + h * 0.3, DwgExport.LevelName(z), h, 0, 'r');
        }
        double bubble = DsgCfg.Get("DwgBubbleMm") / 1000.0 * d.Scale / 2.0;
        for (int i = 0; i < cross.Count; i++)
        {
            d.Line("EJES", cross[i], zmin - 1.0, cross[i], zmax + 1.0);
            d.Circle("EJES", cross[i], zmax + 1.0 + bubble, bubble);
            d.Text("EJES", cross[i], zmax + 1.0 + bubble - h * 0.35, crossLab[i], h, 0, 'c');
        }
        for (int i = 0; i + 1 < lv.Length; i++) d.DimV(lv[i], lv[i + 1], xr + h * 3, xr, RcFmt.N(lv[i + 1] - lv[i], 2));
        for (int i = 0; i + 1 < cross.Count; i++) d.DimH(cross[i], cross[i + 1], zmin - 1.0 - h * 4, zmin - 1.0, RcFmt.N(cross[i + 1] - cross[i], 2));

        // ---- title and reinforcement summary
        double bx0, by0, bx1, by1; d.Bounds(out bx0, out by0, out bx1, out by1);
        d.Text("NIVELES", bx0, by1 + h * 2.5, I18n.T("Elevation on axis") + " " + axLabel + "  (" + (alongX ? "X" : "Y") + " = " + RcFmt.N(c, 2) + " m)", h * 1.6);
        d.Text("NIVELES", bx0, by1 + h * 0.8, I18n.T("Scale") + " 1:" + RcFmt.N(d.Scale, 0), h);
        double ty = by0 - h * 3;
        if (summary.Count > 0 && opt.Labels > 0)
        {
            d.Text("TEXTO", bx0, ty, I18n.T("Reinforcement summary"), h * 1.2);
            ty -= h * 2;
            foreach (var s in summary)
            {
                d.Text("TEXTO", bx0, ty, s[0], h);
                d.Text("TEXTO", bx0 + h * 18, ty, s[1], h);
                if (opt.Labels >= 2) d.Text("TEXTO", bx0 + h * 34, ty, s[2], h);
                ty -= h * 1.6;
            }
        }
    }

    static RcElementResult FindCol(List<RcElementResult> res, Node n1, Node n2, double tol)
    {
        foreach (var r in res)
        {
            if (r.Skipped || r.DetailTag != "column") continue;
            var k = r.Dkv;
            bool a = (Math.Abs(k.Num("x0") - n1.X) <= tol && Math.Abs(k.Num("y0") - n1.Y) <= tol) || (Math.Abs(k.Num("x1") - n1.X) <= tol && Math.Abs(k.Num("y1") - n1.Y) <= tol);
            double rz0 = Math.Min(k.Num("z0"), k.Num("z1")), rz1 = Math.Max(k.Num("z0"), k.Num("z1")), bz0 = Math.Min(n1.Z, n2.Z), bz1 = Math.Max(n1.Z, n2.Z);
            if (a && bz0 >= rz0 - tol && bz1 <= rz1 + tol) return r;
        }
        return null;
    }

    static RcElementResult FindBeam(List<RcElementResult> res, Node n1, Node n2, double tol)
    {
        double mx = (n1.X + n2.X) / 2, my = (n1.Y + n2.Y) / 2, mz = (n1.Z + n2.Z) / 2;
        foreach (var r in res)
        {
            if (r.Skipped || r.DetailTag != "beam") continue;
            var k = r.Dkv;
            double x0 = k.Num("x0"), y0 = k.Num("y0"), x1 = k.Num("x1"), y1 = k.Num("y1");
            if (Math.Abs(k.Num("z0") - mz) > tol) continue;
            double l2 = (x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0);
            if (l2 < 1e-12) continue;
            double t = ((mx - x0) * (x1 - x0) + (my - y0) * (y1 - y0)) / l2;
            if (t < -0.001 || t > 1.001) continue;
            double px = x0 + t * (x1 - x0) - mx, py = y0 + t * (y1 - y0) - my;
            if (px * px + py * py <= (tol * 2) * (tol * 2)) return r;
        }
        return null;
    }

    static void LabelH(DwgDoc d, DwgOptions opt, RcElementResult r, double x, double y)
    {
        if (opt.Labels <= 0) return;
        var lines = new List<string> { r.Label };
        if (r.Section.Length > 0) lines.Add(r.Section);
        if (opt.Labels >= 2 && r.Summary.Length > 0) lines.Add(r.Summary);
        d.Label("TEXTO", x, y, lines, 0, 'c');
    }

    static void LabelV(DwgDoc d, DwgOptions opt, RcElementResult r, double x, double y)
    {
        if (opt.Labels <= 0) return;
        var lines = new List<string> { r.Label };
        if (r.Section.Length > 0) lines.Add(r.Section);
        if (opt.Labels >= 2 && r.Summary.Length > 0) lines.Add(r.Summary);
        d.Label("TEXTO", x, y, lines, 90, 'c');
    }
}
