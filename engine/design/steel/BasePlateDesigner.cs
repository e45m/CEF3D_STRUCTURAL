namespace CEF;

// Automatic base plates of the steel columns that rest on a vertical support (Dsg kind BasePlate).
// Demands: forces at the base end of the column bar for every design combination.
public static class BasePlateDesigner
{
    public static List<RcElementResult> RunAll(DsgContext ctx, List<RcElementResult> steel)
    {
        var res = new List<RcElementResult>();
        var m = ctx.M;
        if (m == null || steel == null) return res;
        foreach (var sr in steel)
        {
            if (sr.KindCode != DsgKind.SteelMember || sr.Skipped || sr.DetailTag != "steel") continue;
            var bar = m.bars.FindByID(sr.Id);
            if (bar == null) continue;
            var asg = SteelAsg.Get(m, bar.ID);
            bool want = asg != null && asg.BasePlate == 1 || (asg == null || asg.BasePlate < 0) && DsgCfg.GetInt("BasePlateAuto") == 1;
            if (!want) continue;
            var n0 = m.nodes.FindByID(bar.startNode); var n1 = m.nodes.FindByID(bar.endNode);
            if (n0 == null || n1 == null) continue;
            double dx = n1.X - n0.X, dy = n1.Y - n0.Y, dz = n1.Z - n0.Z, len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 1e-9 || Math.Abs(dz) / len < 0.7) continue;                   // not a column
            bool startIsBase = n0.Z < n1.Z;
            var bn = startIsBase ? n0 : n1;
            nodalRestraint sup = null;
            foreach (var s in m.nodalRestraints) if (s.ID == bn.ID) { sup = s; break; }
            if (sup == null || sup.uz != 1) continue;                                // the column base is not on a vertical support
            string label = Tx.F("Base plate node {0}", string.IsNullOrEmpty(bn.label) ? bn.ID.ToString() : bn.label);
            RcElementResult r;
            try { r = Design(ctx, sr, bar, bn, startIsBase, label); }
            catch (Exception ex)
            {
                r = new RcElementResult { KindCode = DsgKind.BasePlate, Kind = DsgKind.Name(DsgKind.BasePlate), Id = bn.ID, Label = label, Ok = false, Ratio = double.NaN };
                r.FailText = ex.Message; r.Summary = ex.Message; r.Report = label + "\n" + I18n.T("Design error: ") + ex.Message + "\n";
            }
            res.Add(r);
        }
        return res;
    }

    static RcElementResult Design(DsgContext ctx, RcElementResult sr, Bar bar, Node bn, bool startIsBase, string label)
    {
        var m = ctx.M;
        const int K = DsgKind.BasePlate;
        Section sec; Material mat;
        string why = DesignGate.ForBar(m, bar, DsgKind.SteelMember, out sec, out mat);
        if (why.Length > 0) return RcElementResult.Skip(K, bn.ID, label, why);
        SteelProps p;
        why = SteelProps.Build(sec, out p);
        if (why.Length > 0) return RcElementResult.Skip(K, bn.ID, label, why);
        if (p.Shape != SteelShape.I && p.Shape != SteelShape.HssRect && p.Shape != SteelShape.HssRound)
            return RcElementResult.Skip(K, bn.ID, label, I18n.T("Base plate: profile not supported."));
        Dictionary<int, List<barInternForce>> byCase;
        if (!ctx.Rows.TryGetValue(bar.ID, out byCase)) return RcElementResult.Skip(K, bn.ID, label, I18n.T("The bar has no analysis results."));
        var inp = BpInput.Defaults();
        inp.D = p.d; inp.Bf = p.bf; inp.Tf = p.tf;
        double s = ctx.NTensPos ? -1.0 : 1.0;
        foreach (var lc in ctx.Ult)
        {
            List<barInternForce> rows;
            if (!byCase.TryGetValue(lc.ID, out rows) || rows.Count == 0) continue;
            var row = startIsBase ? rows[0] : rows[rows.Count - 1];
            double Fx = startIsBase ? row.Fxi : row.Fxj, Fy = startIsBase ? row.Fyi : row.Fyj, Fz = startIsBase ? row.Fzi : row.Fzj;
            double my = startIsBase ? row.Myi : row.Myj, mz = startIsBase ? row.Mzi : row.Mzj;
            double pu = s * Fx;   // compression positive
            inp.Cases.Add(new BpCase { Name = lc.Name, Pu = pu, M1 = Math.Abs(my), M2 = Math.Abs(mz), Vu = Math.Sqrt(Fy * Fy + Fz * Fz) });
        }
        if (inp.Cases.Count == 0) return RcElementResult.Skip(K, bn.ID, label, I18n.T("The bar has no analysis results for the design combinations."));
        var bp = BasePlate.Design(inp);
        var r0 = new RcElementResult { KindCode = K, Kind = DsgKind.Name(K), Id = bn.ID, Label = label, Section = sec.Name ?? "", DetailTag = "baseplate" };
        r0.Z = bn.Z;
        r0.Checks.AddRange(bp.Conn.Checks);
        r0.Warnings.AddRange(bp.Conn.Notes);
        r0.Warnings.Add(I18n.T("Demands are the end forces of the column bar at its base."));
        r0.Ratio = bp.Conn.Ratio; r0.Ok = bp.Conn.Ok;
        r0.FailText = RcChecks.Worst(r0.Checks);
        r0.Summary = RcFmt.N(bp.N, 0) + " x " + RcFmt.N(bp.B, 0) + " x " + RcFmt.N(bp.Tp, 0) + " mm, " + Tx.F("{0} anchor rods d{1}", inp.Na, RcFmt.N(inp.Da, 0));
        r0.Report = bp.Conn.Report;
        var g = bp.Gov ?? inp.Cases[0];
        var kv = r0.Dkv;
        kv.Put("N", bp.N / 1000.0).Put("B", bp.B / 1000.0).Put("tp", bp.Tp / 1000.0).Put("d", inp.D / 1000.0).Put("bf", inp.Bf / 1000.0).Put("tf", inp.Tf / 1000.0);
        kv.Put("na", inp.Na).Put("da", inp.Da / 1000.0).Put("hef", inp.Hef / 1000.0).Put("ae", inp.Edge / 1000.0);
        kv.Put("fy", inp.fyPl * 1000.0).Put("fc", inp.fcPed * 1000.0).Put("ex", inp.Extra / 1000.0);
        kv.Put("Pu", g.Pu).Put("M1", g.M1).Put("M2", g.M2).Put("Vu", g.Vu).Put("gc", g.Name);
        kv.Put("x0", bn.X).Put("y0", bn.Y).Put("z0", bn.Z).Put("n0", bn.ID).Put("lb", label).Put("sec", sec.Name ?? "");
        return r0;
    }
}
