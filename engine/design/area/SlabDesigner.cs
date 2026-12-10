using System.Text;
namespace CEF;

// Slab zone of additional top bars over a support (plan rectangle, bars, direction 0 x / 1 y)
public sealed class SlabZone
{
    public double X, Y, W, H, S; public int Idx, Dir;
}

// Connected horizontal areas at one elevation: designed as one slab panel
public sealed class SlabPanel
{
    public List<AreaInfo> Els = new List<AreaInfo>();
    public double Z, T;                 // m
    public int Id;
    public AreaAsg Asg;
    public List<double> Outline = new List<double>();   // x,y,x,y... [m]
    public double[] Bx0, By0, Bx1, By1; // plan bounding box of each element

    public static List<SlabPanel> Group(DsgContext ctx, List<AreaInfo> slabs)
    {
        var res = new List<SlabPanel>();
        if (slabs.Count == 0) return res;
        double ltol = DsgCfg.Get("AreaLevelTol");
        var parent = new int[slabs.Count];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        var edges = new Dictionary<long, int>();
        for (int i = 0; i < slabs.Count; i++)
        {
            int[] ids = { slabs[i].A.Node1, slabs[i].A.Node2, slabs[i].A.Node3, slabs[i].A.Node4 };
            for (int k = 0; k < 4; k++)
            {
                int u = ids[k], v = ids[(k + 1) % 4];
                long key = ((long)Math.Min(u, v) << 32) | (uint)Math.Max(u, v);
                int other;
                if (edges.TryGetValue(key, out other))
                {
                    if (Math.Abs(slabs[i].Z - slabs[other].Z) <= ltol) Join(parent, i, other);
                }
                else edges[key] = i;
            }
        }
        var groups = new Dictionary<int, SlabPanel>();
        for (int i = 0; i < slabs.Count; i++)
        {
            int r = Root(parent, i);
            SlabPanel p;
            if (!groups.TryGetValue(r, out p)) { p = new SlabPanel(); groups[r] = p; }
            p.Els.Add(slabs[i]);
        }
        foreach (var p in groups.Values) { p.Setup(ctx.M); res.Add(p); }
        res.Sort((a, b) => a.Id.CompareTo(b.Id));
        return res;
    }

    static int Root(int[] p, int i) { while (p[i] != i) { p[i] = p[p[i]]; i = p[i]; } return i; }
    static void Join(int[] p, int a, int b) { a = Root(p, a); b = Root(p, b); if (a != b) p[Math.Max(a, b)] = Math.Min(a, b); }

    void Setup(ModelDB m)
    {
        Id = int.MaxValue; double tw = 0, ws = 0, zs = 0;
        Bx0 = new double[Els.Count]; By0 = new double[Els.Count]; Bx1 = new double[Els.Count]; By1 = new double[Els.Count];
        for (int i = 0; i < Els.Count; i++)
        {
            var a = Els[i];
            if (a.A.ID < Id) Id = a.A.ID;
            if (a.Asg != null && Asg == null) Asg = a.Asg;
            double area = a.Wa * a.Wb;
            tw += a.T * area; ws += area; zs += a.Z * area;
            Bx0[i] = Math.Min(Math.Min(a.P[0], a.P[3]), Math.Min(a.P[6], a.P[9]));
            Bx1[i] = Math.Max(Math.Max(a.P[0], a.P[3]), Math.Max(a.P[6], a.P[9]));
            By0[i] = Math.Min(Math.Min(a.P[1], a.P[4]), Math.Min(a.P[7], a.P[10]));
            By1[i] = Math.Max(Math.Max(a.P[1], a.P[4]), Math.Max(a.P[7], a.P[10]));
        }
        T = ws > 0 ? tw / ws : Els[0].T; Z = ws > 0 ? zs / ws : Els[0].Z;
        BuildOutline(m);
    }

    // Boundary edges (used by one element) chained into loops; the loop of largest area is the outline
    void BuildOutline(ModelDB m)
    {
        var cnt = new Dictionary<long, int>();
        var dirEdge = new Dictionary<int, List<int>>();
        foreach (var a in Els)
        {
            int[] ids = { a.A.Node1, a.A.Node2, a.A.Node3, a.A.Node4 };
            for (int k = 0; k < 4; k++)
            {
                int u = ids[k], v = ids[(k + 1) % 4];
                long key = ((long)Math.Min(u, v) << 32) | (uint)Math.Max(u, v);
                int c; cnt.TryGetValue(key, out c); cnt[key] = c + 1;
            }
        }
        var adj = new Dictionary<int, List<int>>();
        foreach (var kvp in cnt)
        {
            if (kvp.Value != 1) continue;
            int u = (int)(kvp.Key >> 32), v = (int)(kvp.Key & 0xffffffffL);
            List<int> l;
            if (!adj.TryGetValue(u, out l)) { l = new List<int>(); adj[u] = l; }
            l.Add(v);
            if (!adj.TryGetValue(v, out l)) { l = new List<int>(); adj[v] = l; }
            l.Add(u);
        }
        var used = new HashSet<long>();
        List<int> best = null; double bestA = -1;
        foreach (var start in new List<int>(adj.Keys))
        {
            foreach (int first in adj[start])
            {
                long k0 = ((long)Math.Min(start, first) << 32) | (uint)Math.Max(start, first);
                if (used.Contains(k0)) continue;
                var loop = new List<int> { start };
                int prev = start, cur = first; used.Add(k0);
                int guard = 0;
                while (cur != start && guard++ < 100000)
                {
                    loop.Add(cur);
                    int next = -1;
                    foreach (int cand in adj[cur])
                    {
                        long kk = ((long)Math.Min(cur, cand) << 32) | (uint)Math.Max(cur, cand);
                        if (cand == prev && adj[cur].Count > 1) continue;
                        if (used.Contains(kk)) continue;
                        next = cand; used.Add(kk); break;
                    }
                    if (next < 0) break;
                    prev = cur; cur = next;
                }
                if (cur != start || loop.Count < 3) continue;
                double ar = 0;
                for (int i = 0; i < loop.Count; i++)
                {
                    var n1 = m.nodes.FindByID(loop[i]); var n2 = m.nodes.FindByID(loop[(i + 1) % loop.Count]);
                    if (n1 != null && n2 != null) ar += n1.X * n2.Y - n2.X * n1.Y;
                }
                if (Math.Abs(ar) > bestA) { bestA = Math.Abs(ar); best = loop; }
            }
        }
        Outline.Clear();
        if (best == null)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            for (int i = 0; i < Bx0.Length; i++) { x0 = Math.Min(x0, Bx0[i]); y0 = Math.Min(y0, By0[i]); x1 = Math.Max(x1, Bx1[i]); y1 = Math.Max(y1, By1[i]); }
            Outline.AddRange(new[] { x0, y0, x1, y0, x1, y1, x0, y1 });
            return;
        }
        foreach (int id in best)
        {
            var n = m.nodes.FindByID(id);
            if (n != null) { Outline.Add(n.X); Outline.Add(n.Y); }
        }
    }
}

public static class SlabDesigner
{
    sealed class ElDem
    {
        public double BotX, BotY, TopX, TopY;           // Wood-Armer design moments [kN-m/m]
        public string CBotX = "", CBotY = "", CTopX = "", CTopY = "";
        public double V; public string CV = "";          // one-way shear [kN/m]
        public bool Support;                              // touches a column
    }

    sealed class Col { public int Node; public double C1, C2; public List<int> Els = new List<int>(); public List<int> Idx = new List<int>(); }

    public static List<RcElementResult> RunAll(DsgContext ctx)
    {
        var res = new List<RcElementResult>();
        var m = ctx.M;
        var asg = AreaAsg.All(m);
        if (asg.Count == 0) return res;
        var slabs = new List<AreaInfo>();
        foreach (var a in m.areas)
        {
            AreaAsg g;
            if (!asg.TryGetValue(a.ID, out g)) continue;
            var ai = AreaInfo.Build(m, a, g);
            if (ai.Kind == DsgKind.Slab) slabs.Add(ai);
        }
        if (slabs.Count == 0) return res;
        var src = new ShellSource(m);
        int method = DsgCfg.GetInt("AreaRecovery");
        foreach (var p in SlabPanel.Group(ctx, slabs))
        {
            try { res.Add(Design(ctx, src, method, p)); }
            catch (Exception ex)
            {
                var r = RcElementResult.Skip(DsgKind.Slab, p.Id, I18n.T("Slab") + " " + p.Id, ex.Message);
                r.Skipped = false; r.Ok = false; r.FailText = ex.Message; r.Ratio = double.NaN;
                res.Add(r);
            }
        }
        return res;
    }

    // ------------------------------------------------------------------ helpers
    // Wood-Armer design moments for one face: mx, my, mxy with tension on that face positive
    static void WoodArmer(double mx, double my, double mxy, out double dx, out double dy)
    {
        double t = Math.Abs(mxy);
        dx = mx + t; dy = my + t;
        if (dx < 0) { dx = 0; dy = my + mxy * mxy / Math.Abs(mx); }
        else if (dy < 0) { dy = 0; dx = mx + mxy * mxy / Math.Abs(my); }
        if (dx < 0) dx = 0;
        if (dy < 0) dy = 0;
    }

    // Steel area [mm2/m] for a design moment [kN-m/m]; ok false when the section is too small
    static double AsFlex(double mu, double d, double fc, double fy, double phi, double b1, double epsMin, out bool ok)
    {
        ok = true;
        if (mu <= 1e-9) return 0.0;
        double k = 2.0 * (mu * 1e6 / phi) / (0.85 * fc * 1000.0);
        double disc = d * d - k;
        if (disc < 0) { ok = false; return 1e9; }
        double a = d - Math.Sqrt(disc);
        double c = a / b1;
        if (c > 1e-9 && 0.003 * (d - c) / c < epsMin) ok = false;
        return 0.85 * fc * 1000.0 * a / fy;
    }

    // Bar and spacing [mm] for a steel area [mm2/m]
    static bool Choose(double asReq, double sMax, double sMin, double sStep, double pref, int iFrom, int iTo, out int idx, out double s)
    {
        idx = Math.Max(0, iFrom); s = sMin;
        int fbIdx = -1; double fbS = 0;
        for (int i = Math.Max(0, iFrom); i <= Math.Min(iTo, RcBars.Count - 1); i++)
        {
            double sp = asReq > 1e-9 ? Math.Floor(RcBars.A(i) * 1000.0 / asReq / sStep) * sStep : sMax;
            if (sp > sMax) sp = sMax;
            if (sp < sMin) continue;
            if (sp >= pref - 1e-9) { idx = i; s = sp; return true; }
            fbIdx = i; fbS = sp;
        }
        if (fbIdx >= 0) { idx = fbIdx; s = fbS; return true; }
        idx = Math.Min(iTo, RcBars.Count - 1); s = sMin;
        return false;
    }

    // One layer: iterates the bar because the effective depth depends on it. dbOuter: diameter of the bars below it (0 for the outer layer)
    static bool Layer(double mu, double asMin, double dbOuter, double t, double cover, double fc, double fy, RcCode code,
        double sMax, double sMin, double sStep, double pref, int iFrom, int iTo, double epsMin, out int idx, out double s, out double asReq)
    {
        int guess = Math.Max(0, iFrom); bool ok = true; asReq = asMin; idx = guess; s = sMin;
        bool found = false;
        for (int it = 0; it < 4; it++)
        {
            double d = t - cover - dbOuter - RcBars.D(guess) / 2.0;
            bool f;
            double a = AsFlex(mu, d, fc, fy, code.PhiFlex, code.Beta1(fc), epsMin, out f);
            if (!f) ok = false;
            asReq = Math.Max(a, asMin);
            found = Choose(asReq, sMax, sMin, sStep, pref, iFrom, iTo, out idx, out s);
            if (idx == guess) break;
            guess = idx;
        }
        return ok && found;
    }

    static string Cm(double mm) { return RcFmt.N(mm / 10.0, 0); }

    // ------------------------------------------------------------------ panel design
    static RcElementResult Design(DsgContext ctx, ShellSource src, int method, SlabPanel p)
    {
        var code = ctx.Code;
        var m = ctx.M;
        string label = I18n.T("Slab") + " " + p.Id;
        var asg = p.Asg ?? new AreaAsg();
        double fc = asg.fc > 0 ? asg.fc / 1000.0 : p.Els[0].Fc / 1000.0;
        if (!(fc > 1.0)) fc = DsgCfg.Get("FcDefault");
        double fy = asg.FyMPa, cover = asg.CoverMm(false);
        double t = p.T * 1000.0, lam = DsgCfg.Get("Lambda"), phiV = code.PhiShear;
        var warn = new List<string>();
        var fails = new List<string>();
        int n = p.Els.Count;
        int smooth = DsgCfg.GetInt("AreaSmooth");
        double strip = DsgCfg.Get("AreaStrip");
        bool skipSup = DsgCfg.GetInt("SlabShearSkip") != 0;
        var cols = Columns(m, p);
        var dem = new ElDem[n];
        for (int i = 0; i < n; i++) dem[i] = new ElDem();
        foreach (var c in cols) foreach (int i in c.Idx) dem[i].Support = true;

        // ---- demands per element, all strength cases
        var mxA = new double[n]; var myA = new double[n]; var mxyA = new double[n];
        var sm = new double[3][]; for (int q = 0; q < 3; q++) sm[q] = new double[n];
        foreach (var lc in ctx.Ult)
        {
            var samples = new List<double[]>[n];
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                samples[i] = new List<double[]>();
                var ai = p.Els[i];
                var f = src.Get(ai, lc.ID, method);
                if (f == null) continue;
                any = true;
                double th = ai.DesignAngle(), sg = ai.Ez[2] >= 0 ? -1.0 : 1.0;   // positive = tension at the bottom
                var mean = ShellVals.Rotate(f.Mean, th);
                mxA[i] = sg * mean[ShellVals.M11]; myA[i] = sg * mean[ShellVals.M22]; mxyA[i] = sg * mean[ShellVals.M12];
                if (smooth == 0 && !f.Approx)
                    for (int g = 0; g < 4; g++)
                    {
                        var v = ShellVals.Rotate(f.Gauss[g], th);
                        samples[i].Add(new[] { sg * v[ShellVals.M11], sg * v[ShellVals.M22], sg * v[ShellVals.M12] });
                    }
                else samples[i].Add(new[] { mxA[i], myA[i], mxyA[i] });
                // one-way shear (mean) in the design axes
                double vm = Math.Sqrt(mean[ShellVals.V13] * mean[ShellVals.V13] + mean[ShellVals.V23] * mean[ShellVals.V23]);
                if (vm > dem[i].V) { dem[i].V = vm; dem[i].CV = lc.Name; }
            }
            if (!any) continue;
            if (smooth == 2)
            {
                double rad = strip / 2.0;
                var cx = new double[n]; var cy = new double[n];
                for (int i = 0; i < n; i++) { cx[i] = (p.Bx0[i] + p.Bx1[i]) / 2.0; cy[i] = (p.By0[i] + p.By1[i]) / 2.0; }
                for (int i = 0; i < n; i++)
                {
                    double a0 = 0, a1 = 0, a2 = 0; int k = 0;
                    for (int j = 0; j < n; j++)
                        if (Math.Abs(cx[i] - cx[j]) <= rad + 1e-9 && Math.Abs(cy[i] - cy[j]) <= rad + 1e-9) { a0 += mxA[j]; a1 += myA[j]; a2 += mxyA[j]; k++; }
                    sm[0][i] = a0 / Math.Max(k, 1); sm[1][i] = a1 / Math.Max(k, 1); sm[2][i] = a2 / Math.Max(k, 1);
                }
                for (int i = 0; i < n; i++) { samples[i].Clear(); samples[i].Add(new[] { sm[0][i], sm[1][i], sm[2][i] }); }
            }
            for (int i = 0; i < n; i++)
            {
                foreach (var sp in samples[i])
                {
                    double bx, by, tx, ty;
                    WoodArmer(sp[0], sp[1], sp[2], out bx, out by);
                    WoodArmer(-sp[0], -sp[1], sp[2], out tx, out ty);
                    var d = dem[i];
                    if (bx > d.BotX) { d.BotX = bx; d.CBotX = lc.Name; }
                    if (by > d.BotY) { d.BotY = by; d.CBotY = lc.Name; }
                    if (tx > d.TopX) { d.TopX = tx; d.CTopX = lc.Name; }
                    if (ty > d.TopY) { d.TopY = ty; d.CTopY = lc.Name; }
                }
            }
        }
        bool hasRes = false;
        foreach (var d in dem) if (d.CBotX.Length + d.CBotY.Length + d.CTopX.Length + d.CTopY.Length + d.CV.Length > 0) { hasRes = true; break; }
        if (!hasRes) return RcElementResult.Skip(DsgKind.Slab, p.Id, label, I18n.T("The strength combinations have no results for the slab."));

        // ---- bottom mesh from the largest requirement
        double sStep = DsgCfg.Get("AreaSpacingStep"), sMin = DsgCfg.Get("AreaMinSpacing");
        double sMax = Math.Min(DsgCfg.Get("AreaMaxSpacing"), DsgCfg.Get("SlabMaxSpacingH") * t);
        double pref = DsgCfg.Get("SlabPreferSpacing"), epsMin = DsgCfg.Get("SlabMinEpsT");
        int bFrom = (int)DsgCfg.Get("SlabBarMinIdx"), bTo = (int)DsgCfg.Get("SlabBarMaxIdx");
        int xF = asg.BarIdx >= 0 ? asg.BarIdx : bFrom, xT = asg.BarIdx >= 0 ? asg.BarIdx : bTo;
        int yF = asg.BarIdx2 >= 0 ? asg.BarIdx2 : bFrom, yT = asg.BarIdx2 >= 0 ? asg.BarIdx2 : bTo;
        double asMin = DsgCfg.Get("SlabRhoMin") * 1000.0 * t;
        double asMinTop = DsgCfg.Get("SlabTopMinFactor") * asMin;
        double mBx = 0, mBy = 0, mTx = 0, mTy = 0; string cBx = "", cBy = "", cTx = "", cTy = ""; int iBx = 0, iBy = 0, iTx = 0, iTy = 0;
        for (int i = 0; i < n; i++)
        {
            if (dem[i].BotX > mBx) { mBx = dem[i].BotX; cBx = dem[i].CBotX; iBx = i; }
            if (dem[i].BotY > mBy) { mBy = dem[i].BotY; cBy = dem[i].CBotY; iBy = i; }
            if (dem[i].TopX > mTx) { mTx = dem[i].TopX; cTx = dem[i].CTopX; iTx = i; }
            if (dem[i].TopY > mTy) { mTy = dem[i].TopY; cTy = dem[i].CTopY; iTy = i; }
        }
        int bxI, byI; double bxS, byS, aBx, aBy;
        bool ok1 = Layer(mBx, asMin, 0, t, cover, fc, fy, code, sMax, sMin, sStep, pref, xF, xT, epsMin, out bxI, out bxS, out aBx);
        bool ok2 = Layer(mBy, asMin, RcBars.D(bxI), t, cover, fc, fy, code, sMax, sMin, sStep, pref, yF, yT, epsMin, out byI, out byS, out aBy);
        if (!ok1 || !ok2) fails.Add(I18n.T("The bottom moment exceeds the section strength: increase the thickness."));
        // base top mesh (minimum) and zones of additional bars
        int btx, bty; double bts, btys, aa, ab;
        Layer(0, asMinTop, 0, t, cover, fc, fy, code, sMax, sMin, sStep, pref, xF, xT, epsMin, out btx, out bts, out aa);
        Layer(0, asMinTop, RcBars.D(btx), t, cover, fc, fy, code, sMax, sMin, sStep, pref, yF, yT, epsMin, out bty, out btys, out ab);
        double aTopBx = RcBars.A(btx) * 1000.0 / bts, aTopBy = RcBars.A(bty) * 1000.0 / btys;
        var zones = new List<SlabZone>();
        double dTx = t - cover - RcBars.D(btx) / 2.0, dTy = t - cover - RcBars.D(btx) - RcBars.D(bty) / 2.0;
        bool topOk = true;
        var topReqX = new double[n]; var topReqY = new double[n];
        for (int i = 0; i < n; i++)
        {
            bool fx, fyy;
            topReqX[i] = AsFlex(dem[i].TopX, dTx, fc, fy, code.PhiFlex, code.Beta1(fc), epsMin, out fx);
            topReqY[i] = AsFlex(dem[i].TopY, dTy, fc, fy, code.PhiFlex, code.Beta1(fc), epsMin, out fyy);
            if (!fx || !fyy) topOk = false;
        }
        if (!topOk) fails.Add(I18n.T("The top moment exceeds the section strength: increase the thickness."));
        for (int dir = 0; dir < 2; dir++)
        {
            double aBase = dir == 0 ? aTopBx : aTopBy;
            for (int i = 0; i < n; i++)
            {
                double req = dir == 0 ? topReqX[i] : topReqY[i];
                if (req <= aBase * 1.0001) continue;
                int zi; double zs;
                Choose(req - aBase, sMax, sMin, sStep, pref, dir == 0 ? xF : yF, dir == 0 ? xT : yT, out zi, out zs);
                zones.Add(new SlabZone { X = p.Bx0[i], Y = p.By0[i], W = p.Bx1[i] - p.Bx0[i], H = p.By1[i] - p.By0[i], Idx = zi, S = zs, Dir = dir });
            }
        }
        int maxZones = (int)DsgCfg.Get("SlabMaxZones");
        zones = Merge(zones);
        if (zones.Count > maxZones)
        {
            for (int dir = 0; dir < 2; dir++)
            {
                SlabZone hv = null;
                foreach (var z in zones) if (z.Dir == dir && (hv == null || RcBars.A(z.Idx) / z.S > RcBars.A(hv.Idx) / hv.S)) hv = z;
                if (hv == null) continue;
                foreach (var z in zones) if (z.Dir == dir) { z.Idx = hv.Idx; z.S = hv.S; }
            }
            zones = Merge(zones);
            if (zones.Count > maxZones) warn.Add(Tx.F("The top reinforcement has {0} zones, above the limit of {1}.", zones.Count, maxZones));
        }

        // ---- one-way shear (elements touching columns are skipped when configured)
        double dMin = t - cover - RcBars.D(bxI) - RcBars.D(byI) / 2.0;
        double vcap = phiV * 0.17 * lam * Math.Sqrt(fc) * dMin;      // kN/m
        double vMax = 0; string cVm = ""; int iV = -1;
        for (int i = 0; i < n; i++)
        {
            if (skipSup && dem[i].Support) continue;
            if (dem[i].V > vMax) { vMax = dem[i].V; cVm = dem[i].CV; iV = i; }
        }

        // ---- punching at the columns
        var punch = new List<RcCheck>();
        if (DsgCfg.GetInt("SlabPunch") != 0 && cols.Count > 0)
        {
            double dP = t - cover - (RcBars.D(bxI) + RcBars.D(byI)) / 2.0;
            var best = new RcCheck[1];
            foreach (var c in cols)
            {
                if (!(c.C1 > 0) || !(c.C2 > 0)) { warn.Add(Tx.F("The column at node {0} has no section size: punching not checked.", c.Node)); continue; }
                int nEl = c.Els.Count;
                double b0, alphaS, jc;
                double a1 = c.C1 * 1000.0 + dP, a2 = c.C2 * 1000.0 + dP;
                if (nEl >= 4) { b0 = 2.0 * (a1 + a2); alphaS = 40.0; }
                else if (nEl >= 2) { b0 = 2.0 * (c.C1 * 1000.0 + dP / 2.0) + a2; alphaS = 30.0; }
                else { b0 = (c.C1 * 1000.0 + dP / 2.0) + (c.C2 * 1000.0 + dP / 2.0); alphaS = 20.0; }
                jc = dP * Math.Pow(a1, 3) / 6.0 + a1 * Math.Pow(dP, 3) / 6.0 + dP * a2 * a1 * a1 / 2.0;
                double beta = Math.Max(c.C1, c.C2) / Math.Min(c.C1, c.C2);
                double vcP = Math.Min(Math.Min(0.33, 0.17 * (1.0 + 2.0 / beta)), 0.083 * (alphaS * dP / b0 + 2.0)) * lam * Math.Sqrt(fc);
                double gv = 1.0 - 1.0 / (1.0 + 2.0 / 3.0 * Math.Sqrt(a1 / a2));
                foreach (var lc in ctx.Ult)
                {
                    double vz = 0, mgx = 0, mgy = 0; bool got = false;
                    for (int q = 0; q < c.Els.Count; q++)
                    {
                        var ai = p.Els[c.Els[q]];
                        double[] fz, mx, my;
                        if (!src.NodalForces(ai, lc.ID, out fz, out mx, out my)) continue;
                        got = true;
                        int k = c.Idx[q] >= 0 ? NodeIndex(ai, c.Node) : 0;
                        vz += fz[k] * ai.Ez[2];
                        mgx += mx[k] * ai.Ex[0] + my[k] * ai.Ey[0];
                        mgy += mx[k] * ai.Ex[1] + my[k] * ai.Ey[1];
                    }
                    if (!got) continue;
                    double vu = Math.Abs(vz) * 1000.0, mu = Math.Sqrt(mgx * mgx + mgy * mgy) * 1e6;
                    double stress = vu / (b0 * dP) + gv * mu * (a1 / 2.0) / jc;
                    var ck = RcCheck.Make(Tx.F("Punching at node {0}", c.Node), lc.Name, nEl >= 4 ? I18n.T("Interior column") : (nEl >= 2 ? I18n.T("Edge column") : I18n.T("Corner column")),
                        stress, phiV * vcP, "MPa");
                    if (best[0] == null || ck.Ratio > best[0].Ratio) best[0] = ck;
                    if (ck.Ratio > 1.0001 && !punch.Exists(x => x.Name == ck.Name)) punch.Add(ck);
                }
            }
            if (punch.Count == 0 && best[0] != null) punch.Add(best[0]);
        }

        // ---- checks, report, detail
        var checks = new List<RcCheck>();
        string nameBx = I18n.T("Bottom, direction 1"), nameBy = I18n.T("Bottom, direction 2"), nameTx = I18n.T("Top, direction 1"), nameTy = I18n.T("Top, direction 2");
        checks.Add(RcCheck.Make(nameBx, cBx, Loc(p, iBx), aBx / 100.0, RcBars.A(bxI) * 10.0 / bxS, "cm2/m"));
        checks.Add(RcCheck.Make(nameBy, cBy, Loc(p, iBy), aBy / 100.0, RcBars.A(byI) * 10.0 / byS, "cm2/m"));
        // top: worst element, provided = base mesh + the zone bars that cover it
        RcCheck wt = null;
        for (int i = 0; i < n; i++)
            for (int dir = 0; dir < 2; dir++)
            {
                double req = dir == 0 ? topReqX[i] : topReqY[i];
                if (req <= 1e-9) continue;
                double prov = dir == 0 ? aTopBx : aTopBy;
                double cx = (p.Bx0[i] + p.Bx1[i]) / 2.0, cy = (p.By0[i] + p.By1[i]) / 2.0;
                foreach (var z in zones)
                    if (z.Dir == dir && cx >= z.X - 1e-6 && cx <= z.X + z.W + 1e-6 && cy >= z.Y - 1e-6 && cy <= z.Y + z.H + 1e-6) prov += RcBars.A(z.Idx) * 1000.0 / z.S;
                var ck = RcCheck.Make(dir == 0 ? nameTx : nameTy, dir == 0 ? dem[i].CTopX : dem[i].CTopY, Loc(p, i), req / 100.0, prov / 100.0, "cm2/m");
                if (wt == null || ck.Ratio > wt.Ratio) wt = ck;
            }
        if (wt != null) checks.Add(wt);
        checks.Add(RcCheck.Make(I18n.T("One-way shear per meter"), cVm, iV >= 0 ? Loc(p, iV) : "", vMax, vcap, "kN/m"));
        checks.Add(RcCheck.Make(I18n.T("Minimum thickness"), "", "", DsgCfg.Get("SlabMinThickness"), t, "mm"));
        checks.AddRange(punch);

        var r0 = new RcElementResult { KindCode = DsgKind.Slab, Kind = DsgKind.Name(DsgKind.Slab), Id = p.Id, Label = label, Z = p.Z };
        r0.Section = Tx.F("t {0} mm", RcFmt.N(t, 0));
        r0.Checks = checks; r0.Warnings = warn;
        double ratio = 0; RcCheck worst = null;
        foreach (var c in checks) if (c.Ratio > ratio) { ratio = c.Ratio; worst = c; }
        r0.Ratio = ratio; r0.Ok = ratio <= 1.0001 && fails.Count == 0;
        if (!r0.Ok) r0.FailText = fails.Count > 0 ? fails[0] : worst.Name;
        double zTopMax = 0;
        foreach (var z in zones) zTopMax = Math.Max(zTopMax, RcBars.A(z.Idx) / z.S);
        r0.Summary = Tx.F("t {0} cm: bottom {1} @ {2}/{3}, top {4} @ {5}/{6}", Cm(t), RcBars.Name(bxI), Cm(bxS), Cm(byS), RcBars.Name(btx), Cm(bts), Cm(btys))
            + (zones.Count > 0 ? Tx.F(" + {0} zone(s)", zones.Count) : "");
        var sb = new StringBuilder();
        sb.AppendLine(label + "  " + r0.Section + "  " + I18n.T("Elevation") + " " + RcFmt.N(p.Z, 2) + " m  f'c " + RcFmt.N(fc, 1) + " MPa  fy " + RcFmt.N(fy, 0) + " MPa");
        sb.AppendLine(I18n.T("Areas") + ": " + n + "   " + I18n.T("Columns") + ": " + cols.Count);
        sb.AppendLine(I18n.T("Bottom") + ": " + RcBars.Name(bxI) + " @" + RcFmt.N(bxS, 0) + " / " + RcBars.Name(byI) + " @" + RcFmt.N(byS, 0));
        sb.AppendLine(I18n.T("Top") + ": " + RcBars.Name(btx) + " @" + RcFmt.N(bts, 0) + " / " + RcBars.Name(bty) + " @" + RcFmt.N(btys, 0));
        sb.AppendLine(I18n.T("Zones of additional top bars") + ": " + zones.Count);
        sb.AppendLine();
        sb.Append(RcChecks.Table(checks));
        foreach (var w in warn) sb.AppendLine(I18n.T("NOTE: ") + w);
        r0.Report = sb.ToString();

        var kv = new Kv();
        kv.Put("z", p.Z).PutList("pts", p.Outline);
        kv.Put("t", p.T).Put("cover", cover / 1000.0).Put("fc", fc * 1000.0).Put("fy", fy * 1000.0);
        kv.Put("bxIdx", bxI).Put("bxS", bxS / 1000.0).Put("byIdx", byI).Put("byS", byS / 1000.0);
        kv.Put("txIdx", btx).Put("txS", bts / 1000.0).Put("tyIdx", bty).Put("tyS", btys / 1000.0);
        kv.Put("ang", asg.Angle).Put("lb", label).Put("x0", p.Outline.Count > 0 ? p.Outline[0] : 0.0).Put("y0", p.Outline.Count > 1 ? p.Outline[1] : 0.0).Put("z0", p.Z);
        var zl = new List<double>();
        foreach (var z in zones) { zl.Add(z.X); zl.Add(z.Y); zl.Add(z.W); zl.Add(z.H); zl.Add(z.Idx); zl.Add(z.S / 1000.0); zl.Add(z.Dir); }
        kv.PutList("tsup", zl);
        r0.DetailTag = "slab"; r0.Dkv = kv;
        return r0;
    }

    static string Loc(SlabPanel p, int i)
    {
        return Tx.F("x {0} y {1} m", RcFmt.N((p.Bx0[i] + p.Bx1[i]) / 2.0, 2), RcFmt.N((p.By0[i] + p.By1[i]) / 2.0, 2));
    }

    static int NodeIndex(AreaInfo ai, int node)
    {
        if (ai.A.Node1 == node) return 0;
        if (ai.A.Node2 == node) return 1;
        if (ai.A.Node3 == node) return 2;
        return 3;
    }

    // Merges zones with the same bars and direction that touch along a full side
    static List<SlabZone> Merge(List<SlabZone> zs)
    {
        double tol = 1e-4;
        bool changed = true;
        var l = new List<SlabZone>(zs);
        while (changed)
        {
            changed = false;
            l.Sort((a, b) =>
            {
                int c = a.Dir.CompareTo(b.Dir); if (c != 0) return c;
                c = a.Idx.CompareTo(b.Idx); if (c != 0) return c;
                c = a.S.CompareTo(b.S); if (c != 0) return c;
                c = a.Y.CompareTo(b.Y); if (c != 0) return c;
                return a.X.CompareTo(b.X);
            });
            for (int i = 0; i < l.Count && !changed; i++)
                for (int j = i + 1; j < l.Count && !changed; j++)
                {
                    var a = l[i]; var b = l[j];
                    if (a.Dir != b.Dir || a.Idx != b.Idx || Math.Abs(a.S - b.S) > 1e-9) continue;
                    if (Math.Abs(a.Y - b.Y) < tol && Math.Abs(a.H - b.H) < tol && Math.Abs(a.X + a.W - b.X) < tol) { a.W += b.W; l.RemoveAt(j); changed = true; }
                    else if (Math.Abs(a.X - b.X) < tol && Math.Abs(a.W - b.W) < tol && Math.Abs(a.Y + a.H - b.Y) < tol) { a.H += b.H; l.RemoveAt(j); changed = true; }
                }
        }
        return l;
    }

    // Columns that support the panel: vertical bars with an end at a node of the panel (section size in m)
    static List<Col> Columns(ModelDB m, SlabPanel p)
    {
        var res = new List<Col>();
        var byNode = new Dictionary<int, Col>();
        double ltol = DsgCfg.Get("AreaLevelTol");
        foreach (var b in m.bars)
        {
            var n1 = m.nodes.FindByID(b.startNode); var n2 = m.nodes.FindByID(b.endNode);
            if (n1 == null || n2 == null) continue;
            double dx = n2.X - n1.X, dy = n2.Y - n1.Y, dz = n2.Z - n1.Z;
            if (Math.Abs(dz) <= Math.Sqrt(dx * dx + dy * dy)) continue;      // not vertical
            var sec = m.sections.FindByID(b.SectionID);
            for (int e = 0; e < 2; e++)
            {
                var nd = e == 0 ? n1 : n2;
                if (Math.Abs(nd.Z - p.Z) > ltol + p.T) continue;
                Col c;
                if (!byNode.TryGetValue(nd.ID, out c)) { c = new Col { Node = nd.ID }; byNode[nd.ID] = c; }
                if (sec != null && c.C1 <= 0) { c.C1 = Math.Max(sec.h, sec.b); c.C2 = Math.Min(sec.h, sec.b); }
            }
        }
        foreach (var kvp in byNode)
        {
            var c = kvp.Value;
            for (int i = 0; i < p.Els.Count; i++)
            {
                var a = p.Els[i].A;
                if (a.Node1 == c.Node || a.Node2 == c.Node || a.Node3 == c.Node || a.Node4 == c.Node) { c.Els.Add(i); c.Idx.Add(i); }
            }
            if (c.Els.Count > 0) res.Add(c);
        }
        return res;
    }
}
