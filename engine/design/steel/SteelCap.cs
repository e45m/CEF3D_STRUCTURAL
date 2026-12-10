namespace CEF;

// The profile or the demand is outside what the module implements: the element is omitted with this reason.
public sealed class SteelUnsupported : Exception { public SteelUnsupported(string msg) : base(msg) { } }

// Capacities of a steel member, AISC 360-10 (chapters B, D, E, F, G, H) = NSR-10 Titulo F. Units: N, mm, MPa, N-mm.
public sealed class SteelCap
{
    public readonly SteelProps P;
    public readonly double fy, fu, E, G;

    public SteelCap(SteelProps p, double fy, double fu, double e)
    {
        P = p; this.fy = fy; this.fu = fu > 0 ? fu : 1.25 * fy; E = e; G = e / 2.6;
    }

    double Sq { get { return Math.Sqrt(E / fy); } }

    // ------------------------------------------------------------ slenderness ratios
    // flange: wall in compression under strong axis bending; web: the other wall
    public double LamFlange
    {
        get
        {
            switch (P.Shape)
            {
                case SteelShape.I: return P.bf / (2.0 * P.tf);
                case SteelShape.Channel: return P.bf / P.tf;
                case SteelShape.HssRect: return (P.bf - 3.0 * P.tw) / P.tw;
                case SteelShape.Angle: return Math.Max(P.bf, P.d) / P.tw;
                default: return 0;
            }
        }
    }
    public double LamWeb
    {
        get
        {
            switch (P.Shape)
            {
                case SteelShape.I:
                case SteelShape.Channel: return (P.d - 2.0 * P.tf) / P.tw;
                case SteelShape.HssRect: return (P.d - 3.0 * P.tf) / P.tf;
                default: return 0;
            }
        }
    }
    public double LamRound { get { return P.Shape == SteelShape.HssRound ? P.d / P.tw : 0; } }

    // ------------------------------------------------------------ tension (D2)
    public double TensionYield() { return fy * P.A; }
    public double TensionRupture(double netRatio, double u) { return fu * netRatio * P.A * u; }

    // ------------------------------------------------------------ compression (E3, E7)
    // Reduction factor Q for slender elements (E7), with f = fy (conservative)
    public double Q(out string note)
    {
        note = "";
        double q = 1.0;
        switch (P.Shape)
        {
            case SteelShape.I:
            case SteelShape.Channel:
            {
                double lf = LamFlange, lim = 0.56 * Sq, lim2 = 1.03 * Sq, qs = 1.0;
                if (lf > lim2) qs = 0.69 * E / (fy * lf * lf);
                else if (lf > lim) qs = 1.415 - 0.74 * lf / Sq;
                double lw = LamWeb, qa = 1.0;
                if (lw > 1.49 * Sq)
                {
                    double h = P.d - 2.0 * P.tf;
                    double be = Math.Min(h, 1.92 * P.tw * Sq * (1.0 - 0.34 / lw * Sq));
                    qa = (P.A - (h - be) * P.tw) / P.A;
                }
                q = qs * qa;
                break;
            }
            case SteelShape.Angle:
            {
                double lf = LamFlange, lim = 0.45 * Sq, lim2 = 0.91 * Sq;
                if (lf > lim2) q = 0.53 * E / (fy * lf * lf);
                else if (lf > lim) q = 1.34 - 0.76 * lf / Sq;
                break;
            }
            case SteelShape.HssRect:
            {
                double lim = 1.40 * Sq, loss = 0;
                double lf = LamFlange, lw = LamWeb;
                if (lf > lim) { double w = P.bf - 3.0 * P.tw; double be = Math.Min(w, 1.92 * P.tw * Sq * (1.0 - 0.38 / lf * Sq)); loss += 2.0 * (w - be) * P.tw; }
                if (lw > lim) { double w = P.d - 3.0 * P.tf; double be = Math.Min(w, 1.92 * P.tf * Sq * (1.0 - 0.38 / lw * Sq)); loss += 2.0 * (w - be) * P.tf; }
                q = (P.A - loss) / P.A;
                break;
            }
            case SteelShape.HssRound:
            {
                double l = LamRound;
                if (l > 0.45 * E / fy) throw new SteelUnsupported(I18n.T("The tube wall is too slender for compression."));
                if (l > 0.11 * E / fy) q = 0.038 * E / (fy * l) + 2.0 / 3.0;
                break;
            }
        }
        if (q < 1.0) note = I18n.T("Slender elements in compression: Q reduction applied.");
        return Math.Max(q, 0.05);
    }

    // Fcr [MPa] of E3 / E7 from the elastic buckling stress fe and Q
    public double Fcr(double fe, double q)
    {
        if (fe <= 0) return 0;
        double qf = q * fy;
        return qf / fe <= 2.25 ? q * Math.Pow(0.658, qf / fe) * fy : 0.877 * fe;
    }

    // Nominal compression strength [N]. klrS / klrW: KL/r about the strong / weak axis; lt: torsional unbraced length [mm]
    public double CompressionPn(double ks, double ls, double kw, double lw, double lt, out double klrMax, out string note)
    {
        double klrS = ks * ls / P.rx, klrW = kw * lw / P.ry;
        klrMax = Math.Max(klrS, klrW);
        double fe = Math.PI * Math.PI * E / Math.Pow(Math.Max(klrMax, 1e-6), 2);
        note = "";
        if (P.Shape == SteelShape.I)
        {
            double fet = (Math.PI * Math.PI * E * P.Cw / Math.Pow(Math.Max(lt, 1.0), 2) + G * P.J) / (P.Ix + P.Iy);
            if (fet < fe) { fe = fet; note = I18n.T("Torsional buckling governs."); }
        }
        string qn;
        double q = Q(out qn);
        if (qn.Length > 0) note = note.Length > 0 ? note + " " + qn : qn;
        return Fcr(fe, q) * P.A;
    }

    // ------------------------------------------------------------ flexure (F)
    // Moment gradient factor of F1 from the moments at the quarter points [any unit]
    public static double Cb(double mmax, double ma, double mb, double mc)
    {
        double den = 2.5 * mmax + 3.0 * ma + 4.0 * mb + 3.0 * mc;
        return den <= 1e-9 ? 1.0 : Math.Min(3.0, 12.5 * mmax / den);
    }

    // Nominal strength about the strong axis [N-mm]. lb: unbraced length [mm]
    public double MnStrong(double lb, double cb, out string note)
    {
        note = "";
        double mp = fy * P.Zx, my = fy * P.Sx;
        switch (P.Shape)
        {
            case SteelShape.I:
            case SteelShape.Channel:
            {
                double lf = LamFlange, lw = LamWeb;
                double pw = 3.76 * Sq, rw = 5.70 * Sq, pf = 0.38 * Sq, rf = 1.0 * Sq;
                if (lw > rw) throw new SteelUnsupported(I18n.T("Slender web in flexure is not implemented."));
                double mn = mp;
                if (lw > pw) { mn = mp - (mp - my) * (lw - pw) / (rw - pw); note = I18n.T("Noncompact web."); }
                double mnf = mp;
                if (lf > rf)
                {
                    double kc = Math.Max(0.35, Math.Min(0.76, 4.0 / Math.Sqrt(lw)));
                    mnf = 0.9 * E * kc * P.Sx / (lf * lf);
                    note = I18n.T("Slender flange.");
                }
                else if (lf > pf) { mnf = mp - (mp - 0.7 * fy * P.Sx) * (lf - pf) / (rf - pf); note = I18n.T("Noncompact flange."); }
                mn = Math.Min(mn, mnf);
                double lp = 1.76 * P.ry * Sq;
                double jc = P.J * P.c / (P.Sx * P.ho);
                double lr = 1.95 * P.rts * E / (0.7 * fy) * Math.Sqrt(jc + Math.Sqrt(jc * jc + 6.76 * Math.Pow(0.7 * fy / E, 2)));
                double mltb;
                if (lb <= lp) mltb = mp;
                else if (lb <= lr) mltb = Math.Min(mp, cb * (mp - (mp - 0.7 * fy * P.Sx) * (lb - lp) / (lr - lp)));
                else
                {
                    double x = lb / P.rts;
                    mltb = Math.Min(mp, cb * Math.PI * Math.PI * E / (x * x) * Math.Sqrt(1.0 + 0.078 * jc * x * x) * P.Sx);
                }
                if (mltb < mn) note = I18n.T("Lateral-torsional buckling governs.");
                return Math.Min(mn, mltb);
            }
            case SteelShape.HssRect:
            {
                double lf = LamFlange, lw = LamWeb;
                if (lf > 1.40 * Sq || lw > 5.70 * Sq) throw new SteelUnsupported(I18n.T("Slender tube walls in flexure are not implemented."));
                double mn = mp;
                if (lf > 1.12 * Sq) { mn = Math.Min(mn, mp - (mp - my) * (3.57 * lf / Sq - 4.0)); note = I18n.T("Noncompact flange."); }
                if (lw > 2.42 * Sq) { mn = Math.Min(mn, mp - (mp - my) * (0.305 * lw / Sq - 0.738)); note = I18n.T("Noncompact web."); }
                double ja = Math.Sqrt(P.J * P.A);
                double lp = 0.13 * E * P.ry * ja / mp, lr = 2.0 * E * P.ry * ja / (0.7 * fy * P.Sx);
                double mltb = mp;
                if (lb > lr) mltb = Math.Min(mp, 2.0 * E * cb * ja / (lb / P.ry));
                else if (lb > lp) mltb = Math.Min(mp, cb * (mp - (mp - my) * (lb - lp) / (lr - lp)));
                if (mltb < mn) note = I18n.T("Lateral-torsional buckling governs.");
                return Math.Min(mn, mltb);
            }
            case SteelShape.HssRound: return MnRound(out note);
            case SteelShape.SolidRound: return Math.Min(mp, 1.6 * my);
            case SteelShape.SolidRect:
            {
                double v = lb * P.d / (P.bf * P.bf);
                double lim1 = 0.08 * E / fy, lim2 = 1.9 * E / fy;
                if (v <= lim1) return Math.Min(mp, 1.6 * my);
                if (v <= lim2) return Math.Min(mp, cb * (1.52 - 0.274 * v * fy / E) * my);
                return Math.Min(mp, 1.9 * E * cb * P.Sx / v);
            }
            default: throw new SteelUnsupported(I18n.T("Bending of angles is not implemented."));
        }
    }

    // Nominal strength about the weak axis [N-mm]
    public double MnWeak(out string note)
    {
        note = "";
        switch (P.Shape)
        {
            case SteelShape.I:
            case SteelShape.Channel:
            {
                double mp = Math.Min(fy * P.Zy, 1.6 * fy * P.Sy);
                double lf = LamFlange, pf = 0.38 * Sq, rf = 1.0 * Sq;
                if (lf > rf) { note = I18n.T("Slender flange."); return 0.69 * E / (lf * lf) * P.Sy; }
                if (lf > pf) { note = I18n.T("Noncompact flange."); return mp - (mp - 0.7 * fy * P.Sy) * (lf - pf) / (rf - pf); }
                return mp;
            }
            case SteelShape.HssRect:
            {
                double mp = fy * P.Zy, my = fy * P.Sy;
                double lf = LamWeb, lw = LamFlange;    // the vertical walls are in compression
                if (lf > 1.40 * Sq || lw > 5.70 * Sq) throw new SteelUnsupported(I18n.T("Slender tube walls in flexure are not implemented."));
                double mn = mp;
                if (lf > 1.12 * Sq) { mn = Math.Min(mn, mp - (mp - my) * (3.57 * lf / Sq - 4.0)); note = I18n.T("Noncompact flange."); }
                if (lw > 2.42 * Sq) { mn = Math.Min(mn, mp - (mp - my) * (0.305 * lw / Sq - 0.738)); note = I18n.T("Noncompact web."); }
                return mn;
            }
            case SteelShape.HssRound: return MnRound(out note);
            case SteelShape.SolidRect:
            case SteelShape.SolidRound: return Math.Min(fy * P.Zy, 1.6 * fy * P.Sy);
            default: throw new SteelUnsupported(I18n.T("Bending of angles is not implemented."));
        }
    }

    double MnRound(out string note)
    {
        note = "";
        double l = LamRound, mp = fy * P.Zx;
        if (l <= 0.07 * E / fy) return mp;
        if (l <= 0.31 * E / fy) { note = I18n.T("Noncompact wall."); return (0.021 * E / l + fy) * P.Sx; }
        if (l <= 0.45 * E / fy) { note = I18n.T("Slender wall."); return 0.33 * E / l * P.Sx; }
        throw new SteelUnsupported(I18n.T("The tube wall is too slender for flexure."));
    }

    // ------------------------------------------------------------ shear (G)
    static double Cv2(double lam, double kv, double sq)
    {
        double a = 1.10 * Math.Sqrt(kv) * sq, b = 1.37 * Math.Sqrt(kv) * sq;
        if (lam <= a) return 1.0;
        if (lam <= b) return a / lam;
        return 1.51 * kv * sq * sq / (lam * lam);
    }

    // Nominal shear strength [N] for a force along the local z axis (strong, web shear) or local y (weak). phi receives the factor.
    public double Vn(bool strong, double len, out double phi)
    {
        double phiV = DsgCfg.Get("PhiV");
        phi = phiV;
        switch (P.Shape)
        {
            case SteelShape.I:
            case SteelShape.Channel:
            {
                if (strong)
                {
                    double h = P.d - 2.0 * P.tf, lam = h / P.tw, aw = P.d * P.tw;
                    if (lam <= 2.24 * Sq && P.Shape == SteelShape.I) { phi = DsgCfg.Get("PhiVWeb"); return 0.6 * fy * aw; }
                    return 0.6 * fy * aw * Cv2(lam, 5.34, Sq);
                }
                double bt = P.Shape == SteelShape.I ? P.bf / 2.0 : P.bf;
                return 0.6 * fy * 2.0 * P.bf * P.tf * Cv2(bt / P.tf, 1.2, Sq);
            }
            case SteelShape.HssRect:
            {
                double h = strong ? P.d - 3.0 * P.tf : P.bf - 3.0 * P.tw, t = strong ? P.tf : P.tw;
                return 0.6 * fy * 2.0 * h * t * Cv2(h / t, 5.0, Sq);
            }
            case SteelShape.HssRound:
            {
                double lv = Math.Max(len, P.d);
                double f1 = 1.60 * E / (Math.Sqrt(lv / P.d) * Math.Pow(P.d / P.tw, 1.25));
                double f2 = 0.78 * E / Math.Pow(P.d / P.tw, 1.5);
                return Math.Min(0.6 * fy, Math.Max(f1, f2)) * P.A / 2.0;
            }
            case SteelShape.Angle: return 0.6 * fy * P.tw * (strong ? P.d : P.bf);
            default: return 0.6 * fy * P.A;
        }
    }
}
