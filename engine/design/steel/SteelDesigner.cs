using System.Text;
namespace CEF;

// Design of steel members (bars with a steel section) with AISC 360-10 / NSR-10 Titulo F, from the analysis results of the design combinations.
// Every bar is a member; the unbraced lengths come from the assignment (0: bar length).
public static class SteelDesigner
{
    sealed class Dem { public double P, Vy, Vz, My, Mz, Pos; public string Combo = ""; }

    sealed class Best
    {
        public double Ratio = -1, Dem, Cap, Pos; public string Combo = "";
        public void Upd(double dem, double cap, double pos, string combo)
        {
            double r = cap > 1e-9 ? dem / cap : (dem > 1e-9 ? 1e9 : 0.0);
            if (r > Ratio) { Ratio = r; Dem = dem; Cap = cap; Pos = pos; Combo = combo; }
        }
        public RcCheck ToCheck(string name, string unit)
        {
            return RcCheck.Make(name, Combo, Tx.F("At x: {0} m", RcFmt.N(Pos, 2)), Math.Max(Dem, 0), Cap, unit);
        }
    }

    public static List<RcElementResult> RunAll(DsgContext ctx)
    {
        var res = new List<RcElementResult>();
        var m = ctx.M;
        if (m == null) return res;
        var asg = SteelAsg.LoadAll(m);
        bool auto = DsgCfg.GetInt("SteelAutoAll") == 1;
        foreach (var bar in m.bars)
        {
            SteelAsg a;
            if (!asg.TryGetValue(bar.ID, out a))
            {
                if (!auto) continue;
                Section s0; Material m0;
                if (DesignGate.ForBar(m, bar, DsgKind.SteelMember, out s0, out m0).Length > 0) continue;
                a = new SteelAsg();
            }
            string label = Tx.F("Bar {0}", string.IsNullOrEmpty(bar.label) ? bar.ID.ToString() : bar.label);
            RcElementResult r;
            try { r = Design(ctx, bar, a, label); }
            catch (SteelUnsupported ex) { r = RcElementResult.Skip(DsgKind.SteelMember, bar.ID, label, ex.Message); }
            catch (Exception ex)
            {
                r = new RcElementResult { KindCode = DsgKind.SteelMember, Kind = DsgKind.Name(DsgKind.SteelMember), Id = bar.ID, Label = label, Ok = false, Ratio = double.NaN };
                r.FailText = ex.Message; r.Summary = ex.Message; r.Report = label + "\n" + I18n.T("Design error: ") + ex.Message + "\n";
            }
            res.Add(r);
        }
        return res;
    }

    static double Interp(List<double[]> pts, double x)
    {
        if (pts.Count == 0) return 0;
        if (x <= pts[0][0]) return pts[0][1];
        for (int i = 1; i < pts.Count; i++)
            if (x <= pts[i][0])
            {
                double dx = pts[i][0] - pts[i - 1][0];
                return dx < 1e-12 ? pts[i][1] : pts[i - 1][1] + (pts[i][1] - pts[i - 1][1]) * (x - pts[i - 1][0]) / dx;
            }
        return pts[pts.Count - 1][1];
    }

    static RcElementResult Design(DsgContext ctx, Bar bar, SteelAsg a, string label)
    {
        var m = ctx.M;
        const int K = DsgKind.SteelMember;
        Section sec; Material mat;
        string why = DesignGate.ForBar(m, bar, K, out sec, out mat);
        if (why.Length > 0) return RcElementResult.Skip(K, bar.ID, label, why);
        SteelProps p;
        why = SteelProps.Build(sec, out p);
        if (why.Length > 0) return RcElementResult.Skip(K, bar.ID, label, why);
        double fy = mat.fy / 1000.0, fu = mat.fu / 1000.0;
        if (!(fy > 0)) return RcElementResult.Skip(K, bar.ID, label, I18n.T("The material has no yield stress fy."));
        double ee = mat.E > 0 ? mat.E / 1000.0 : DsgCfg.Get("SteelEDefault");
        var n0 = m.nodes.FindByID(bar.startNode); var n1 = m.nodes.FindByID(bar.endNode);
        if (n0 == null || n1 == null) return RcElementResult.Skip(K, bar.ID, label, I18n.T("The bar has no nodes."));
        double lm = Math.Sqrt(Math.Pow(n1.X - n0.X, 2) + Math.Pow(n1.Y - n0.Y, 2) + Math.Pow(n1.Z - n0.Z, 2));
        double L = lm * 1000.0;
        if (L < 1) return RcElementResult.Skip(K, bar.ID, label, I18n.T("The bar has no length."));
        if (ctx.Ult.Count == 0) return RcElementResult.Skip(K, bar.ID, label, I18n.T("No design combinations selected."));
        Dictionary<int, List<barInternForce>> byCase;
        if (!ctx.Rows.TryGetValue(bar.ID, out byCase)) return RcElementResult.Skip(K, bar.ID, label, I18n.T("The bar has no analysis results."));

        var cap = new SteelCap(p, fy, fu, ee);
        double ly = (a.Ly > 0 ? a.Ly : lm) * 1000.0, lz = (a.Lz > 0 ? a.Lz : lm) * 1000.0;
        double lb = (a.Lb > 0 ? a.Lb : lm) * 1000.0, lt = (a.Lt > 0 ? a.Lt : lm) * 1000.0;
        double ky = a.Ky > 0 ? a.Ky : 1.0, kz = a.Kz > 0 ? a.Kz : 1.0;
        double u = a.U > 0 ? a.U : DsgCfg.Get("ShearLagU");
        double net = a.NetRatio > 0 ? a.NetRatio : DsgCfg.Get("NetAreaRatio");
        double phiT = DsgCfg.Get("PhiT"), phiTr = DsgCfg.Get("PhiTr"), phiC = DsgCfg.Get("PhiC"), phiB = DsgCfg.Get("PhiB");

        // capacities independent of the combination
        double klrMax; string noteC;
        double pnc = cap.CompressionPn(ky, ly, kz, lz, lt, out klrMax, out noteC);
        double pcC = phiC * pnc / 1000.0;                                            // kN
        double pcT = Math.Min(phiT * cap.TensionYield(), phiTr * cap.TensionRupture(net, u)) / 1000.0;
        double pcTy = phiT * cap.TensionYield() / 1000.0, pcTr = phiTr * cap.TensionRupture(net, u) / 1000.0;
        string noteW = "";
        double mnW = double.NaN; string unsupW = "";
        try { mnW = cap.MnWeak(out noteW); } catch (SteelUnsupported ex) { unsupW = ex.Message; }
        double mcW = phiB * mnW / 1e6;                                               // kN-m
        double phiVs, phiVw;
        double vcS = 0, vcW = 0;
        vcS = cap.Vn(true, L, out phiVs) * phiVs / 1000.0;
        vcW = cap.Vn(false, L, out phiVw) * phiVw / 1000.0;
        double pe1S = Math.PI * Math.PI * ee * p.Ix / (L * L), pe1W = Math.PI * Math.PI * ee * p.Iy / (L * L);
        double cm = DsgCfg.Get("SteelCm");

        var bT = new Best(); var bTr = new Best(); var bC = new Best(); var bMs = new Best(); var bMw = new Best();
        var bVs = new Best(); var bVw = new Best(); var bH = new Best();
        Dem gov = null; double govRatio = -1;
        double maxTors = 0, mcS0 = double.NaN, cbGov = 1.0; string noteS = "";
        string unsupS = ""; double maxPr = 0;

        foreach (var lc in ctx.Ult)
        {
            List<barInternForce> rows;
            if (!byCase.TryGetValue(lc.ID, out rows) || rows.Count == 0) continue;
            var ds = new List<Dem>();
            var myPts = new List<double[]>();
            double mmax = 0;
            foreach (var r in rows)
            {
                double s = ctx.NTensPos ? -1.0 : 1.0;
                var di = new Dem { P = s * r.Fxi, Vy = r.Fyi, Vz = r.Fzi, My = r.Myi, Mz = r.Mzi, Pos = r.Pos, Combo = lc.Name };
                var dj = new Dem { P = s * r.Fxj, Vy = r.Fyj, Vz = r.Fzj, My = r.Myj, Mz = r.Mzj, Pos = r.Pos, Combo = lc.Name };
                ds.Add(di); ds.Add(dj);
                myPts.Add(new[] { r.Pos, Math.Abs(r.Myi) });
                mmax = Math.Max(mmax, Math.Max(Math.Abs(r.Myi), Math.Abs(r.Myj)));
                maxTors = Math.Max(maxTors, Math.Max(Math.Abs(r.Mxi), Math.Abs(r.Mxj)));
            }
            double x0 = rows[0].Pos, span = rows[rows.Count - 1].Pos - x0;
            double cb = 1.0;
            if (a.Cb > 0) cb = a.Cb;
            else if (lb >= 0.999 * L && span > 1e-9 && mmax > 1e-9)
                cb = SteelCap.Cb(mmax, Interp(myPts, x0 + 0.25 * span), Interp(myPts, x0 + 0.5 * span), Interp(myPts, x0 + 0.75 * span));
            double mnS = double.NaN;
            string nS = "";
            try { mnS = cap.MnStrong(lb, cb, out nS); } catch (SteelUnsupported ex) { unsupS = ex.Message; }
            double mcS = phiB * mnS / 1e6;
            if (double.IsNaN(mcS0) || (!double.IsNaN(mcS) && mcS < mcS0)) { mcS0 = mcS; cbGov = cb; noteS = nS; }

            foreach (var d in ds)
            {
                double pr = Math.Max(d.P, 0), pt = Math.Max(-d.P, 0);
                double aMy = Math.Abs(d.My), aMz = Math.Abs(d.Mz);
                maxPr = Math.Max(maxPr, pr);
                if (aMy > 1e-3 && double.IsNaN(mcS)) throw new SteelUnsupported(unsupS);
                if (aMz > 1e-3 && double.IsNaN(mcW)) throw new SteelUnsupported(unsupW);
                if (pt > 0) { bT.Upd(pt, pcTy, d.Pos, d.Combo); bTr.Upd(pt, pcTr, d.Pos, d.Combo); }
                if (pr > 0) bC.Upd(pr, pcC, d.Pos, d.Combo);
                if (aMy > 0) bMs.Upd(aMy, mcS, d.Pos, d.Combo);
                if (aMz > 0) bMw.Upd(aMz, mcW, d.Pos, d.Combo);
                bVs.Upd(Math.Abs(d.Vz), vcS, d.Pos, d.Combo);
                bVw.Upd(Math.Abs(d.Vy), vcW, d.Pos, d.Combo);
                // H1: combined axial force and bending (B1 amplification of the moments unless the analysis is second order)
                double b1x = 1.0, b1y = 1.0, bad = 0;
                if (pr > 0 && !a.PDelta)
                {
                    double prN = pr * 1000.0;
                    if (prN >= pe1S || prN >= pe1W) bad = 1e3;
                    else { b1x = Math.Max(1.0, cm / (1.0 - prN / pe1S)); b1y = Math.Max(1.0, cm / (1.0 - prN / pe1W)); }
                }
                double pc = pr > 0 ? pcC : pcT, pa = pr > 0 ? pr : pt;
                double mx = (mcS > 0 ? b1x * aMy / mcS : (aMy > 1e-3 ? 1e9 : 0)), my = (mcW > 0 ? b1y * aMz / mcW : (aMz > 1e-3 ? 1e9 : 0));
                double ratio;
                if (pc <= 1e-9) ratio = pa > 1e-9 ? 1e9 : mx + my;
                else
                {
                    double x = pa / pc;
                    ratio = x >= 0.2 ? x + 8.0 / 9.0 * (mx + my) : x / 2.0 + (mx + my);
                }
                ratio = Math.Max(ratio, bad);
                if (ratio > govRatio)
                {
                    govRatio = ratio; gov = d;
                    bH.Ratio = ratio; bH.Dem = ratio; bH.Cap = 1.0; bH.Pos = d.Pos; bH.Combo = d.Combo;
                }
            }
        }
        if (gov == null) return RcElementResult.Skip(K, bar.ID, label, I18n.T("The bar has no analysis results for the design combinations."));

        var r0 = new RcElementResult { KindCode = K, Kind = DsgKind.Name(K), Id = bar.ID, Label = label, Section = sec.Name ?? "", DetailTag = "steel" };
        r0.Z = 0.5 * (n0.Z + n1.Z);
        if (bT.Ratio >= 0) r0.Checks.Add(bT.ToCheck(I18n.T("Tension, yielding"), "kN"));
        if (bTr.Ratio >= 0) r0.Checks.Add(bTr.ToCheck(I18n.T("Tension, rupture"), "kN"));
        if (bC.Ratio >= 0) r0.Checks.Add(bC.ToCheck(I18n.T("Compression"), "kN"));
        if (bMs.Ratio >= 0) r0.Checks.Add(bMs.ToCheck(I18n.T("Flexure about local y"), "kN-m"));
        if (bMw.Ratio >= 0) r0.Checks.Add(bMw.ToCheck(I18n.T("Flexure about local z"), "kN-m"));
        r0.Checks.Add(bVs.ToCheck(I18n.T("Shear along local z"), "kN"));
        r0.Checks.Add(bVw.ToCheck(I18n.T("Shear along local y"), "kN"));
        r0.Checks.Add(bH.ToCheck(I18n.T("Combined axial force and bending"), ""));
        double rmin = Math.Min(p.rx, p.ry);
        if (maxPr > 0) r0.Checks.Add(RcCheck.Make(I18n.T("Slenderness KL/r"), "", "", klrMax, DsgCfg.Get("SlendComp"), ""));
        else r0.Checks.Add(RcCheck.Make(I18n.T("Slenderness L/r"), "", "", L / rmin, DsgCfg.Get("SlendTens"), ""));

        double mx2 = 0; bool ok = true;
        foreach (var c in r0.Checks) { mx2 = Math.Max(mx2, c.Ratio); if (!c.Ok) ok = false; }
        r0.Ratio = mx2; r0.Ok = ok;
        r0.FailText = RcChecks.Worst(r0.Checks);
        r0.Summary = (sec.Name ?? "") + ", fy " + RcFmt.N(fy, 0) + " MPa";

        if (noteC.Length > 0) r0.Warnings.Add(noteC);
        if (noteS.Length > 0) r0.Warnings.Add(noteS);
        if (noteW.Length > 0) r0.Warnings.Add(noteW);
        if (p.Shape == SteelShape.Channel) r0.Warnings.Add(I18n.T("Flexural-torsional buckling of channels and shear center eccentricity are not checked."));
        if (p.Shape == SteelShape.Angle) r0.Warnings.Add(I18n.T("Angles: axial force only, the eccentricity of the connection is not considered."));
        if (maxTors > DsgCfg.Get("TorsionWarn")) r0.Warnings.Add(Tx.F("Torsion of {0} kN-m is not checked.", RcFmt.N(maxTors, 1)));
        r0.Warnings.Add(I18n.T("Fillets are neglected in the section properties."));
        if (!a.PDelta && maxPr > 0) r0.Warnings.Add(I18n.T("Moments amplified with B1 (Cm from the settings, K1: 1); use the second order option when the analysis includes P-Delta."));

        // detail data (SI) with the governing forces, ready to preload the connections
        var kv = r0.Dkv;
        kv.Put("sec", sec.Name ?? "").Put("len", lm).Put("mat", mat.Name ?? "");
        kv.Put("x0", n0.X).Put("y0", n0.Y).Put("z0", n0.Z).Put("x1", n1.X).Put("y1", n1.Y).Put("z1", n1.Z);
        kv.Put("n0", bar.startNode).Put("n1", bar.endNode).Put("lb", label);
        var f = new double[9];
        double rot = 0;
        if (BarAxes.getFrame(m, bar.startNode, bar.endNode, f)) { BarAxes.applyRoll(f, BarAxes.getRoll(bar)); rot = Math.Atan2(f[4], f[3]) * 180.0 / Math.PI; }
        kv.Put("rot", rot).Put("fy", mat.fy).Put("fu", mat.fu);
        kv.Put("gP", gov.P).Put("gVy", gov.Vy).Put("gVz", gov.Vz).Put("gMy", gov.My).Put("gMz", gov.Mz).Put("gc", gov.Combo);
        kv.Put("phiPnc", pcC).Put("phiPnt", pcT).Put("shape", (int)p.Shape);

        var sb = new StringBuilder();
        sb.AppendLine(label + "  -  " + sec.Name + "  (" + ctx.Code.Name + ")");
        sb.AppendLine(I18n.T("Material") + ": " + mat.Name + "   fy " + RcFmt.N(fy, 0) + ", fu " + RcFmt.N(cap.fu, 0) + ", E " + RcFmt.N(ee, 0) + " MPa");
        sb.AppendLine(I18n.T("Length") + " " + RcFmt.N(lm, 2) + " m   Ly " + RcFmt.N(ly / 1000, 2) + ", Lz " + RcFmt.N(lz / 1000, 2) + ", Lb " + RcFmt.N(lb / 1000, 2) + ", Lt " + RcFmt.N(lt / 1000, 2) + " m   Ky " + RcFmt.N(ky, 2) + ", Kz " + RcFmt.N(kz, 2) + "   Cb " + RcFmt.N(cbGov, 2));
        sb.AppendLine("Ag " + RcFmt.N(p.A / 100, 1) + " cm2   rx " + RcFmt.N(p.rx / 10, 2) + ", ry " + RcFmt.N(p.ry / 10, 2) + " cm   Zx " + RcFmt.N(p.Zx / 1000, 0) + ", Zy " + RcFmt.N(p.Zy / 1000, 0) + " cm3   KL/r " + RcFmt.N(klrMax, 0));
        sb.AppendLine("φPn,c " + RcFmt.N(pcC, 0) + " kN   φPn,t " + RcFmt.N(pcT, 0) + " kN   φMn,y " + RcFmt.N(double.IsNaN(mcS0) ? 0 : mcS0, 1) + ", φMn,z " + RcFmt.N(double.IsNaN(mcW) ? 0 : mcW, 1) + " kN-m   φVn,z " + RcFmt.N(vcS, 0) + ", φVn,y " + RcFmt.N(vcW, 0) + " kN");
        sb.AppendLine();
        string fl = RcChecks.Failures(r0.Checks);
        sb.AppendLine(fl.Length > 0 ? fl : I18n.T("All the checks pass.") + "\n");
        sb.Append(RcChecks.Table(r0.Checks));
        foreach (var w in r0.Warnings) sb.AppendLine(I18n.T("NOTE: ") + w);
        r0.Report = sb.ToString();
        return r0;
    }
}
