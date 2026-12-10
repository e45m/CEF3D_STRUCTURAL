using System.Text;
namespace CEF;

// One combination of base reactions on a footing (global axes). P = vertical load pressing on the soil (compression +) [kN].
// Mx, My = reaction moments about the global X and Y axes [kN-m]; Hx, Hy = horizontal reactions [kN].
// Only magnitudes of moments and horizontal forces are used (worst sign).
public sealed class RcFootingCase
{
    public string Name = "";
    public double P, Mx, My, Hx, Hy;
}

public sealed class RcFootingInput
{
    public double B, L, H;                // m; 0 = automatic
    public double Qa = 150;               // kPa (net allowable)
    public double Cover = 0.075;          // m
    public double Fc = 21, Fy = 420;      // MPa
    public double ColX = 0.4, ColY = 0.4; // m: column / pedestal / bearing dimensions in the footing plan
    public int BarIdx = -1;               // -1 = automatic
    public double ServiceDivisor = 1.4;   // factored -> service when no service combination exists
    public double Fric = 0.4;             // soil-concrete friction coefficient (0 = sliding not checked)
    public double FsOverturn = 1.5, FsSliding = 1.5;
    public int ColBars = 0;               // bars of the column that continue into the footing (0 = no column: starters are designed)
    public double ColDb = 0;              // mm
    public List<RcFootingCase> Factored = new List<RcFootingCase>();
    public List<RcFootingCase> Service = new List<RcFootingCase>();   // empty -> Factored / ServiceDivisor
}

public sealed class RcFootingResult
{
    public RcFootingInput Input;
    public double B, L, H, D;             // m
    public double QMaxService, QRatio;
    public double PunchVu, PunchPhiVc, PunchRatio;
    public double ShearRatioX, ShearRatioY;
    public double AsReqX, AsReqY;         // cm2/m
    public int IdxX, IdxY;
    public double SX, SY;                 // mm: spacing of bars parallel to X / to Y
    public int NX, NY;                    // number of bars parallel to X / to Y
    public int DowelN; public double DowelDb;   // bars that cross the column-footing interface
    public double DowelLapMm;
    public double Ratio;
    public bool Ok;
    public List<RcCheck> Checks = new List<RcCheck>();
    public List<string> Warnings = new List<string>();
    public string ServiceBasis = "";
    public string Report = "";
}

public static class RcFootingDesign
{
    // Maximum soil pressure [kPa] for vertical load p on a B x L footing with moments mx, my
    public static double QMax(double p, double mx, double my, double b, double l, out double qmin, out bool partial)
    {
        double a = b * l;
        double ex = Math.Abs(my) / Math.Max(p, 1e-9), ey = Math.Abs(mx) / Math.Max(p, 1e-9);
        partial = false;
        double k = 6.0 * ex / b + 6.0 * ey / l;
        if (p <= 0) { qmin = 0; return 0; }
        if (k <= 1.0)
        {
            qmin = p / a * (1.0 - k);
            return p / a * (1.0 + k);
        }
        partial = true;
        double be = b - 2.0 * ex, le = l - 2.0 * ey;
        qmin = 0;
        if (be <= 0.05 || le <= 0.05) return 1e9;
        return p / (be * le);
    }

    // Pressures along the direction of length len (other dimension wid) for one case: returns qmax/qmin averaged over the width
    static void DirPressures(double p, double e, double len, double wid, out double qMaxD, out double qMinD)
    {
        double a = len * wid;
        double k = 6.0 * e / len;
        if (k <= 1.0) { qMaxD = p / a * (1.0 + k); qMinD = p / a * (1.0 - k); }
        else
        {
            double lef = len - 2.0 * e;
            qMaxD = lef > 0.05 ? p / (lef * wid) : 1e9; qMinD = 0.0;
        }
    }

    // Overhang moment (per m of width) and shear at distance x from the edge, for pressures qE (edge) and qO (opposite edge)
    static double CantMoment(double qE, double qO, double len, double x)
    {
        if (x <= 0) return 0;
        double qF = qE - (qE - qO) * x / len;
        return qF * x * x / 2.0 + (qE - qF) * x * x / 3.0;
    }
    static double CantShear(double qE, double qO, double len, double x)
    {
        if (x <= 0) return 0;
        double qS = qE - (qE - qO) * x / len;
        return (qE + qS) / 2.0 * x;
    }

    static double Ceil05(double v) { return Math.Ceiling(v / 0.05 - 1e-9) * 0.05; }

    // Moments at the footing base: reaction moment plus the horizontal reaction acting at the footing thickness (magnitudes)
    static double Mxe(RcFootingCase c, double h, double div) { return (Math.Abs(c.Mx) + Math.Abs(c.Hy) * h) / div; }
    static double Mye(RcFootingCase c, double h, double div) { return (Math.Abs(c.My) + Math.Abs(c.Hx) * h) / div; }

    // ------------------------------------------------------------------ service checks
    sealed class Svc
    {
        public double Q, K = 0, PMin = 1e12, FsX = 1e12, FsY = 1e12, FsS = 1e12;
        public string QCase = "", KCase = "", PCase = "", FsXCase = "", FsYCase = "", FsSCase = "";
    }

    static Svc Service(RcFootingInput inp, double b, double l, double h)
    {
        var s = new Svc();
        double w = DsgCfg.Get("ConcreteUnitWeight") * b * l * h;   // footing self weight
        List<RcFootingCase> src = inp.Service.Count > 0 ? inp.Service : inp.Factored;
        double div = inp.Service.Count > 0 ? 1.0 : inp.ServiceDivisor;
        foreach (var c in src)
        {
            double p = c.P / div + w, mx = Mxe(c, h, div), my = Mye(c, h, div);
            if (p < s.PMin) { s.PMin = p; s.PCase = c.Name; }
            double qmin; bool part;
            double q = QMax(p, mx, my, b, l, out qmin, out part);
            if (q > s.Q) { s.Q = q; s.QCase = c.Name; }
            if (p > 0)
            {
                double k = 6.0 * my / p / b + 6.0 * mx / p / l;
                if (k > s.K) { s.K = k; s.KCase = c.Name; }
                double fx = my > 1e-9 ? p * b / 2.0 / my : 1e12, fy = mx > 1e-9 ? p * l / 2.0 / mx : 1e12;
                if (fx < s.FsX) { s.FsX = fx; s.FsXCase = c.Name; }
                if (fy < s.FsY) { s.FsY = fy; s.FsYCase = c.Name; }
                double hr = Math.Sqrt(c.Hx * c.Hx + c.Hy * c.Hy) / div;
                if (inp.Fric > 0 && hr > 1e-9)
                {
                    double fs = inp.Fric * p / hr;
                    if (fs < s.FsS) { s.FsS = fs; s.FsSCase = c.Name; }
                }
            }
        }
        return s;
    }

    // ------------------------------------------------------------------ strength checks
    sealed class Str
    {
        public double Punch, PunchVu, PunchCap; public string PunchCase = "";
        public double ShX, ShXV, ShXCap; public string ShXCase = "";
        public double ShY, ShYV, ShYCap; public string ShYCase = "";
        public double Bear, BearPu, BearCap; public string BearCase = "";
        public double BearColCap;
    }

    static Str Strength(RcCode code, RcFootingInput inp, double b, double l, double h, double d)
    {
        var ck = new Str();
        double sq = Math.Sqrt(inp.Fc);
        double phi = code.PhiShear;
        double cx = inp.ColX, cy = inp.ColY;
        double b1x = cx + d, b1y = cy + d, bo = 2.0 * (b1x + b1y);
        double beta = Math.Max(cx, cy) / Math.Max(Math.Min(cx, cy), 1e-6);
        double coef = Math.Min(0.33, Math.Min(0.17 * (1.0 + 2.0 / beta), 0.083 * (40.0 * d / bo + 2.0)));
        ck.PunchCap = phi * coef * sq * 1000.0 * bo * d;
        // bearing (NSR-10 C.10.14 / C.15.8): A1 = column area, A2 = largest frustum with 1:2 side slope
        double a1 = cx * cy;
        double a2 = Math.Min(cx + 4.0 * h, b) * Math.Min(cy + 4.0 * h, l);
        double fa = Math.Min(Math.Sqrt(Math.Max(a2 / a1, 1.0)), 2.0);
        ck.BearCap = 0.65 * 0.85 * inp.Fc * 1000.0 * a1 * fa;
        ck.BearColCap = 0.65 * 0.85 * inp.Fc * 1000.0 * a1;
        double jy = d * Math.Pow(b1x, 3) / 6.0 + b1x * Math.Pow(d, 3) / 6.0 + d * b1y * b1x * b1x / 2.0;   // moment about Y (eccentricity along X)
        double jx = d * Math.Pow(b1y, 3) / 6.0 + b1y * Math.Pow(d, 3) / 6.0 + d * b1x * b1y * b1y / 2.0;   // moment about X
        double gvy = 1.0 - 1.0 / (1.0 + 2.0 / 3.0 * Math.Sqrt(b1x / b1y));
        double gvx = 1.0 - 1.0 / (1.0 + 2.0 / 3.0 * Math.Sqrt(b1y / b1x));
        foreach (var c in inp.Factored)
        {
            if (c.P <= 0) continue;
            // punching: shear on the critical perimeter plus the fraction of the moment transferred by eccentricity of shear
            double vuC = Math.Max(0.0, c.P * (1.0 - b1x * b1y / (b * l)));
            double stress = vuC / (bo * d) + gvy * Math.Abs(c.My) * (b1x / 2.0) / jy + gvx * Math.Abs(c.Mx) * (b1y / 2.0) / jx;
            double vuEff = stress * bo * d;
            if (vuEff / ck.PunchCap > ck.Punch) { ck.Punch = vuEff / ck.PunchCap; ck.PunchVu = vuEff; ck.PunchCase = c.Name; }
            // one-way shear at d from the column face
            double ex = Mye(c, h, 1.0) / c.P, ey = Mxe(c, h, 1.0) / c.P;
            double qxMax, qxMin, qyMax, qyMin;
            DirPressures(c.P, ex, b, l, out qxMax, out qxMin);
            DirPressures(c.P, ey, l, b, out qyMax, out qyMin);
            double xo = (b - cx) / 2.0 - d, yo = (l - cy) / 2.0 - d;
            double vx = CantShear(qxMax, qxMin, b, xo) * l;
            double vy = CantShear(qyMax, qyMin, l, yo) * b;
            double pcx = phi * 0.17 * sq * 1000.0 * l * d, pcy = phi * 0.17 * sq * 1000.0 * b * d;
            if (vx / pcx > ck.ShX) { ck.ShX = vx / pcx; ck.ShXV = vx; ck.ShXCap = pcx; ck.ShXCase = c.Name; }
            if (vy / pcy > ck.ShY) { ck.ShY = vy / pcy; ck.ShYV = vy; ck.ShYCap = pcy; ck.ShYCase = c.Name; }
            if (c.P / ck.BearCap > ck.Bear) { ck.Bear = c.P / ck.BearCap; ck.BearPu = c.P; ck.BearCase = c.Name; }
        }
        return ck;
    }

    static double SpacingFor(double asPerM, int idx, double hm)
    {
        double s = RcBars.A(idx) / Math.Max(asPerM, 1e-6) * 1000.0;   // asPerM in mm2/m -> s in mm
        s = Math.Floor(s / 25.0) * 25.0;
        double smax = Math.Min(3.0 * hm * 1000.0, 450.0);
        return Math.Max(50.0, Math.Min(smax, s));
    }

    // Minimum steel for shrinkage and temperature [ratio of b*h] (NSR-10 C.7.12.2.1)
    static double RhoMinTemp(double fy)
    {
        if (fy <= 350.0) return 0.0020;
        if (fy <= 420.0) return 0.0018;
        return Math.Max(0.0014, 0.0018 * 420.0 / fy);
    }

    public static RcFootingResult Run(RcFootingInput inp, RcCode code)
    {
        var r = new RcFootingResult();
        r.Input = inp;
        r.ServiceBasis = inp.Service.Count > 0 ? I18n.T("service combinations") : I18n.T("factored envelope / ") + RcFmt.N(inp.ServiceDivisor, 2);
        if (inp.Factored.Count == 0) { string g = I18n.T("No reactions for the selected combinations."); r.Warnings.Add(g); r.Report = g; return r; }
        double pMaxS = 0;
        foreach (var c in inp.Factored) pMaxS = Math.Max(pMaxS, c.P);
        if (inp.Service.Count > 0) { pMaxS = 0; foreach (var c in inp.Service) pMaxS = Math.Max(pMaxS, c.P); }
        else pMaxS /= inp.ServiceDivisor;
        if (pMaxS <= 0)
        {
            string g = I18n.T("The vertical reaction does not compress the soil in any combination (check the sign of Fz).");
            r.Warnings.Add(g); r.Report = g;
            r.Checks.Add(RcCheck.Make(I18n.T("Net compression on the soil"), "", "", 1.0, 0.0, ""));
            r.Ratio = 99.0;
            return r;
        }
        if (inp.Qa <= 0) { string g = I18n.T("Invalid bearing capacity."); r.Warnings.Add(g); r.Report = g; return r; }

        bool autoB = inp.B <= 0, autoL = inp.L <= 0, autoH = inp.H <= 0;
        double b = autoB ? Ceil05(Math.Max(Math.Sqrt(pMaxS / inp.Qa), inp.ColX + 0.4)) : inp.B;
        double l = autoL ? Ceil05(Math.Max(Math.Sqrt(pMaxS / inp.Qa), inp.ColY + 0.4)) : inp.L;
        double h = autoH ? 0.40 : inp.H;
        Svc sv = null;
        for (int outer = 0; outer < 4; outer++)
        {
            // plan size: pressure and overturning
            for (int it = 0; it < 300; it++)
            {
                sv = Service(inp, b, l, h);
                bool fsOk = Math.Min(sv.FsX, sv.FsY) >= inp.FsOverturn;
                if ((sv.Q <= inp.Qa && fsOk) || (!autoB && !autoL)) break;
                double exr = 0, eyr = 0;
                foreach (var c in inp.Factored)
                {
                    exr = Math.Max(exr, Mye(c, h, 1.0) / Math.Max(c.P, 1e-9) / b);
                    eyr = Math.Max(eyr, Mxe(c, h, 1.0) / Math.Max(c.P, 1e-9) / l);
                }
                bool incB;
                if (autoB && !autoL) incB = true;
                else if (!autoB && autoL) incB = false;
                else if (exr > eyr + 1e-9) incB = true;
                else if (eyr > exr + 1e-9) incB = false;
                else incB = b <= l;
                if (incB) b += 0.05; else l += 0.05;
            }
            // thickness: punching, one-way shear, bearing and minimum depth
            if (autoH)
            {
                double hh = 0.30;
                for (; hh < 2.0; hh += 0.05)
                {
                    double dd = hh - inp.Cover - 0.03;
                    if (dd < 0.15) continue;
                    Str ck = Strength(code, inp, b, l, hh, dd);
                    if (ck.Punch <= 1.0 && ck.ShX <= 1.0 && ck.ShY <= 1.0 && ck.Bear <= 1.0) break;
                }
                h = hh;
            }
            else break;
        }
        sv = Service(inp, b, l, h);
        r.B = b; r.L = l; r.H = h;
        r.QMaxService = sv.Q; r.QRatio = sv.Q / inp.Qa;
        if (b < inp.ColX || l < inp.ColY) r.Warnings.Add(I18n.T("The footing is smaller than the column."));

        // ---- flexure demands (per metre of width) at the column face
        double momX = 0, momY = 0; string momXc = "", momYc = "";
        foreach (var c in inp.Factored)
        {
            if (c.P <= 0) continue;
            double ex = Mye(c, h, 1.0) / c.P, ey = Mxe(c, h, 1.0) / c.P;
            double qxMax, qxMin, qyMax, qyMin;
            DirPressures(c.P, ex, b, l, out qxMax, out qxMin);
            DirPressures(c.P, ey, l, b, out qyMax, out qyMin);
            double mX = CantMoment(qxMax, qxMin, b, (b - inp.ColX) / 2.0), mY = CantMoment(qyMax, qyMin, l, (l - inp.ColY) / 2.0);
            if (mX > momX) { momX = mX; momXc = c.Name; }
            if (mY > momY) { momY = mY; momYc = c.Name; }
        }
        // ---- reinforcement
        int idx = inp.BarIdx >= 0 ? inp.BarIdx : RcBars.Clamp(DsgCfg.GetInt("FootBarMinIdx"));
        int idxMax = RcBars.Clamp(DsgCfg.GetInt("FootBarMaxIdx"));
        double rhoMin = RhoMinTemp(inp.Fy);
        double asMinM = rhoMin * 1000.0 * h * 1000.0;   // mm2 per m
        bool thick = true;
        double dx = 0, dy = 0, asX = 0, asY = 0, sx = 0, sy = 0;
        for (int pass = 0; pass < 6; pass++)
        {
            double db = RcBars.D(idx);
            dx = h * 1000.0 - inp.Cover * 1000.0 - db / 2.0;      // bars parallel to X (bottom layer)
            dy = dx - db;                                           // bars parallel to Y (second layer)
            RcBeamDesign.Flex fx = RcBeamDesign.FlexureAs(code, momX, 1000.0, dx, inp.Cover * 1000.0, inp.Fc, inp.Fy);
            RcBeamDesign.Flex fy = RcBeamDesign.FlexureAs(code, momY, 1000.0, dy, inp.Cover * 1000.0, inp.Fc, inp.Fy);
            thick = fx.Ok && fy.Ok;
            asX = Math.Max(fx.As, asMinM); asY = Math.Max(fy.As, asMinM);
            r.AsReqX = asX / 100.0; r.AsReqY = asY / 100.0;
            sx = SpacingFor(asX, idx, h); sy = SpacingFor(asY, idx, h);
            if ((sx < 100.0 || sy < 100.0) && inp.BarIdx < 0 && idx < idxMax) { idx++; continue; }
            r.IdxX = idx; r.IdxY = idx; r.SX = sx; r.SY = sy;
            break;
        }
        r.NX = (int)Math.Floor((l - 2.0 * inp.Cover) / (r.SX / 1000.0) + 1e-9) + 1;
        r.NY = (int)Math.Floor((b - 2.0 * inp.Cover) / (r.SY / 1000.0) + 1e-9) + 1;
        double dbb = RcBars.D(r.IdxX);
        double dAvg = h - inp.Cover - dbb;                         // average effective depth for shear / punching [m]
        Str st = Strength(code, inp, b, l, h, dAvg);
        r.D = dAvg;
        r.PunchRatio = st.Punch; r.PunchVu = st.PunchVu; r.PunchPhiVc = st.PunchCap;
        r.ShearRatioX = st.ShX; r.ShearRatioY = st.ShY;

        // ---- dowels (column bars continuing into the footing, or starters when a beam / no column arrives)
        double a1mm = inp.ColX * inp.ColY * 1e6;
        int dowN; double dowDb;
        if (inp.ColBars > 0 && inp.ColDb > 0) { dowN = inp.ColBars; dowDb = inp.ColDb; }
        else
        {
            int dwIdx = RcBars.Clamp(DsgCfg.GetInt("DowelIdx"));
            dowDb = RcBars.D(dwIdx);
            dowN = Math.Max(4, (int)Math.Ceiling(0.005 * a1mm / RcBars.A(dwIdx) - 1e-9));
            if (dowN % 2 == 1) dowN++;
            r.Warnings.Add(Tx.F("No column bars continue into this footing (a beam or pedestal is supported): {0} starter bars {1} are proposed (minimum 0.005 Ag).", dowN, RcBars.Name(dwIdx)));
        }
        r.DowelN = dowN; r.DowelDb = dowDb;
        r.DowelLapMm = Math.Max(300.0, Math.Ceiling(DsgCfg.Get("ColLapFactor") * inp.Fy * dowDb / 50.0) * 50.0);

        // ---- checks (each with its governing combination and place)
        string fcBase = I18n.T("base of the footing");
        r.Checks.Add(RcCheck.Make(I18n.T("Soil pressure (service)"), sv.QCase, I18n.T("most loaded corner"), sv.Q, inp.Qa, "kPa"));
        if (sv.PMin <= 0) r.Checks.Add(RcCheck.Make(I18n.T("Net compression with self weight (no uplift)"), sv.PCase, fcBase, 1.0, 0.0, ""));
        if (sv.FsX < 1e11) r.Checks.Add(RcCheck.Make(I18n.T("Overturning about Y (FS)"), sv.FsXCase, fcBase, inp.FsOverturn, sv.FsX, "FS"));
        if (sv.FsY < 1e11) r.Checks.Add(RcCheck.Make(I18n.T("Overturning about X (FS)"), sv.FsYCase, fcBase, inp.FsOverturn, sv.FsY, "FS"));
        if (inp.Fric > 0 && sv.FsS < 1e11) r.Checks.Add(RcCheck.Make(Tx.F("Sliding on the soil (FS, friction {0})", RcFmt.N(inp.Fric, 2)), sv.FsSCase, fcBase, inp.FsSliding, sv.FsS, "FS"));
        else if (inp.Fric <= 0) r.Warnings.Add(I18n.T("Sliding was not checked (friction coefficient is 0)."));
        if (sv.K > 1.0001) r.Warnings.Add(Tx.F("Partial loss of contact (e > B/6) in combination {0}: the pressure uses the reduced area; verify it is acceptable for that combination.", sv.KCase));
        r.Checks.Add(RcCheck.Make(I18n.T("Punching shear (with moment transfer)"), st.PunchCase, I18n.T("perimeter at d/2 from the column"), st.PunchVu, st.PunchCap, "kN"));
        r.Checks.Add(RcCheck.Make(I18n.T("One-way shear, direction X"), st.ShXCase, I18n.T("section at d from the column face"), st.ShXV, st.ShXCap, "kN"));
        r.Checks.Add(RcCheck.Make(I18n.T("One-way shear, direction Y"), st.ShYCase, I18n.T("section at d from the column face"), st.ShYV, st.ShYCap, "kN"));
        double capMx, capMy, phiF;
        double asProvX = RcBars.A(r.IdxX) / (r.SX / 1000.0), asProvY = RcBars.A(r.IdxY) / (r.SY / 1000.0);
        capMx = RcMath.FlexCapacity(code, asProvX, 0.0, 1000.0, dx, inp.Cover * 1000.0, inp.Fc, inp.Fy, out phiF);
        capMy = RcMath.FlexCapacity(code, asProvY, 0.0, 1000.0, dy, inp.Cover * 1000.0, inp.Fc, inp.Fy, out phiF);
        if (!thick)
        {
            // thickness insufficient: the capacity is limited by the largest practical steel (2% + 2%)
            capMx = Math.Min(capMx, RcMath.FlexCapacity(code, 0.02 * 1000.0 * dx, 0.02 * 1000.0 * dx, 1000.0, dx, inp.Cover * 1000.0, inp.Fc, inp.Fy, out phiF));
            capMy = Math.Min(capMy, RcMath.FlexCapacity(code, 0.02 * 1000.0 * dy, 0.02 * 1000.0 * dy, 1000.0, dy, inp.Cover * 1000.0, inp.Fc, inp.Fy, out phiF));
        }
        string colFace = I18n.T("column face (per m)");
        string thin = thick ? "" : I18n.T(" (thickness insufficient)");
        r.Checks.Add(RcCheck.Make(I18n.T("Flexure, bars parallel to X") + thin, momXc, colFace, momX, capMx, "kN·m/m"));
        r.Checks.Add(RcCheck.Make(I18n.T("Flexure, bars parallel to Y") + thin, momYc, colFace, momY, capMy, "kN·m/m"));
        r.Checks.Add(RcCheck.Make(I18n.T("Minimum steel (shrinkage and temperature), X"), "", "", asMinM, asProvX, "mm2/m"));
        r.Checks.Add(RcCheck.Make(I18n.T("Minimum steel (shrinkage and temperature), Y"), "", "", asMinM, asProvY, "mm2/m"));
        r.Checks.Add(RcCheck.Make(I18n.T("Depth above the bottom steel ≥ 150 mm (C.15.7)"), "", "", 150.0, h * 1000.0 - inp.Cover * 1000.0 - 2.0 * dbb, "mm"));
        r.Checks.Add(RcCheck.Make(I18n.T("Maximum bar spacing (3h or 450 mm)"), "", "", Math.Max(r.SX, r.SY), Math.Min(3.0 * h * 1000.0, 450.0), "mm"));
        double psi = dbb <= 19.1 ? 0.8 : 1.0;
        double ld = Math.Max(300.0, inp.Fy * psi * dbb / (2.75 * Math.Sqrt(inp.Fc)));
        double ldhook = Math.Max(Math.Max(0.24 * inp.Fy * dbb / Math.Sqrt(inp.Fc), 8.0 * dbb), 150.0);
        double avail = Math.Min((b - inp.ColX) / 2.0, (l - inp.ColY) / 2.0) * 1000.0 - inp.Cover * 1000.0;
        bool hooked = ld > avail;
        r.Checks.Add(RcCheck.Make(hooked ? I18n.T("Development of the bars (straight bar does not fit: 90-degree hook)") : I18n.T("Development of the bars (straight)"),
            "", I18n.T("from the column face to the edge"), hooked ? ldhook : ld, avail, "mm"));
        // bearing at the column-footing interface and dowels
        r.Checks.Add(RcCheck.Make(I18n.T("Bearing on the footing (C.10.14 / C.15.8)"), st.BearCase, I18n.T("column-footing interface"), st.BearPu, st.BearCap, "kN"));
        double asDow = dowN * RcBars.AreaOfDb(dowDb);
        r.Checks.Add(RcCheck.Make(I18n.T("Dowel area ≥ 0.005 Ag (C.15.8.2.1)"), "", I18n.T("column-footing interface"), 0.005 * a1mm, asDow, "mm2"));
        if (st.BearPu > st.BearColCap)
            r.Checks.Add(RcCheck.Make(I18n.T("Excess bearing carried by dowels (phi fy As)"), st.BearCase, I18n.T("column-footing interface"),
                st.BearPu - st.BearColCap, 0.65 * inp.Fy * asDow / 1000.0, "kN"));
        double ldc = Math.Max(Math.Max(0.24 * inp.Fy * dowDb / Math.Sqrt(inp.Fc), 0.043 * inp.Fy * dowDb), 200.0);
        r.Checks.Add(RcCheck.Make(I18n.T("Compression development of the dowels in the footing"), "", I18n.T("footing depth above the bottom steel"),
            ldc, h * 1000.0 - inp.Cover * 1000.0 - 2.0 * dbb, "mm"));

        double mxr = 0; bool allOk = true;
        foreach (var ck in r.Checks) { mxr = Math.Max(mxr, ck.Ratio); if (!ck.Ok) allOk = false; }
        r.Ratio = mxr; r.Ok = allOk;
        r.Warnings.Add(I18n.T("Service loads include the footing self weight; the weight of the soil above the footing is not included. Horizontal reactions are applied at the footing thickness."));
        r.Report = BuildReport(r, code, ld, hooked ? ldhook : ld, avail);
        return r;
    }

    static string BuildReport(RcFootingResult r, RcCode code, double ld, double ldUsed, double avail)
    {
        var inp = r.Input;
        var sb = new StringBuilder();
        sb.AppendLine(I18n.T("ISOLATED FOOTING  -  ") + code.Name);
        sb.AppendLine("B (X) = " + RcFmt.N(r.B, 2) + " m, L (Y) = " + RcFmt.N(r.L, 2) + " m, h = " + RcFmt.N(r.H, 2) + " m, d = " + RcFmt.N(r.D * 1000, 0) + " mm");
        sb.AppendLine(I18n.T("Column / support ") + RcFmt.N(inp.ColX, 2) + " x " + RcFmt.N(inp.ColY, 2) + " m,  f'c = " + RcFmt.N(inp.Fc, 1) + " MPa,  fy = " + RcFmt.N(inp.Fy, 0) + " MPa,  qa = " + RcFmt.N(inp.Qa, 1) + " kPa");
        var names = new List<string>();
        foreach (var c in inp.Factored) names.Add(c.Name);
        sb.AppendLine(I18n.T("Strength combinations (") + names.Count + "): " + (names.Count <= 8 ? string.Join(", ", names) : string.Join(", ", names.GetRange(0, 8)) + "..."));
        sb.AppendLine(I18n.T("Service loads: ") + r.ServiceBasis);
        string fl = RcChecks.Failures(r.Checks);
        sb.AppendLine();
        if (fl.Length > 0) sb.AppendLine(fl);
        else sb.AppendLine(I18n.T("All the checks pass.") + "\n");
        sb.AppendLine(I18n.T("Reinforcement parallel to X: As") + " = " + RcFmt.N(r.AsReqX, 2) + " cm2/m -> " + r.NX + " " + RcBars.Name(r.IdxX) + " c/" + RcFmt.N(r.SX, 0) + " mm");
        sb.AppendLine(I18n.T("Reinforcement parallel to Y: As") + " = " + RcFmt.N(r.AsReqY, 2) + " cm2/m -> " + r.NY + " " + RcBars.Name(r.IdxY) + " c/" + RcFmt.N(r.SY, 0) + " mm");
        sb.AppendLine(I18n.T("Dowels: ") + r.DowelN + " " + RcBars.NameOfDb(r.DowelDb) + I18n.T(", lap ") + RcFmt.N(r.DowelLapMm, 0) + " mm");
        sb.AppendLine(I18n.T("Development: ld") + " = " + RcFmt.N(ld, 0) + I18n.T(" mm, available") + " = " + RcFmt.N(avail, 0) + " mm");
        sb.AppendLine(I18n.T("Governing demand/capacity ratio: ") + RcFmt.N(Math.Min(r.Ratio, 99.99), 2));
        sb.AppendLine();
        sb.Append(RcChecks.Table(r.Checks));
        foreach (var w in r.Warnings) sb.AppendLine(I18n.T("NOTE: ") + w);
        return sb.ToString();
    }
}
