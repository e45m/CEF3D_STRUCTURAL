using System.Text;
namespace CEF;

// Forces of ONE combination along a member, already projected on the bending plane being designed.
// Arrays are sorted by X. "L" values are the left (i-) side of each station, "R" the right (j+) side.
public sealed class RcStationSet
{
    public string Name = "";
    public double[] X = new double[0];     // m
    public double[] ML = new double[0], MR = new double[0];   // kN-m
    public double[] VL = new double[0], VR = new double[0];   // kN
    public double[] NL = new double[0], NR = new double[0];   // kN, compression POSITIVE

    static double Interp(double[] x, double[] right, double[] left, double q)
    {
        int n = x.Length;
        if (n == 0) return 0.0;
        if (q <= x[0]) return right[0];
        if (q >= x[n - 1]) return left[n - 1];
        for (int k = 0; k < n - 1; k++)
        {
            if (q <= x[k + 1])
            {
                double x0 = x[k], x1 = x[k + 1];
                if (x1 - x0 < 1e-12) return left[k + 1];
                return right[k] + (left[k + 1] - right[k]) * (q - x0) / (x1 - x0);
            }
        }
        return left[n - 1];
    }
    public double MAt(double q) { return 0.5 * (Interp(X, MR, ML, q) + Interp(X, ML, MR, q)); }
    public double VAt(double q) { return Interp(X, VR, VL, q); }
    public double NAt(double q) { return 0.5 * (Interp(X, NR, NL, q) + Interp(X, NL, NR, q)); }

    public double MaxAbsV(double xa, double xb)
    {
        double m = Math.Max(Math.Abs(VAt(xa)), Math.Abs(VAt(xb)));
        for (int k = 0; k < X.Length; k++)
            if (X[k] > xa && X[k] < xb) m = Math.Max(m, Math.Max(Math.Abs(VL[k]), Math.Abs(VR[k])));
        return m;
    }
    public List<double> Samples(double xa, double xb)
    {
        var l = new List<double>();
        l.Add(xa); l.Add(xb);
        for (int k = 0; k < X.Length; k++) if (X[k] > xa && X[k] < xb) l.Add(X[k]);
        return l;
    }
}

public sealed class RcBeamInput
{
    public double Bw, H;            // mm: width and total depth in the bending plane
    public double Fc, Fy;           // MPa
    public double Cover;            // mm, clear cover to the stirrup
    public int StirIdx = 0;
    public int LongIdx = -1;        // -1 = automatic
    public RcDuctility Duct = RcDuctility.DMI;
    public double L;                // m, member length (node to node)
    public double SupportW = 400;   // mm
    public bool PosBottom = true;
    public List<RcStationSet> Cases = new List<RcStationSet>();
}

public sealed class RcBeamZone
{
    public string Name = "";
    public double Mpos, Mneg, Vu;                 // demands: kN-m, kN-m, kN
    public double AsBotReq, AsTopReq;             // mm2
    public double AsBotProv, AsTopProv;           // mm2
    public double RatioBot, RatioTop, RatioV;
    public double S;                              // adopted stirrup spacing, mm
}

public sealed class RcBeamResult
{
    public RcBeamInput Input;
    public RcBeamZone[] Zones = new RcBeamZone[3];
    public double D;                               // effective depth used, mm
    public int N1, I1, N2, I2, N3, I3;             // bottom continuous / top continuous / extra top bars at each support
    public int LayersBot = 1, LayersTop = 1;
    public double Lb;                              // m, length of the extra top bars measured from the support face
    public int StirIdx;
    public double S1, S2, ZoneLen;                 // mm, mm, m
    public double Ratio;                           // governing ratio
    public bool Ok;
    public List<string> Warnings = new List<string>();
    public string Report = "";
}

public static class RcBeamDesign
{
    internal struct Flex { public double As, AsComp; public bool Ok; }

    internal static Flex FlexureAs(RcCode code, double muKNm, double bw, double d, double dp, double fc, double fy)
    {
        var r = new Flex();
        r.Ok = true;
        double asMin = Math.Max(0.25 * Math.Sqrt(fc) / fy, 1.4 / fy) * bw * d;
        double b1 = code.Beta1(fc);
        double et = code.EtLimit(fy);
        double cmax = RcCode.Ecu / (RcCode.Ecu + et) * d;
        double amax = b1 * cmax;
        double mnMax = 0.85 * fc * bw * amax * (d - amax / 2.0);
        double mReq = Math.Abs(muKNm) * 1e6 / code.PhiFlex;
        if (mReq <= mnMax)
        {
            double rn = mReq / (bw * d * d);
            double arg = 1.0 - 2.0 * rn / (0.85 * fc);
            if (arg < 0) arg = 0;
            double rho = 0.85 * fc / fy * (1.0 - Math.Sqrt(arg));
            r.As = Math.Max(rho * bw * d, asMin);
            r.AsComp = 0;
        }
        else
        {
            double m2 = mReq - mnMax;
            double fsp = Math.Min(fy, RcCode.Es * RcCode.Ecu * (cmax - dp) / cmax);
            if (fsp <= 0 || d - dp <= 0) { r.Ok = false; r.As = 0; return r; }
            r.AsComp = m2 / (fsp * (d - dp));
            r.As = 0.85 * fc * bw * amax / fy + r.AsComp * fsp / fy;
            if (r.As + r.AsComp > 0.04 * bw * d * 1.25) r.Ok = false;
        }
        return r;
    }

    // Number of bars of diameter db that fit in one layer
    static int MaxPerLayer(double bw, double cover, double dt, double db)
    {
        double clear = Math.Max(25.0, db);
        int n = (int)Math.Floor((bw - 2.0 * (cover + dt) + clear) / (db + clear));
        return Math.Max(n, 2);
    }

    // Selects bar size and count for a required area. Returns number of layers (1 or 2+).
    static void PickBars(double areaReq, int minN, int fixedIdx, double bw, double cover, double dt,
        out int n, out int idx, out int layers)
    {
        int lo = fixedIdx >= 0 ? fixedIdx : 1;
        int hi = fixedIdx >= 0 ? fixedIdx : 6;
        n = minN; idx = hi; layers = 1;
        for (int i = lo; i <= hi; i++)
        {
            int cnt = Math.Max(minN, (int)Math.Ceiling(areaReq / RcBars.A(i) - 1e-9));
            int nmax = MaxPerLayer(bw, cover, dt, RcBars.D(i));
            if (cnt <= nmax) { n = cnt; idx = i; layers = 1; return; }
        }
        idx = hi;
        n = Math.Max(minN, (int)Math.Ceiling(areaReq / RcBars.A(idx) - 1e-9));
        int nm = MaxPerLayer(bw, cover, dt, RcBars.D(idx));
        layers = (int)Math.Ceiling((double)n / nm);
    }

    static double Mpr(double as_, double bw, double d, double fc, double fy)
    {
        double a = 1.25 * as_ * fy / (0.85 * fc * bw);
        return 1.25 * as_ * fy * (d - a / 2.0) * 1e-6; // kN-m
    }

    public static RcBeamResult Run(RcBeamInput inp, RcCode code)
    {
        var r = new RcBeamResult();
        r.Input = inp;
        r.StirIdx = inp.StirIdx;
        for (int z = 0; z < 3; z++) r.Zones[z] = new RcBeamZone();
        r.Zones[0].Name = "Apoyo izq."; r.Zones[1].Name = "Centro"; r.Zones[2].Name = "Apoyo der.";
        double L = inp.L;
        if (L <= 0 || inp.Bw <= 0 || inp.H <= 0) { r.Warnings.Add("Geometría inválida."); r.Report = "Geometría inválida."; return r; }
        if (inp.Cases.Count == 0) { r.Warnings.Add("Sin resultados: ejecute el análisis."); r.Report = "Sin resultados."; return r; }

        double sgn = inp.PosBottom ? 1.0 : -1.0;
        double dt = RcBars.D(inp.StirIdx);
        double dbGuess = inp.LongIdx >= 0 ? RcBars.D(inp.LongIdx) : 19.1;
        double dp = inp.Cover + dt + dbGuess / 2.0;
        double d = inp.H - dp;
        if (d <= 50) { r.Warnings.Add("Peralte efectivo insuficiente (revise recubrimiento)."); r.Report = "Peralte insuficiente."; return r; }

        double[] zx0 = { 0.0, 0.25 * L, 0.75 * L };
        double[] zx1 = { 0.25 * L, 0.75 * L, L };

        // ---- demands
        foreach (var c in inp.Cases)
        {
            for (int z = 0; z < 3; z++)
            {
                foreach (double x in c.Samples(zx0[z], zx1[z]))
                {
                    double m = sgn * c.MAt(x);
                    if (m > r.Zones[z].Mpos) r.Zones[z].Mpos = m;
                    if (-m > r.Zones[z].Mneg) r.Zones[z].Mneg = -m;
                }
            }
        }

        double fyt = Math.Min(inp.Fy, 420.0);
        double av = 2.0 * RcBars.A(inp.StirIdx);
        double[] asBot = new double[3], asTop = new double[3], asBotC = new double[3], asTopC = new double[3];
        int pass = 0;
        bool insufficient = false;
        int n1 = 2, i1 = 1, n2 = 2, i2 = 1, n3 = 0, i3 = 1, lay1 = 1, lay2 = 1;
        while (true)
        {
            insufficient = false;
            for (int z = 0; z < 3; z++)
            {
                Flex fb = FlexureAs(code, r.Zones[z].Mpos, inp.Bw, d, dp, inp.Fc, inp.Fy);
                Flex ft = FlexureAs(code, r.Zones[z].Mneg, inp.Bw, d, dp, inp.Fc, inp.Fy);
                if (!fb.Ok || !ft.Ok) insufficient = true;
                asBot[z] = fb.As; asTop[z] = ft.As; asBotC[z] = fb.AsComp; asTopC[z] = ft.AsComp;
            }
            // ductility rules (C.21.3.4 / C.21.5.2)
            if (inp.Duct != RcDuctility.DMI)
            {
                double f = inp.Duct == RcDuctility.DES ? 0.5 : 1.0 / 3.0;
                asBot[0] = Math.Max(asBot[0], f * asTop[0]);
                asBot[2] = Math.Max(asBot[2], f * asTop[2]);
                double fa = inp.Duct == RcDuctility.DES ? 0.25 : 0.2;
                double mx = Math.Max(Math.Max(asTop[0], asTop[2]), Math.Max(asBot[0], asBot[2]));
                for (int z = 0; z < 3; z++)
                {
                    asBot[z] = Math.Max(asBot[z], fa * mx);
                    asTop[z] = Math.Max(asTop[z], fa * mx);
                }
            }
            double botMax = Math.Max(asBot[0], Math.Max(asBot[1], asBot[2]));
            double topEnd = Math.Max(asTop[0], asTop[2]);
            double topCont = Math.Max(asTop[1], 0.25 * topEnd);
            PickBars(botMax, 2, inp.LongIdx, inp.Bw, inp.Cover, dt, out n1, out i1, out lay1);
            PickBars(topCont, 2, inp.LongIdx, inp.Bw, inp.Cover, dt, out n2, out i2, out lay2);
            double extra = topEnd - n2 * RcBars.A(i2);
            n3 = 0; i3 = i2;
            if (extra > 1e-6)
            {
                int fixedIdx = inp.LongIdx >= 0 ? inp.LongIdx : i2;
                n3 = (int)Math.Ceiling(extra / RcBars.A(fixedIdx) - 1e-9);
                i3 = fixedIdx;
                int nmax = MaxPerLayer(inp.Bw, inp.Cover, dt, RcBars.D(i3));
                if (n2 + n3 > nmax && inp.LongIdx < 0 && i3 < 5)
                {
                    // try a bigger size for the extra bars
                    for (int k = i3 + 1; k <= 6; k++)
                    {
                        int cnt = (int)Math.Ceiling(extra / RcBars.A(k) - 1e-9);
                        if (n2 + cnt <= MaxPerLayer(inp.Bw, inp.Cover, dt, RcBars.D(k))) { i3 = k; n3 = cnt; break; }
                    }
                }
                double dbMax = Math.Max(RcBars.D(i2), RcBars.D(i3));
                int nm = MaxPerLayer(inp.Bw, inp.Cover, dt, dbMax);
                lay2 = (int)Math.Ceiling((double)(n2 + n3) / nm);
            }
            if (pass == 0 && (lay1 > 1 || lay2 > 1))
            {
                double dbL = Math.Max(RcBars.D(i1), Math.Max(RcBars.D(i2), RcBars.D(i3)));
                double dbRef = dbGuess;
                d = d - (dbL + Math.Max(25.0, dbL)) / 2.0 - (dbL - dbRef) / 2.0;
                dp = dp + (dbL - dbRef) / 2.0;
                pass = 1;
                continue;
            }
            break;
        }
        r.D = d; r.N1 = n1; r.I1 = i1; r.N2 = n2; r.I2 = i2; r.N3 = n3; r.I3 = i3;
        r.LayersBot = lay1; r.LayersTop = lay2;
        if (insufficient) r.Warnings.Add("Sección insuficiente a flexión (aumente b, h o f'c).");
        if (lay1 > 2 || lay2 > 2) r.Warnings.Add("Se requieren más de 2 capas de refuerzo longitudinal.");
        if (inp.Duct == RcDuctility.DES)
        {
            double rhoMax = Math.Max(Math.Max(asBot[0], asBot[1]), Math.Max(Math.Max(asBot[2], asTop[0]), Math.Max(asTop[1], asTop[2]))) / (inp.Bw * d);
            if (rhoMax > 0.025) r.Warnings.Add("Cuantía mayor que 0.025 (DES, C.21.5.2.1).");
            if (inp.Bw < 250) r.Warnings.Add("Ancho menor que 250 mm (DES, C.21.5.1.3).");
        }

        // ---- provided steel and flexural ratios
        double aB = n1 * RcBars.A(i1), a2 = n2 * RcBars.A(i2), a3 = n3 * RcBars.A(i3);
        for (int z = 0; z < 3; z++)
        {
            var zn = r.Zones[z];
            zn.AsBotReq = asBot[z]; zn.AsTopReq = asTop[z];
            zn.AsBotProv = aB;
            zn.AsTopProv = a2 + (z == 1 ? 0.0 : a3);
            double phi;
            double cb = RcMath.FlexCapacity(code, zn.AsBotProv, zn.AsTopProv, inp.Bw, d, dp, inp.Fc, inp.Fy, out phi);
            double ct = RcMath.FlexCapacity(code, zn.AsTopProv, zn.AsBotProv, inp.Bw, d, dp, inp.Fc, inp.Fy, out phi);
            zn.RatioBot = cb > 0 ? zn.Mpos / cb : 0;
            zn.RatioTop = ct > 0 ? zn.Mneg / ct : 0;
        }
        // extra top bars: length from the support (C.12.10.3: beyond the cut-off point by d or 12 db)
        double dbT = RcBars.D(i3);
        r.Lb = n3 > 0 ? 0.25 * L + Math.Max(d, 12.0 * dbT) / 1000.0 : 0.0;

        // ---- shear
        double dm = d / 1000.0;
        double xe = Math.Min(dm, 0.25 * L);
        double[] vu = new double[3];
        foreach (var c in inp.Cases)
        {
            vu[0] = Math.Max(vu[0], c.MaxAbsV(xe, 0.25 * L));
            vu[1] = Math.Max(vu[1], c.MaxAbsV(0.25 * L, 0.75 * L));
            vu[2] = Math.Max(vu[2], c.MaxAbsV(0.75 * L, L - xe));
        }
        double ln = Math.Max(0.1, L - inp.SupportW / 1000.0);
        double veSway = 0.0;
        if (inp.Duct != RcDuctility.DMI)
        {
            double mprTL = Mpr(r.Zones[0].AsTopProv, inp.Bw, d, inp.Fc, inp.Fy);
            double mprBL = Mpr(r.Zones[0].AsBotProv, inp.Bw, d, inp.Fc, inp.Fy);
            double mprTR = Mpr(r.Zones[2].AsTopProv, inp.Bw, d, inp.Fc, inp.Fy);
            double mprBR = Mpr(r.Zones[2].AsBotProv, inp.Bw, d, inp.Fc, inp.Fy);
            veSway = Math.Max((mprTL + mprBR) / ln, (mprBL + mprTR) / ln);
            r.Warnings.Add("Cortante de capacidad (C.21.5.4): se usa Ve = max(Vu, ΣMpr/ln) sin sumar el cortante gravitacional; verifique Ve.");
        }
        bool ignoreVc = inp.Duct == RcDuctility.DES;
        double[] vd = { Math.Max(vu[0], veSway), vu[1], Math.Max(vu[2], veSway) };
        double[] sz = new double[3];
        for (int z = 0; z < 3; z++)
        {
            double vc; bool ok;
            double s = RcMath.ShearSpacing(code, vd[z], inp.Fc, fyt, inp.Bw, d, av, 0.0, inp.Bw * inp.H, ignoreVc && z != 1, out vc, out ok);
            if (!ok) r.Warnings.Add("Cortante excesivo en " + r.Zones[z].Name + " (Vs > 0.66√f'c·bw·d): aumente la sección.");
            if (inp.Duct != RcDuctility.DMI && z != 1)
            {
                double dbMin = Math.Min(RcBars.D(i1), Math.Min(RcBars.D(i2), RcBars.D(i3)));
                s = Math.Min(s, Math.Floor(Math.Min(Math.Min(d / 4.0, 8.0 * dbMin), Math.Min(24.0 * dt, 300.0)) / 5.0) * 5.0);
            }
            if (s < 50) { r.Warnings.Add("Separación de estribos < 50 mm en " + r.Zones[z].Name + ": aumente diámetro o sección."); s = 50; }
            sz[z] = s;
            r.Zones[z].Vu = vd[z];
            r.Zones[z].S = s;
            double vcP = ignoreVc && z != 1 ? 0.0 : code.Vc(inp.Fc, inp.Bw, d, 0.0, inp.Bw * inp.H);
            double vsP = Math.Min(av * fyt * d / s / 1000.0, 0.66 * Math.Sqrt(inp.Fc) * inp.Bw * d / 1000.0);
            r.Zones[z].RatioV = vd[z] / (code.PhiShear * (vcP + vsP));
        }
        r.S1 = Math.Min(sz[0], sz[2]);
        r.S2 = sz[1];
        r.ZoneLen = Math.Max(2.0 * inp.H / 1000.0, 0.25 * L);

        double mxr = 0;
        for (int z = 0; z < 3; z++) mxr = Math.Max(mxr, Math.Max(r.Zones[z].RatioBot, Math.Max(r.Zones[z].RatioTop, r.Zones[z].RatioV)));
        r.Ratio = mxr;
        r.Ok = !insufficient && mxr <= 1.0001 && r.Warnings.FindAll(w => w.StartsWith("Cortante excesivo") || w.StartsWith("Sección insuf")).Count == 0;
        r.Report = BuildReport(r, code);
        return r;
    }

    static string BuildReport(RcBeamResult r, RcCode code)
    {
        var inp = r.Input;
        var sb = new StringBuilder();
        sb.AppendLine("VIGA  -  " + code.Name);
        sb.AppendLine("b = " + RcFmt.N(inp.Bw, 0) + " mm, h = " + RcFmt.N(inp.H, 0) + " mm, d = " + RcFmt.N(r.D, 0) + " mm, L = " + RcFmt.N(inp.L, 2) + " m");
        sb.AppendLine("f'c = " + RcFmt.N(inp.Fc, 1) + " MPa, fy = " + RcFmt.N(inp.Fy, 0) + " MPa, recubrimiento = " + RcFmt.N(inp.Cover, 0) + " mm, ductilidad = " + inp.Duct);
        sb.AppendLine("Combinaciones evaluadas: " + inp.Cases.Count);
        sb.AppendLine();
        sb.AppendLine("Zona          Mu+[kN-m] Mu-[kN-m]  As inf req/prov [cm2]  As sup req/prov [cm2]  Vu[kN]  s[mm]  Flex+  Flex-  Cort.");
        foreach (var z in r.Zones)
        {
            sb.AppendLine(z.Name.PadRight(13) + RcFmt.N(z.Mpos, 1).PadLeft(9) + RcFmt.N(z.Mneg, 1).PadLeft(10) + "  "
                + (RcFmt.N(z.AsBotReq / 100, 2) + " / " + RcFmt.N(z.AsBotProv / 100, 2)).PadLeft(20) + "   "
                + (RcFmt.N(z.AsTopReq / 100, 2) + " / " + RcFmt.N(z.AsTopProv / 100, 2)).PadLeft(20)
                + RcFmt.N(z.Vu, 1).PadLeft(8) + RcFmt.N(z.S, 0).PadLeft(7)
                + RcFmt.N(z.RatioBot, 2).PadLeft(7) + RcFmt.N(z.RatioTop, 2).PadLeft(7) + RcFmt.N(z.RatioV, 2).PadLeft(7));
        }
        sb.AppendLine();
        sb.AppendLine("Refuerzo inferior corrido: " + r.N1 + " " + RcBars.Name(r.I1) + (r.LayersBot > 1 ? " (" + r.LayersBot + " capas)" : ""));
        sb.AppendLine("Refuerzo superior corrido: " + r.N2 + " " + RcBars.Name(r.I2));
        if (r.N3 > 0) sb.AppendLine("Bastones en cada apoyo: " + r.N3 + " " + RcBars.Name(r.I3) + ", longitud " + RcFmt.N(r.Lb, 2) + " m desde el apoyo" + (r.LayersTop > 1 ? " (" + r.LayersTop + " capas superiores)" : ""));
        sb.AppendLine("Estribos " + RcBars.Name(r.StirIdx) + ": c/" + RcFmt.N(r.S1, 0) + " mm en " + RcFmt.N(r.ZoneLen, 2) + " m de cada apoyo, c/" + RcFmt.N(r.S2, 0) + " mm en el centro");
        sb.AppendLine("Relación demanda/capacidad máxima: " + RcFmt.N(r.Ratio, 2));
        foreach (var w in r.Warnings) sb.AppendLine("AVISO: " + w);
        return sb.ToString();
    }
}
