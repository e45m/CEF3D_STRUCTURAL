using System.Text;
namespace CEF;

// Beam-column joint check (shear and bearing at the beam-column contact), NSR-10 C.21.7 / ACI 318-19 18.8 and C.10.14 / 22.8.
// Forces from the beam bars provided (alpha fy As); the joint shear uses the column shear estimated from the beam moments.
public static class RcJoint
{
    sealed class Face
    {
        public bool Has;
        public double TTop, TBot;     // kN: alpha fy As of top / bottom bars
        public double MTop, MBot;     // kN-m: probable moments at the joint face
        public double AsTop, AsBot;   // mm2
        public double Bw, H, Fc, Fy;
    }

    sealed class Col { public RcElementResult R; public bool Head; }

    public static List<RcElementResult> RunAll(DsgContext ctx, List<RcElementResult> concrete)
    {
        var res = new List<RcElementResult>();
        if (concrete == null) return res;
        var cols = new Dictionary<int, List<Col>>();
        var beams = new Dictionary<int, List<KeyValuePair<RcElementResult, int>>>();   // node -> (beam, end index 0/1)
        foreach (var r in concrete)
        {
            if (r.Member == null || r.Skipped || r.Member.Nodes.Count < 2) continue;
            var nodes = r.Member.Nodes;
            if (r.Col != null && r.KindCode == DsgKind.Column)
            {
                foreach (int n in nodes)
                {
                    List<Col> l; if (!cols.TryGetValue(n, out l)) { l = new List<Col>(); cols[n] = l; }
                    l.Add(new Col { R = r, Head = n == nodes[nodes.Count - 1] });
                }
            }
            else if (r.Beam != null && r.KindCode == DsgKind.Beam)
            {
                for (int e = 0; e < 2; e++)
                {
                    int n = e == 0 ? nodes[0] : nodes[nodes.Count - 1];
                    List<KeyValuePair<RcElementResult, int>> l; if (!beams.TryGetValue(n, out l)) { l = new List<KeyValuePair<RcElementResult, int>>(); beams[n] = l; }
                    l.Add(new KeyValuePair<RcElementResult, int>(r, e));
                }
            }
        }
        var ids = new List<int>(beams.Keys);
        ids.Sort();
        foreach (int n in ids)
        {
            List<Col> cl;
            if (!cols.TryGetValue(n, out cl)) continue;
            RcElementResult r;
            try { r = Check(ctx, n, cl, beams[n]); }
            catch (Exception ex)
            {
                r = RcElementResult.Skip(DsgKind.Joint, n, Tx.F("Joint node {0}", n), I18n.T("Design error: ") + ex.Message);
                r.Ok = false; r.Skipped = false; r.FailText = ex.Message;
            }
            if (r != null) res.Add(r);
        }
        return res;
    }

    static double Dot(double[] a, double[] b) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }

    static RcElementResult Check(DsgContext ctx, int node, List<Col> cl, List<KeyValuePair<RcElementResult, int>> bl)
    {
        string label = Tx.F("Joint node {0}", node);
        var code = ctx.Code;
        double alpha;
        // column below / above the node: the smallest section and f'c govern; the first column gives the local axes
        double b = double.MaxValue, h = double.MaxValue, fcCol = double.MaxValue, hav = 0; int nh = 0;
        RcDuctility duct = RcDuctility.DMI;
        double[] frame = null;
        foreach (var c in cl)
        {
            var i = c.R.Col.Input;
            b = Math.Min(b, i.B); h = Math.Min(h, i.H); fcCol = Math.Min(fcCol, i.Fc);
            hav += c.R.Member.Length; nh++;
            if ((int)i.Duct > (int)duct) duct = i.Duct;
            if (frame == null && c.R.Frame != null) frame = c.R.Frame;
        }
        hav = nh > 0 ? hav / nh : 3.0;
        if (frame == null || frame.Length < 9) return RcElementResult.Skip(DsgKind.Joint, node, label, I18n.T("The column local axes are not available."));
        alpha = duct == RcDuctility.DES ? DsgCfg.Get("JointAlphaDES") : DsgCfg.Get("JointAlphaOther");
        var ey = new[] { frame[3], frame[4], frame[5] };
        var ez = new[] { frame[6], frame[7], frame[8] };

        // faces: [axis 0 = y / 1 = z][side 0 = +, 1 = -]
        var faces = new Face[2, 2];
        for (int a = 0; a < 2; a++) for (int s = 0; s < 2; s++) faces[a, s] = new Face();
        foreach (var kvp in bl)
        {
            var br = kvp.Key; int e = kvp.Value;
            var bm = br.Member; var bres = br.Beam; var bi = bres.Input;
            var d = bm.Dir;
            double dx = e == 0 ? d[0] : -d[0], dy = e == 0 ? d[1] : -d[1], dz = e == 0 ? d[2] : -d[2];
            double hl = Math.Sqrt(dx * dx + dy * dy);
            if (hl < 0.5) continue;   // vertical or steep member: not a framing beam
            var u = new[] { dx / hl, dy / hl, 0.0 };
            double py = Dot(u, ey), pz = Dot(u, ez);
            int axis = Math.Abs(py) >= Math.Abs(pz) ? 0 : 1;
            double comp = axis == 0 ? py : pz;
            int side = comp >= 0 ? 0 : 1;
            var zn = bres.Zones[e == 0 ? 0 : 2];
            var f = faces[axis, side];
            double tT = alpha * bi.Fy * zn.AsTopProv / 1000.0, tB = alpha * bi.Fy * zn.AsBotProv / 1000.0;
            if (!f.Has || tT + tB > f.TTop + f.TBot)
            {
                f.Has = true; f.TTop = tT; f.TBot = tB;
                f.AsTop = zn.AsTopProv; f.AsBot = zn.AsBotProv;
                f.MTop = alpha * bres.MnTop[e]; f.MBot = alpha * bres.MnBot[e];
                f.Bw = bi.Bw; f.H = bi.H; f.Fc = bi.Fc; f.Fy = bi.Fy;
            }
        }

        // confinement of the joint (beams at least 3/4 of the column width on each face)
        int confined = 0;
        bool oppY = false, oppZ = false;
        for (int a = 0; a < 2; a++)
        {
            double perp = a == 0 ? h : b;   // column dimension perpendicular to the beam
            bool p0 = faces[a, 0].Has && faces[a, 0].Bw >= 0.75 * perp;
            bool p1 = faces[a, 1].Has && faces[a, 1].Bw >= 0.75 * perp;
            if (p0) confined++;
            if (p1) confined++;
            if (a == 0) oppY = p0 && p1; else oppZ = p0 && p1;
        }
        double gamma;
        if (confined == 4) gamma = DsgCfg.Get("JointGamma4");
        else if (confined == 3 || oppY || oppZ) gamma = DsgCfg.Get("JointGamma3");
        else gamma = DsgCfg.Get("JointGamma2");

        var r = new RcElementResult { KindCode = DsgKind.Joint, Kind = DsgKind.Name(DsgKind.Joint), Id = node, Label = label, DetailTag = "joint" };
        r.Section = RcFmt.N(b, 0) + "x" + RcFmt.N(h, 0);
        var nd = ctx.M.nodes.FindByID(node);
        r.Z = nd != null ? nd.Z : 0.0;
        double phi = DsgCfg.Get("JointPhi");
        double fcFloor = 0.0;
        string[] axName = { I18n.T("plane of local y"), I18n.T("plane of local z") };
        for (int a = 0; a < 2; a++)
        {
            var fp = faces[a, 0]; var fm = faces[a, 1];
            if (!fp.Has && !fm.Has) continue;
            double hj = a == 0 ? b : h;     // column dimension along the beam
            double bc = a == 0 ? h : b;     // column dimension across the beam
            double bw = Math.Max(fp.Has ? fp.Bw : 0, fm.Has ? fm.Bw : 0);
            double bj = Math.Min(bw + hj, bc);
            double aj = bj * hj;
            // moment reversal: top bars of one side with bottom bars of the other
            double vA = fp.TTop + fm.TBot - (fp.MTop + fm.MBot) / hav;
            double vB = fp.TBot + fm.TTop - (fp.MBot + fm.MTop) / hav;
            double vj = Math.Max(0.0, Math.Max(vA, vB));
            double vn = phi * gamma * Math.Sqrt(fcCol) * aj / 1000.0;
            r.Checks.Add(RcCheck.Make(I18n.T("Joint shear") + ", " + axName[a], I18n.T("Capacity design"), label, vj, vn, "kN"));
            // bearing of the beam compression block on the column
            for (int s = 0; s < 2; s++)
            {
                var f = s == 0 ? fp : fm;
                if (!f.Has) continue;
                fcFloor = Math.Max(fcFloor, f.Fc);
                double worstDem = 0, worstCap = double.MaxValue, worstRatio = -1;
                for (int rev = 0; rev < 2; rev++)
                {
                    double asT = rev == 0 ? f.AsTop : f.AsBot, asC = rev == 0 ? f.AsBot : f.AsTop;
                    double cf = Math.Max(0.0, alpha * f.Fy * asT - f.Fy * asC);   // N, concrete compression force
                    if (cf <= 0) continue;
                    double a1h = cf / (0.85 * f.Fc * f.Bw);                          // mm, depth of the compression block
                    a1h = Math.Min(a1h, f.H);
                    double a1 = f.Bw * a1h;
                    double w2 = Math.Min(bc, f.Bw + 4.0 * a1h), l2 = 5.0 * a1h;      // loaded area enlarged at 1:2
                    double k = Math.Min(DsgCfg.Get("BearingMaxK"), Math.Sqrt(Math.Max(1.0, w2 * l2 / a1)));
                    double cap = DsgCfg.Get("BearingPhi") * 0.85 * fcCol * a1 * k;
                    double ratio = cap > 0 ? cf / cap : 1e9;
                    if (ratio > worstRatio) { worstRatio = ratio; worstDem = cf / 1000.0; worstCap = cap / 1000.0; }
                }
                if (worstRatio >= 0)
                    r.Checks.Add(RcCheck.Make(I18n.T("Bearing at the beam-column contact") + ", " + axName[a] + (s == 0 ? " +" : " -"), I18n.T("Capacity design"), label, worstDem, worstCap, "kN"));
            }
        }
        if (fcFloor > 0)
        {
            double lim = DsgCfg.Get("FcColumnRatio");
            r.Checks.Add(RcCheck.Make(I18n.T("Column f'c against floor f'c"), "", label, lim * fcFloor, fcCol, "MPa"));
            if (fcCol < lim * fcFloor)
                r.Warnings.Add(I18n.T("Column f'c is lower than the allowed ratio of the floor f'c: extend the column concrete into the floor or use the reduced strength procedure."));
        }
        r.Warnings.Add(I18n.T("Column shear in the joint estimated as sum of probable beam moments / average column height; bearing area A2 spread at 1:2 and limited by the column width."));
        double mx = 0; bool ok = true;
        foreach (var c in r.Checks) { mx = Math.Max(mx, c.Ratio); if (!c.Ok) ok = false; }
        r.Ratio = mx; r.Ok = ok;
        r.FailText = RcChecks.Worst(r.Checks);
        r.Summary = "γ = " + RcFmt.N(gamma, 1) + ", f'c = " + RcFmt.N(fcCol, 1) + " MPa";
        var sb = new StringBuilder();
        sb.AppendLine(label + "  -  " + code.Name);
        sb.AppendLine(I18n.T("Column") + " " + RcFmt.N(b, 0) + " x " + RcFmt.N(h, 0) + " mm, f'c = " + RcFmt.N(fcCol, 1) + " MPa, " + Tx.F("Beams on {0} confining faces", confined) + ", γ = " + RcFmt.N(gamma, 1));
        string fl = RcChecks.Failures(r.Checks);
        sb.AppendLine();
        sb.AppendLine(fl.Length > 0 ? fl : I18n.T("All the checks pass.") + "\n");
        sb.Append(RcChecks.Table(r.Checks));
        foreach (var w in r.Warnings) sb.AppendLine(I18n.T("NOTE: ") + w);
        r.Report = sb.ToString();
        return r;
    }
}
