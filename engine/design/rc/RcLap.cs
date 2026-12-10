namespace CEF;

// Splice (lap) lengths and layout of the bars. NSR-10 C.12.2 (development), C.12.15 (tension), C.12.16 (compression), C.21 (special zones).
// All lengths in mm, stresses in MPa.
public static class RcLap
{
    // Development length in tension [mm] (C.12.2.2): clear spacing and cover not less than db, minimum stirrups or spacing of 2db
    public static double Development(double db, double fc, double fy, bool top)
    {
        double lam = DsgCfg.Get("Lambda"), psiT = top ? DsgCfg.Get("LapPsiTop") : 1.0, psiE = DsgCfg.Get("LapPsiE");
        double k = db <= 19.1 ? 2.1 : 1.7;
        double ld = fy * Math.Min(psiT * psiE, 1.7) / (k * lam * Math.Sqrt(fc)) * db;
        return Math.Max(ld, DsgCfg.Get("LapMin"));
    }

    // Tension lap [mm]: class A 1.0 ld, class B 1.3 ld (C.12.15.1). cls 0 A, 1 B
    public static double Tension(double db, double fc, double fy, bool top, int cls)
    {
        double ld = Development(db, fc, fy, top);
        return Math.Max(DsgCfg.Get("LapMin"), (cls == 0 ? 1.0 : 1.3) * ld);
    }

    // Compression lap [mm] (C.12.16.1)
    public static double Compression(double db, double fc, double fy)
    {
        double l = fy <= 420.0 ? 0.071 * fy * db : (0.13 * fy - 24.0) * db;
        if (fc < 21.0) l *= 4.0 / 3.0;
        return Math.Max(l, DsgCfg.Get("LapMin"));
    }

    // Starts of the splices along a bar of total length [mm] cut in commercial lengths lcom: the pieces are placed as far as possible
    // and moved back when the lap would fall in a forbidden interval [a, b]. Empty list when no splice is needed.
    // ok is false when no valid position exists for some splice (the first allowed position is used).
    public static List<double> Splices(double total, double lap, double lcom, List<double[]> forbidden, out bool ok)
    {
        ok = true;
        var res = new List<double>();
        if (total <= lcom + 1e-6 || lcom <= lap + 1.0) return res;
        double cur = 0.0;
        int guard = 0;
        while (total - cur > lcom + 1e-6 && guard++ < 200)
        {
            double s = cur + lcom - lap, step = 10.0;
            double pos = -1;
            for (double c = s; c > cur + lap + 1.0; c -= step)
                if (Allowed(c, lap, forbidden)) { pos = c; break; }
            if (pos < 0) { ok = false; pos = s; }
            res.Add(pos);
            cur = pos;
        }
        return res;
    }

    static bool Allowed(double s, double lap, List<double[]> forbidden)
    {
        if (forbidden == null) return true;
        foreach (var f in forbidden)
            if (s < f[1] && s + lap > f[0]) return false;
        return true;
    }

    // Pieces [start, end] of a bar of the given total length with splices starting at the given positions (each piece overlaps the next by lap)
    public static List<double[]> Pieces(double total, double lap, List<double> splices)
    {
        var l = new List<double[]>();
        double a = 0;
        foreach (double s in splices) { l.Add(new[] { a, s + lap }); a = s; }
        l.Add(new[] { a, total });
        return l;
    }
}

// One splice group listed in the schedule
public sealed class RcLapInfo
{
    public int Mark;
    public double Db;                   // mm
    public double Lap;                  // mm
    public int Count;                   // number of splices (per bar x number of bars)
    public string Kind = "";            // text: class and type
    public string Where = "";
}
