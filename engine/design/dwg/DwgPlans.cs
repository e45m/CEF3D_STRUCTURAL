namespace CEF;

// Plan drawings by level: elements, supports, reinforcement labels from the persisted results (model coordinates, meters)
public static class DwgPlans
{
    // Elevations of the floors and supports
    public static List<double> Levels(ModelDB m, List<RcElementResult> res, double tol)
    {
        var z = new List<double>();
        foreach (var b in m.bars)
        {
            var n1 = m.nodes.FindByID(b.startNode); var n2 = m.nodes.FindByID(b.endNode);
            if (n1 == null || n2 == null) continue;
            double dx = n2.X - n1.X, dy = n2.Y - n1.Y;
            if (Math.Abs(n2.Z - n1.Z) <= tol) z.Add(n1.Z);
            else if (Math.Abs(n2.Z - n1.Z) > Math.Sqrt(dx * dx + dy * dy)) { z.Add(n1.Z); z.Add(n2.Z); }
        }
        foreach (var a in m.areas)
        {
            var n = new[] { m.nodes.FindByID(a.Node1), m.nodes.FindByID(a.Node2), m.nodes.FindByID(a.Node3), m.nodes.FindByID(a.Node4) };
            if (n[0] == null || n[1] == null || n[2] == null || n[3] == null) continue;
            double zmin = Math.Min(Math.Min(n[0].Z, n[1].Z), Math.Min(n[2].Z, n[3].Z)), zmax = Math.Max(Math.Max(n[0].Z, n[1].Z), Math.Max(n[2].Z, n[3].Z));
            if (zmax - zmin <= tol) z.Add(zmax); else { z.Add(zmin); z.Add(zmax); }
        }
        foreach (var r in m.nodalRestraints)
        {
            if (r.ux + r.uy + r.uz == 0) continue;
            var nd = m.nodes.FindByID(r.ID);
            if (nd != null) z.Add(nd.Z);
        }
        foreach (var r in res)
            if (r.DetailTag == "footing" || r.DetailTag == "slab") z.Add(r.Dkv.Num("z0", r.Z));
        z.Sort();
        var l = new List<double>();
        foreach (double v in z) if (l.Count == 0 || v - l[l.Count - 1] > tol) l.Add(v);
        return l;
    }

    static string Key(double x, double y) { return Math.Round(x * 20).ToString() + "_" + Math.Round(y * 20).ToString(); }

    static double Along(double x0, double y0, double x1, double y1) // text angle, never upside down
    {
        double a = Math.Atan2(y1 - y0, x1 - x0) * 180.0 / Math.PI;
        if (a > 90.0 + 1e-9) a -= 180.0;
        if (a <= -90.0 + 1e-9) a += 180.0;
        return a;
    }

    public static void Plan(DwgDoc d, ModelDB m, List<RcElementResult> res, double L, DwgAxes axes, DwgOptions opt)
    {
        double tol = DsgCfg.Get("AreaLevelTol"), h = d.TextH;
        double bw0 = DsgCfg.Get("DwgBeamMinWidth");
        var colRes = new Dictionary<string, RcElementResult>();
        foreach (var r in res)
            if (r.DetailTag == "column")
            {
                if (Math.Abs(r.Dkv.Num("z1") - L) <= tol) colRes[Key(r.Dkv.Num("x1"), r.Dkv.Num("y1"))] = r;
                else if (Math.Abs(r.Dkv.Num("z0") - L) <= tol && !colRes.ContainsKey(Key(r.Dkv.Num("x0"), r.Dkv.Num("y0")))) colRes[Key(r.Dkv.Num("x0"), r.Dkv.Num("y0"))] = r;
            }

        // ---- bars: beams and columns
        var colDone = new HashSet<string>();
        foreach (var b in m.bars)
        {
            var n1 = m.nodes.FindByID(b.startNode); var n2 = m.nodes.FindByID(b.endNode);
            if (n1 == null || n2 == null) continue;
            var sec = m.sections.FindByID(b.SectionID);
            double dx = n2.X - n1.X, dy = n2.Y - n1.Y, dz = n2.Z - n1.Z, len = Math.Sqrt(dx * dx + dy * dy);
            if (Math.Abs(n1.Z - L) <= tol && Math.Abs(n2.Z - L) <= tol && len > 1e-6)
            {
                double w = sec != null && sec.b > 0 ? sec.b : bw0;
                double ux = dx / len, uy = dy / len, px = -uy * w / 2.0, py = ux * w / 2.0;
                d.Line("VIGAS", n1.X + px, n1.Y + py, n2.X + px, n2.Y + py);
                d.Line("VIGAS", n1.X - px, n1.Y - py, n2.X - px, n2.Y - py);
                d.Line("VIGAS", n1.X, n1.Y, n2.X, n2.Y);
            }
            else if (Math.Abs(dz) > len)
            {
                for (int e = 0; e < 2; e++)
                {
                    var nd = e == 0 ? n1 : n2;
                    if (Math.Abs(nd.Z - L) > tol) continue;
                    string key = Key(nd.X, nd.Y);
                    if (!colDone.Add(key)) continue;
                    double bb = sec != null && sec.b > 0 ? sec.b : 0.3, hh = sec != null && sec.h > 0 ? sec.h : bb, rot = 0;
                    RcElementResult cr;
                    if (colRes.TryGetValue(key, out cr))
                    {
                        double cb = cr.Dkv.Num("cb"), ch = cr.Dkv.Num("ch");
                        if (cb > 0 && ch > 0) { bb = cb; hh = ch; }
                        rot = cr.Dkv.Num("rot");
                    }
                    d.Rect("COLUMNAS", nd.X, nd.Y, bb, hh, rot);
                    d.Line("COLUMNAS", nd.X - bb / 2, nd.Y - hh / 2, nd.X + bb / 2, nd.Y + hh / 2);
                    d.Line("COLUMNAS", nd.X - bb / 2, nd.Y + hh / 2, nd.X + bb / 2, nd.Y - hh / 2);
                }
            }
        }

        // ---- areas: walls and slab outlines
        var wallDone = new HashSet<string>();
        var slabEdges = new Dictionary<string, double[]>();
        var slabCount = new Dictionary<string, int>();
        foreach (var a in m.areas)
        {
            var n = new[] { m.nodes.FindByID(a.Node1), m.nodes.FindByID(a.Node2), m.nodes.FindByID(a.Node3), m.nodes.FindByID(a.Node4) };
            if (n[0] == null || n[1] == null || n[2] == null || n[3] == null) continue;
            double zmin = Math.Min(Math.Min(n[0].Z, n[1].Z), Math.Min(n[2].Z, n[3].Z)), zmax = Math.Max(Math.Max(n[0].Z, n[1].Z), Math.Max(n[2].Z, n[3].Z));
            var sec = m.areaSections.FindByID(a.SectionID);
            double t = sec != null && sec.Thickness > 0 ? sec.Thickness : 0.2;
            if (zmax - zmin <= tol)
            {
                if (Math.Abs(zmax - L) > tol) continue;
                for (int k = 0; k < 4; k++)
                {
                    var p = n[k]; var q = n[(k + 1) % 4];
                    string ka = Key(p.X, p.Y), kb = Key(q.X, q.Y);
                    string key = string.CompareOrdinal(ka, kb) < 0 ? ka + "|" + kb : kb + "|" + ka;
                    int c; slabCount.TryGetValue(key, out c); slabCount[key] = c + 1;
                    slabEdges[key] = new[] { p.X, p.Y, q.X, q.Y };
                }
            }
            else if (Math.Abs(zmax - L) <= tol)
            {
                // wall that arrives at this level: the two nodes at the top give the trace
                var top = new List<Node>();
                foreach (var nd in n) if (Math.Abs(nd.Z - zmax) <= tol) top.Add(nd);
                if (top.Count < 2) continue;
                double x0 = top[0].X, y0 = top[0].Y, x1 = top[1].X, y1 = top[1].Y, len = Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
                if (len < 1e-6) continue;
                string ka = Key(x0, y0), kb = Key(x1, y1);
                if (!wallDone.Add(string.CompareOrdinal(ka, kb) < 0 ? ka + "|" + kb : kb + "|" + ka)) continue;
                double ux = (x1 - x0) / len, uy = (y1 - y0) / len, px = -uy * t / 2.0, py = ux * t / 2.0;
                d.Poly("MUROS", new[] { x0 + px, y0 + py, x1 + px, y1 + py, x1 - px, y1 - py, x0 - px, y0 - py }, true);
                d.Line("MUROS", x0 + px, y0 + py, x1 - px, y1 - py);
                d.Line("MUROS", x0 - px, y0 - py, x1 + px, y1 + py);
            }
        }
        foreach (var kv in slabEdges)
            if (slabCount[kv.Key] == 1) d.Line("LOSAS", kv.Value[0], kv.Value[1], kv.Value[2], kv.Value[3]);

        // ---- supports
        double sz = DsgCfg.Get("DwgSupportMm") / 1000.0 * d.Scale;
        foreach (var r in m.nodalRestraints)
        {
            if (r.ux + r.uy + r.uz == 0) continue;
            var nd = m.nodes.FindByID(r.ID);
            if (nd == null || Math.Abs(nd.Z - L) > tol) continue;
            d.Poly("APOYOS", new[] { nd.X, nd.Y, nd.X - sz / 2, nd.Y - sz, nd.X + sz / 2, nd.Y - sz }, true);
        }

        // ---- results: footings, labels and slab reinforcement
        var used = new HashSet<string>();
        foreach (var r in res)
        {
            if (r.Skipped) continue;
            var k = r.Dkv;
            string tag = r.DetailTag;
            if (tag == "footing" && Math.Abs(k.Num("z0", r.Z) - L) <= tol)
            {
                double fb = k.Num("B"), fl = k.Num("L"), x0 = k.Num("x0"), y0 = k.Num("y0");
                if (fb > 0 && fl > 0) d.Rect("ZAPATAS", x0, y0, fb, fl);
                Label(d, opt, r, x0 + (fb > 0 ? fb / 2 : 0.3) + h * 0.3, y0, 0, 'l');
            }
            else if ((tag == "beam" || tag == "steel") && Math.Abs(k.Num("z0") - L) <= tol && Math.Abs(k.Num("z1") - L) <= tol)
            {
                double x0 = k.Num("x0"), y0 = k.Num("y0"), x1 = k.Num("x1"), y1 = k.Num("y1");
                double ang = Along(x0, y0, x1, y1);
                double cx = (x0 + x1) / 2, cy = (y0 + y1) / 2, ar = ang * Math.PI / 180.0;
                double off = (tag == "beam" ? Math.Max(k.Num("Bw"), bw0) : bw0) / 2.0 + h * 0.4;
                Label(d, opt, r, cx - Math.Sin(ar) * off, cy + Math.Cos(ar) * off, ang, 'c');
            }
            else if ((tag == "column" || tag == "steel") && (Math.Abs(k.Num("z1") - L) <= tol || Math.Abs(k.Num("z0") - L) <= tol) && Math.Abs(k.Num("z1") - k.Num("z0")) > tol)
            {
                bool top = Math.Abs(k.Num("z1") - L) <= tol;
                double x = top ? k.Num("x1") : k.Num("x0"), y = top ? k.Num("y1") : k.Num("y0");
                if (!used.Add("c" + Key(x, y))) continue;
                Label(d, opt, r, x + Math.Max(k.Num("cb"), 0.3) / 2.0 + h * 0.3, y, 0, 'l');
            }
            else if (tag == "wall" && Math.Abs(k.Num("z1") - L) <= tol)
            {
                double x0 = k.Num("x0"), y0 = k.Num("y0"), x1 = k.Num("x1"), y1 = k.Num("y1");
                double ang = Along(x0, y0, x1, y1), ar = ang * Math.PI / 180.0;
                double off = k.Num("t") / 2.0 + h * 0.4;
                Label(d, opt, r, (x0 + x1) / 2 - Math.Sin(ar) * off, (y0 + y1) / 2 + Math.Cos(ar) * off, ang, 'c');
            }
            else if (tag == "slab" && Math.Abs(k.Num("z", r.Z) - L) <= tol)
            {
                var pts = k.NumList("pts");
                double cx = 0, cy = 0; int np = pts.Count / 2;
                for (int i = 0; i + 1 < pts.Count; i += 2) { cx += pts[i]; cy += pts[i + 1]; }
                if (np > 0) { cx /= np; cy /= np; }
                Label(d, opt, r, cx, cy, 0, 'c');
                if (opt.Labels >= 2)
                {
                    double ang = k.Num("ang"), ar = ang * Math.PI / 180.0, ln = 4.0 * h;
                    d.Line("ACERO", cx - Math.Cos(ar) * ln / 2, cy - h * 3 - Math.Sin(ar) * ln / 2, cx + Math.Cos(ar) * ln / 2, cy - h * 3 + Math.Sin(ar) * ln / 2);
                    d.Line("ACERO", cx + Math.Sin(ar) * ln / 2, cy - h * 3 - Math.Cos(ar) * ln / 2, cx - Math.Sin(ar) * ln / 2, cy - h * 3 + Math.Cos(ar) * ln / 2);
                    d.Text("ACERO", cx + Math.Cos(ar) * (ln / 2 + h * 0.3), cy - h * 3 + Math.Sin(ar) * (ln / 2 + h * 0.3), "1", h * 0.8, 0, 'l');
                    d.Text("ACERO", cx - Math.Sin(ar) * (ln / 2 + h * 0.3), cy - h * 3 + Math.Cos(ar) * (ln / 2 + h * 0.3), "2", h * 0.8, 0, 'c');
                }
                var z = k.NumList("tsup");
                for (int i = 0; i + 6 < z.Count; i += 7)
                {
                    d.Rect("ACERO", z[i] + z[i + 2] / 2, z[i + 1] + z[i + 3] / 2, z[i + 2], z[i + 3]);
                    string lab = RcBars.Name((int)z[i + 4]) + " c/" + RcFmt.N(z[i + 5], 2) + (z[i + 6] > 0.5 ? " Y" : " X");
                    d.Text("ACERO", z[i] + z[i + 2] / 2, z[i + 1] + z[i + 3] / 2 - h * 0.35, lab, h * 0.8, 0, 'c');
                }
            }
        }

        // ---- title
        double bx0, by0, bx1, by1;
        d.Bounds(out bx0, out by0, out bx1, out by1);
        d.Text("NIVELES", bx0, by0 - 2.5 * h, I18n.T("Plan at level") + " " + DwgExport.LevelName(L), h * 1.6);
        d.Text("NIVELES", bx0, by0 - 4.5 * h, I18n.T("Scale") + " 1:" + RcFmt.N(d.Scale, 0), h);
    }

    // Name, section and reinforcement of a result as text lines centered or left aligned at (x, y); the lines grow upward
    static void Label(DwgDoc d, DwgOptions opt, RcElementResult r, double x, double y, double ang, char ha)
    {
        if (opt.Labels <= 0) return;
        var lines = new List<string> { r.Label };
        if (r.Section.Length > 0) lines.Add(r.Section);
        if (opt.Labels >= 2 && r.Summary.Length > 0) lines.Add(r.Summary);
        d.Label("TEXTO", x, y, lines, ang, ha);
    }
}
