using System.Text;
namespace CEF;

// One combination of base reactions on a footing. P = vertical load pressing on the soil (compression +) [kN].
// Mx, My = moments about the global X and Y axes [kN-m]. Only magnitudes are used (worst sign).
public sealed class RcFootingCase
{
    public string Name = "";
    public double P, Mx, My;
}

public sealed class RcFootingInput
{
    public double B, L, H;                // m; 0 = automatic
    public double Qa = 150;               // kPa (net allowable)
    public double Cover = 0.075;          // m
    public double Fc = 21, Fy = 420;      // MPa
    public double ColX = 0.4, ColY = 0.4; // m
    public int BarIdx = -1;               // -1 = automatic
    public double ServiceDivisor = 1.4;   // factored -> service when no service combination exists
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
    public double Ratio;
    public bool Ok;
    public List<string> Warnings = new List<string>();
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

    // Overhang moment (per m of width) and shear at distance d from the column face, for pressures qE (edge) and qO (opposite edge)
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

    static double ServiceQ(RcFootingInput inp, double b, double l, double h, out string gov)
    {
        double w = 24.0 * b * l * h;   // footing self weight
        double worst = 0; gov = "";
        List<RcFootingCase> src = inp.Service.Count > 0 ? inp.Service : inp.Factored;
        double div = inp.Service.Count > 0 ? 1.0 : inp.ServiceDivisor;
        foreach (var c in src)
        {
            double p = c.P / div + w, mx = c.Mx / div, my = c.My / div;
            double qmin; bool part;
            double q = QMax(p, mx, my, b, l, out qmin, out part);
            if (q > worst) { worst = q; gov = c.Name; }
        }
        return worst;
    }

    struct Chk { public double Punch, PunchVu, PunchPhi, ShX, ShY, Q; }

    static Chk Checks(RcCode code, RcFootingInput inp, double b, double l, double h, double d)
    {
        var ck = new Chk();
        double sq = Math.Sqrt(inp.Fc);
        double phi = code.PhiShear;
        double cx = inp.ColX, cy = inp.ColY;
        double beta = Math.Max(cx, cy) / Math.Max(Math.Min(cx, cy), 1e-6);
        double bo = 2.0 * (cx + d) + 2.0 * (cy + d);
        double coef = Math.Min(0.33, Math.Min(0.17 * (1.0 + 2.0 / beta), 0.083 * (40.0 * d / bo + 2.0)));
        double phiVcP = phi * coef * sq * 1000.0 * bo * d;
        ck.PunchPhi = phiVcP;
        foreach (var c in inp.Factored)
        {
            double qmin; bool part;
            double qm = QMax(c.P, c.Mx, c.My, b, l, out qmin, out part);
            double vu = qm * (b * l - (cx + d) * (cy + d));
            double pv = Math.Min(vu, c.P) ;
            vu = Math.Max(pv, 0.0);
            if (vu / phiVcP > ck.Punch) { ck.Punch = vu / phiVcP; ck.PunchVu = vu; }
            double ex = Math.Abs(c.My) / Math.Max(c.P, 1e-9), ey = Math.Abs(c.Mx) / Math.Max(c.P, 1e-9);
            double qxMax, qxMin, qyMax, qyMin;
            DirPressures(c.P, ex, b, l, out qxMax, out qxMin);
            DirPressures(c.P, ey, l, b, out qyMax, out qyMin);
            double xo = (b - cx) / 2.0 - d, yo = (l - cy) / 2.0 - d;
            double vx = CantShear(qxMax, qxMin, b, xo) * l;
            double vy = CantShear(qyMax, qyMin, l, yo) * b;
            double pcx = phi * 0.17 * sq * 1000.0 * l * d, pcy = phi * 0.17 * sq * 1000.0 * b * d;
            ck.ShX = Math.Max(ck.ShX, vx / pcx);
            ck.ShY = Math.Max(ck.ShY, vy / pcy);
        }
        return ck;
    }

    static double SpacingFor(double asPerM, int idx, double hm)
    {
        double s = RcBars.A(idx) / Math.Max(asPerM, 1e-6) * 1000.0 / 1.0; // asPerM in mm2/m -> s in mm
        s = Math.Floor(s / 25.0) * 25.0;
        double smax = Math.Min(3.0 * hm * 1000.0, 450.0);
        return Math.Max(50.0, Math.Min(smax, s));
    }

    public static RcFootingResult Run(RcFootingInput inp, RcCode code)
    {
        var r = new RcFootingResult();
        r.Input = inp;
        if (inp.Factored.Count == 0) { r.Warnings.Add("Sin reacciones: ejecute el análisis."); r.Report = "Sin reacciones."; return r; }
        double pMaxS = 0;
        foreach (var c in inp.Factored) pMaxS = Math.Max(pMaxS, c.P);
        if (inp.Service.Count > 0) { pMaxS = 0; foreach (var c in inp.Service) pMaxS = Math.Max(pMaxS, c.P); }
        else pMaxS /= inp.ServiceDivisor;
        if (pMaxS <= 0) { r.Warnings.Add("La reacción vertical no comprime el suelo en ninguna combinación (¿signo de Fz?)."); r.Report = "Sin compresión."; return r; }
        if (inp.Qa <= 0) { r.Warnings.Add("Capacidad portante inválida."); r.Report = "qa inválida."; return r; }

        bool autoB = inp.B <= 0, autoL = inp.L <= 0, autoH = inp.H <= 0;
        double b = autoB ? Ceil05(Math.Max(Math.Sqrt(pMaxS / inp.Qa), inp.ColX + 0.4)) : inp.B;
        double l = autoL ? Ceil05(Math.Max(Math.Sqrt(pMaxS / inp.Qa), inp.ColY + 0.4)) : inp.L;
        double h = autoH ? 0.40 : inp.H;
        string gov = "";
        double q = 0;
        for (int outer = 0; outer < 4; outer++)
        {
            // plan size
            for (int it = 0; it < 300; it++)
            {
                q = ServiceQ(inp, b, l, h, out gov);
                if (q <= inp.Qa || (!autoB && !autoL)) break;
                double exr = 0, eyr = 0;
                foreach (var c in inp.Factored)
                {
                    exr = Math.Max(exr, Math.Abs(c.My) / Math.Max(c.P, 1e-9) / b);
                    eyr = Math.Max(eyr, Math.Abs(c.Mx) / Math.Max(c.P, 1e-9) / l);
                }
                bool incB;
                if (autoB && !autoL) incB = true;
                else if (!autoB && autoL) incB = false;
                else if (exr > eyr + 1e-9) incB = true;
                else if (eyr > exr + 1e-9) incB = false;
                else incB = b <= l;
                if (incB) b += 0.05; else l += 0.05;
            }
            // thickness
            if (autoH)
            {
                double hh = 0.30;
                for (; hh < 2.0; hh += 0.05)
                {
                    double dd = hh - inp.Cover - 0.02;
                    if (dd < 0.15) continue;
                    Chk ck = Checks(code, inp, b, l, hh, dd);
                    if (ck.Punch <= 1.0 && ck.ShX <= 1.0 && ck.ShY <= 1.0) break;
                }
                h = hh;
            }
            else break;
        }
        q = ServiceQ(inp, b, l, h, out gov);
        r.B = b; r.L = l; r.H = h;
        double d0 = h - inp.Cover - 0.02;
        r.D = d0;
        r.QMaxService = q; r.QRatio = q / inp.Qa;
        if (r.QRatio > 1.0001) r.Warnings.Add("Presión de contacto mayor que qa con las dimensiones dadas.");
        if (b < inp.ColX || l < inp.ColY) r.Warnings.Add("La zapata es menor que la columna.");

        Chk c0 = Checks(code, inp, b, l, h, d0);
        r.PunchRatio = c0.Punch; r.PunchVu = c0.PunchVu; r.PunchPhiVc = c0.PunchPhi;
        r.ShearRatioX = c0.ShX; r.ShearRatioY = c0.ShY;
        if (c0.Punch > 1.0001) r.Warnings.Add("Punzonamiento no cumple: aumente el espesor.");
        if (c0.ShX > 1.0001 || c0.ShY > 1.0001) r.Warnings.Add("Cortante en una dirección no cumple: aumente el espesor.");

        // ---- flexure (per metre of width)
        double momX = 0, momY = 0;
        foreach (var c in inp.Factored)
        {
            double ex = Math.Abs(c.My) / Math.Max(c.P, 1e-9), ey = Math.Abs(c.Mx) / Math.Max(c.P, 1e-9);
            double qxMax, qxMin, qyMax, qyMin;
            DirPressures(c.P, ex, b, l, out qxMax, out qxMin);
            DirPressures(c.P, ey, l, b, out qyMax, out qyMin);
            momX = Math.Max(momX, CantMoment(qxMax, qxMin, b, (b - inp.ColX) / 2.0));
            momY = Math.Max(momY, CantMoment(qyMax, qyMin, l, (l - inp.ColY) / 2.0));
        }
        int idx = inp.BarIdx >= 0 ? inp.BarIdx : 2;
        double asMinM = 0.0018 * 1000.0 * h * 1000.0;   // mm2 per m
        for (int pass = 0; pass < 6; pass++)
        {
            double db = RcBars.D(idx);
            double dx = h * 1000.0 - inp.Cover * 1000.0 - db / 2.0;      // bars parallel to X (bottom layer)
            double dy = dx - db;                                           // bars parallel to Y (second layer)
            RcBeamDesign.Flex fx = RcBeamDesign.FlexureAs(code, momX, 1000.0, dx, inp.Cover * 1000.0, inp.Fc, inp.Fy);
            RcBeamDesign.Flex fy = RcBeamDesign.FlexureAs(code, momY, 1000.0, dy, inp.Cover * 1000.0, inp.Fc, inp.Fy);
            double asX = Math.Max(fx.As, asMinM), asY = Math.Max(fy.As, asMinM);
            if (!fx.Ok || !fy.Ok) { r.Warnings.Add("Espesor insuficiente a flexión."); }
            r.AsReqX = asX / 100.0; r.AsReqY = asY / 100.0;
            double sx = SpacingFor(asX, idx, h), sy = SpacingFor(asY, idx, h);
            if ((sx < 100.0 || sy < 100.0) && inp.BarIdx < 0 && idx < 5) { idx++; continue; }
            r.IdxX = idx; r.IdxY = idx; r.SX = sx; r.SY = sy;
            break;
        }
        r.NX = (int)Math.Floor((l - 2.0 * inp.Cover) / (r.SX / 1000.0) + 1e-9) + 1;
        r.NY = (int)Math.Floor((b - 2.0 * inp.Cover) / (r.SY / 1000.0) + 1e-9) + 1;
        double dbb = RcBars.D(r.IdxX);
        double psi = dbb <= 19.1 ? 0.8 : 1.0;
        double ld = Math.Max(300.0, inp.Fy * psi * dbb / (2.75 * Math.Sqrt(inp.Fc)));
        double avail = Math.Min((b - inp.ColX) / 2.0, (l - inp.ColY) / 2.0) * 1000.0 - inp.Cover * 1000.0;
        if (ld > avail) r.Warnings.Add("Longitud de desarrollo " + RcFmt.N(ld, 0) + " mm > disponible " + RcFmt.N(avail, 0) + " mm: se requieren ganchos de 90° (el despiece los incluye).");

        r.Ratio = Math.Max(r.QRatio, Math.Max(r.PunchRatio, Math.Max(r.ShearRatioX, r.ShearRatioY)));
        r.Ok = r.Ratio <= 1.0001 && r.Warnings.FindAll(w => w.StartsWith("Espesor insuficiente")).Count == 0;
        r.Report = BuildReport(r, code, gov, ld, avail);
        return r;
    }

    static string BuildReport(RcFootingResult r, RcCode code, string gov, double ld, double avail)
    {
        var inp = r.Input;
        var sb = new StringBuilder();
        sb.AppendLine("ZAPATA AISLADA  -  " + code.Name);
        sb.AppendLine("B (X) = " + RcFmt.N(r.B, 2) + " m, L (Y) = " + RcFmt.N(r.L, 2) + " m, h = " + RcFmt.N(r.H, 2) + " m, d = " + RcFmt.N(r.D * 1000, 0) + " mm");
        sb.AppendLine("Columna " + RcFmt.N(inp.ColX, 2) + " x " + RcFmt.N(inp.ColY, 2) + " m,  f'c = " + RcFmt.N(inp.Fc, 1) + " MPa,  fy = " + RcFmt.N(inp.Fy, 0) + " MPa");
        sb.AppendLine("Cargas de servicio: " + (inp.Service.Count > 0 ? "combinación de servicio" : "envolvente mayorada / " + RcFmt.N(inp.ServiceDivisor, 2)) + " + peso propio de la zapata");
        sb.AppendLine("Presión máxima de servicio = " + RcFmt.N(r.QMaxService, 1) + " kPa  (qa = " + RcFmt.N(inp.Qa, 1) + " kPa, caso: " + gov + ")  ->  " + RcFmt.N(r.QRatio, 2));
        sb.AppendLine("Punzonamiento: Vu = " + RcFmt.N(r.PunchVu, 1) + " kN,  φVc = " + RcFmt.N(r.PunchPhiVc, 1) + " kN  ->  " + RcFmt.N(r.PunchRatio, 2));
        sb.AppendLine("Cortante una dirección: X " + RcFmt.N(r.ShearRatioX, 2) + ",  Y " + RcFmt.N(r.ShearRatioY, 2));
        sb.AppendLine("Refuerzo paralelo a X: As = " + RcFmt.N(r.AsReqX, 2) + " cm2/m -> " + r.NX + " " + RcBars.Name(r.IdxX) + " c/" + RcFmt.N(r.SX, 0) + " mm");
        sb.AppendLine("Refuerzo paralelo a Y: As = " + RcFmt.N(r.AsReqY, 2) + " cm2/m -> " + r.NY + " " + RcBars.Name(r.IdxY) + " c/" + RcFmt.N(r.SY, 0) + " mm");
        sb.AppendLine("Desarrollo: ld = " + RcFmt.N(ld, 0) + " mm, disponible = " + RcFmt.N(avail, 0) + " mm");
        sb.AppendLine("Relación demanda/capacidad máxima: " + RcFmt.N(r.Ratio, 2));
        foreach (var w in r.Warnings) sb.AppendLine("AVISO: " + w);
        return sb.ToString();
    }
}
