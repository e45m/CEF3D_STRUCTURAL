namespace CEF;

// The design engines work in N, mm, MPa (and kN, kN-m for forces). The model file stores strictly SI (m, kN, kPa).
// This table converts the units used by the engines to SI and back; it is used when results are persisted.
public static class DsgUnits
{
    // engine unit -> (SI unit, factor engine value -> SI value)
    public static bool ToSi(string unit, out string si, out double f)
    {
        switch (unit ?? "")
        {
            case "mm": si = "m"; f = 1e-3; return true;
            case "mm2": si = "m2"; f = 1e-6; return true;
            case "cm2": si = "m2"; f = 1e-4; return true;
            case "cm2/m": si = "m2/m"; f = 1e-4; return true;
            case "mm3": si = "m3"; f = 1e-9; return true;
            case "mm4": si = "m4"; f = 1e-12; return true;
            case "MPa": si = "kPa"; f = 1e3; return true;
            case "N/mm2": si = "kPa"; f = 1e3; return true;
            default: si = unit ?? ""; f = 1.0; return false;
        }
    }
    public static double Si(string unit, double v) { string s; double f; ToSi(unit, out s, out f); return v * f; }
    public static double FromSi(string unit, double v) { string s; double f; ToSi(unit, out s, out f); return v / f; }

    public const double MmToM = 1e-3, MToMm = 1e3, MPaToKPa = 1e3, KPaToMPa = 1e-3;
}
