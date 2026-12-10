using System.Text;
namespace CEF;

// Result of a connection check (bolted, welded, base plate)
public sealed class ConnResult
{
    public List<RcCheck> Checks = new List<RcCheck>();
    public List<string> Notes = new List<string>();
    public double Ratio;
    public bool Ok;
    public string Report = "";

    public void Close(string title, string header)
    {
        double mx = 0; bool ok = true;
        foreach (var c in Checks) { mx = Math.Max(mx, c.Ratio); if (!c.Ok) ok = false; }
        Ratio = mx; Ok = ok;
        var sb = new StringBuilder();
        sb.AppendLine(title);
        if (header.Length > 0) sb.AppendLine(header);
        sb.AppendLine();
        string fl = RcChecks.Failures(Checks);
        sb.AppendLine(fl.Length > 0 ? fl : I18n.T("All the checks pass.") + "\n");
        sb.Append(RcChecks.Table(Checks));
        foreach (var n in Notes) sb.AppendLine(I18n.T("NOTE: ") + n);
        Report = sb.ToString();
    }
}

public sealed class BoltInput
{
    public int Grade = 1, DiaIdx = 1;           // catalog indexes (SteelCfg)
    public bool ThreadsExcl;                    // threads excluded from the shear plane
    public bool SlipCritical;
    public int Nc = 2, Nr = 3;                  // bolts along x (columns) and along y (rows)
    public double Sx = 70, Sy = 70, Lev = 40, Leh = 40;   // mm. Lev: edge distance along y, Leh: along x
    public double Tp = 10, fyPl = 250, fuPl = 400;        // mm, MPa: connected plate
    public double Ubs = 1.0;                    // block shear tension stress factor
    public double V1, V2, Nt, M;                // kN along x, kN along y, kN tension normal to the plane, kN-m in the plane
}

public sealed class WeldInput
{
    public int Shape;                           // 0 line, 1 two parallel lines, 2 C shape, 3 box
    public double L = 200, B = 100;             // mm: length of the vertical lines, width of the group
    public double W = 6;                        // mm: fillet leg size
    public double Tp = 10, fyPl = 250, fuPl = 400;   // thinner connected part
    public double V1, V2, Nt, M;                // kN along x, kN along y, kN normal to the plane, kN-m in the plane
}

// Generic connection checks, AISC 360-10 chapter J (= NSR-10 Titulo F.2.10). Units: N, mm, MPa inside; kN, kN-m in the checks.
public static class SteelConn
{
    public static string[] ShapeNames { get { return new[] { I18n.T("Line"), I18n.T("Two parallel lines"), I18n.T("C shape"), I18n.T("Box") }; } }

    // ------------------------------------------------------------------ bolted
    public static ConnResult Bolted(BoltInput i)
    {
        var r = new ConnResult();
        double d = SteelCfg.BoltD(i.DiaIdx), ab = Math.PI / 4.0 * d * d;
        int g = Math.Max(0, Math.Min(2, i.Grade));
        string gs = g.ToString();
        double fnt = DsgCfg.Get("Boltfnt" + gs), fnv = DsgCfg.Get((i.ThreadsExcl ? "BoltfnvX" : "BoltfnvN") + gs);
        double phi = DsgCfg.Get("BoltPhi"), dh = d + DsgCfg.Get("BoltHoleExtra");
        int nc = Math.Max(1, i.Nc), nr = Math.Max(1, i.Nr), n = nc * nr;
        // Table F.2.10.3-2 note a: fnv is reduced to 83.3 % when the bolt pattern is longer than 965 mm
        double patternLen = Math.Max((nc - 1) * i.Sx, (nr - 1) * i.Sy);
        if (patternLen > 965.0)
        {
            fnv *= 0.833;
            r.Notes.Add(I18n.T("Bolt pattern longer than 965 mm: fnv reduced to 83.3 % (Table F.2.10.3-2)."));
        }
        double ip = 0;
        var xs = new double[n]; var ys = new double[n];
        for (int a = 0; a < nc; a++)
            for (int b = 0; b < nr; b++)
            {
                int k = a * nr + b;
                xs[k] = (a - (nc - 1) / 2.0) * i.Sx; ys[k] = (b - (nr - 1) / 2.0) * i.Sy;
                ip += xs[k] * xs[k] + ys[k] * ys[k];
            }
        double v1 = Math.Abs(i.V1) * 1e3, v2 = Math.Abs(i.V2) * 1e3, mm = Math.Abs(i.M) * 1e6;
        double rmax = 0;
        for (int s1 = -1; s1 <= 1; s1 += 2)
            for (int s2 = -1; s2 <= 1; s2 += 2)
                for (int k = 0; k < n; k++)
                {
                    double px = s1 * v1 / n - (ip > 0 ? mm * ys[k] / ip : 0.0);
                    double py = s2 * v2 / n + (ip > 0 ? mm * xs[k] / ip : 0.0);
                    rmax = Math.Max(rmax, Math.Sqrt(px * px + py * py));
                }
        double tb = Math.Abs(i.Nt) * 1e3 / n;
        string cmb = "";
        string where = Tx.F("Governing bolt, {0} bolts", n);
        r.Checks.Add(RcCheck.Make(I18n.T("Bolt shear"), cmb, where, rmax / 1e3, phi * fnv * ab / 1e3, "kN"));
        if (tb > 0)
        {
            r.Checks.Add(RcCheck.Make(I18n.T("Bolt tension"), cmb, where, tb / 1e3, phi * fnt * ab / 1e3, "kN"));
            double frv = rmax / ab;
            double fntp = Math.Min(fnt, 1.3 * fnt - fnt / (phi * fnv) * frv);
            r.Checks.Add(RcCheck.Make(I18n.T("Bolt shear and tension combined"), cmb, where, tb / 1e3, phi * Math.Max(fntp, 0.0) * ab / 1e3, "kN"));
        }
        double lc = i.Lev - dh / 2.0;
        lc = Math.Min(lc, i.Leh - dh / 2.0);
        if (nr > 1) lc = Math.Min(lc, i.Sy - dh);
        if (nc > 1) lc = Math.Min(lc, i.Sx - dh);
        double rn = Math.Min(1.2 * Math.Max(lc, 0) * i.Tp * i.fuPl, 2.4 * d * i.Tp * i.fuPl);
        r.Checks.Add(RcCheck.Make(I18n.T("Bearing and tear-out"), cmb, where, rmax / 1e3, phi * rn / 1e3, "kN"));
        double fub = DsgCfg.Get("Boltfu" + gs);
        if (i.SlipCritical)
        {
            if (fub <= 0) r.Notes.Add(I18n.T("The bolt grade has no pretension: slip-critical check omitted."));
            else
            {
                double tpre = 0.7 * fub * ab, du = DsgCfg.Get("SlipDu");
                double rs = DsgCfg.Get("SlipMu") * du * DsgCfg.Get("SlipHf") * tpre * (1.0 - tb / (du * tpre));
                r.Checks.Add(RcCheck.Make(I18n.T("Slip resistance"), cmb, where, rmax / 1e3, DsgCfg.Get("SlipPhi") * Math.Max(rs, 0.0) / 1e3, "kN"));
            }
        }
        if (nc > 1) r.Checks.Add(RcCheck.Make(I18n.T("Minimum spacing along x"), "", "", DsgCfg.Get("BoltMinSpaceK") * d, i.Sx, "mm"));
        if (nr > 1) r.Checks.Add(RcCheck.Make(I18n.T("Minimum spacing along y"), "", "", DsgCfg.Get("BoltMinSpaceK") * d, i.Sy, "mm"));
        r.Checks.Add(RcCheck.Make(I18n.T("Minimum edge distance"), "", "", SteelCfg.BoltMinEdge(d), Math.Min(i.Lev, i.Leh), "mm"));

        // block shear (J4.3) in both directions: shear along y with tension along x, and the reverse
        double t = i.Tp, fy = i.fyPl, fu = i.fuPl, ubs = i.Ubs;
        for (int dir = 0; dir < 2; dir++)
        {
            double force = dir == 0 ? v2 : v1;
            if (force <= 0) continue;
            int nShear = dir == 0 ? nr : nc, nTens = dir == 0 ? nc : nr;
            double sShear = dir == 0 ? i.Sy : i.Sx, sTens = dir == 0 ? i.Sx : i.Sy;
            double eShear = dir == 0 ? i.Lev : i.Leh, eTens = dir == 0 ? i.Leh : i.Lev;
            double lgv = eShear + (nShear - 1) * sShear, lgt = (nTens - 1) * sTens + eTens;
            double anv = (lgv - (nShear - 0.5) * dh) * t, agv = lgv * t, ant = (lgt - (nTens - 0.5) * dh) * t;
            double rbs = Math.Min(0.6 * fu * anv + ubs * fu * ant, 0.6 * fy * agv + ubs * fu * ant);
            r.Checks.Add(RcCheck.Make(dir == 0 ? I18n.T("Block shear, load along y") : I18n.T("Block shear, load along x"), cmb, "", force / 1e3, 0.75 * Math.Max(rbs, 0) / 1e3, "kN"));
        }
        // plate strip sections
        double wy = (nr - 1) * i.Sy + 2.0 * i.Lev;
        if (v1 > 0)
        {
            double ag = wy * t, an = (wy - nr * dh) * t;
            r.Checks.Add(RcCheck.Make(I18n.T("Plate tension, yielding and rupture"), cmb, "", v1 / 1e3, Math.Min(0.9 * fy * ag, 0.75 * fu * Math.Max(an, 0)) / 1e3, "kN"));
        }
        if (v2 > 0)
        {
            double agv = wy * t, anv = (wy - nr * dh) * t;
            r.Checks.Add(RcCheck.Make(I18n.T("Plate shear, yielding and rupture"), cmb, "", v2 / 1e3, Math.Min(1.0 * 0.6 * fy * agv, 0.75 * 0.6 * fu * Math.Max(anv, 0)) / 1e3, "kN"));
        }
        r.Notes.Add(I18n.T("Elastic method with the worst sign combination of the forces; prying action and plate bending are not checked."));
        r.Notes.Add(I18n.T("Tear-out uses the smallest clear distance of the group; the plate section is the strip of the bolt group."));
        r.Close(Tx.F("Bolted connection {0}", n + " x " + SteelCfg.BoltGrades[g] + " d" + RcFmt.N(d, 0)),
            Tx.F("Plate {0} mm, fy {1} MPa, fu {2} MPa", RcFmt.N(t, 0), RcFmt.N(fy, 0), RcFmt.N(fu, 0)));
        return r;
    }

    // ------------------------------------------------------------------ welded
    sealed class Elem { public double x, y, dl, ux, uy; }

    static void AddSeg(List<Elem> l, double x0, double y0, double x1, double y1)
    {
        double len = Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
        if (len < 1e-9) return;
        const int n = 40;
        for (int k = 0; k < n; k++)
        {
            double t = (k + 0.5) / n;
            l.Add(new Elem { x = x0 + t * (x1 - x0), y = y0 + t * (y1 - y0), dl = len / n, ux = (x1 - x0) / len, uy = (y1 - y0) / len });
        }
    }

    public static ConnResult Welded(WeldInput i)
    {
        var r = new ConnResult();
        var el = new List<Elem>();
        double L = i.L, B = i.B;
        switch (i.Shape)
        {
            case 0: AddSeg(el, 0, 0, 0, L); break;
            case 1: AddSeg(el, 0, 0, 0, L); AddSeg(el, B, 0, B, L); break;
            case 2: AddSeg(el, 0, 0, 0, L); AddSeg(el, 0, 0, B, 0); AddSeg(el, 0, L, B, L); break;
            default: AddSeg(el, 0, 0, 0, L); AddSeg(el, B, 0, B, L); AddSeg(el, 0, 0, B, 0); AddSeg(el, 0, L, B, L); break;
        }
        double lt = 0, xc = 0, yc = 0;
        foreach (var e in el) { lt += e.dl; xc += e.dl * e.x; yc += e.dl * e.y; }
        if (lt <= 0 || i.W <= 0) { r.Notes.Add(I18n.T("The weld group has no length or no size.")); r.Close(I18n.T("Welded connection"), ""); return r; }
        xc /= lt; yc /= lt;
        double ip = 0;
        foreach (var e in el) ip += e.dl * ((e.x - xc) * (e.x - xc) + (e.y - yc) * (e.y - yc));
        double v1 = Math.Abs(i.V1) * 1e3, v2 = Math.Abs(i.V2) * 1e3, nt = Math.Abs(i.Nt) * 1e3, mm = Math.Abs(i.M) * 1e6;
        double fexx = DsgCfg.Get("Weldfexx"), phi = DsgCfg.Get("WeldPhi");
        bool inc = DsgCfg.GetInt("WeldDirInc") == 1;
        double throat = 0.707 * i.W;
        double worst = 0, qWorst = 0, qMax = 0;
        for (int s1 = -1; s1 <= 1; s1 += 2)
            for (int s2 = -1; s2 <= 1; s2 += 2)
                foreach (var e in el)
                {
                    double wx = s1 * v1 / lt - (ip > 0 ? mm * (e.y - yc) / ip : 0.0);
                    double wy = s2 * v2 / lt + (ip > 0 ? mm * (e.x - xc) / ip : 0.0);
                    double wz = nt / lt;
                    double wa = wx * e.ux + wy * e.uy, wp = Math.Abs(wx * e.uy - wy * e.ux);
                    double perp = Math.Sqrt(wp * wp + wz * wz);
                    double q = Math.Sqrt(wa * wa + perp * perp);
                    double th = Math.Atan2(perp, Math.Abs(wa));
                    double fnw = 0.6 * fexx * (inc ? 1.0 + 0.5 * Math.Pow(Math.Sin(th), 1.5) : 1.0);
                    double cap = phi * fnw * throat;
                    double ratio = q / cap;
                    if (ratio > worst) { worst = ratio; qWorst = q; }
                    qMax = Math.Max(qMax, q);
                }
        double capWorst = worst > 1e-12 ? qWorst / worst : phi * 0.6 * fexx * throat;
        string where = Tx.F("Weld group length {0} mm", RcFmt.N(lt, 0));
        r.Checks.Add(RcCheck.Make(I18n.T("Weld force per length [kN/m]"), "", where, qWorst, capWorst, ""));
        r.Checks.Add(RcCheck.Make(I18n.T("Weld leg size, required against provided"), "", "", Math.Max(i.W * worst, 0), i.W, "mm"));
        double tp = i.Tp;
        r.Checks.Add(RcCheck.Make(I18n.T("Base metal shear rupture [kN/m]"), "", "", qMax, 0.75 * 0.6 * i.fuPl * tp, ""));
        double wmin = tp <= 6 ? 3 : (tp <= 13 ? 5 : (tp <= 19 ? 6 : 8));
        double wmax = tp >= 6 ? tp - 2 : tp;
        r.Checks.Add(RcCheck.Make(I18n.T("Minimum leg size"), "", "", wmin, i.W, "mm"));
        r.Checks.Add(RcCheck.Make(I18n.T("Maximum leg size"), "", "", i.W, wmax, "mm"));
        // F.2.10.2.2: the effective length of a fillet weld is not less than 4 times its leg size
        double lShort = double.MaxValue;
        foreach (var e in el) lShort = Math.Min(lShort, e.dl);
        r.Checks.Add(RcCheck.Make(I18n.T("Minimum length of each fillet weld segment (4 x leg size)"), "", "", 4.0 * i.W, lShort, "mm"));
        r.Notes.Add(I18n.T("Vector elastic method with the worst sign combination; the force normal to the plane is added to the perpendicular component."));
        if (!inc) r.Notes.Add(I18n.T("Directional strength increase not used."));
        r.Close(Tx.F("Welded connection {0}", ShapeNames[Math.Max(0, Math.Min(3, i.Shape))] + " w" + RcFmt.N(i.W, 0)),
            Tx.F("L {0} mm, B {1} mm, fexx {2} MPa, plate {3} mm", RcFmt.N(L, 0), RcFmt.N(B, 0), RcFmt.N(fexx, 0), RcFmt.N(tp, 0)));
        return r;
    }
}
