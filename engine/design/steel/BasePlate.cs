namespace CEF;

// One load case of a base plate: Pu compression positive (negative: uplift) [kN], M1 about the strong axis and M2 about the weak axis [kN-m], Vu resultant shear [kN]
public sealed class BpCase
{
    public string Name = "";
    public double Pu, M1, M2, Vu;
}

public sealed class BpInput
{
    public double D, Bf, Tf;                    // mm: column depth, flange width, flange (wall) thickness
    public double N, B, Tp;                     // mm: plate dimensions (N along the column depth) and thickness; 0: automatic
    public double fyPl, fcPed;                  // MPa: plate yield stress, pedestal concrete
    public double Extra, Overhang, Round, ThickStep;   // mm
    public int Na;                              // anchor rods (even, at least 2)
    public double Da, Hef, Edge, futa;          // mm, mm, mm, MPa
    public List<BpCase> Cases = new List<BpCase>();

    public static BpInput Defaults()
    {
        return new BpInput
        {
            fyPl = DsgCfg.Get("BPPlatefy"), fcPed = DsgCfg.Get("BPPedestalfc"), Extra = DsgCfg.Get("BPPedestalExtra"), Overhang = DsgCfg.Get("BPOverhang"),
            Round = DsgCfg.Get("BPRound"), ThickStep = DsgCfg.Get("BPThickStep"), Na = DsgCfg.GetInt("BPAnchorN"), Da = DsgCfg.Get("BPAnchorDia"),
            Hef = DsgCfg.Get("BPHef"), Edge = DsgCfg.Get("BPAnchorEdge"), futa = DsgCfg.Get("BPAnchorfu")
        };
    }
}

public sealed class BpResult
{
    public double N, B, Tp;                     // mm, thickness rounded
    public ConnResult Conn = new ConnResult();
    public BpCase Gov;                          // governing case
}

// Column base plates: AISC Design Guide 1 (concentric and eccentric loads, LRFD) and anchor rods (ACI 318 chapter 17, simplified).
public static class BasePlate
{
    sealed class Ax { public bool Ok = true; public double Tp, Tu, Y, Bear; }

    static double Up(double v, double step) { return step > 0 ? Math.Ceiling(v / step - 1e-9) * step : v; }

    // One axis of one case. n: plate dimension in the bending direction, b: across; dn, bfn, tfn: column dimensions in that direction
    static Ax EvalAxis(double puKN, double mKNm, double n, double b, double dn, double bfn, double tfn, double fp, double fy, double ae)
    {
        var a = new Ax();
        double pu = puKN * 1e3, mm = Math.Abs(mKNm) * 1e6;
        double qmax = fp * b;                                  // N/mm
        double f = n / 2.0 - ae;                               // anchor line to the plate center
        double x = Math.Max(f - (dn - tfn) / 2.0, 1.0);        // anchor line to the column flange centerline
        double beff = Math.Min(b, bfn + 2.0 * x);
        double phiB = DsgCfg.Get("BPPhiPlate");
        double tpC = 0;
        if (pu > 0)
        {
            double e = mm / pu, ecrit = n / 2.0 - pu / (2.0 * qmax);
            if (mm < 1e-9)
            {
                double mM = (n - 0.95 * dn) / 2.0, nM = (b - 0.8 * bfn) / 2.0;
                double xx = 4.0 * dn * bfn / Math.Pow(dn + bfn, 2) * pu / (fp * n * b);
                double lam = xx >= 1.0 ? 1.0 : Math.Min(1.0, 2.0 * Math.Sqrt(xx) / (1.0 + Math.Sqrt(1.0 - xx)));
                double ln = lam * Math.Sqrt(dn * bfn) / 4.0;
                double l = Math.Max(mM, Math.Max(nM, ln));
                a.Y = n; a.Bear = pu / (fp * n * b);
                a.Ok = a.Bear <= 1.0001;
                a.Tp = Math.Max(l, 0) * Math.Sqrt(2.0 * pu / (phiB * fy * n * b));
                return a;
            }
            double y;
            if (e <= ecrit) { y = n - 2.0 * e; a.Tu = 0; }
            else
            {
                double rad = Math.Pow(f + n / 2.0, 2) - 2.0 * pu * (e + f) / qmax;
                if (rad < 0) { a.Ok = false; a.Y = 0; a.Bear = 99; return a; }
                y = (f + n / 2.0) - Math.Sqrt(rad);
                a.Tu = Math.Max(qmax * y - pu, 0.0);
            }
            if (y <= 0) { a.Ok = false; a.Bear = 99; return a; }
            double fpr = Math.Min(pu / (b * y) * (e <= ecrit ? 1.0 : 1.0), fp);
            if (e > ecrit) fpr = fp;
            a.Y = y; a.Bear = (e <= ecrit ? pu / (b * y) : fp) / fp;
            double mC = (n - 0.95 * dn) / 2.0, nC = (b - 0.8 * bfn) / 2.0;
            double mpl = y >= mC ? fpr * mC * mC / 2.0 : fpr * y * (mC - y / 2.0);
            double mpln = fpr * nC * nC / 2.0;
            tpC = Math.Sqrt(4.0 * Math.Max(mpl, mpln) / (phiB * fy));
            double tpT = a.Tu > 0 ? Math.Sqrt(4.0 * a.Tu * x / (phiB * fy * beff)) : 0;
            a.Tp = Math.Max(tpC, tpT);
            a.Ok = a.Bear <= 1.0001;
            return a;
        }
        // uplift (with or without moment): the tension anchor row carries the greatest force
        double t0 = -pu;
        double tRow = t0 / 2.0 + (f > 1 ? mm / (2.0 * f) : 0.0);
        a.Tu = Math.Max(tRow, 0.0);
        a.Tp = a.Tu > 0 ? Math.Sqrt(4.0 * a.Tu * x / (phiB * fy * beff)) : 0;
        return a;
    }

    public static BpResult Design(BpInput i)
    {
        var res = new BpResult();
        var cr = res.Conn;
        double phiC = DsgCfg.Get("BPPhiBear");
        double ae = i.Edge;
        double puMax = 0;
        foreach (var c in i.Cases) puMax = Math.Max(puMax, c.Pu);
        bool auto = i.N <= 0 || i.B <= 0;
        double N = i.N, B = i.B;
        if (auto)
        {
            double a1 = Math.Max(puMax * 1e3 / (phiC * 0.85 * i.fcPed * 2.0), 1.0);
            double dl = 0.5 * (0.95 * i.D - 0.8 * i.Bf);
            N = Math.Max(i.D + 2.0 * i.Overhang, Math.Sqrt(a1) + dl);
            B = Math.Max(i.Bf + 2.0 * i.Overhang, a1 / N);
            N = Up(N, i.Round); B = Up(B, i.Round);
        }
        Func<double, double, double> fpOf = (nn, bb) =>
        {
            double a1 = nn * bb, a2 = (nn + 2.0 * i.Extra) * (bb + 2.0 * i.Extra);
            return phiC * 0.85 * i.fcPed * Math.Min(2.0, Math.Sqrt(a2 / a1));
        };
        var axes = new List<KeyValuePair<BpCase, Ax>>();
        for (int it = 0; it < 60; it++)
        {
            axes.Clear();
            bool ok = true;
            double fp = fpOf(N, B);
            foreach (var c in i.Cases)
            {
                var a1 = EvalAxis(c.Pu, c.M1, N, B, i.D, i.Bf, i.Tf, fp, i.fyPl, ae);
                var a2 = EvalAxis(c.Pu, c.M2, B, N, i.Bf, i.D, i.Tf, fp, i.fyPl, ae);
                axes.Add(new KeyValuePair<BpCase, Ax>(c, a1)); axes.Add(new KeyValuePair<BpCase, Ax>(c, a2));
                if (!a1.Ok || !a2.Ok) ok = false;
            }
            if (ok || !auto) break;
            N += i.Round; B += i.Round;
        }
        double fpF = fpOf(N, B);
        double tpReq = 0, bearMax = 0; BpCase govB = null, govT = null;
        foreach (var kv in axes)
        {
            if (kv.Value.Tp > tpReq) { tpReq = kv.Value.Tp; govT = kv.Key; }
            if (kv.Value.Bear > bearMax) { bearMax = kv.Value.Bear; govB = kv.Key; }
        }
        double tp = i.Tp > 0 ? i.Tp : Math.Max(Up(tpReq, i.ThickStep), i.ThickStep);
        res.N = N; res.B = B; res.Tp = tp;
        string wh = RcFmt.N(N, 0) + " x " + RcFmt.N(B, 0) + " mm";
        // concrete bearing: demand as a fraction of the available stress (ratio of fp,max)
        cr.Checks.Add(RcCheck.Make(I18n.T("Concrete bearing [fraction of the strength]"), govB != null ? govB.Name : "", wh, bearMax, 1.0, ""));
        cr.Checks.Add(RcCheck.Make(I18n.T("Plate thickness, required against provided"), govT != null ? govT.Name : "", wh, tpReq, tp, "mm"));
        cr.Checks.Add(RcCheck.Make(I18n.T("Plate overhang beyond the column"), "", wh, i.Overhang, Math.Min((N - i.D) / 2.0, (B - i.Bf) / 2.0), "mm"));

        // anchor rods
        double da = i.Da, ab = Math.PI / 4.0 * da * da, ase = 0.75 * ab;
        int na = Math.Max(2, i.Na);
        double phiA = DsgCfg.Get("BPPhiAnchor"), phiAt = 0.75, phiCo = DsgCfg.Get("BPPhiConc"), phiF = DsgCfg.Get("BPPhiFric"), mu = DsgCfg.Get("BPFriction");
        double nsa = ase * i.futa, vsa = 0.6 * ase * i.futa;
        double sa = Math.Max(B - 2.0 * ae, 0.0);
        var bT = new double[] { -1, 0, 0 }; var bB = new double[] { -1, 0, 0 }; var bV = new double[] { -1, 0, 0 }; var bC = new double[] { -1, 0, 0 };
        var nameT = ""; var nameV = ""; var nameC = ""; double rCombMax = -1; string nameCm = "";
        foreach (var c in i.Cases)
        {
            double tu = 0;
            foreach (var kv in axes) if (kv.Key == c) tu = Math.Max(tu, kv.Value.Tu);
            int nt = c.M1 > 1e-6 || c.M2 > 1e-6 || c.Pu > 0 ? Math.Max(1, na / 2) : na;
            if (c.Pu <= 0 && Math.Abs(c.M1) < 1e-6 && Math.Abs(c.M2) < 1e-6) nt = na;
            double tPer = tu / nt;                                 // N per anchor
            double vf = phiF * mu * Math.Max(c.Pu, 0) * 1e3;
            double vPer = Math.Max(c.Vu * 1e3 - vf, 0.0) / na;
            double ratT = nsa > 0 ? tPer / (phiAt * nsa) : 0, ratV = vsa > 0 ? vPer / (phiA * vsa) : 0;
            double rComb = (ratT > 0.2 && ratV > 0.2) ? (ratT + ratV) / 1.2 : Math.Max(ratT, ratV);
            double nb = 10.0 * Math.Sqrt(i.fcPed) * Math.Pow(i.Hef, 1.5);
            double anco = 9.0 * i.Hef * i.Hef, anc = (3.0 * i.Hef + (nt - 1) * sa) * 3.0 * i.Hef;
            double ncb = Math.Min(anc / anco, nt) * nb;
            if (tPer > bT[0]) { bT[0] = tPer; bT[1] = tPer; bT[2] = phiAt * nsa; nameT = c.Name; }
            if (tu > bC[0]) { bC[0] = tu; bC[1] = tu; bC[2] = phiCo * ncb; nameC = c.Name; }
            if (vPer > bV[0]) { bV[0] = vPer; bV[1] = vPer; bV[2] = phiA * vsa; nameV = c.Name; }
            if (rComb > rCombMax) { rCombMax = rComb; nameCm = c.Name; }
            if (c.Pu < 0 || tu > 0) { }
        }
        string wa = Tx.F("{0} anchor rods d{1}", na, RcFmt.N(da, 0));
        if (bT[0] >= 0) cr.Checks.Add(RcCheck.Make(I18n.T("Anchor rod tension, steel"), nameT, wa, bT[1] / 1e3, bT[2] / 1e3, "kN"));
        if (bC[0] >= 0) cr.Checks.Add(RcCheck.Make(I18n.T("Anchor group tension, concrete breakout"), nameC, wa, bC[1] / 1e3, bC[2] / 1e3, "kN"));
        if (bV[0] >= 0) cr.Checks.Add(RcCheck.Make(I18n.T("Anchor rod shear, steel"), nameV, wa, bV[1] / 1e3, bV[2] / 1e3, "kN"));
        if (rCombMax >= 0) cr.Checks.Add(RcCheck.Make(I18n.T("Anchor tension and shear combined"), nameCm, wa, rCombMax, 1.0, ""));
        cr.Checks.Add(RcCheck.Make(I18n.T("Anchor distance to the pedestal edge"), "", wa, 6.0 * da, ae + i.Extra, "mm"));
        cr.Checks.Add(RcCheck.Make(I18n.T("Anchor distance to the plate edge"), "", wa, SteelCfg.BoltMinEdge(da), ae, "mm"));
        cr.Notes.Add(I18n.T("Design Guide 1 method; biaxial moments are checked one axis at a time with the full axial load."));
        cr.Notes.Add(I18n.T("Anchors: headed rods, steel area 0.75 Ab, cracked concrete without edge reduction; pullout is not checked."));
        cr.Notes.Add(I18n.T("Shear is first resisted by friction with the compression force; anchors take the rest, shared by all rods."));
        string title = Tx.F("Base plate {0}", RcFmt.N(N, 0) + " x " + RcFmt.N(B, 0) + " x " + RcFmt.N(tp, 0));
        string head = Tx.F("Column {0} x {1} mm, pedestal f'c {2} MPa, plate fy {3} MPa", RcFmt.N(i.D, 0), RcFmt.N(i.Bf, 0), RcFmt.N(i.fcPed, 0), RcFmt.N(i.fyPl, 0));
        cr.Close(title, head);
        res.Gov = govT;
        return res;
    }
}
