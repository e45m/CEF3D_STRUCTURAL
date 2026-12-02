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

// US customary bar designations. Index 0 = #3 ... 7 = #10 (same convention as the standalone design tools).
public static class RcBars
{
    public static readonly string[] Names = { "#3", "#4", "#5", "#6", "#7", "#8", "#9", "#10" };
    public static readonly double[] Db = { 9.5, 12.7, 15.9, 19.1, 22.2, 25.4, 28.7, 32.3 };      // mm
    public static readonly double[] Area = { 71, 129, 199, 284, 387, 510, 645, 819 };              // mm2
    public const int Count = 8;

    public static int Clamp(int i) { return i < 0 ? 0 : (i >= Count ? Count - 1 : i); }
    public static string Name(int i) { return Names[Clamp(i)]; }
    public static double D(int i) { return Db[Clamp(i)]; }
    public static double A(int i) { return Area[Clamp(i)]; }
    public static int IndexOfDb(double db)
    {
        int best = 0; double bd = 1e300;
        for (int i = 0; i < Count; i++)
        {
            double dd = Math.Abs(Db[i] - db);
            if (dd < bd) { bd = dd; best = i; }
        }
        return best;
    }
    public static string NameOfDb(double db) { return Names[IndexOfDb(db)]; }
    public static double AreaOfDb(double db) { return Area[IndexOfDb(db)]; }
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

    public double PhiFlex { get { return 0.90; } }
    public double PhiShear { get { return 0.75; } }
    public double PhiTied { get { return 0.65; } }
    public double PhiSpiral { get { return 0.75; } }
    public double ColRhoMin { get { return 0.01; } }
    public double ColRhoMax { get { return Kind == RcCodeKind.NSR10 ? 0.04 : 0.08; } }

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
