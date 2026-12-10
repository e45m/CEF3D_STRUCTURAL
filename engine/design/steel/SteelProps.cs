namespace CEF;

public enum SteelShape { I = 0, Channel = 1, Angle = 2, HssRect = 3, HssRound = 4, SolidRect = 5, SolidRound = 6 }

// Section properties of a steel profile computed from its dimensions (mm, mm2, mm3, mm4).
// Local axes as in the model: depth h along local z, width b along local y. Strong axis = local y (AISC x), weak axis = local z (AISC y).
// Fillets are neglected. Thin-wall tubes use the design thickness (HssTFactor).
public sealed class SteelProps
{
    public SteelShape Shape;
    public string Name = "";
    public double d, bf, tf, tw;          // mm: depth, width, flange (horizontal wall) thickness, web (vertical wall) thickness
    public double A;                      // mm2
    public double Ix, Iy;                 // mm4: strong (about local y) and weak (about local z) axis
    public double Sx, Sy, Zx, Zy;         // mm3
    public double rx, ry;                 // mm (rx: strong axis; ry: weak axis or minimum principal for angles)
    public double J, Cw, ho;              // mm4, mm6, mm
    public double rts;                    // mm
    public double c = 1.0;                // LTB factor of F2 (channels differ)

    sealed class Rect { public double y0, z0, y1, z1; public Rect(double a, double b, double c, double d) { y0 = a; z0 = b; y1 = c; z1 = d; } }

    // Returns "" when the section is supported, otherwise the reason
    public static string Build(Section s, out SteelProps p)
    {
        p = null;
        double k = 1000.0;
        var q = new SteelProps { Name = s.Name ?? "" };
        q.d = s.h * k; q.bf = s.b * k; q.tf = s.tf * k; q.tw = s.tw * k;
        double ft = DsgCfg.Get("HssTFactor");
        var r = new List<Rect>();
        int t = s.Type;
        string bad = I18n.T("The section dimensions are incomplete.");
        if (t == (int)sectType.IShape || t == (int)sectType.WShape || t == (int)sectType.CProfile)
        {
            if (q.d <= 0 || q.bf <= 0 || q.tf <= 0 || q.tw <= 0 || q.d <= 2 * q.tf) return bad;
            bool ch = t == (int)sectType.CProfile;
            q.Shape = ch ? SteelShape.Channel : SteelShape.I;
            double hw = q.d - 2 * q.tf;
            r.Add(new Rect(0, 0, q.bf, q.tf));
            r.Add(new Rect(0, q.d - q.tf, q.bf, q.d));
            double y0 = ch ? 0 : (q.bf - q.tw) / 2.0;
            r.Add(new Rect(y0, q.tf, y0 + q.tw, q.tf + hw));
            q.ho = q.d - q.tf;
            q.J = (2.0 * q.bf * Math.Pow(q.tf, 3) + (q.d - q.tf) * Math.Pow(q.tw, 3)) / 3.0;
        }
        else if (t == (int)sectType.HolRec)
        {
            if (q.d <= 0 || q.bf <= 0 || q.tw <= 0) return bad;
            if (q.tf <= 0) q.tf = q.tw;
            q.tf *= ft; q.tw *= ft;
            if (q.d <= 2 * q.tf || q.bf <= 2 * q.tw) return bad;
            q.Shape = SteelShape.HssRect;
            r.Add(new Rect(0, 0, q.bf, q.tf));
            r.Add(new Rect(0, q.d - q.tf, q.bf, q.d));
            r.Add(new Rect(0, q.tf, q.tw, q.d - q.tf));
            r.Add(new Rect(q.bf - q.tw, q.tf, q.bf, q.d - q.tf));
            double tm = 0.5 * (q.tf + q.tw);
            double am = (q.bf - q.tw) * (q.d - q.tf);
            q.J = 2.0 * tm * am * am / ((q.bf - q.tw) + (q.d - q.tf));
            q.ho = q.d - q.tf;
        }
        else if (t == (int)sectType.Angle)
        {
            if (q.d <= 0 || q.bf <= 0 || q.tw <= 0) return bad;
            q.Shape = SteelShape.Angle;
            q.tf = q.tw;
            r.Add(new Rect(0, 0, q.bf, q.tw));
            r.Add(new Rect(0, q.tw, q.tw, q.d));
            q.J = (q.bf + q.d - q.tw) * Math.Pow(q.tw, 3) / 3.0;
        }
        else if (t == (int)sectType.Rect)
        {
            if (q.d <= 0 || q.bf <= 0) return bad;
            q.Shape = SteelShape.SolidRect;
            r.Add(new Rect(0, 0, q.bf, q.d));
            double a = Math.Max(q.d, q.bf), b = Math.Min(q.d, q.bf);
            q.J = a * Math.Pow(b, 3) * (1.0 / 3.0 - 0.21 * (b / a) * (1.0 - Math.Pow(b, 4) / (12.0 * Math.Pow(a, 4))));
        }
        else if (t == (int)sectType.Circ || t == (int)sectType.HolCirc)
        {
            double D = q.bf > 0 ? q.bf : q.d;
            if (D <= 0) return bad;
            double tt = t == (int)sectType.HolCirc ? q.tw * ft : 0;
            if (t == (int)sectType.HolCirc)
            {
                if (tt <= 0 || D <= 2 * tt) return bad;
                q.Shape = SteelShape.HssRound; q.tw = tt; q.tf = tt;
            }
            else q.Shape = SteelShape.SolidRound;
            double di = D - 2 * tt;
            q.d = D; q.bf = D;
            q.A = Math.PI / 4.0 * (D * D - di * di);
            q.Ix = q.Iy = Math.PI / 64.0 * (Math.Pow(D, 4) - Math.Pow(di, 4));
            q.Sx = q.Sy = q.Ix / (D / 2.0);
            q.Zx = q.Zy = (Math.Pow(D, 3) - Math.Pow(di, 3)) / 6.0;
            q.rx = q.ry = Math.Sqrt(q.Ix / q.A);
            q.J = Math.PI / 32.0 * (Math.Pow(D, 4) - Math.Pow(di, 4));
            q.ho = D;
            p = q;
            return "";
        }
        else return I18n.T("Section type not supported for steel design.");

        // composite rectangles
        double area = 0, ycm = 0, zcm = 0;
        foreach (var x in r) { double a = (x.y1 - x.y0) * (x.z1 - x.z0); area += a; ycm += a * (x.y0 + x.y1) / 2; zcm += a * (x.z0 + x.z1) / 2; }
        ycm /= area; zcm /= area;
        double iy = 0, iz = 0, iyz = 0, zmax = 0, ymax = 0;
        foreach (var x in r)
        {
            double w = x.y1 - x.y0, h = x.z1 - x.z0, a = w * h;
            double dy = (x.y0 + x.y1) / 2 - ycm, dz = (x.z0 + x.z1) / 2 - zcm;
            iy += w * h * h * h / 12.0 + a * dz * dz;
            iz += h * w * w * w / 12.0 + a * dy * dy;
            iyz += a * dy * dz;
            zmax = Math.Max(zmax, Math.Max(Math.Abs(x.z0 - zcm), Math.Abs(x.z1 - zcm)));
            ymax = Math.Max(ymax, Math.Max(Math.Abs(x.y0 - ycm), Math.Abs(x.y1 - ycm)));
        }
        q.A = area; q.Ix = iy; q.Iy = iz;
        q.Sx = iy / zmax; q.Sy = iz / ymax;
        q.Zx = Plastic(r, true); q.Zy = Plastic(r, false);
        q.rx = Math.Sqrt(iy / area); q.ry = Math.Sqrt(iz / area);
        if (q.Shape == SteelShape.Angle)
        {
            double imin = (iy + iz) / 2.0 - Math.Sqrt(Math.Pow((iy - iz) / 2.0, 2) + iyz * iyz);
            q.ry = Math.Sqrt(Math.Max(imin, 1e-9) / area);
        }
        if (q.Shape == SteelShape.I || q.Shape == SteelShape.Channel)
        {
            q.Cw = q.Shape == SteelShape.I ? q.Iy * q.ho * q.ho / 4.0
                : (q.tf * Math.Pow(q.bf, 3) * q.ho * q.ho / 12.0) * (3.0 * q.bf * q.tf + 2.0 * q.ho * q.tw) / (6.0 * q.bf * q.tf + q.ho * q.tw);
            q.rts = Math.Sqrt(Math.Sqrt(q.Iy * q.Cw) / q.Sx);
            if (q.Shape == SteelShape.Channel) q.c = q.ho / 2.0 * Math.Sqrt(q.Iy / q.Cw);
        }
        p = q;
        return "";
    }

    // Plastic modulus: about the horizontal axis (strong, along z) or the vertical axis (weak). Bisection of the equal-area axis.
    static double Plastic(List<Rect> r, bool strong)
    {
        double lo = double.MaxValue, hi = double.MinValue, total = 0;
        foreach (var x in r)
        {
            double a0 = strong ? x.z0 : x.y0, a1 = strong ? x.z1 : x.y1, w = strong ? x.y1 - x.y0 : x.z1 - x.z0;
            lo = Math.Min(lo, a0); hi = Math.Max(hi, a1); total += w * (a1 - a0);
        }
        for (int it = 0; it < 60; it++)
        {
            double mid = 0.5 * (lo + hi), above = 0;
            foreach (var x in r)
            {
                double a0 = strong ? x.z0 : x.y0, a1 = strong ? x.z1 : x.y1, w = strong ? x.y1 - x.y0 : x.z1 - x.z0;
                if (a1 > mid) above += w * (a1 - Math.Max(a0, mid));
            }
            if (above > total / 2.0) lo = mid; else hi = mid;
        }
        double ax = 0.5 * (lo + hi), z = 0;
        foreach (var x in r)
        {
            double a0 = strong ? x.z0 : x.y0, a1 = strong ? x.z1 : x.y1, w = strong ? x.y1 - x.y0 : x.z1 - x.z0;
            double up = Math.Max(0, a1 - Math.Max(a0, ax)), dn = Math.Max(0, Math.Min(a1, ax) - a0);
            z += w * (up * (Math.Max(a0, ax) + a1) / 2.0 - up * ax + dn * ax - dn * (a0 + Math.Min(a1, ax)) / 2.0);
        }
        return z;
    }
}
