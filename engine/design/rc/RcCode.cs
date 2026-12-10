using System.Globalization;
namespace CEF;

// ============================================================================
// Reinforced-concrete design core (no UI). Internal design units: N, mm, MPa
// (the model database is kN, m, kPa; conversions happen in RcDesigner).
// ============================================================================

public enum RcCodeKind { NSR10 = 0, ACI318 = 1 }
public enum RcDuctility { DMI = 0, DMO = 1, DES = 2 }   // minimal / moderate / special energy dissipation

// Names of the programParams rows used by the design module (all optional: a missing row means "default")
public static class RcParams
{
    public const string Code = "Rc Design Code";               // 0 = NSR-10, 1 = ACI 318-19
    public const string MomentPositiveBottom = "Rc M+ Bottom"; // 1 = positive bending moment puts tension at the bottom (default)
    public const string AxialTensionPositive = "Rc N+ Tension"; // 1 = positive axial force is tension (default)
    public const string CombosUlt = "Rc Combos Ult";            // IDs (separated by ;) of the load cases / combinations used for strength design
    public const string CombosServ = "Rc Combos Serv";          // IDs of the load cases / combinations used for the service checks of footings

    public static List<int> GetIds(ModelDB m, string name)
    {
        var l = new List<int>();
        if (m == null) return l;
        foreach (var reg in m.programParams)
        {
            if (reg.Name != name || string.IsNullOrWhiteSpace(reg.Value)) continue;
            foreach (var s in reg.Value.Split(';'))
            {
                int v;
                if (int.TryParse(s.Trim(), out v) && !l.Contains(v)) l.Add(v);
            }
        }
        return l;
    }

    public static void SetIds(ModelDB m, string name, IList<int> ids)
    {
        string val = string.Join(";", ids);
        foreach (var reg in m.programParams)
            if (reg.Name == name) { reg.Value = val; return; }
        m.programParams.Add(new programParam { Name = name, Value = val });
    }
}

// Parameters of the concrete module (registered in DsgCfg; edited in Design > Design settings)
public static class RcCfg
{
    public static void Register()
    {
        const string g = "Concrete";
        DsgCfg.Def(g, "BeamBarMinIdx", 1, "", "Automatic beam bars: first catalog index");
        DsgCfg.Def(g, "BeamBarMaxIdx", 6, "", "Automatic beam bars: last catalog index");
        DsgCfg.Def(g, "ColBarMinIdx", 2, "", "Automatic column bars: first catalog index");
        DsgCfg.Def(g, "ColBarMaxIdx", 6, "", "Automatic column bars: last catalog index");
        DsgCfg.Def(g, "FootBarMinIdx", 2, "", "Automatic footing bars: first catalog index");
        DsgCfg.Def(g, "FootBarMaxIdx", 5, "", "Automatic footing bars: last catalog index");
        DsgCfg.Def(g, "TieFyMax", 420, "MPa", "Largest fy used for ties and stirrups", 1e3);
        DsgCfg.Def(g, "ColLapFactor", 0.071, "", "Column compression lap: factor of fy db");
        DsgCfg.Def(g, "ContourAlpha", 1.0, "", "Biaxial load contour exponent (1: linear, 1.5: usual)");
        DsgCfg.Def(g, "ColDmoAshFactor", 1.0, "", "DMO column confinement area as a fraction of the DES requirement (C.21.3.5.7; 1.0 is conservative)");
        DsgCfg.Def(g, "FsOverturn", 1.5, "", "Footing safety factor, overturning");
        DsgCfg.Def(g, "FsSliding", 1.5, "", "Footing safety factor, sliding");
        DsgCfg.Def(g, "ServiceDivisor", 1.4, "", "Factored to service divisor when no service combination exists");
        const string j = "Joints";
        DsgCfg.Def(j, "JointPhi", 0.85, "", "Strength factor, joint shear");
        DsgCfg.Def(j, "JointAlphaDES", 1.25, "", "Beam bar stress factor in joints, DES");
        DsgCfg.Def(j, "JointAlphaOther", 1.0, "", "Beam bar stress factor in joints, DMO and DMI");
        DsgCfg.Def(j, "JointGamma4", 1.7, "", "Joint shear coefficient, beams on four faces");
        DsgCfg.Def(j, "JointGamma3", 1.2, "", "Joint shear coefficient, beams on three faces or two opposite faces");
        DsgCfg.Def(j, "JointGamma2", 1.0, "", "Joint shear coefficient, other joints");
        DsgCfg.Def(j, "BearingPhi", 0.65, "", "Strength factor, bearing");
        DsgCfg.Def(j, "BearingMaxK", 2.0, "", "Largest value of sqrt(A2/A1)");
        DsgCfg.Def(j, "FcColumnRatio", 0.7, "", "Smallest column to floor f'c ratio without special measures");
        DsgCfg.Def(j, "ColBeamRatio", 1.2, "", "Strong column - weak beam: sum Mnc / sum Mnb (C.21-4), DES and DMO");
        DsgCfg.Def(j, "DmoColFailMax", 0.10, "", "Largest fraction of DMO columns per story that may fail the strong column check (C.21.3.6.3)");
    }
}

// One verification of the design (a code check): demand, capacity, governing combination and place.
public sealed class RcCheck
{
    public string Name = "", Combo = "", Where = "", Unit = "";
    public double Demand, Capacity, Ratio;      // Ratio = Demand / Capacity (more than 1 means it fails)
    public bool Ok { get { return Ratio <= 1.0001; } }

    public static RcCheck Make(string name, string combo, string where, double demand, double capacity, string unit)
    {
        var c = new RcCheck { Name = name, Combo = combo ?? "", Where = where ?? "", Unit = unit ?? "", Demand = demand, Capacity = capacity };
        c.Ratio = capacity > 1e-12 ? demand / capacity : (demand > 1e-12 ? 1e9 : 0.0);
        return c;
    }
}

public static class RcChecks
{
    public static string Table(List<RcCheck> l)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(I18n.T("CODE CHECKS (governing combination and location of each one)"));
        sb.AppendLine((I18n.T("Check")).PadRight(40) + (I18n.T("Combination")).PadRight(18) + (I18n.T("Location")).PadRight(34)
            + (I18n.T("Demand")).PadLeft(10) + (I18n.T("Capacity")).PadLeft(11) + "  D/C   " + I18n.T("Status"));
        foreach (var c in l)
        {
            sb.AppendLine(Cut(c.Name, 39).PadRight(40) + Cut(c.Combo, 17).PadRight(18) + Cut(c.Where, 33).PadRight(34)
                + Num(c.Demand).PadLeft(10) + Num(c.Capacity).PadLeft(11) + "  " + RcFmt.N(Math.Min(c.Ratio, 99.99), 2).PadLeft(5) + "  "
                + (c.Ok ? "OK" : I18n.T("FAILS")) + (c.Unit.Length > 0 ? "  [" + c.Unit + "]" : ""));
        }
        return sb.ToString();
    }

    // Failure list with cause, combination and place (empty string when everything passes)
    public static string Failures(List<RcCheck> l)
    {
        var sb = new System.Text.StringBuilder();
        int n = 0;
        foreach (var c in l)
        {
            if (c.Ok) continue;
            n++;
            sb.AppendLine(n + ". " + c.Name + ": " + I18n.T("demand ") + Num(c.Demand) + " > " + I18n.T("capacity ") + Num(c.Capacity)
                + (c.Unit.Length > 0 ? " " + c.Unit : "") + "  (D/C = " + RcFmt.N(Math.Min(c.Ratio, 99.99), 2) + ")"
                + (c.Combo.Length > 0 ? I18n.T(" - combination ") + c.Combo : "")
                + (c.Where.Length > 0 ? I18n.T(" - at ") + c.Where : ""));
        }
        if (n == 0) return "";
        return Tx.F("FAILURES ({0})", n) + "\n" + sb.ToString();
    }

    public static string Worst(List<RcCheck> l)
    {
        RcCheck w = null;
        foreach (var c in l) if (!c.Ok && (w == null || c.Ratio > w.Ratio)) w = c;
        return w == null ? "" : w.Name;
    }

    static string Cut(string s, int n) { s = s ?? ""; return s.Length <= n ? s : s.Substring(0, n - 1) + "~"; }
    static string Num(double v)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return "-";
        double a = Math.Abs(v);
        return a >= 1000 ? RcFmt.N(v, 0) : (a >= 100 ? RcFmt.N(v, 1) : RcFmt.N(v, 2));
    }
}

public static class RcFmt
{
    public static string N(double v, int dec = 2)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return "-";
        return v.ToString("F" + dec, CultureInfo.InvariantCulture);
    }
    public static string Pct(double v) => N(v * 100.0, 0) + "%";
}

// Reinforcement catalog (configurable: Design > Design settings). Index = position in DsgCfg.Bars. Db [mm], Area [mm2].
public static class RcBars
{
    public static int Count { get { return DsgCfg.Bars.Count; } }
    public static int Clamp(int i) { return i < 0 ? 0 : (i >= Count ? Count - 1 : i); }
    public static string Name(int i) { return DsgCfg.Bars[Clamp(i)].Name; }
    public static double D(int i) { return DsgCfg.Bars[Clamp(i)].Db; }
    public static double A(int i) { return DsgCfg.Bars[Clamp(i)].Area; }
    public static int IndexOfDb(double db)
    {
        int best = 0; double bd = 1e300;
        for (int i = 0; i < Count; i++)
        {
            double dd = Math.Abs(DsgCfg.Bars[i].Db - db);
            if (dd < bd) { bd = dd; best = i; }
        }
        return best;
    }
    public static string NameOfDb(double db) { return Name(IndexOfDb(db)); }
    public static double AreaOfDb(double db) { return A(IndexOfDb(db)); }
    public static double MassKgM(double db) { return AreaOfDb(db) * 7.85e-3; } // steel 7850 kg/m3
}

// Code-dependent factors and formulas (NSR-10 Titulo C / ACI 318-19)
public sealed class RcCode
{
    public const double Es = 200000.0;   // MPa
    public const double Ecu = 0.003;

    public readonly RcCodeKind Kind;
    public RcCode(RcCodeKind kind) { Kind = kind; }

    public static RcCode FromModel(ModelDB m)
    {
        int v = m == null ? -1 : m.getParamValue(RcParams.Code);
        return new RcCode(v == 1 ? RcCodeKind.ACI318 : RcCodeKind.NSR10);
    }

    public string Name { get { return Kind == RcCodeKind.NSR10 ? "NSR-10" : "ACI 318-19"; } }

    public double PhiFlex { get { return DsgCfg.Get("PhiFlex"); } }
    public double PhiShear { get { return DsgCfg.Get("PhiShear"); } }
    public double PhiTied { get { return DsgCfg.Get("PhiTied"); } }
    public double PhiSpiral { get { return DsgCfg.Get("PhiSpiral"); } }
    public double ColRhoMin { get { return DsgCfg.Get("ColRhoMin"); } }
    public double ColRhoMax { get { return Kind == RcCodeKind.NSR10 ? 0.04 : 0.08; } }

    // Smallest ratio between the smaller and the perpendicular dimension of a DES column (NSR-10 C.21.6.1.2).
    // ACI 318-19 18.7.2.1 uses 0.4 whatever the size.
    public double ColSideRatioMin(double minDimMm)
    {
        if (Kind == RcCodeKind.ACI318) return 0.4;
        return minDimMm <= 300.0 ? 0.35 : (minDimMm <= 500.0 ? 0.25 : 0.20);
    }

    public double Beta1(double fc)
    {
        double b = 0.85 - 0.05 * (fc - 28.0) / 7.0;
        return Math.Max(0.65, Math.Min(0.85, b));
    }

    // Net tensile strain from which a section is tension-controlled (phi = 0.90)
    public double EtLimit(double fy)
    {
        return Kind == RcCodeKind.NSR10 ? 0.005 : fy / Es + 0.003;
    }

    // epsT: net tensile strain in the extreme tension steel (positive = tension)
    public double PhiFromStrain(double epsT, double fy, bool spiral)
    {
        double phiC = spiral ? PhiSpiral : PhiTied;
        double ey = fy / Es, el = EtLimit(fy);
        if (epsT <= ey) return phiC;
        if (epsT >= el) return PhiFlex;
        return phiC + (PhiFlex - phiC) * (epsT - ey) / (el - ey);
    }

    // Concrete shear strength [kN]. bw, d in mm; nuKN = axial force, compression positive; agMm2 = gross area.
    public double Vc(double fc, double bw, double d, double nuKN, double agMm2)
    {
        double sq = Math.Sqrt(fc), v;
        if (nuKN >= 0)
        {
            if (Kind == RcCodeKind.NSR10) v = 0.17 * (1.0 + nuKN * 1000.0 / (14.0 * agMm2)) * sq;      // C.11.2.1.2
            else v = Math.Min(0.17 * sq + nuKN * 1000.0 / (6.0 * agMm2), 0.42 * sq);                   // ACI 22.5.5.1(a)
        }
        else v = 0.0; // net tension: concrete contribution neglected (conservative)
        return v * bw * d / 1000.0;
    }

    public static double Ec(double fc) { return 4700.0 * Math.Sqrt(fc); }
}

// ---- shared small helpers -------------------------------------------------
public static class RcMath
{
    // Stirrup / tie spacing [mm] for the shear demand vuKN [kN]. av = area of all legs [mm2].
    // Returns spacing rounded down to 5 mm, minimum 0 when the section is insufficient (Vs > 0.66 sqrt(fc) bw d).
    public static double ShearSpacing(RcCode code, double vuKN, double fc, double fyt, double bw, double d,
        double av, double nuKN, double agMm2, bool ignoreVc, out double vcKN, out bool sectionOk)
    {
        double phi = code.PhiShear;
        vcKN = ignoreVc ? 0.0 : code.Vc(fc, bw, d, nuKN, agMm2);
        double vsKN = Math.Max(0.0, vuKN / phi - vcKN);
        double sq = Math.Sqrt(fc);
        double vsMaxKN = 0.66 * sq * bw * d / 1000.0;
        sectionOk = vsKN <= vsMaxKN + 1e-9;
        double sReq = vsKN > 1e-9 ? av * fyt * d / (vsKN * 1000.0) : 1e9;
        double sAvMin = av * fyt / (Math.Max(0.062 * sq, 0.35) * bw);
        double sMaxCode = vsKN <= 0.33 * sq * bw * d / 1000.0 ? Math.Min(d / 2.0, 600.0) : Math.Min(d / 4.0, 300.0);
        double s = Math.Min(sReq, Math.Min(sAvMin, sMaxCode));
        s = Math.Floor(s / 5.0) * 5.0;
        return s;
    }

    // Design moment strength [kN-m] of a rectangular section with tension steel as and (optional) compression steel asComp [mm2]
    public static double FlexCapacity(RcCode code, double as_, double asComp, double bw, double d, double dp, double fc, double fy, out double phi)
    {
        double b1 = code.Beta1(fc);
        double fsp = fy;
        double a = 0, c = 0;
        double asc = Math.Max(0.0, Math.Min(asComp, as_));
        for (int it = 0; it < 6; it++)
        {
            a = (as_ * fy - asc * fsp) / (0.85 * fc * bw);
            if (a < 0) a = 0;
            c = a / b1;
            if (asc > 0 && c > 1e-9)
            {
                double f = RcCode.Es * RcCode.Ecu * (c - dp) / c;
                fsp = Math.Max(0.0, Math.Min(fy, f));
            }
        }
        if (asc > 0 && fsp <= 0) { asc = 0; a = as_ * fy / (0.85 * fc * bw); c = a / b1; fsp = fy; }
        double mn = (as_ * fy - asc * fsp) * (d - a / 2.0) + asc * fsp * (d - dp);
        double epsT = c > 1e-9 ? RcCode.Ecu * (d - c) / c : 1.0;
        phi = code.PhiFromStrain(epsT, fy, false);
        return phi * mn * 1e-6;
    }
}
