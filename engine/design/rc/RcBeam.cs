using System.Text;
namespace CEF;

// Forces of ONE combination along a member, already projected on the bending plane being designed.
// Arrays are sorted by X. "L" values are the left (i-) side of each station, "R" the right (j+) side.
public sealed class RcStationSet
{
    public string Name = "";
    public double[] X = new double[0];     // m
    public double[] ML = new double[0], MR = new double[0];   // kN-m
    public double[] VL = new double[0], VR = new double[0];   // kN
    public double[] NL = new double[0], NR = new double[0];   // kN, compression POSITIVE

    static double Interp(double[] x, double[] right, double[] left, double q)
    {
        int n = x.Length;
        if (n == 0) return 0.0;
        if (q <= x[0]) return right[0];
        if (q >= x[n - 1]) return left[n - 1];
        for (int k = 0; k < n - 1; k++)
        {
            if (q <= x[k + 1])
            {
                double x0 = x[k], x1 = x[k + 1];
                if (x1 - x0 < 1e-12) return left[k + 1];
                return right[k] + (left[k + 1] - right[k]) * (q - x0) / (x1 - x0);
            }
        }
        return left[n - 1];
    }
    public double MAt(double q) { return 0.5 * (Interp(X, MR, ML, q) + Interp(X, ML, MR, q)); }
    public double VAt(double q) { return Interp(X, VR, VL, q); }
    public double NAt(double q) { return 0.5 * (Interp(X, NR, NL, q) + Interp(X, NL, NR, q)); }

    public double MaxAbsV(double xa, double xb)
    {
        double xAt;
        return MaxAbsVAt(xa, xb, out xAt);
    }
    // Largest |V| in [xa, xb] and the abscissa where it occurs
    public double MaxAbsVAt(double xa, double xb, out double xAt)
    {
        double m = Math.Abs(VAt(xa)); xAt = xa;
        double t = Math.Abs(VAt(xb));
        if (t > m) { m = t; xAt = xb; }
        for (int k = 0; k < X.Length; k++)
        {
            if (X[k] > xa && X[k] < xb)
            {
                double v = Math.Max(Math.Abs(VL[k]), Math.Abs(VR[k]));
                if (v > m) { m = v; xAt = X[k]; }
            }
        }
        return m;
    }
    public List<double> Samples(double xa, double xb)
    {
        var l = new List<double>();
        l.Add(xa); l.Add(xb);
        for (int k = 0; k < X.Length; k++) if (X[k] > xa && X[k] < xb) l.Add(X[k]);
        return l;
    }
}

public sealed class RcBeamInput
{
    public double Bw, H;            // mm: width and total depth in the bending plane
    public double Fc, Fy;           // MPa
    public double Cover;            // mm, clear cover to the stirrup
    public int StirIdx = 0;
    public int LongIdx = -1;        // -1 = automatic
    public RcDuctility Duct = RcDuctility.DMI;
    public double L;                // m, member length (axis to axis, may be several bars)
    public double SupportWL = 400;  // mm, width of the support at the left end (along the member)
    public double SupportWR = 400;  // mm, width of the support at the right end
    public bool PosBottom = true;
    public List<RcStationSet> Cases = new List<RcStationSet>();
    public Func<double, string> Locate;   // member abscissa [m] -> readable place (bar / node), optional
}

public sealed class RcBeamZone
{
    public string Name = "";
    public double Mpos, Mneg, Vu;                 // demands: kN-m, kN-m, kN
    public string MposCase = "", MnegCase = "", VuCase = "";
    public double MposX, MnegX, VuX;              // abscissa where each demand occurs [m]
    public double AsBotReq, AsTopReq;             // mm2
    public double AsBotProv, AsTopProv;           // mm2
    public double PhiMnBot, PhiMnTop, PhiVn;      // capacities: kN-m, kN-m, kN
    public double RatioBot, RatioTop, RatioV;
    public double S;                              // adopted stirrup spacing, mm
}

public sealed class RcBeamResult
{
    public RcBeamInput Input;
    public RcBeamZone[] Zones = new RcBeamZone[3];
    public double D;                               // effective depth used, mm
    public int N1, I1, N2, I2, N3, I3;             // bottom continuous / top continuous / extra top bars at each support
    public int LayersBot = 1, LayersTop = 1;
    public double Lb;                              // m, length of the extra top bars measured from the support
    public int StirIdx;
    public double S1, S2, ZoneLen;                 // mm, mm, m
    public double[] MnTop = new double[2], MnBot = new double[2];   // nominal moment strength at the left / right end [kN-m]
    public double Ratio;                           // governing ratio
    public bool Ok;
    public List<RcCheck> Checks = new List<RcCheck>();
    public List<string> Warnings = new List<string>();
    public string Report = "";
}

public static class RcBeamDesign
{
    internal struct Flex { public double As, AsComp; public bool Ok; }

    internal static Flex FlexureAs(RcCode code, double muKNm, double bw, double d, double dp, double fc, double fy)
    {
        var r = new Flex();
        r.Ok = true;
        double asMin = Math.Max(0.25 * Math.Sqrt(fc) / fy, 1.4 / fy) * bw * d;
        double b1 = code.Beta1(fc);
        double et = code.EtLimit(fy);
        double cmax = RcCode.Ecu / (RcCode.Ecu + et) * d;
        double amax = b1 * cmax;
        double mnMax = 0.85 * fc * bw * amax * (d - amax / 2.0);
        double mReq = Math.Abs(muKNm) * 1e6 / code.PhiFlex;
        if (mReq <= mnMax)
        {
            double rn = mReq / (bw * d * d);
            double arg = 1.0 - 2.0 * rn / (0.85 * fc);
            if (arg < 0) arg = 0;
            double rho = 0.85 * fc / fy * (1.0 - Math.Sqrt(arg));
            r.As = Math.Max(rho * bw * d, asMin);
            r.AsComp = 0;
        }
        else
        {
            double m2 = mReq - mnMax;
            double fsp = Math.Min(fy, RcCode.Es * RcCode.Ecu * (cmax - dp) / cmax);
            if (fsp <= 0 || d - dp <= 0) { r.Ok = false; r.As = 0; return r; }
            r.AsComp = m2 / (fsp * (d - dp));
            r.As = 0.85 * fc * bw * amax / fy + r.AsComp * fsp / fy;
            if (r.As + r.AsComp > 0.04 * bw * d * 1.25) r.Ok = false;
        }
        return r;
    }

    // Number of bars of diameter db that fit in one layer
    static int MaxPerLayer(double bw, double cover, double dt, double db)
    {
        double clear = Math.Max(25.0, db);
        int n = (int)Math.Floor((bw - 2.0 * (cover + dt) + clear) / (db + clear));
        return Math.Max(n, 2);
    }

    // Selects bar size and count for a required area. Returns number of layers (1 or 2+).
    static void PickBars(double areaReq, int minN, int fixedIdx, double bw, double cover, double dt,
        out int n, out int idx, out int layers)
    {
        int lo = fixedIdx >= 0 ? fixedIdx : DsgCfg.GetInt("BeamBarMinIdx");
        int hi = fixedIdx >= 0 ? fixedIdx : DsgCfg.GetInt("BeamBarMaxIdx");
        lo = RcBars.Clamp(lo); hi = Math.Max(lo, RcBars.Clamp(hi));
        n = minN; idx = hi; layers = 1;
        for (int i = lo; i <= hi; i++)
        {
            int cnt = Math.Max(minN, (int)Math.Ceiling(areaReq / RcBars.A(i) - 1e-9));
            int nmax = MaxPerLayer(bw, cover, dt, RcBars.D(i));
            if (cnt <= nmax) { n = cnt; idx = i; layers = 1; return; }
        }
        idx = hi;
        n = Math.Max(minN, (int)Math.Ceiling(areaReq / RcBars.A(idx) - 1e-9));
        int nm = MaxPerLayer(bw, cover, dt, RcBars.D(idx));
        layers = (int)Math.Ceiling((double)n / nm);
    }

    static double Mpr(double as_, double bw, double d, double fc, double fy)
    {
        double al = DsgCfg.Get("JointAlphaDES");
        double a = al * as_ * fy / (0.85 * fc * bw);
        return al * as_ * fy * (d - a / 2.0) * 1e-6; // kN-m
    }

    // Development length of a standard 90-degree hook [mm] (NSR-10 C.12.5 / ACI 25.4.3)
    public static double HookLd(double fy, double fc, double db)
    {
        return Math.Max(Math.Max(0.24 * fy * db / Math.Sqrt(fc), 8.0 * db), 150.0);
    }

    static string Loc(RcBeamInput inp, double x)
    {
        return inp.Locate != null ? inp.Locate(x) : "x = " + RcFmt.N(x, 2) + " m";
    }

    public static RcBeamResult Run(RcBeamInput inp, RcCode code)
    {
        var r = new RcBeamResult();
        r.Input = inp;
        r.StirIdx = inp.StirIdx;
        for (int z = 0; z < 3; z++) r.Zones[z] = new RcBeamZone();
        r.Zones[0].Name = I18n.T("Left support"); r.Zones[1].Name = I18n.T("Midspan"); r.Zones[2].Name = I18n.T("Right support");
        double L = inp.L;
        if (L <= 0 || inp.Bw <= 0 || inp.H <= 0) { string g = I18n.T("Invalid geometry."); r.Warnings.Add(g); r.Report = g; return r; }
        if (inp.Cases.Count == 0) { string g = I18n.T("No results for the selected combinations."); r.Warnings.Add(g); r.Report = g; return r; }

        double sgn = inp.PosBottom ? 1.0 : -1.0;
        double dt = RcBars.D(inp.StirIdx);
        double dbGuess = inp.LongIdx >= 0 ? RcBars.D(inp.LongIdx) : 19.1;
        double dp = inp.Cover + dt + dbGuess / 2.0;
        double d = inp.H - dp;
        if (d <= 50) { string g = I18n.T("Insufficient effective depth (check the cover)."); r.Warnings.Add(g); r.Report = g; return r; }

        double wL = Math.Max(0.0, inp.SupportWL) / 1000.0, wR = Math.Max(0.0, inp.SupportWR) / 1000.0;
        double ln = Math.Max(0.1, L - 0.5 * (wL + wR));
        double fL = Math.Min(0.5 * wL, 0.2 * L), fR = Math.Min(0.5 * wR, 0.2 * L);   // support faces
        double[] zx0 = { fL, 0.25 * L, 0.75 * L };
        double[] zx1 = { 0.25 * L, 0.75 * L, L - fR };

        // ---- demands (moments at the support faces)
        foreach (var c in inp.Cases)
        {
            for (int z = 0; z < 3; z++)
            {
                var zn = r.Zones[z];
                foreach (double x in c.Samples(zx0[z], zx1[z]))
                {
                    double m = sgn * c.MAt(x);
                    if (m > zn.Mpos) { zn.Mpos = m; zn.MposCase = c.Name; zn.MposX = x; }
                    if (-m > zn.Mneg) { zn.Mneg = -m; zn.MnegCase = c.Name; zn.MnegX = x; }
                }
            }
        }

        double fyt = Math.Min(inp.Fy, DsgCfg.Get("TieFyMax"));
        double av = 2.0 * RcBars.A(inp.StirIdx);
        double[] asBot = new double[3], asTop = new double[3], asBotC = new double[3], asTopC = new double[3];
        bool[] insBot = new bool[3], insTop = new bool[3];
        int pass = 0;
        int n1 = 2, i1 = 1, n2 = 2, i2 = 1, n3 = 0, i3 = 1, lay1 = 1, lay2 = 1;
        while (true)
        {
            for (int z = 0; z < 3; z++)
            {
                Flex fb = FlexureAs(code, r.Zones[z].Mpos, inp.Bw, d, dp, inp.Fc, inp.Fy);
                Flex ft = FlexureAs(code, r.Zones[z].Mneg, inp.Bw, d, dp, inp.Fc, inp.Fy);
                insBot[z] = !fb.Ok; insTop[z] = !ft.Ok;
                asBot[z] = fb.As; asTop[z] = ft.As; asBotC[z] = fb.AsComp; asTopC[z] = ft.AsComp;
            }
            // ductility rules (NSR-10 C.21.3.4 / C.21.5.2)
            if (inp.Duct != RcDuctility.DMI)
            {
                double f = inp.Duct == RcDuctility.DES ? 0.5 : 1.0 / 3.0;
                asBot[0] = Math.Max(asBot[0], f * asTop[0]);
                asBot[2] = Math.Max(asBot[2], f * asTop[2]);
                double fa = inp.Duct == RcDuctility.DES ? 0.25 : 0.2;
                double mx = Math.Max(Math.Max(asTop[0], asTop[2]), Math.Max(asBot[0], asBot[2]));
                for (int z = 0; z < 3; z++)
                {
                    asBot[z] = Math.Max(asBot[z], fa * mx);
                    asTop[z] = Math.Max(asTop[z], fa * mx);
                }
            }
            double botMax = Math.Max(asBot[0], Math.Max(asBot[1], asBot[2]));
            double topEnd = Math.Max(asTop[0], asTop[2]);
            double topCont = Math.Max(asTop[1], 0.25 * topEnd);
            PickBars(botMax, 2, inp.LongIdx, inp.Bw, inp.Cover, dt, out n1, out i1, out lay1);
            PickBars(topCont, 2, inp.LongIdx, inp.Bw, inp.Cover, dt, out n2, out i2, out lay2);
            double extra = topEnd - n2 * RcBars.A(i2);
            n3 = 0; i3 = i2;
            if (extra > 1e-6)
            {
                int fixedIdx = inp.LongIdx >= 0 ? inp.LongIdx : i2;
                n3 = (int)Math.Ceiling(extra / RcBars.A(fixedIdx) - 1e-9);
                i3 = fixedIdx;
                int nmax = MaxPerLayer(inp.Bw, inp.Cover, dt, RcBars.D(i3));
                if (n2 + n3 > nmax && inp.LongIdx < 0 && i3 < 5)
                {
                    // try a bigger size for the extra bars
                    for (int k = i3 + 1; k <= 6; k++)
                    {
                        int cnt = (int)Math.Ceiling(extra / RcBars.A(k) - 1e-9);
                        if (n2 + cnt <= MaxPerLayer(inp.Bw, inp.Cover, dt, RcBars.D(k))) { i3 = k; n3 = cnt; break; }
                    }
                }
                double dbMax = Math.Max(RcBars.D(i2), RcBars.D(i3));
                int nm = MaxPerLayer(inp.Bw, inp.Cover, dt, dbMax);
                lay2 = (int)Math.Ceiling((double)(n2 + n3) / nm);
            }
            if (pass == 0 && (lay1 > 1 || lay2 > 1))
            {
                double dbL = Math.Max(RcBars.D(i1), Math.Max(RcBars.D(i2), RcBars.D(i3)));
                double dbRef = dbGuess;
                d = d - (dbL + Math.Max(25.0, dbL)) / 2.0 - (dbL - dbRef) / 2.0;
                dp = dp + (dbL - dbRef) / 2.0;
                pass = 1;
                continue;
            }
            break;
        }
        r.D = d; r.N1 = n1; r.I1 = i1; r.N2 = n2; r.I2 = i2; r.N3 = n3; r.I3 = i3;
        r.LayersBot = lay1; r.LayersTop = lay2;
        if (lay1 > 2 || lay2 > 2) r.Warnings.Add(I18n.T("More than 2 layers of longitudinal reinforcement are required."));

        // ---- provided steel and flexural checks
        double aB = n1 * RcBars.A(i1), a2 = n2 * RcBars.A(i2), a3 = n3 * RcBars.A(i3);
        double asLim = 0.02 * inp.Bw * d;
        for (int z = 0; z < 3; z++)
        {
            var zn = r.Zones[z];
            zn.AsBotReq = asBot[z]; zn.AsTopReq = asTop[z];
            zn.AsBotProv = aB;
            zn.AsTopProv = a2 + (z == 1 ? 0.0 : a3);
            double phi, phiL;
            double cb = RcMath.FlexCapacity(code, zn.AsBotProv, zn.AsTopProv, inp.Bw, d, dp, inp.Fc, inp.Fy, out phi);
            double ct = RcMath.FlexCapacity(code, zn.AsTopProv, zn.AsBotProv, inp.Bw, d, dp, inp.Fc, inp.Fy, out phi);
            double cLim = RcMath.FlexCapacity(code, asLim, asLim, inp.Bw, d, dp, inp.Fc, inp.Fy, out phiL);
            zn.PhiMnBot = cb; zn.PhiMnTop = ct;
            string nm = zn.Name;
            double capB = insBot[z] ? Math.Min(cb, cLim) : cb, capT = insTop[z] ? Math.Min(ct, cLim) : ct;
            r.Checks.Add(RcCheck.Make(I18n.T("Positive bending (bottom tension) - ") + nm + (insBot[z] ? I18n.T(" (section insufficient)") : ""),
                zn.MposCase, Loc(inp, zn.MposX), zn.Mpos, capB, "kN·m"));
            r.Checks.Add(RcCheck.Make(I18n.T("Negative bending (top tension) - ") + nm + (insTop[z] ? I18n.T(" (section insufficient)") : ""),
                zn.MnegCase, Loc(inp, zn.MnegX), zn.Mneg, capT, "kN·m"));
            zn.RatioBot = cb > 0 ? zn.Mpos / cb : 0;
            zn.RatioTop = ct > 0 ? zn.Mneg / ct : 0;
        }
        // nominal strength at the ends (for the strong column - weak beam check)
        for (int e = 0; e < 2; e++)
        {
            var zn = r.Zones[e == 0 ? 0 : 2];
            double ph;
            double mt = RcMath.FlexCapacity(code, zn.AsTopProv, zn.AsBotProv, inp.Bw, d, dp, inp.Fc, inp.Fy, out ph);
            r.MnTop[e] = ph > 0 ? mt / ph : mt;
            double mb = RcMath.FlexCapacity(code, zn.AsBotProv, zn.AsTopProv, inp.Bw, d, dp, inp.Fc, inp.Fy, out ph);
            r.MnBot[e] = ph > 0 ? mb / ph : mb;
        }
        // extra top bars: length from the support axis (NSR-10 C.12.10.3: beyond the cut-off point by d or 12 db)
        double dbT = RcBars.D(i3);
        r.Lb = n3 > 0 ? 0.25 * L + Math.Max(d, 12.0 * dbT) / 1000.0 : 0.0;

        // ---- shear
        double dm = d / 1000.0;
        double xeL = Math.Min(fL + dm, 0.25 * L), xeR = Math.Min(fR + dm, 0.25 * L);
        double[] vu = new double[3], vx = new double[3];
        string[] vc0 = { "", "", "" };
        foreach (var c in inp.Cases)
        {
            double xa;
            double v0 = c.MaxAbsVAt(xeL, 0.25 * L, out xa); if (v0 > vu[0]) { vu[0] = v0; vx[0] = xa; vc0[0] = c.Name; }
            double v1 = c.MaxAbsVAt(0.25 * L, 0.75 * L, out xa); if (v1 > vu[1]) { vu[1] = v1; vx[1] = xa; vc0[1] = c.Name; }
            double v2 = c.MaxAbsVAt(0.75 * L, L - xeR, out xa); if (v2 > vu[2]) { vu[2] = v2; vx[2] = xa; vc0[2] = c.Name; }
        }
        // Capacity shear: gravity shear + shear that develops with the moments at both ends.
        // DES: probable moments Mpr (1.25 fy, C.21.5.4.1). DMO: nominal moments Mn (C.21.3.3.1a).
        double veSway = 0.0, vGrav = 0.0;
        string veTag = "";
        if (inp.Duct != RcDuctility.DMI)
        {
            foreach (var c in inp.Cases)
                vGrav = Math.Max(vGrav, Math.Abs(c.VAt(0.0) - c.VAt(L)) / 2.0);   // simple-span shear of the case: half of the load on the span
            double mTL, mBL, mTR, mBR;
            if (inp.Duct == RcDuctility.DES)
            {
                mTL = Mpr(r.Zones[0].AsTopProv, inp.Bw, d, inp.Fc, inp.Fy);
                mBL = Mpr(r.Zones[0].AsBotProv, inp.Bw, d, inp.Fc, inp.Fy);
                mTR = Mpr(r.Zones[2].AsTopProv, inp.Bw, d, inp.Fc, inp.Fy);
                mBR = Mpr(r.Zones[2].AsBotProv, inp.Bw, d, inp.Fc, inp.Fy);
                veTag = "Ve (Vg + ΣMpr/ln)";
            }
            else
            {
                mTL = r.MnTop[0]; mBL = r.MnBot[0]; mTR = r.MnTop[1]; mBR = r.MnBot[1];
                veTag = "Ve (Vg + ΣMn/ln)";
            }
            veSway = vGrav + Math.Max((mTL + mBR) / ln, (mBL + mTR) / ln);
            r.Warnings.Add(inp.Duct == RcDuctility.DES
                ? I18n.T("Capacity shear (C.21.5.4): Ve = Vg + sum Mpr / ln with Mpr from 1.25 fy; Vg is the largest simple-span shear of the design combinations.")
                : I18n.T("Capacity shear (C.21.3.3): Ve = Vg + sum Mn / ln with the nominal moments of the provided steel; Vg is the largest simple-span shear of the design combinations."));
        }
        bool ignoreVc = inp.Duct == RcDuctility.DES;
        double[] vd = { Math.Max(vu[0], veSway), vu[1], Math.Max(vu[2], veSway) };
        double[] sz = new double[3];
        for (int z = 0; z < 3; z++)
        {
            var zn = r.Zones[z];
            double vc; bool ok;
            bool isVe = z != 1 && veSway > vu[z];
            double s = RcMath.ShearSpacing(code, vd[z], inp.Fc, fyt, inp.Bw, d, av, 0.0, inp.Bw * inp.H, ignoreVc && z != 1, out vc, out ok);
            if (!ok)
            {
                double vsReq = vd[z] / code.PhiShear - vc;
                double vsMax = 0.66 * Math.Sqrt(inp.Fc) * inp.Bw * d / 1000.0;
                r.Checks.Add(RcCheck.Make(I18n.T("Shear section limit Vs ≤ 0.66 sqrt(f'c) bw d - ") + zn.Name,
                    isVe ? veTag : vc0[z], Loc(inp, vx[z]), vsReq, vsMax, "kN"));
            }
            if (inp.Duct != RcDuctility.DMI && z != 1)
            {
                double dbMin = Math.Min(RcBars.D(i1), Math.Min(RcBars.D(i2), RcBars.D(i3)));
                double sMaxConf = inp.Duct == RcDuctility.DES
                    ? Math.Min(Math.Min(d / 4.0, 6.0 * dbMin), 150.0)                                   // C.21.5.3.2
                    : Math.Min(Math.Min(d / 4.0, 8.0 * dbMin), Math.Min(24.0 * dt, 300.0));              // C.21.3.4.2
                s = Math.Min(s, Math.Floor(sMaxConf / 5.0) * 5.0);
            }
            if (s < 50)
            {
                r.Warnings.Add(I18n.T("Stirrup spacing < 50 mm at ") + zn.Name + I18n.T(": increase the stirrup diameter or the section."));
                s = 50;
            }
            sz[z] = s;
            zn.Vu = vd[z]; zn.VuCase = isVe ? veTag : vc0[z]; zn.VuX = vx[z];
            zn.S = s;
            double vcP = ignoreVc && z != 1 ? 0.0 : code.Vc(inp.Fc, inp.Bw, d, 0.0, inp.Bw * inp.H);
            double vsP = Math.Min(av * fyt * d / s / 1000.0, 0.66 * Math.Sqrt(inp.Fc) * inp.Bw * d / 1000.0);
            zn.PhiVn = code.PhiShear * (vcP + vsP);
            zn.RatioV = vd[z] / zn.PhiVn;
            r.Checks.Add(RcCheck.Make(I18n.T("Shear - ") + zn.Name, zn.VuCase, Loc(inp, vx[z]), vd[z], zn.PhiVn, "kN"));
        }
        r.S1 = Math.Min(sz[0], sz[2]);
        r.S2 = sz[1];
        r.ZoneLen = Math.Max(2.0 * inp.H / 1000.0, 0.25 * L);

        // ---- anchorage of the bars in the end supports (standard 90-degree hook, NSR-10 C.12.5)
        double dbAnc = Math.Max(RcBars.D(i1), Math.Max(RcBars.D(i2), n3 > 0 ? RcBars.D(i3) : 0.0));
        double ldh = HookLd(inp.Fy, inp.Fc, dbAnc);
        r.Checks.Add(RcCheck.Make(I18n.T("Hook anchorage in the left support"), "", Loc(inp, 0.0), ldh, Math.Max(0.0, inp.SupportWL - inp.Cover), "mm"));
        r.Checks.Add(RcCheck.Make(I18n.T("Hook anchorage in the right support"), "", Loc(inp, L), ldh, Math.Max(0.0, inp.SupportWR - inp.Cover), "mm"));

        // ---- other code requirements
        if (inp.Duct == RcDuctility.DES)
        {
            double asMaxProv = Math.Max(aB, a2 + a3);
            r.Checks.Add(RcCheck.Make(I18n.T("DES: reinforcement ratio ≤ 0.025 (C.21.5.2.1)"), "", I18n.T("end sections"), asMaxProv / (inp.Bw * d), 0.025, ""));
            r.Checks.Add(RcCheck.Make(I18n.T("DES: width ≥ 250 mm (C.21.5.1.3)"), "", "", 250.0, inp.Bw, "mm"));
            r.Checks.Add(RcCheck.Make(I18n.T("DES: bw/h ≥ 0.3 (C.21.5.1.3)"), "", "", 0.3, inp.Bw / inp.H, ""));
            r.Checks.Add(RcCheck.Make(I18n.T("DES: clear span ≥ 4d (C.21.5.1.2)"), "", "", 4.0 * d, ln * 1000.0, "mm"));
        }
        double hMin = L * 1000.0 / 21.0 * (0.4 + inp.Fy / 700.0);
        if (inp.H < hMin)
            r.Warnings.Add(Tx.F("Depth h of {0} mm is below L/21 ({1} mm, C.9.5(a), both ends continuous): verify deflections.", RcFmt.N(inp.H, 0), RcFmt.N(hMin, 0)));
        r.Warnings.Add(I18n.T("Design moments are taken at the support faces; the nodes of the model are at the member axes."));

        double mxr = 0; bool allOk = true;
        foreach (var ck in r.Checks) { mxr = Math.Max(mxr, ck.Ratio); if (!ck.Ok) allOk = false; }
        r.Ratio = mxr;
        r.Ok = allOk;
        r.Report = BuildReport(r, code);
        return r;
    }

    static string BuildReport(RcBeamResult r, RcCode code)
    {
        var inp = r.Input;
        var sb = new StringBuilder();
        sb.AppendLine(I18n.T("BEAM  -  ") + code.Name);
        sb.AppendLine("bw = " + RcFmt.N(inp.Bw, 0) + " mm, h = " + RcFmt.N(inp.H, 0) + " mm, d = " + RcFmt.N(r.D, 0) + " mm, L = " + RcFmt.N(inp.L, 2) + " m ("
            + I18n.T("axis to axis") + "), " + I18n.T("supports ") + RcFmt.N(inp.SupportWL, 0) + " / " + RcFmt.N(inp.SupportWR, 0) + " mm");
        sb.AppendLine("f'c = " + RcFmt.N(inp.Fc, 1) + " MPa, fy = " + RcFmt.N(inp.Fy, 0) + " MPa, " + I18n.T("cover") + " = " + RcFmt.N(inp.Cover, 0) + " mm, " + I18n.T("ductility") + " = " + inp.Duct);
        var names = new List<string>();
        foreach (var c in inp.Cases) names.Add(c.Name);
        sb.AppendLine(I18n.T("Combinations evaluated (") + inp.Cases.Count + "): " + (names.Count <= 8 ? string.Join(", ", names) : string.Join(", ", names.GetRange(0, 8)) + "..."));
        string fl = RcChecks.Failures(r.Checks);
        sb.AppendLine();
        if (fl.Length > 0) { sb.AppendLine(fl.Replace("\\n", "\n")); }
        else sb.AppendLine(I18n.T("All the checks pass.") + "\n");
        sb.AppendLine(I18n.T("Zone          Mu+[kN-m] Mu-[kN-m]  As bot req/prov [cm2]  As top req/prov [cm2]  Vu[kN]  s[mm]"));
        foreach (var z in r.Zones)
        {
            sb.AppendLine(z.Name.PadRight(13) + RcFmt.N(z.Mpos, 1).PadLeft(9) + RcFmt.N(z.Mneg, 1).PadLeft(10) + "  "
                + (RcFmt.N(z.AsBotReq / 100, 2) + " / " + RcFmt.N(z.AsBotProv / 100, 2)).PadLeft(20) + "   "
                + (RcFmt.N(z.AsTopReq / 100, 2) + " / " + RcFmt.N(z.AsTopProv / 100, 2)).PadLeft(20)
                + RcFmt.N(z.Vu, 1).PadLeft(8) + RcFmt.N(z.S, 0).PadLeft(7));
        }
        sb.AppendLine();
        sb.AppendLine(I18n.T("Continuous bottom reinforcement: ") + r.N1 + " " + RcBars.Name(r.I1) + (r.LayersBot > 1 ? " (" + r.LayersBot + I18n.T(" layers)") : ""));
        sb.AppendLine(I18n.T("Continuous top reinforcement: ") + r.N2 + " " + RcBars.Name(r.I2));
        if (r.N3 > 0) sb.AppendLine(I18n.T("Extra top bars at each support: ") + r.N3 + " " + RcBars.Name(r.I3) + ", " + I18n.T("length ") + RcFmt.N(r.Lb, 2) + I18n.T(" m from the support axis") + (r.LayersTop > 1 ? " (" + r.LayersTop + I18n.T(" top layers)") : ""));
        sb.AppendLine(I18n.T("Stirrups ") + RcBars.Name(r.StirIdx) + ": c/" + RcFmt.N(r.S1, 0) + " mm " + I18n.T("over ") + RcFmt.N(r.ZoneLen, 2) + I18n.T(" m at each support, c/") + RcFmt.N(r.S2, 0) + I18n.T(" mm at midspan"));
        sb.AppendLine(I18n.T("Governing demand/capacity ratio: ") + RcFmt.N(Math.Min(r.Ratio, 99.99), 2));
        sb.AppendLine();
        sb.Append(RcChecks.Table(r.Checks));
        foreach (var w in r.Warnings) sb.AppendLine((I18n.T("NOTE: ")) + w);
        return sb.ToString();
    }
}
