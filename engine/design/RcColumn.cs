using System.Text;
namespace CEF;

// One load combination at one station of a column. Pu is COMPRESSION POSITIVE [kN].
public sealed class RcDemand
{
    public string Case = "";
    public double Pu;          // kN
    public double Muy, Muz;    // kN-m: moment about local y (depth H) and about local z (depth B)
    public double Vy, Vz;      // kN
}

public sealed class RcColumnInput
{
    public double B, H;                 // mm: B along local y, H along local z
    public double Fc, Fy, Cover;        // MPa, MPa, mm (clear cover to the tie)
    public int StirIdx = 0;
    public int LongIdx = -1;
    public RcDuctility Duct = RcDuctility.DMI;
    public double Height;               // m
    public double K = 1.0;
    public List<RcDemand> Demands = new List<RcDemand>();
}

public sealed class RcColumnResult
{
    public RcColumnInput Input;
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
    public List<string> Warnings = new List<string>();
    public string Report = "";
}

// Uniaxial design interaction curve (phi Pn, phi Mn) of a rectangular section with discrete bars
public sealed class RcPmCurve
{
    public double[] PhiP = new double[0], PhiM = new double[0];   // kN, kN-m
    public double P0, PhiPmax;                                      // kN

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
    public static double ContourAlpha = 1.0;
    const int Steps = 60;

    // b = width perpendicular to bending, h = depth in the bending direction.
    // nb = bars in the extreme rows (parallel to b), nh = number of rows.
    public static RcPmCurve BuildCurve(RcCode code, double b, double h, int nb, int nh, double db, double dp, double fc, double fy)
    {
        var rows = new List<double>();   // y of each bar, measured from the compression face
        var areas = new List<double>();
        double ab = Math.PI / 4.0 * db * db;
        ab = RcBars.AreaOfDb(db);
        for (int j = 0; j < nh; j++)
        {
            double y = nh > 1 ? dp + j * (h - 2.0 * dp) / (nh - 1) : h / 2.0;
            int cnt = (j == 0 || j == nh - 1) ? nb : 2;
            rows.Add(y); areas.Add(cnt * ab);
        }
        double ast = 0; foreach (double a in areas) ast += a;
        double ag = b * h;
        double b1 = code.Beta1(fc);
        double p0 = 0.85 * fc * (ag - ast) + fy * ast;
        double phiC = code.PhiTied;
        double phiPmax = 0.80 * phiC * p0;
        var cv = new RcPmCurve();
        cv.P0 = p0 / 1000.0; cv.PhiPmax = phiPmax / 1000.0;

        var pp = new List<double>(); var pm = new List<double>();
        pp.Add(phiPmax / 1000.0); pm.Add(0.0);
        double cmax = h / b1, cmin = 0.05 * h;
        double dtRow = rows[rows.Count - 1];
        for (int k = 0; k <= Steps; k++)
        {
            double c = cmax + (cmin - cmax) * k / Steps;
            double a = Math.Min(b1 * c, h);
            double cc = 0.85 * fc * b * a;
            double pn = cc, mn = cc * (h / 2.0 - a / 2.0);
            for (int i = 0; i < rows.Count; i++)
            {
                double eps = RcCode.Ecu * (c - rows[i]) / c;
                double fs = Math.Max(-fy, Math.Min(fy, RcCode.Es * eps));
                double f = fs - (rows[i] < a ? 0.85 * fc : 0.0);
                pn += areas[i] * f;
                mn += areas[i] * f * (h / 2.0 - rows[i]);
            }
            double epsT = RcCode.Ecu * (dtRow - c) / c;
            double phi = code.PhiFromStrain(epsT, fy, false);
            double phiP = Math.Min(phi * pn, phiPmax) / 1000.0;
            double phiM = phi * mn / 1e6;
            if (phiP > pp[pp.Count - 1]) phiP = pp[pp.Count - 1];
            pp.Add(phiP); pm.Add(Math.Max(phiM, 0.0));
        }
        double pt = -code.PhiFlex * ast * fy / 1000.0;
        pp.Add(Math.Min(pt, pp[pp.Count - 1])); pm.Add(0.0);
        cv.PhiP = pp.ToArray(); cv.PhiM = pm.ToArray();
        return cv;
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
        r.Input = inp; r.StirIdx = inp.StirIdx;
        if (inp.B <= 0 || inp.H <= 0 || inp.Height <= 0) { r.Warnings.Add("Geometría inválida."); r.Report = "Geometría inválida."; return r; }
        if (inp.Demands.Count == 0) { r.Warnings.Add("Sin resultados: ejecute el análisis."); r.Report = "Sin resultados."; return r; }

        double dt = RcBars.D(inp.StirIdx);
        double ag = inp.B * inp.H;
        var cands = new List<Cand>();
        int lo = inp.LongIdx >= 0 ? inp.LongIdx : 2;
        int hi = inp.LongIdx >= 0 ? inp.LongIdx : 6;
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
            r.Warnings.Add("No hay una distribución de barras que cumpla cuantía y separación: cambie la sección o el tamaño de barra.");
            r.Report = "Sin distribución de barras viable.";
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
            r.Warnings.Add("Sección insuficiente a flexocompresión con la cuantía máxima: aumente la sección o f'c.");
        }
        r.Nb = chosen.Nb; r.Nh = chosen.Nh; r.Idx = chosen.Idx; r.N = chosen.N;
        r.Ast = chosen.Ast; r.Rho = chosen.Ast / ag;
        r.RatioPM = chosenRatio; r.GoverningCase = chosenCase;

        double dbl = RcBars.D(r.Idx);
        bool special = inp.Duct == RcDuctility.DES;
        double bcore = inp.B - 2.0 * (inp.Cover + dt) - dbl, hcore = inp.H - 2.0 * (inp.Cover + dt) - dbl;
        double pitchB = bcore / (r.Nb - 1), pitchH = hcore / (r.Nh - 1);
        int xtB = Crossties(r.Nb, pitchB, dbl, special);   // crossties between the H faces?? -> legs parallel to local z
        int xtH = Crossties(r.Nh, pitchH, dbl, special);   // legs parallel to local y
        r.LegsZ = 2 + xtB; r.LegsY = 2 + xtH;
        double at = RcBars.A(inp.StirIdx);
        double fyt = Math.Min(inp.Fy, 420.0);

        // ---- shear (both directions, all demands)
        double sShear = 1e9; bool shOk = true;
        double worstV = 0;
        foreach (var dm in inp.Demands)
        {
            double nu = Math.Max(0.0, dm.Pu);
            // shear Vz resisted by the web of width B, depth along H, legs parallel to z
            double dz = inp.H - inp.Cover - dt - dbl / 2.0;
            double dy = inp.B - inp.Cover - dt - dbl / 2.0;
            double vc; bool ok;
            double s1 = RcMath.ShearSpacing(code, Math.Abs(dm.Vz), inp.Fc, fyt, inp.B, dz, r.LegsZ * at, nu, ag, false, out vc, out ok);
            if (!ok) shOk = false;
            double s2 = RcMath.ShearSpacing(code, Math.Abs(dm.Vy), inp.Fc, fyt, inp.H, dy, r.LegsY * at, nu, ag, false, out vc, out ok);
            if (!ok) shOk = false;
            sShear = Math.Min(sShear, Math.Min(s1, s2));
        }
        double minDim = Math.Min(inp.B, inp.H), maxDim = Math.Max(inp.B, inp.H);
        double sMid = Math.Min(sShear, Math.Min(Math.Min(16.0 * dbl, 48.0 * dt), minDim));
        sMid = Math.Floor(sMid / 5.0) * 5.0;
        double sConf = sMid;
        if (inp.Duct == RcDuctility.DMO)
            sConf = Math.Min(sMid, Math.Floor(Math.Min(Math.Min(8.0 * dbl, 24.0 * dt), Math.Min(minDim / 2.0, 300.0)) / 5.0) * 5.0);
        else if (special)
        {
            double hx = Math.Max(bcore / (r.LegsZ - 1), hcore / (r.LegsY - 1));
            double so = Math.Max(100.0, Math.Min(150.0, 100.0 + (350.0 - hx) / 3.0));
            double sd = Math.Min(Math.Min(minDim / 4.0, 6.0 * dbl), so);
            double ach = (inp.B - 2.0 * inp.Cover) * (inp.H - 2.0 * inp.Cover);
            double kAg = Math.Max(0.3 * (ag / ach - 1.0), 0.09);
            // legs parallel to y confine along the H core dimension and vice versa
            double sAshY = r.LegsY * at * fyt / (kAg * hcore * inp.Fc);
            double sAshZ = r.LegsZ * at * fyt / (kAg * bcore * inp.Fc);
            sConf = Math.Min(Math.Min(sMid, sd), Math.Floor(Math.Min(sAshY, sAshZ) / 5.0) * 5.0);
            if (minDim < 300) r.Warnings.Add("Dimensión menor que 300 mm (DES, C.21.6.1).");
            if (minDim / maxDim < 0.4) r.Warnings.Add("Relación entre dimensiones menor que 0.4 (DES, C.21.6.1).");
        }
        if (!shOk) r.Warnings.Add("Cortante excesivo (Vs > 0.66√f'c·bw·d): aumente la sección.");
        if (sConf < 50) { r.Warnings.Add("Separación de estribos < 50 mm: aumente el diámetro del estribo o la sección."); sConf = 50; }
        if (sMid < 50) sMid = 50;
        r.SConf = sConf; r.SMid = sMid;
        r.Lo = Math.Max(Math.Max(maxDim, inp.Height * 1000.0 / 6.0), 450.0) / 1000.0;
        if (r.LegsY > 2 || r.LegsZ > 2)
            r.Warnings.Add("Se requieren ganchos suplementarios (" + (r.LegsZ - 2) + " paralelos a z, " + (r.LegsY - 2) + " paralelos a y): el despiece no los dibuja.");

        // ratio of shear with the adopted spacing (confinement zone)
        double rv = 0;
        foreach (var dm in inp.Demands)
        {
            double nu = Math.Max(0.0, dm.Pu);
            double dz = inp.H - inp.Cover - dt - dbl / 2.0, dy = inp.B - inp.Cover - dt - dbl / 2.0;
            double vcz = code.Vc(inp.Fc, inp.B, dz, nu, ag), vcy = code.Vc(inp.Fc, inp.H, dy, nu, ag);
            double vsz = Math.Min(r.LegsZ * at * fyt * dz / sConf / 1000.0, 0.66 * Math.Sqrt(inp.Fc) * inp.B * dz / 1000.0);
            double vsy = Math.Min(r.LegsY * at * fyt * dy / sConf / 1000.0, 0.66 * Math.Sqrt(inp.Fc) * inp.H * dy / 1000.0);
            rv = Math.Max(rv, Math.Abs(dm.Vz) / (code.PhiShear * (vcz + vsz)));
            rv = Math.Max(rv, Math.Abs(dm.Vy) / (code.PhiShear * (vcy + vsy)));
        }
        r.RatioV = rv;

        // ---- slenderness (informative)
        double lu = inp.Height * 1000.0;
        double slY = inp.K * lu / (0.3 * inp.H), slZ = inp.K * lu / (0.3 * inp.B);
        if (Math.Max(slY, slZ) > 22.0)
            r.Warnings.Add("Esbeltez kl/r = " + RcFmt.N(Math.Max(slY, slZ), 0) + " > 22: no se incluyen efectos de segundo orden; use análisis P-Δ o magnifique momentos.");

        // ---- lap and embedment
        r.LapMm = Math.Max(300.0, Math.Ceiling(0.071 * inp.Fy * dbl / 50.0) * 50.0);
        double ldh = 0.24 * inp.Fy * dbl / Math.Sqrt(inp.Fc);
        r.EmbMm = Math.Ceiling(Math.Max(Math.Max(ldh, 8.0 * dbl), 150.0) / 50.0) * 50.0;

        r.Ratio = Math.Max(r.RatioPM, r.RatioV);
        r.Ok = pmOk && shOk && r.Ratio <= 1.0001;
        r.Report = BuildReport(r, code);
        return r;
    }

    static string BuildReport(RcColumnResult r, RcCode code)
    {
        var inp = r.Input;
        var sb = new StringBuilder();
        sb.AppendLine("COLUMNA  -  " + code.Name);
        sb.AppendLine("b (eje local y) = " + RcFmt.N(inp.B, 0) + " mm, h (eje local z) = " + RcFmt.N(inp.H, 0) + " mm, altura = " + RcFmt.N(inp.Height, 2) + " m");
        sb.AppendLine("f'c = " + RcFmt.N(inp.Fc, 1) + " MPa, fy = " + RcFmt.N(inp.Fy, 0) + " MPa, recubrimiento = " + RcFmt.N(inp.Cover, 0) + " mm, ductilidad = " + inp.Duct);
        sb.AppendLine("Casos (estaciones x combinaciones) evaluados: " + inp.Demands.Count);
        sb.AppendLine();
        sb.AppendLine("Refuerzo longitudinal: " + r.N + " " + RcBars.Name(r.Idx) + "  (" + r.Nb + " por cara b, " + r.Nh + " por cara h)");
        sb.AppendLine("As = " + RcFmt.N(r.Ast / 100.0, 2) + " cm2,  cuantía = " + RcFmt.N(r.Rho * 100.0, 2) + " %");
        sb.AppendLine("φPn,max = " + RcFmt.N(r.PhiPnMax, 0) + " kN");
        sb.AppendLine("Flexocompresión: demanda/capacidad = " + RcFmt.N(r.RatioPM, 2) + "  (caso: " + r.GoverningCase + ", contorno de carga α = " + RcFmt.N(ContourAlpha, 2) + ")");
        sb.AppendLine("Cortante: demanda/capacidad = " + RcFmt.N(r.RatioV, 2));
        sb.AppendLine("Estribos " + RcBars.Name(r.StirIdx) + " (" + r.LegsY + " ramas // y, " + r.LegsZ + " ramas // z): c/" + RcFmt.N(r.SConf, 0) + " mm en " + RcFmt.N(r.Lo, 2) + " m de cada extremo, c/" + RcFmt.N(r.SMid, 0) + " mm en el centro");
        sb.AppendLine("Empalme por compresión = " + RcFmt.N(r.LapMm, 0) + " mm, anclaje con gancho en la cimentación = " + RcFmt.N(r.EmbMm, 0) + " mm");
        sb.AppendLine("Relación demanda/capacidad máxima: " + RcFmt.N(r.Ratio, 2));
        foreach (var w in r.Warnings) sb.AppendLine("AVISO: " + w);
        return sb.ToString();
    }
}
