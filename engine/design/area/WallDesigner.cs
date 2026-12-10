using System.Text;
namespace CEF;

// Strain compatibility of a wall section in its plane (rectangle Lw x T with discrete vertical bars). N, mm, MPa.
public sealed class WallSection
{
    public double Lw, T, Fc, Fy, B1, Ast;
    public double[] X, A;               // position of each bar from the left edge [mm], area [mm2]
    public RcCode Code;

    public void Point(double c, out double phiP, out double phiM)
    {
        double a = Math.Min(B1 * c, Lw);
        double cc = 0.85 * Fc * a * T;
        double p = cc, m = cc * (Lw / 2.0 - a / 2.0), dmax = 0;
        for (int i = 0; i < X.Length; i++)
        {
            double d = Lw - X[i];
            if (d > dmax) dmax = d;
            double fs = RcCode.Es * 0.003 * (c - d) / c;
            if (fs > Fy) fs = Fy; else if (fs < -Fy) fs = -Fy;
            if (d <= a) fs -= 0.85 * Fc;
            double f = fs * A[i];
            p += f; m += f * (Lw / 2.0 - d);
        }
        double epsT = 0.003 * (dmax - c) / c;
        double phi = Code.PhiFromStrain(epsT, Fy, false);
        phiP = phi * p; phiM = phi * m;
    }

    // Design moment strength [N-mm] for an axial force pu [N, compression positive]; -1 when the axial force alone exceeds the section
    public double PhiMn(double pu)
    {
        double pmax = 0.80 * Code.PhiTied * (0.85 * Fc * (T * Lw - Ast) + Fy * Ast);
        if (pu > pmax) return -1.0;
        double lo = 1e-4 * Lw, hi = 100.0 * Lw, pp, mm;
        Point(lo, out pp, out mm);
        if (pu < pp) return -1.0;
        for (int it = 0; it < 50; it++)
        {
            double mid = 0.5 * (lo + hi);
            Point(mid, out pp, out mm);
            if (pp < pu) lo = mid; else hi = mid;
        }
        Point(hi, out pp, out mm);
        return Math.Max(mm, 0.0);
    }
}

// Mesh option: bar catalog index and spacing [mm]
public sealed class WallMesh
{
    public int Idx; public double S; public double Rho;
}

public static class WallDesigner
{
    public static List<RcElementResult> RunAll(DsgContext ctx)
    {
        var res = new List<RcElementResult>();
        var m = ctx.M;
        var asg = AreaAsg.All(m);
        if (asg.Count == 0) return res;
        var walls = new List<AreaInfo>();
        foreach (var a in m.areas)
        {
            AreaAsg g;
            if (!asg.TryGetValue(a.ID, out g)) continue;
            var ai = AreaInfo.Build(m, a, g);
            if (ai.Kind == DsgKind.Wall) walls.Add(ai);
            else if (ai.Kind == 0)
                res.Add(RcElementResult.Skip(g.Kind == 2 ? DsgKind.Slab : DsgKind.Wall, a.ID, I18n.T("Area") + " " + a.ID, ai.Omit));
        }
        if (walls.Count == 0) return res;
        var src = new ShellSource(m);
        int method = DsgCfg.GetInt("AreaRecovery");
        foreach (var p in WallPier.Group(ctx, walls))
        {
            try { res.Add(Design(ctx, src, method, p)); }
            catch (Exception ex)
            {
                var r = RcElementResult.Skip(DsgKind.Wall, p.Id, I18n.T("Wall") + " " + p.Id, ex.Message);
                r.Skipped = false; r.Ok = false; r.FailText = ex.Message; r.Ratio = double.NaN;
                res.Add(r);
            }
        }
        return res;
    }

    // ------------------------------------------------------------------ section builders
    static WallSection Section(WallPier p, RcCode code, double fc, double fy, double cover, WallMesh vm, int cur, double dbH,
        int bN, int bIdx, double bLen)
    {
        double lw = p.Lw * 1000.0, t = p.T * 1000.0;
        double dbV = RcBars.D(vm.Idx), av = RcBars.A(vm.Idx) * cur;
        double e = cover + dbH + dbV / 2.0;
        var xs = new List<double>(); var ar = new List<double>();
        int n = Math.Max(2, (int)Math.Floor((lw - 2.0 * e) / vm.S) + 1);
        for (int i = 0; i < n; i++) { xs.Add(e + (lw - 2.0 * e) * i / (n - 1)); ar.Add(av); }
        if (bN > 0)
        {
            double ab = RcBars.A(bIdx);
            int cols = (bN + 1) / 2, rem = bN;
            for (int k = 0; k < cols; k++)
            {
                int cnt = Math.Min(2, rem); rem -= cnt;
                double x = cols > 1 ? e + (bLen - 2.0 * e) * k / (cols - 1) : e;
                xs.Add(x); ar.Add(ab * cnt);
                xs.Add(lw - x); ar.Add(ab * cnt);
            }
        }
        var s = new WallSection { Lw = lw, T = t, Fc = fc, Fy = fy, B1 = code.Beta1(fc), Code = code, X = xs.ToArray(), A = ar.ToArray() };
        foreach (double v in ar) s.Ast += v;
        return s;
    }

    // C.14.3: the lower minimum ratios apply to bars up to #5 (16 mm) with fy >= 420 MPa
    static bool LargeBar(int idx, double fy)
    {
        return RcBars.D(idx) > 16.0 || fy < 420.0;
    }

    // Bar and spacing options ordered by steel per meter
    static List<WallMesh> MeshOptions(int idxFrom, int idxTo, double sMax, double sMin, double sStep, double rhoReq, double rhoReqLarge, double fy, int cur, double t)
    {
        var l = new List<WallMesh>();
        for (int i = Math.Max(0, idxFrom); i <= Math.Min(idxTo, RcBars.Count - 1); i++)
            for (double s = sMax; s >= sMin - 1e-9; s -= sStep)
            {
                double rho = RcBars.A(i) * cur / (s * t);
                double req = LargeBar(i, fy) ? Math.Max(rhoReq, rhoReqLarge) : rhoReq;   // C.14.3.2 / C.14.3.3: minimum ratio depends on the bar
                if (rho + 1e-12 < req) continue;
                l.Add(new WallMesh { Idx = i, S = s, Rho = rho });
            }
        l.Sort((a, b) => a.Rho.CompareTo(b.Rho));
        return l;
    }

    // Design moment per meter [kN-m/m] of one layer of bars (As per meter), single or double curtain
    static double OopCap(double asM, double dMm, double fc, double fy, double phi)
    {
        double a = asM * fy / (0.85 * fc * 1000.0);
        return phi * asM * fy * (dMm - a / 2.0) / 1e6;
    }

    static WallMesh Pick(List<WallMesh> opts, double pref)
    {
        foreach (var o in opts) if (o.S >= pref - 1e-9) return o;
        return opts.Count > 0 ? opts[opts.Count - 1] : null;
    }

    // ------------------------------------------------------------------ design of a pier
    static RcElementResult Design(DsgContext ctx, ShellSource src, int method, WallPier p)
    {
        bool retry;
        var r = DesignCore(ctx, src, method, p, 0.0, out retry);
        // C.9.3.4(a): phi = 0.60 for shear when the nominal shear strength is below the shear associated with the nominal flexural strength
        if (retry) r = DesignCore(ctx, src, method, p, 0.60, out retry);
        return r;
    }

    static RcElementResult DesignCore(DsgContext ctx, ShellSource src, int method, WallPier p, double phiShearOverride, out bool retry60)
    {
        retry60 = false;
        var code = ctx.Code;
        string label = I18n.T("Wall") + " " + p.Id;
        var asg = p.Asg ?? new AreaAsg();
        double fcMpa = asg.fc > 0 ? asg.fc / 1000.0 : p.Areas[0].Fc / 1000.0;
        if (!(fcMpa > 1.0)) fcMpa = DsgCfg.Get("FcDefault");
        double fy = asg.FyMPa, cover = asg.CoverMm(true);
        double t = p.T * 1000.0, lw = p.Lw * 1000.0, hw = p.Hw * 1000.0;
        double lam = DsgCfg.Get("Lambda"), phiV = phiShearOverride > 0 ? phiShearOverride : code.PhiShear;
        var warn = new List<string>();
        if (lw < 2.0 * t) warn.Add(I18n.T("The pier is short: it behaves as a column, check it with the column design."));
        double moopV, moopH; string cV, cH;
        var all = p.Demands(ctx, src, method, out moopV, out moopH, out cV, out cH);
        if (all.Count == 0) return Skipped(p, label, I18n.T("The strength combinations have no results for the wall."));
        double acv = t * lw, rtn = Math.Sqrt(fcMpa);
        double vu = 0; WallDemand vd = all[0];
        foreach (var d in all) if (d.V * 1000.0 > vu) { vu = d.V * 1000.0; vd = d; }
        double sigMax = 0; foreach (var d in all) if (d.Sigma > sigMax) sigMax = d.Sigma;
        double ratioHL = lw > 0 ? hw / lw : 0;
        double aLow = DsgCfg.Get("WallAlphaCLow"), aHigh = DsgCfg.Get("WallAlphaCHigh");
        double alphaC = ratioHL <= 1.5 ? aLow : (ratioHL >= 2.0 ? aHigh : aLow + (aHigh - aLow) * (ratioHL - 1.5) / 0.5);
        double vc = alphaC * lam * rtn * acv;
        double vnMax = DsgCfg.Get("WallVnMax") * rtn * acv;
        bool des = asg.Ductility >= 2;
        double vSmall = 0.083 * lam * rtn * acv;                           // C.21.9.2.1: Vu above this value requires rho >= 0.0025 in DES walls
        double vTwo = DsgCfg.Get("WallTwoCurtainV") * lam * rtn * acv;     // C.21.9.2.3 / C.14.3.4: two curtains above this value
        double rhoSh = DsgCfg.Get("WallRhoShear");
        double rhoLmin = DsgCfg.Get("WallRhoLMin"), rhoTmin = DsgCfg.Get("WallRhoTMin");               // bars up to #5 with fy >= 420 MPa
        double rhoLminBig = DsgCfg.Get("WallRhoLMinBig"), rhoTminBig = DsgCfg.Get("WallRhoTMinBig");   // other bars
        if (des && vu > vSmall)
        {
            rhoLmin = Math.Max(rhoLmin, rhoSh); rhoTmin = Math.Max(rhoTmin, rhoSh);
            rhoLminBig = Math.Max(rhoLminBig, rhoSh); rhoTminBig = Math.Max(rhoTminBig, rhoSh);
        }
        int cur = asg.Curtains;
        if (cur == 0) cur = (t > DsgCfg.Get("WallTwoCurtainT") || vu > vTwo) ? 2 : 1;
        double sStep = DsgCfg.Get("AreaSpacingStep"), sMin = DsgCfg.Get("AreaMinSpacing");
        double sMax = Math.Min(Math.Min(DsgCfg.Get("AreaMaxSpacing"), 450.0), DsgCfg.Get("WallMaxSpacingT") * t);
        double pref = DsgCfg.Get("WallPreferSpacing");
        int bFrom = (int)DsgCfg.Get("WallBarMinIdx"), bTo = (int)DsgCfg.Get("WallBarMaxIdx");
        bool oop = DsgCfg.GetInt("WallOop") != 0;
        string fail = "";

        // shear: horizontal ratio
        double rhoT = rhoTmin, rhoTbig = rhoTminBig;
        if (vu / phiV > vnMax) fail = I18n.T("The shear exceeds the maximum strength of the section.");
        double rhoShear = (vu / phiV - vc) / (fy * acv);
        rhoT = Math.Max(rhoT, rhoShear);
        rhoTbig = Math.Max(rhoTbig, rhoShear);
        double rhoL = rhoLmin, rhoLbig = rhoLminBig;
        if (ratioHL <= DsgCfg.Get("WallRhoLEqualT")) { rhoL = Math.Max(rhoL, rhoT); rhoLbig = Math.Max(rhoLbig, rhoTbig); }

        // horizontal mesh (also covers the horizontal out-of-plane bending)
        int hIdxF = asg.BarIdx2 >= 0 ? asg.BarIdx2 : bFrom, hIdxT = asg.BarIdx2 >= 0 ? asg.BarIdx2 : bTo;
        var hOpts = MeshOptions(hIdxF, hIdxT, sMax, sMin, sStep, rhoT, rhoTbig, fy, cur, t);
        if (oop)
        {
            var ok = new List<WallMesh>();
            foreach (var o in hOpts)
            {
                double asM = RcBars.A(o.Idx) * 1000.0 / o.S;
                double dh = cur == 2 ? t - cover - RcBars.D(o.Idx) / 2.0 : t / 2.0;
                if (OopCap(asM, dh, fcMpa, fy, code.PhiFlex) >= moopH) ok.Add(o);
            }
            if (ok.Count > 0) hOpts = ok;
        }
        var hm = Pick(hOpts, pref);
        if (hm == null) { hm = new WallMesh { Idx = Math.Max(0, hIdxT), S = sMin, Rho = RcBars.A(hIdxT) * cur / (sMin * t) }; fail = fail.Length > 0 ? fail : I18n.T("No horizontal mesh satisfies the shear: increase the thickness."); }
        double dbH = RcBars.D(hm.Idx);

        // vertical mesh + boundary bars (flexure and compression in the plane, vertical out-of-plane bending)
        var gov = WallPier.Governing(all, (int)DsgCfg.Get("WallMaxDemands"));
        int vIdxF = asg.BarIdx >= 0 ? asg.BarIdx : bFrom, vIdxT = asg.BarIdx >= 0 ? asg.BarIdx : bTo;
        var vOpts = MeshOptions(vIdxF, vIdxT, sMax, sMin, sStep, rhoL, rhoLbig, fy, cur, t);
        bool beNeeded = asg.Boundary == 1 || (asg.Boundary == 0 && sigMax > DsgCfg.Get("WallBEStress") * fcMpa);
        bool beAllowed = asg.Boundary != 2;
        double bLen = Math.Min(Math.Max(DsgCfg.Get("WallBEMinLen"), DsgCfg.Get("WallBELenFactor") * lw), lw / 3.0);
        var cands = new List<KeyValuePair<double, int[]>>();   // total steel mm2 -> {mesh index, bar idx, n}
        for (int i = 0; i < vOpts.Count; i++)
        {
            var vo = vOpts[i];
            double meshAs = vo.Rho * t * lw;
            if (!beNeeded) cands.Add(new KeyValuePair<double, int[]>(meshAs, new[] { i, 0, 0 }));
            if (!beAllowed) continue;
            int bMin = (int)DsgCfg.Get("WallBEBarMinIdx"), bMax = (int)DsgCfg.Get("WallBEBarMaxIdx"), nMax = (int)DsgCfg.Get("WallBEMaxN");
            for (int bi = bMin; bi <= Math.Min(bMax, RcBars.Count - 1); bi++)
                for (int n = 2; n <= nMax; n += 2)
                {
                    int cols = (n + 1) / 2;
                    if (cols > 1 && (bLen - 2.0 * cover) / (cols - 1) < DsgCfg.Get("WallBEMinSpacingDb") * RcBars.D(bi)) continue;
                    cands.Add(new KeyValuePair<double, int[]>(meshAs + 2.0 * n * RcBars.A(bi), new[] { i, bi, n }));
                }
        }
        cands.Sort((a, b) => a.Key.CompareTo(b.Key));
        WallSection sec = null; WallMesh vm = null; int bIdxSel = 0, bNSel = 0;
        foreach (var c in cands)
        {
            var vo = vOpts[c.Value[0]];
            if (oop)
            {
                double asM = RcBars.A(vo.Idx) * 1000.0 / vo.S;
                double dv = cur == 2 ? t - cover - dbH - RcBars.D(vo.Idx) / 2.0 : t / 2.0;
                if (OopCap(asM, dv, fcMpa, fy, code.PhiFlex) < moopV) continue;
            }
            var s = Section(p, code, fcMpa, fy, cover, vo, cur, dbH, c.Value[2], c.Value[1], bLen);
            bool pass = true;
            foreach (var d in gov)
            {
                double cap = s.PhiMn(d.P * 1000.0) / 1e6;
                if (cap < 0 || d.M > cap + 1e-9) { pass = false; break; }
            }
            if (pass) { sec = s; vm = vo; bIdxSel = c.Value[1]; bNSel = c.Value[2]; break; }
        }
        if (sec == null)
        {
            // nothing passes: report with the heaviest option
            if (cands.Count == 0) return Skipped(p, label, I18n.T("No reinforcement option is available: check the bar limits in the settings."));
            var last = cands[cands.Count - 1];
            vm = vOpts[last.Value[0]]; bIdxSel = last.Value[1]; bNSel = last.Value[2];
            sec = Section(p, code, fcMpa, fy, cover, vm, cur, dbH, bNSel, bIdxSel, bLen);
            if (fail.Length == 0) fail = I18n.T("The axial-moment demand exceeds the section strength: increase the thickness or the length.");
        }
        // boundary details
        double tieS = 0; int tieIdx = (int)DsgCfg.Get("WallBETieIdx");
        if (bNSel > 0) tieS = Math.Floor(Math.Min(6.0 * RcBars.D(bIdxSel), DsgCfg.Get("WallBETieMaxS")) / 5.0) * 5.0;
        double bLenOut = bNSel > 0 ? bLen : 0.0;

        // C.9.3.4(a): compare the nominal shear strength with the shear associated with the nominal flexural strength
        double vnProv = Math.Min(vnMax, vc + hm.Rho * fy * acv);
        double vmn = 0.0;
        if (asg.Ductility >= 1)
        {
            double phiMnV = sec.PhiMn(vd.P * 1000.0) / 1e6;
            if (vd.M > 1e-9 && phiMnV > 0 && code.PhiFlex > 0) vmn = vu * (phiMnV / code.PhiFlex) / vd.M;
            if (phiShearOverride <= 0 && vmn > 0 && vnProv < vmn) retry60 = true;
        }
        if (phiShearOverride > 0)
            warn.Add(Tx.F("Shear strength reduction factor {0} (C.9.3.4a): the nominal shear strength is below the shear associated with the nominal flexural strength.", RcFmt.N(phiV, 2)));

        // ------------------------------------------------------------ checks and report
        var checks = new List<RcCheck>();
        double worstR = -1; WallDemand wd = gov[0]; double wCap = 0;
        foreach (var d in all)
        {
            double cap = sec.PhiMn(d.P * 1000.0) / 1e6;
            double r = cap > 1e-9 ? d.M / cap : (d.M > 1e-9 || cap < 0 ? 1e9 : 0.0);
            if (r > worstR) { worstR = r; wd = d; wCap = Math.Max(cap, 0.0); }
        }
        string loc = Tx.F("Level {0} m", RcFmt.N(wd.Z, 2));
        checks.Add(RcCheck.Make(I18n.T("Axial-moment in the plane"), wd.Combo, loc, wd.M, wCap, "kN-m"));
        checks.Add(RcCheck.Make(I18n.T("Shear in the plane"), vd.Combo, Tx.F("Level {0} m", RcFmt.N(vd.Z, 2)), vu / 1000.0,
            phiV * vnProv / 1000.0, "kN"));
        checks.Add(RcCheck.Make(I18n.T("Shear section limit"), vd.Combo, Tx.F("Level {0} m", RcFmt.N(vd.Z, 2)), vu / 1000.0, phiV * vnMax / 1000.0, "kN"));
        if (oop)
        {
            double asV = RcBars.A(vm.Idx) * 1000.0 / vm.S, asHh = RcBars.A(hm.Idx) * 1000.0 / hm.S;
            double dV = cur == 2 ? t - cover - dbH - RcBars.D(vm.Idx) / 2.0 : t / 2.0, dH = cur == 2 ? t - cover - RcBars.D(hm.Idx) / 2.0 : t / 2.0;
            checks.Add(RcCheck.Make(I18n.T("Out-of-plane bending, vertical bars"), cV, loc, moopV, OopCap(asV, dV, fcMpa, fy, code.PhiFlex), "kN-m"));
            checks.Add(RcCheck.Make(I18n.T("Out-of-plane bending, horizontal bars"), cH, loc, moopH, OopCap(asHh, dH, fcMpa, fy, code.PhiFlex), "kN-m"));
        }
        checks.Add(RcCheck.Make(I18n.T("Vertical reinforcement ratio"), "", "", LargeBar(vm.Idx, fy) ? rhoLbig : rhoL, vm.Rho, ""));
        checks.Add(RcCheck.Make(I18n.T("Horizontal reinforcement ratio"), "", "", LargeBar(hm.Idx, fy) ? rhoTbig : rhoT, hm.Rho, ""));

        var r0 = new RcElementResult { KindCode = DsgKind.Wall, Kind = DsgKind.Name(DsgKind.Wall), Id = p.Id, Label = label, Z = p.Zmin };
        r0.Section = Tx.F("{0} x {1} mm", RcFmt.N(t, 0), RcFmt.N(lw, 0));
        r0.Checks = checks; r0.Warnings = warn;
        double ratio = 0; RcCheck worst = null;
        foreach (var c in checks) if (c.Ratio > ratio) { ratio = c.Ratio; worst = c; }
        r0.Ratio = ratio; r0.Ok = ratio <= 1.0001 && fail.Length == 0;
        if (!r0.Ok) r0.FailText = fail.Length > 0 ? fail : worst.Name;
        string v1 = RcBars.Name(vm.Idx) + " @" + RcFmt.N(vm.S, 0), h1 = RcBars.Name(hm.Idx) + " @" + RcFmt.N(hm.S, 0);
        r0.Summary = Tx.F("{0} curtain(s) V {1} H {2}", cur, v1, h1) + (bNSel > 0 ? Tx.F(" + {0} {1} each end", bNSel, RcBars.Name(bIdxSel)) : "");
        var sb = new StringBuilder();
        sb.AppendLine(label + "  " + r0.Section + "  hw " + RcFmt.N(hw, 0) + " mm  f'c " + RcFmt.N(fcMpa, 1) + " MPa  fy " + RcFmt.N(fy, 0) + " MPa");
        sb.AppendLine(I18n.T("Areas") + ": " + p.Areas.Count + "   hw/lw: " + RcFmt.N(ratioHL, 2) + "   " + I18n.T("Curtains") + ": " + cur);
        sb.AppendLine(I18n.T("Vertical") + ": " + v1 + "   " + I18n.T("Horizontal") + ": " + h1);
        if (bNSel > 0) sb.AppendLine(I18n.T("Boundary elements") + ": " + bNSel + " " + RcBars.Name(bIdxSel) + " x " + RcFmt.N(bLenOut, 0) + " mm, " + I18n.T("ties") + " " + RcBars.Name(tieIdx) + " @" + RcFmt.N(tieS, 0));
        sb.AppendLine();
        sb.Append(RcChecks.Table(checks));
        foreach (var w in warn) sb.AppendLine(I18n.T("NOTE: ") + w);
        r0.Report = sb.ToString();

        double x0, y0, x1, y1; p.Axis(out x0, out y0, out x1, out y1);
        var kv = new Kv();
        kv.Put("x0", x0).Put("y0", y0).Put("z0", p.Zmin).Put("x1", x1).Put("y1", y1).Put("z1", p.Zmax).Put("lb", label);
        kv.Put("t", p.T).Put("cover", cover / 1000.0).Put("fc", fcMpa * 1000.0).Put("fy", fy * 1000.0);
        kv.Put("vIdx", vm.Idx).Put("vS", vm.S / 1000.0).Put("vLay", cur).Put("hIdx", hm.Idx).Put("hS", hm.S / 1000.0);
        kv.Put("bLen", bLenOut / 1000.0).Put("bN", bNSel).Put("bIdx", bNSel > 0 ? bIdxSel : 0).Put("bStirIdx", bNSel > 0 ? tieIdx : 0).Put("bStirS", tieS / 1000.0);
        kv.Put("pier", label).Put("hw", p.Hw).Put("lw", p.Lw).Put("duct", asg.Ductility);
        r0.DetailTag = "wall"; r0.Dkv = kv;
        return r0;
    }

    static RcElementResult Skipped(WallPier p, string label, string reason)
    {
        return RcElementResult.Skip(DsgKind.Wall, p.Id, label, reason);
    }
}
