namespace CEF;

// One axial-moment-shear demand on a horizontal cut of a wall pier (kN, kN-m; compression positive)
public sealed class WallDemand
{
    public double P, M, V, Z, Sigma;   // Sigma: extreme compression stress [MPa]
    public string Combo = "";
}

// Connected coplanar wall areas of one level: the unit that is designed as a wall
public sealed class WallPier
{
    public List<AreaInfo> Areas = new List<AreaInfo>();
    public double[] H = new double[3];          // horizontal direction in the plane
    public double[] N = new double[3];          // normal of the plane
    public double[] O = new double[3];          // origin on the plane
    public double Smin, Smax, Zmin, Zmax, T;    // m
    public int Id;                              // smallest area ID
    public AreaAsg Asg;
    public double Lw { get { return Smax - Smin; } }
    public double Hw { get { return Zmax - Zmin; } }
    public double Sc { get { return (Smin + Smax) / 2.0; } }

    public double S(double x, double y, double z) { return (x - O[0]) * H[0] + (y - O[1]) * H[1] + (z - O[2]) * H[2]; }

    // ------------------------------------------------------------------ grouping
    public static List<WallPier> Group(DsgContext ctx, List<AreaInfo> walls)
    {
        var m = ctx.M;
        var res = new List<WallPier>();
        if (walls.Count == 0) return res;
        double ltol = DsgCfg.Get("AreaLevelTol"), ptol = DsgCfg.Get("AreaPlaneTol");
        bool split = DsgCfg.GetInt("WallSplitLevels") != 0;
        var levels = split ? Levels(m, ltol) : new List<double>();
        var level = new int[walls.Count];
        for (int i = 0; i < walls.Count; i++)
        {
            int lv = -1;
            for (int k = 0; k < levels.Count; k++) if (levels[k] <= walls[i].Z + ltol) lv = k;
            level[i] = lv;
        }
        var parent = new int[walls.Count];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        var edges = new Dictionary<long, int>();
        for (int i = 0; i < walls.Count; i++)
        {
            int[] ids = { walls[i].A.Node1, walls[i].A.Node2, walls[i].A.Node3, walls[i].A.Node4 };
            for (int k = 0; k < 4; k++)
            {
                int u = ids[k], v = ids[(k + 1) % 4];
                long key = ((long)Math.Min(u, v) << 32) | (uint)Math.Max(u, v);
                int other;
                if (edges.TryGetValue(key, out other))
                {
                    if (Joinable(walls[i], walls[other], level[i], level[other], ptol)) Union(parent, i, other);
                }
                else edges[key] = i;
            }
        }
        var groups = new Dictionary<int, WallPier>();
        for (int i = 0; i < walls.Count; i++)
        {
            int r = Find(parent, i);
            WallPier p;
            if (!groups.TryGetValue(r, out p)) { p = new WallPier(); groups[r] = p; }
            p.Areas.Add(walls[i]);
        }
        foreach (var p in groups.Values) { p.Setup(); res.Add(p); }
        res.Sort((a, b) => a.Id.CompareTo(b.Id));
        return res;
    }

    static int Find(int[] p, int i) { while (p[i] != i) { p[i] = p[p[i]]; i = p[i]; } return i; }
    static void Union(int[] p, int a, int b) { a = Find(p, a); b = Find(p, b); if (a != b) p[Math.Max(a, b)] = Math.Min(a, b); }

    static bool Joinable(AreaInfo a, AreaInfo b, int la, int lb, double ptol)
    {
        if (la != lb) return false;
        double dot = a.Ez[0] * b.Ez[0] + a.Ez[1] * b.Ez[1] + a.Ez[2] * b.Ez[2];
        if (Math.Abs(dot) < 0.999) return false;
        double d = (b.P[0] - a.P[0]) * a.Ez[0] + (b.P[1] - a.P[1]) * a.Ez[1] + (b.P[2] - a.P[2]) * a.Ez[2];
        return Math.Abs(d) <= ptol;
    }

    // Elevations of the floors: horizontal bars, horizontal areas and the supports
    static List<double> Levels(ModelDB m, double tol)
    {
        var z = new List<double>();
        foreach (var b in m.bars)
        {
            var n1 = m.nodes.FindByID(b.startNode); var n2 = m.nodes.FindByID(b.endNode);
            if (n1 == null || n2 == null) continue;
            if (Math.Abs(n1.Z - n2.Z) <= tol) z.Add(n1.Z);
        }
        double slabTol = DsgCfg.Get("AreaSlabTol");
        foreach (var a in m.areas)
        {
            var n = new[] { m.nodes.FindByID(a.Node1), m.nodes.FindByID(a.Node2), m.nodes.FindByID(a.Node3), m.nodes.FindByID(a.Node4) };
            if (n[0] == null || n[1] == null || n[2] == null || n[3] == null) continue;
            double zmin = Math.Min(Math.Min(n[0].Z, n[1].Z), Math.Min(n[2].Z, n[3].Z)), zmax = Math.Max(Math.Max(n[0].Z, n[1].Z), Math.Max(n[2].Z, n[3].Z));
            if (zmax - zmin <= tol) z.Add(zmax);
        }
        z.Sort();
        var l = new List<double>();
        foreach (double v in z) if (l.Count == 0 || v - l[l.Count - 1] > tol) l.Add(v);
        return l;
    }

    // ------------------------------------------------------------------ geometry
    void Setup()
    {
        var a0 = Areas[0];
        Id = int.MaxValue;
        foreach (var a in Areas) { if (a.A.ID < Id) Id = a.A.ID; if (a.Asg != null && Asg == null) Asg = a.Asg; }
        N = (double[])a0.Ez.Clone();
        // horizontal direction in the plane: Z x normal
        double hx = -N[1], hy = N[0], hz = 0.0, hl = Math.Sqrt(hx * hx + hy * hy);
        if (hl < 1e-9) { hx = 1; hy = 0; hl = 1; }
        H[0] = hx / hl; H[1] = hy / hl; H[2] = hz;
        O[0] = a0.P[0]; O[1] = a0.P[1]; O[2] = a0.P[2];
        Smin = double.MaxValue; Smax = double.MinValue; Zmin = double.MaxValue; Zmax = double.MinValue; T = 0;
        double tw = 0, ws = 0;
        foreach (var a in Areas)
        {
            for (int k = 0; k < 4; k++)
            {
                double s = S(a.P[3 * k], a.P[3 * k + 1], a.P[3 * k + 2]);
                Smin = Math.Min(Smin, s); Smax = Math.Max(Smax, s);
                Zmin = Math.Min(Zmin, a.P[3 * k + 2]); Zmax = Math.Max(Zmax, a.P[3 * k + 2]);
            }
            tw += a.T * a.Wa * a.Wb; ws += a.Wa * a.Wb;
        }
        T = ws > 0 ? tw / ws : Areas[0].T;
    }

    // Plan end points of the wall axis at the mid height (m)
    public void Axis(out double x0, out double y0, out double x1, out double y1)
    {
        double cx = 0, cy = 0;
        foreach (var a in Areas) for (int k = 0; k < 4; k++) { cx += a.P[3 * k]; cy += a.P[3 * k + 1]; }
        cx /= 4.0 * Areas.Count; cy /= 4.0 * Areas.Count;
        double sm = (cx - O[0]) * H[0] + (cy - O[1]) * H[1];
        x0 = cx + H[0] * (Smin - sm); y0 = cy + H[1] * (Smin - sm);
        x1 = cx + H[0] * (Smax - sm); y1 = cy + H[1] * (Smax - sm);
    }

    // ------------------------------------------------------------------ demands
    // Rows of elements at the same elevation (the horizontal cuts)
    List<List<AreaInfo>> Rows()
    {
        var l = new List<AreaInfo>(Areas);
        l.Sort((a, b) => a.Z.CompareTo(b.Z));
        double hmin = double.MaxValue;
        foreach (var a in l)
        {
            double zl = Math.Min(Math.Min(a.P[2], a.P[5]), Math.Min(a.P[8], a.P[11])), zh = Math.Max(Math.Max(a.P[2], a.P[5]), Math.Max(a.P[8], a.P[11]));
            if (zh - zl > 1e-6) hmin = Math.Min(hmin, zh - zl);
        }
        double gap = hmin == double.MaxValue ? 0.1 : 0.25 * hmin;
        var rows = new List<List<AreaInfo>>();
        List<AreaInfo> cur = null; double last = 0;
        foreach (var a in l)
        {
            if (cur == null || a.Z - last > gap) { cur = new List<AreaInfo>(); rows.Add(cur); }
            cur.Add(a); last = a.Z;
        }
        return rows;
    }

    // Demands of every strength case at every row (N, M about the pier centroid, V in the plane) and the out-of-plane moments
    public List<WallDemand> Demands(DsgContext ctx, ShellSource src, int method, out double moopV, out double moopH, out string comboV, out string comboH)
    {
        var res = new List<WallDemand>();
        moopV = 0; moopH = 0; comboV = ""; comboH = "";
        var rows = Rows();
        double t = T, lw = Lw;
        foreach (var lc in ctx.Ult)
        {
            foreach (var row in rows)
            {
                double pT = 0, mm = 0, vv = 0, zr = 0; int cnt = 0;
                foreach (var ai in row)
                {
                    var f = src.Get(ai, lc.ID, method);
                    if (f == null) continue;
                    double th = ai.DesignAngle();
                    double s0 = double.MaxValue, s1 = double.MinValue;
                    for (int k = 0; k < 4; k++) { double s = S(ai.P[3 * k], ai.P[3 * k + 1], ai.P[3 * k + 2]); s0 = Math.Min(s0, s); s1 = Math.Max(s1, s); }
                    double w = s1 - s0, sm = (s0 + s1) / 2.0;
                    var mean = ShellVals.Rotate(f.Mean, th);
                    double nA = mean[ShellVals.N11], nB = nA;
                    if (!f.Approx)
                    {
                        double exh = ai.Ex[0] * H[0] + ai.Ex[1] * H[1] + ai.Ex[2] * H[2], eyh = ai.Ey[0] * H[0] + ai.Ey[1] * H[1] + ai.Ey[2] * H[2];
                        var g = new double[4];
                        for (int q = 0; q < 4; q++) g[q] = ShellVals.Rotate(f.Gauss[q], th)[ShellVals.N11];
                        double lowV, highV;
                        if (Math.Abs(exh) >= Math.Abs(eyh))
                        {
                            double a1 = (g[0] + g[3]) / 2.0, a2 = (g[1] + g[2]) / 2.0;
                            if (exh >= 0) { lowV = a1; highV = a2; } else { lowV = a2; highV = a1; }
                        }
                        else
                        {
                            double a1 = (g[0] + g[1]) / 2.0, a2 = (g[2] + g[3]) / 2.0;
                            if (eyh >= 0) { lowV = a1; highV = a2; } else { lowV = a2; highV = a1; }
                        }
                        nA = lowV; nB = highV;
                    }
                    pT += (nA + nB) / 2.0 * w;
                    mm += nA * (w / 2.0) * ((sm - w / 4.0) - Sc) + nB * (w / 2.0) * ((sm + w / 4.0) - Sc);
                    vv += mean[ShellVals.N12] * w;
                    zr += ai.Z; cnt++;
                    // out of plane: Wood-Armer on the element mean (kN-m/m)
                    double m11 = mean[ShellVals.M11], m22 = mean[ShellVals.M22], m12 = Math.Abs(mean[ShellVals.M12]);
                    double dv = Math.Max(Math.Abs(m11 + m12), Math.Abs(m11 - m12)), dh = Math.Max(Math.Abs(m22 + m12), Math.Abs(m22 - m12));
                    if (dv > moopV) { moopV = dv; comboV = lc.Name; }
                    if (dh > moopH) { moopH = dh; comboH = lc.Name; }
                }
                if (cnt == 0) continue;
                var d = new WallDemand { P = -pT, M = Math.Abs(mm), V = Math.Abs(vv), Z = zr / cnt, Combo = lc.Name };
                d.Sigma = (d.P * 1000.0 / (t * 1000.0 * lw * 1000.0)) + d.M * 1e6 * (lw * 1000.0 / 2.0) / (t * 1000.0 * Math.Pow(lw * 1000.0, 3) / 12.0);
                res.Add(d);
            }
        }
        return res;
    }

    // Axial-moment pairs that are not dominated (the same moment with more or less compression)
    public static List<WallDemand> Governing(List<WallDemand> all, int max)
    {
        var keep = new List<WallDemand>();
        var a = new List<WallDemand>(all);
        a.Sort((p, q) => q.P.CompareTo(p.P));
        double best = -1;
        foreach (var d in a) if (d.M > best) { keep.Add(d); best = d.M; }
        a.Sort((p, q) => p.P.CompareTo(q.P));
        best = -1;
        foreach (var d in a) if (d.M > best) { if (!keep.Contains(d)) keep.Add(d); best = d.M; }
        if (keep.Count > max)
        {
            keep.Sort((p, q) => q.M.CompareTo(p.M));
            keep = keep.GetRange(0, max);
        }
        return keep;
    }
}
