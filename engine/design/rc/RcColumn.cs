using System.Text;
namespace CEF;

// One load combination at one station of a column. Pu is COMPRESSION POSITIVE [kN].
public sealed class RcDemand
{
    public string Case = "";
    public double Pu;          // kN
    public double Muy, Muz;    // kN-m: moment about local y (depth H) and about local z (depth B)
    public double Vy, Vz;      // kN
    public string Where = "";  // readable place (bar / node / abscissa) of the station
}

public sealed class RcColumnInput
{
    public double B, H;                 // mm: B along local y, H along local z
    public double Fc, Fy, Cover;        // MPa, MPa, mm (clear cover to the tie)
    public int StirIdx = 0;
    public int LongIdx = -1;
    public RcDuctility Duct = RcDuctility.DMI;
    public double Height;               // m, axis to axis (may be several bars)
    public double Lu;                   // m, clear height used for slenderness (0 = Height)
    public double K = 1.0;
    public List<RcDemand> Demands = new List<RcDemand>();
}

public sealed class RcColumnResult
{
    public RcColumnInput Input;
    public RcCodeKind Code;             // design code used
    public int Nb, Nh, Idx, N;          // bars along B faces, along H faces, size, total
    public double Ast, Rho;
    public double RatioPM, RatioV;
    public string GoverningCase = "";
    public int StirIdx;
    public int LegsY, LegsZ;            // tie legs parallel to local y / local z
    public double SConf, SMid, Lo;      // mm, mm, m
    public double LapMm, EmbMm;         // compression lap and hook embedment [mm]
    public double PhiPnMax;             // kN
    public double Ratio;
    public bool Ok;
    public RcPmCurve CurveY, CurveZ;    // interaction curves of the adopted layout (bending about y / about z)
    public double PuMin;                // smallest factored axial load of all the demands (compression +) [kN]
    public double PuMax;                // largest factored axial load of all the demands (compression +) [kN]
    public double VeY, VeZ;             // capacity shear (DMO: from Mn, DES: from Mpr) for shear along local y / z [kN], 0 in DMI
    public bool FullHeight;             // DMO column that fails the strong column check: confinement over the full height (C.21.3.6.3)
    public List<RcCheck> Checks = new List<RcCheck>();
    public List<string> Warnings = new List<string>();
    public string Report = "";
}

// Uniaxial design interaction curve (phi Pn, phi Mn) of a rectangular section with discrete bars
public sealed class RcPmCurve
{
    public double[] PhiP = new double[0], PhiM = new double[0];   // kN, kN-m
    public double[] NomP = new double[0], NomM = new double[0];   // nominal curve (no phi, no cap), kN, kN-m
    public double P0, PhiPmax;                                      // kN

    // Nominal moment strength Mn [kN-m] at the axial load pu (compression +), i.e. the strength used by C.21-4 and C.21.3.3.2.
    // 0 when pu is outside the range of the curve (above P0 or beyond the pure tension strength).
    public double NominalMomentAt(double pu)
    {
        int n = NomP.Length;
        if (n < 2) return 0.0;
        if (pu >= NomP[0] || pu <= NomP[n - 1]) return 0.0;
        for (int k = 0; k < n - 1; k++)
        {
            if (NomP[k] >= pu && pu > NomP[k + 1])
            {
                double dp = NomP[k] - NomP[k + 1];
                if (dp < 1e-12) return NomM[k];
                double t = (NomP[k] - pu) / dp;
                return NomM[k] + (NomM[k + 1] - NomM[k]) * t;
            }
        }
        return 0.0;
    }

    // Moment capacity [kN-m] at axial load pu (compression +). -1 if pu exceeds the axial limit.
    public double MomentAt(double pu)
    {
        int n = PhiP.Length;
        if (n == 0) return 0.0;
        if (pu > PhiP[0] + 1e-9) return -1.0;
        int k = -1;
        for (int i = 0; i < n; i++) { if (PhiP[i] >= pu) k = i; else break; }
        if (k < 0) return -1.0;
        if (k == n - 1) return PhiM[n - 1];
        double dp = PhiP[k] - PhiP[k + 1];
        if (dp < 1e-12) return PhiM[k];
        double t = (PhiP[k] - pu) / dp;
        return PhiM[k] + (PhiM[k + 1] - PhiM[k]) * t;
    }
}

public static class RcColumnDesign
{
    // Exponent of the biaxial load contour (1.0 = linear, conservative; 1.5 is common for rectangular sections)
    public static double ContourAlpha { get { double a = DsgCfg.Get("ContourAlpha"); return a < 1.0 ? 1.0 : a; } }
    const int Steps = 60;

    // Bar rows of a rectangular section: y of each row measured from the compression face, and the steel area of each row.
    // nb = bars in the extreme rows (parallel to b), nh = number of rows.
    static void BarRows(int nb, int nh, double h, double db, double dp, out double[] rows, out double[] areas)
    {
        double ab = RcBars.AreaOfDb(db);
        rows = new double[nh]; areas = new double[nh];
        for (int j = 0; j < nh; j++)
        {
            rows[j] = nh > 1 ? dp + j * (h - 2.0 * dp) / (nh - 1) : h / 2.0;
            int cnt = (j == 0 || j == nh - 1) ? nb : 2;
            areas[j] = cnt * ab;
        }
    }

    // Axial force [N] and moment about the section centroid [N-mm] at neutral axis depth c (strain compatibility)
    static double PnMn(double[] rows, double[] areas, double b, double h, double fc, double fy, double b1, double c, out double mn)
    {
        double a = Math.Min(b1 * c, h);
        double cc = 0.85 * fc * b * a;
        double pn = cc;
        mn = cc * (h / 2.0 - a / 2.0);
        for (int i = 0; i < rows.Length; i++)
        {
            double eps = RcCode.Ecu * (c - rows[i]) / c;
            double fs = Math.Max(-fy, Math.Min(fy, RcCode.Es * eps));
            double f = fs - (rows[i] < a ? 0.85 * fc : 0.0);
            pn += areas[i] * f;
            mn += areas[i] * f * (h / 2.0 - rows[i]);
        }
        return pn;
    }

    // b = width perpendicular to bending, h = depth in the bending direction.
    // nb = bars in the extreme rows (parallel to b), nh = number of rows.
    public static RcPmCurve BuildCurve(RcCode code, double b, double h, int nb, int nh, double db, double dp, double fc, double fy)
    {
        double[] rows, areas;
        BarRows(nb, nh, h, db, dp, out rows, out areas);
        double ast = 0; foreach (double a in areas) ast += a;
        double ag = b * h;
        double b1 = code.Beta1(fc);
        double p0 = 0.85 * fc * (ag - ast) + fy * ast;
        double phiC = code.PhiTied;
        double phiPmax = 0.80 * phiC * p0;
        var cv = new RcPmCurve();
        cv.P0 = p0 / 1000.0; cv.PhiPmax = phiPmax / 1000.0;

        var pp = new List<double>(); var pm = new List<double>();
        var np = new List<double>(); var nm = new List<double>();
        pp.Add(phiPmax / 1000.0); pm.Add(0.0);
        np.Add(p0 / 1000.0); nm.Add(0.0);
        double cmax = h / b1, cmin = 0.05 * h;
        double dtRow = rows[rows.Length - 1];
        for (int k = 0; k <= Steps; k++)
        {
            double c = cmax + (cmin - cmax) * k / Steps;
            double mn;
            double pn = PnMn(rows, areas, b, h, fc, fy, b1, c, out mn);
            double epsT = RcCode.Ecu * (dtRow - c) / c;
            double phi = code.PhiFromStrain(epsT, fy, false);
            double phiP = Math.Min(phi * pn, phiPmax) / 1000.0;
            double phiM = phi * mn / 1e6;
            if (phiP > pp[pp.Count - 1]) phiP = pp[pp.Count - 1];
            pp.Add(phiP); pm.Add(Math.Max(phiM, 0.0));
            double nomP = Math.Min(pn / 1000.0, np[np.Count - 1]);
            np.Add(nomP); nm.Add(Math.Max(mn / 1e6, 0.0));
        }
        double pt = -code.PhiFlex * ast * fy / 1000.0;
        pp.Add(Math.Min(pt, pp[pp.Count - 1])); pm.Add(0.0);
        np.Add(Math.Min(-ast * fy / 1000.0, np[np.Count - 1])); nm.Add(0.0);
        cv.PhiP = pp.ToArray(); cv.PhiM = pm.ToArray();
        cv.NomP = np.ToArray(); cv.NomM = nm.ToArray();
        return cv;
    }

    // Nominal moment [kN-m] of the section at the axial load puKN (compression +) with steel yield stress fy (no phi).
    // Used with 1.25 fy to get the probable moment Mpr (DES) and with fy to get Mn (DMO).
    public static double MomentAtAxial(RcCode code, double b, double h, int nb, int nh, double db, double dp, double fc, double fy, double puKN)
    {
        double[] rows, areas;
        BarRows(nb, nh, h, db, dp, out rows, out areas);
        double b1 = code.Beta1(fc), mn;
        double target = puKN * 1000.0;
        double lo = 0.02 * h, hi = 4.0 * h;
        double pLo = PnMn(rows, areas, b, h, fc, fy, b1, lo, out mn);
        if (target <= pLo) return Math.Max(0.0, mn / 1e6);
        double pHi = PnMn(rows, areas, b, h, fc, fy, b1, hi, out mn);
        if (target >= pHi) return Math.Max(0.0, mn / 1e6);
        for (int it = 0; it < 60; it++)
        {
            double mid = 0.5 * (lo + hi);
            double pm = PnMn(rows, areas, b, h, fc, fy, b1, mid, out mn);
            if (pm < target) lo = mid; else hi = mid;
        }
        PnMn(rows, areas, b, h, fc, fy, b1, 0.5 * (lo + hi), out mn);
        return Math.Max(0.0, mn / 1e6);
    }

    // Largest nominal moment [kN-m] for the axial loads between puMin and puMax (the capacity shear uses the axial load that gives the largest strength)
    public static double MaxMomentOverRange(RcCode code, double b, double h, int nb, int nh, double db, double dp, double fc, double fy, double puMin, double puMax)
    {
        double best = 0.0;
        const int n = 12;
        for (int k = 0; k <= n; k++)
        {
            double pu = puMin + (puMax - puMin) * k / n;
            best = Math.Max(best, MomentAtAxial(code, b, h, nb, nh, db, dp, fc, fy, pu));
        }
        return best;
    }

    // Load-contour check. Returns the demand/capacity ratio of one demand.
    public static double Ratio(RcPmCurve cy, RcPmCurve cz, double pu, double muy, double muz)
    {
        double capY = cy.MomentAt(pu), capZ = cz.MomentAt(pu);
        if (capY < 0 || capZ < 0) return Math.Max(1.0001, pu / Math.Max(cy.PhiPmax, 1e-9));
        double a = capY > 1e-9 ? Math.Abs(muy) / capY : (Math.Abs(muy) < 1e-9 ? 0.0 : 1e9);
        double bb = capZ > 1e-9 ? Math.Abs(muz) / capZ : (Math.Abs(muz) < 1e-9 ? 0.0 : 1e9);
        double al = ContourAlpha;
        double r = Math.Pow(Math.Pow(a, al) + Math.Pow(bb, al), 1.0 / al);
        // axial-only check against the capped axial strength
        double ra = pu > 0 ? pu / Math.Max(cy.PhiPmax, 1e-9) : 0.0;
        return Math.Max(r, ra);
    }

    // Legs that cross the section for the intermediate bars of one face. nBars = bars along that face (incl. corners)
    static int Crossties(int nBars, double pitch, double db, bool special)
    {
        int inter = Math.Max(0, nBars - 2);
        if (inter == 0) return 0;
        double clear = pitch - db;
        int xt = clear > 150.0 ? inter : inter / 2;
        if (special && 2.0 * pitch > 350.0) xt = inter;
        return xt;
    }

    class Cand { public int Nb, Nh, Idx, N; public double Ast; }

    public static RcColumnResult Run(RcColumnInput inp, RcCode code)
    {
        var r = new RcColumnResult();
        r.Input = inp; r.StirIdx = inp.StirIdx; r.Code = code.Kind;
        if (inp.B <= 0 || inp.H <= 0 || inp.Height <= 0) { string g = I18n.T("Invalid geometry."); r.Warnings.Add(g); r.Report = g; return r; }
        if (inp.Demands.Count == 0) { string g = I18n.T("No results for the selected combinations."); r.Warnings.Add(g); r.Report = g; return r; }

        double dt = RcBars.D(inp.StirIdx);
        double ag = inp.B * inp.H;
        var cands = new List<Cand>();
        int lo = inp.LongIdx >= 0 ? inp.LongIdx : DsgCfg.GetInt("ColBarMinIdx");
        int hi = inp.LongIdx >= 0 ? inp.LongIdx : DsgCfg.GetInt("ColBarMaxIdx");
        lo = RcBars.Clamp(lo); hi = Math.Max(lo, RcBars.Clamp(hi));
        for (int idx = lo; idx <= hi; idx++)
        {
            double db = RcBars.D(idx);
            for (int n = 4; n <= 44; n += 2)
            {
                double bc = inp.B - 2.0 * (inp.Cover + dt) - db, hc = inp.H - 2.0 * (inp.Cover + dt) - db;
                if (bc <= 0 || hc <= 0) continue;
                int inter = (n - 4) / 2;
                int kb = (int)Math.Round(inter * bc / (bc + hc));
                int nb = kb + 2, nh = inter - kb + 2;
                double clB = bc / (nb - 1) - db, clH = hc / (nh - 1) - db;
                double minClear = Math.Max(40.0, 1.5 * db);
                if (clB < minClear || clH < minClear) continue;
                double ast = n * RcBars.A(idx);
                double rho = ast / ag;
                if (rho < code.ColRhoMin - 1e-9 || rho > code.ColRhoMax + 1e-9) continue;
                cands.Add(new Cand { Nb = nb, Nh = nh, Idx = idx, N = n, Ast = ast });
            }
        }
        if (cands.Count == 0)
        {
            string g = I18n.T("No bar layout satisfies the reinforcement ratio and clear spacing: change the section or the bar size.");
            r.Warnings.Add(g);
            r.Report = g;
            r.Ratio = 99.0;
            r.Checks.Add(RcCheck.Make(I18n.T("Feasible bar layout (ratio and spacing)"), "", "", 1.0, 0.0, ""));
            return r;
        }
        cands.Sort((p, q) => p.Ast != q.Ast ? p.Ast.CompareTo(q.Ast) : p.Idx.CompareTo(q.Idx));

        Cand chosen = null; double chosenRatio = 0; string chosenCase = "";
        Cand lastTried = null; double lastRatio = 0; string lastCase = "";
        foreach (var cd in cands)
        {
            double db = RcBars.D(cd.Idx);
            double dp = inp.Cover + dt + db / 2.0;
            RcPmCurve cy = BuildCurve(code, inp.B, inp.H, cd.Nb, cd.Nh, db, dp, inp.Fc, inp.Fy);   // bending about local y: depth H
            RcPmCurve cz = BuildCurve(code, inp.H, inp.B, cd.Nh, cd.Nb, db, dp, inp.Fc, inp.Fy);   // bending about local z: depth B
            double worst = 0; string wc = "";
            foreach (var dm in inp.Demands)
            {
                double rt = Ratio(cy, cz, dm.Pu, dm.Muy, dm.Muz);
                if (rt > worst) { worst = rt; wc = dm.Case; }
            }
            lastTried = cd; lastRatio = worst; lastCase = wc;
            if (worst <= 1.0) { chosen = cd; chosenRatio = worst; chosenCase = wc; r.PhiPnMax = cy.PhiPmax; break; }
        }
        bool pmOk = chosen != null;
        if (!pmOk)
        {
            chosen = lastTried; chosenRatio = lastRatio; chosenCase = lastCase;
            r.Warnings.Add(I18n.T("Section insufficient for axial load and bending with the maximum reinforcement ratio: increase the section or f'c."));
        }
        r.Nb = chosen.Nb; r.Nh = chosen.Nh; r.Idx = chosen.Idx; r.N = chosen.N;
        r.Ast = chosen.Ast; r.Rho = chosen.Ast / ag;
        r.RatioPM = chosenRatio; r.GoverningCase = chosenCase;
        double dbA = RcBars.D(r.Idx), dpA = inp.Cover + dt + dbA / 2.0;
        r.CurveY = BuildCurve(code, inp.B, inp.H, r.Nb, r.Nh, dbA, dpA, inp.Fc, inp.Fy);
        r.CurveZ = BuildCurve(code, inp.H, inp.B, r.Nh, r.Nb, dbA, dpA, inp.Fc, inp.Fy);
        r.PhiPnMax = r.CurveY.PhiPmax;
        RcDemand wPM = inp.Demands[0], wAx = inp.Demands[0]; double wPMr = -1, wAxP = double.MinValue;
        foreach (var dm0 in inp.Demands)
        {
            double rt0 = Ratio(r.CurveY, r.CurveZ, dm0.Pu, dm0.Muy, dm0.Muz);
            if (rt0 > wPMr) { wPMr = rt0; wPM = dm0; }
            if (dm0.Pu > wAxP) { wAxP = dm0.Pu; wAx = dm0; }
        }
        r.RatioPM = wPMr; r.GoverningCase = wPM.Case;
        r.PuMin = double.MaxValue; r.PuMax = double.MinValue;
        foreach (var dm1 in inp.Demands) { r.PuMin = Math.Min(r.PuMin, dm1.Pu); r.PuMax = Math.Max(r.PuMax, dm1.Pu); }

        double dbl = RcBars.D(r.Idx);
        bool special = inp.Duct == RcDuctility.DES;
        bool ductile = inp.Duct != RcDuctility.DMI;
        double bcore = inp.B - 2.0 * (inp.Cover + dt) - dbl, hcore = inp.H - 2.0 * (inp.Cover + dt) - dbl;
        double pitchB = bcore / (r.Nb - 1), pitchH = hcore / (r.Nh - 1);
        int xtB = Crossties(r.Nb, pitchB, dbl, ductile);   // crossties on the faces along B: legs parallel to local z
        int xtH = Crossties(r.Nh, pitchH, dbl, ductile);   // legs parallel to local y
        r.LegsZ = 2 + xtB; r.LegsY = 2 + xtH;
        double at = RcBars.A(inp.StirIdx);
        double fyt = Math.Min(inp.Fy, DsgCfg.Get("TieFyMax"));

        // ---- capacity shear Ve (NSR-10 C.21.3.3.2 DMO from Mn, C.21.6.5.1 DES from Mpr = moment with 1.25 fy), for the axial load that gives the largest strength
        double luM = Math.Max(0.1, inp.Lu > 0 ? inp.Lu : inp.Height);
        double veZ = 0.0, veY = 0.0;
        string veLabel = inp.Duct == RcDuctility.DES ? "Ve (Mpr)" : "Ve (Mn)";
        if (ductile)
        {
            double alphaVe = special ? DsgCfg.Get("JointAlphaDES") : 1.0;
            double mY = MaxMomentOverRange(code, inp.B, inp.H, r.Nb, r.Nh, dbA, dpA, inp.Fc, alphaVe * inp.Fy, r.PuMin, r.PuMax);
            double mZ = MaxMomentOverRange(code, inp.H, inp.B, r.Nh, r.Nb, dbA, dpA, inp.Fc, alphaVe * inp.Fy, r.PuMin, r.PuMax);
            veZ = 2.0 * mY / luM;     // moment about local y gives shear along local z
            veY = 2.0 * mZ / luM;
        }
        r.VeZ = veZ; r.VeY = veY;
        if (ductile)
        {
            r.Warnings.Add(I18n.T("Capacity shear Ve = 2 M / lu with the column strength at both ends; the limit given by the strength of the beams at the joints is not applied (conservative)."));
            if (!special)
                r.Warnings.Add(Tx.F("DMO confinement area: {0} x the DES requirement (parameter ColDmoAshFactor, C.21.3.5.7).", RcFmt.N(Math.Max(0.0, DsgCfg.Get("ColDmoAshFactor")), 2)));
        }
        double pLim = 0.05 * ag * inp.Fc / 1000.0;   // kN, Ag f'c / 20: Vc = 0 in the confinement zone of DES columns below this axial load (C.21.6.5.2)

        // ---- shear (both directions, all demands): spacing required outside (with Vc) and inside (Vc = 0 in DES when Pu < Ag f'c/20) the confinement length
        double sShearMid = 1e9, sShearConf = 1e9;
        foreach (var dm in inp.Demands)
        {
            double nu = Math.Max(0.0, dm.Pu);
            // shear Vz resisted by the web of width B, depth along H, legs parallel to z
            double dz = inp.H - inp.Cover - dt - dbl / 2.0;
            double dy = inp.B - inp.Cover - dt - dbl / 2.0;
            double vzd = ductile ? Math.Max(Math.Abs(dm.Vz), veZ) : Math.Abs(dm.Vz);
            double vyd = ductile ? Math.Max(Math.Abs(dm.Vy), veY) : Math.Abs(dm.Vy);
            double vc; bool ok;
            double s1 = RcMath.ShearSpacing(code, vzd, inp.Fc, fyt, inp.B, dz, r.LegsZ * at, nu, ag, false, out vc, out ok);
            double s2 = RcMath.ShearSpacing(code, vyd, inp.Fc, fyt, inp.H, dy, r.LegsY * at, nu, ag, false, out vc, out ok);
            sShearMid = Math.Min(sShearMid, Math.Min(s1, s2));
            if (special && dm.Pu < pLim)
            {
                s1 = RcMath.ShearSpacing(code, vzd, inp.Fc, fyt, inp.B, dz, r.LegsZ * at, nu, ag, true, out vc, out ok);
                s2 = RcMath.ShearSpacing(code, vyd, inp.Fc, fyt, inp.H, dy, r.LegsY * at, nu, ag, true, out vc, out ok);
            }
            sShearConf = Math.Min(sShearConf, Math.Min(s1, s2));
        }
        double minDim = Math.Min(inp.B, inp.H), maxDim = Math.Max(inp.B, inp.H);
        double sMid = Math.Min(sShearMid, Math.Min(Math.Min(16.0 * dbl, 48.0 * dt), minDim));
        if (special) sMid = Math.Min(sMid, Math.Min(6.0 * dbl, 150.0));     // C.21.6.4.5: outside the confinement length
        sMid = Math.Floor(sMid / 5.0) * 5.0;
        double sConf = Math.Floor(Math.Min(sMid, sShearConf) / 5.0) * 5.0;
        if (ductile)
        {
            double ach = (inp.B - 2.0 * inp.Cover) * (inp.H - 2.0 * inp.Cover);
            double ashFactor = special ? 1.0 : Math.Max(0.0, DsgCfg.Get("ColDmoAshFactor"));
            double kAg = ashFactor * Math.Max(0.3 * (ag / ach - 1.0), 0.09);
            // legs parallel to y confine along the H core dimension and vice versa (equations C.21-5 and C.21-6; in DMO C.21-2 and C.21-3)
            double sAshY = r.LegsY * at * fyt / (kAg * hcore * inp.Fc);
            double sAshZ = r.LegsZ * at * fyt / (kAg * bcore * inp.Fc);
            double sAsh = Math.Floor(Math.Min(sAshY, sAshZ) / 5.0) * 5.0;
            double sLim;
            if (special)
            {
                double hx = Math.Max(bcore / (r.LegsZ - 1), hcore / (r.LegsY - 1));
                double so = Math.Max(100.0, Math.Min(150.0, 100.0 + (350.0 - hx) / 3.0));
                sLim = Math.Min(Math.Min(minDim / 4.0, 6.0 * dbl), so);                                  // C.21.6.4.3
            }
            else
                sLim = Math.Min(Math.Min(8.0 * dbl, 16.0 * dt), Math.Min(minDim / 3.0, 150.0));          // C.21.3.5.6
            sConf = Math.Min(Math.Min(sConf, Math.Floor(sLim / 5.0) * 5.0), sAsh);
            if (inp.Duct == RcDuctility.DMO) sMid = Math.Min(sMid, Math.Floor(2.0 * sConf / 5.0) * 5.0);   // C.21.3.5.11
        }
        if (sConf < 50) { r.Warnings.Add(I18n.T("Tie spacing < 50 mm: increase the tie diameter or the section.")); sConf = 50; }
        if (sMid < 50) sMid = 50;
        r.SConf = sConf; r.SMid = sMid;
        double luMm = luM * 1000.0;
        r.Lo = Math.Max(Math.Max(maxDim, luMm / 6.0), ductile ? (special ? 450.0 : 500.0) : 450.0) / 1000.0;   // C.21.6.4.1 / C.21.3.5.6
        if (r.LegsY > 2 || r.LegsZ > 2)
            r.Warnings.Add(Tx.F("Supplementary crossties are required ({0} parallel to z, {1} parallel to y): the detail does not draw them.", (r.LegsZ - 2), (r.LegsY - 2)));

        // ---- shear with the adopted spacing (confinement zone), per direction, with combination and place
        double dzS = inp.H - inp.Cover - dt - dbl / 2.0, dyS = inp.B - inp.Cover - dt - dbl / 2.0;
        double rvz = 0, rvy = 0, rsec = 0, capVz = 0, capVy = 0, vsReqW = 0, vsMaxW = 1;
        double demVz = 0, demVy = 0;
        string cVz = inp.Demands[0].Case, cVy = cVz, cSec = cVz, wVz = inp.Demands[0].Where, wVy = wVz, wSec = wVz;
        foreach (var dm in inp.Demands)
        {
            double nu = Math.Max(0.0, dm.Pu);
            bool vc0 = special && dm.Pu < pLim;
            double vzd = ductile ? Math.Max(Math.Abs(dm.Vz), veZ) : Math.Abs(dm.Vz);
            double vyd = ductile ? Math.Max(Math.Abs(dm.Vy), veY) : Math.Abs(dm.Vy);
            string lz = ductile && veZ > Math.Abs(dm.Vz) ? veLabel : dm.Case;
            string ly = ductile && veY > Math.Abs(dm.Vy) ? veLabel : dm.Case;
            double vcz = vc0 ? 0.0 : code.Vc(inp.Fc, inp.B, dzS, nu, ag), vcy = vc0 ? 0.0 : code.Vc(inp.Fc, inp.H, dyS, nu, ag);
            double vsMz = 0.66 * Math.Sqrt(inp.Fc) * inp.B * dzS / 1000.0, vsMy = 0.66 * Math.Sqrt(inp.Fc) * inp.H * dyS / 1000.0;
            double vsz = Math.Min(r.LegsZ * at * fyt * dzS / sConf / 1000.0, vsMz);
            double vsy = Math.Min(r.LegsY * at * fyt * dyS / sConf / 1000.0, vsMy);
            double cz1 = code.PhiShear * (vcz + vsz), cy1 = code.PhiShear * (vcy + vsy);
            double qz = vzd / cz1, qy = vyd / cy1;
            if (qz > rvz) { rvz = qz; capVz = cz1; demVz = vzd; cVz = lz; wVz = dm.Where; }
            if (qy > rvy) { rvy = qy; capVy = cy1; demVy = vyd; cVy = ly; wVy = dm.Where; }
            double sz1 = (vzd / code.PhiShear - vcz) / vsMz, sy1 = (vyd / code.PhiShear - vcy) / vsMy;
            if (sz1 > rsec) { rsec = sz1; vsReqW = vzd / code.PhiShear - vcz; vsMaxW = vsMz; cSec = lz; wSec = dm.Where; }
            if (sy1 > rsec) { rsec = sy1; vsReqW = vyd / code.PhiShear - vcy; vsMaxW = vsMy; cSec = ly; wSec = dm.Where; }
        }
        r.RatioV = Math.Max(rvz, rvy);

        // ---- slenderness
        double lu = (inp.Lu > 0 ? inp.Lu : inp.Height) * 1000.0;
        double slY = inp.K * lu / (0.3 * inp.H), slZ = inp.K * lu / (0.3 * inp.B), slMax = Math.Max(slY, slZ);
        if (slMax > 22.0)
            r.Warnings.Add(Tx.F("Slenderness klu/r of {0} > 22: second-order effects are not included; use P-delta analysis or magnify the moments.", RcFmt.N(slMax, 0)));

        // ---- lap and embedment
        r.LapMm = Math.Max(300.0, Math.Ceiling(DsgCfg.Get("ColLapFactor") * inp.Fy * dbl / 50.0) * 50.0);
        double ldh = 0.24 * inp.Fy * dbl / Math.Sqrt(inp.Fc);
        r.EmbMm = Math.Ceiling(Math.Max(Math.Max(ldh, 8.0 * dbl), 150.0) / 50.0) * 50.0;

        // ---- checks
        r.Checks.Add(RcCheck.Make(I18n.T("Axial load + biaxial bending (load contour)"), wPM.Case,
            wPM.Where + " | Pu=" + RcFmt.N(wPM.Pu, 0) + " kN, Muy=" + RcFmt.N(wPM.Muy, 1) + ", Muz=" + RcFmt.N(wPM.Muz, 1) + " kN·m", wPMr, 1.0, "D/C"));
        r.Checks.Add(RcCheck.Make(I18n.T("Maximum axial strength phiPn,max"), wAx.Case, wAx.Where, Math.Max(0.0, wAx.Pu), r.PhiPnMax, "kN"));
        r.Checks.Add(RcCheck.Make(I18n.T("Shear Vz (ties parallel to z)"), cVz, wVz, demVz, capVz, "kN"));
        r.Checks.Add(RcCheck.Make(I18n.T("Shear Vy (ties parallel to y)"), cVy, wVy, demVy, capVy, "kN"));
        r.Checks.Add(RcCheck.Make(I18n.T("Shear section limit Vs ≤ 0.66 sqrt(f'c) bw d"), cSec, wSec, Math.Max(0.0, vsReqW), vsMaxW, "kN"));
        if (special)
        {
            r.Checks.Add(RcCheck.Make(I18n.T("DES: smaller dimension ≥ 300 mm (C.21.6.1.1)"), "", "", 300.0, minDim, "mm"));
            r.Checks.Add(RcCheck.Make(I18n.T("DES: ratio of dimensions (C.21.6.1.2)"), "", "", code.ColSideRatioMin(minDim), minDim / maxDim, ""));
        }
        else if (inp.Duct == RcDuctility.DMO)
        {
            r.Checks.Add(RcCheck.Make(I18n.T("DMO: smaller dimension ≥ 250 mm (C.21.3.5.1)"), "", "", 250.0, minDim, "mm"));
            r.Checks.Add(RcCheck.Make(I18n.T("DMO: tie diameter ≥ 9.5 mm (C.21.3.5.8)"), "", "", 9.5, dt, "mm"));
        }
        r.Checks.Add(RcCheck.Make(I18n.T("Slenderness klu/r ≤ 100 (C.10.10)"), "", "", slMax, 100.0, ""));

        double mxr = 0; bool allOk = true;
        foreach (var ck in r.Checks) { mxr = Math.Max(mxr, ck.Ratio); if (!ck.Ok) allOk = false; }
        r.Ratio = mxr;
        r.Ok = allOk;
        r.Report = BuildReport(r, code);
        return r;
    }

    // Recomputes the governing ratio, the status and the report after checks were added from outside (e.g. strong column - weak beam)
    public static void Refresh(RcColumnResult r, RcCode code)
    {
        if (r.FullHeight)
        {
            // DMO column that does not satisfy C.21-4 at a joint: ties of the confinement zone over the full height (C.21.3.6.3)
            r.Lo = r.Input.Height;
            r.SMid = r.SConf;
        }
        double mxr = 0; bool allOk = true;
        foreach (var ck in r.Checks) { mxr = Math.Max(mxr, ck.Ratio); if (!ck.Ok) allOk = false; }
        r.Ratio = mxr; r.Ok = allOk;
        r.Report = BuildReport(r, code);
    }

    static string BuildReport(RcColumnResult r, RcCode code)
    {
        var inp = r.Input;
        var sb = new StringBuilder();
        sb.AppendLine(I18n.T("COLUMN  -  ") + code.Name);
        sb.AppendLine("b (" + I18n.T("local y axis") + ") = " + RcFmt.N(inp.B, 0) + " mm, h (" + I18n.T("local z axis") + ") = " + RcFmt.N(inp.H, 0) + " mm, " + I18n.T("height") + " = " + RcFmt.N(inp.Height, 2) + " m");
        sb.AppendLine("f'c = " + RcFmt.N(inp.Fc, 1) + " MPa, fy = " + RcFmt.N(inp.Fy, 0) + " MPa, " + I18n.T("cover") + " = " + RcFmt.N(inp.Cover, 0) + " mm, " + I18n.T("ductility") + " = " + inp.Duct);
        var cases = new List<string>();
        foreach (var d in inp.Demands) if (!cases.Contains(d.Case)) cases.Add(d.Case);
        sb.AppendLine(I18n.T("Combinations evaluated (") + cases.Count + "): " + (cases.Count <= 8 ? string.Join(", ", cases) : string.Join(", ", cases.GetRange(0, 8)) + "..."));
        string fl = RcChecks.Failures(r.Checks);
        sb.AppendLine();
        if (fl.Length > 0) sb.AppendLine(fl);
        else sb.AppendLine(I18n.T("All the checks pass.") + "\n");
        sb.AppendLine(I18n.T("Longitudinal reinforcement: ") + r.N + " " + RcBars.Name(r.Idx) + "  (" + r.Nb + I18n.T(" per b face, ") + r.Nh + I18n.T(" per h face)"));
        sb.AppendLine("As = " + RcFmt.N(r.Ast / 100.0, 2) + " cm2,  " + I18n.T("ratio") + " = " + RcFmt.N(r.Rho * 100.0, 2) + " %,  phiPn,max = " + RcFmt.N(r.PhiPnMax, 0) + " kN  (" + I18n.T("load contour exponent ") + RcFmt.N(ContourAlpha, 2) + ")");
        sb.AppendLine(I18n.T("Ties ") + RcBars.Name(r.StirIdx) + " (" + r.LegsY + I18n.T(" legs // y, ") + r.LegsZ + I18n.T(" legs // z): c/") + RcFmt.N(r.SConf, 0) + " mm " + I18n.T("over ") + RcFmt.N(r.Lo, 2) + I18n.T(" m at each end, c/") + RcFmt.N(r.SMid, 0) + I18n.T(" mm elsewhere"));
        if (r.VeY > 0 || r.VeZ > 0)
            sb.AppendLine(I18n.T("Capacity shear") + ": Ve,z = " + RcFmt.N(r.VeZ, 0) + " kN, Ve,y = " + RcFmt.N(r.VeY, 0) + " kN (" + (inp.Duct == RcDuctility.DES ? "Mpr, 1.25 fy" : "Mn") + ")");
        if (r.FullHeight)
            sb.AppendLine(I18n.T("DMO column that does not satisfy the strong column check: confinement ties over the full height (C.21.3.6.3)."));
        sb.AppendLine(I18n.T("Compression lap") + " = " + RcFmt.N(r.LapMm, 0) + I18n.T(" mm, hook anchorage in the footing") + " = " + RcFmt.N(r.EmbMm, 0) + " mm");
        sb.AppendLine(I18n.T("Governing demand/capacity ratio: ") + RcFmt.N(Math.Min(r.Ratio, 99.99), 2));
        sb.AppendLine();
        sb.Append(RcChecks.Table(r.Checks));
        foreach (var w in r.Warnings) sb.AppendLine(I18n.T("NOTE: ") + w);
        return sb.ToString();
    }
}
