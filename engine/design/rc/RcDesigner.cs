using System.Text;
namespace CEF;

// Orchestrates the design: reads the analysis results from ModelDB / AppDB, calls the design core and builds the details.
public static class RcDesigner
{
    sealed class Ent { public double X, ML, MR, VL, VR, NL, NR; }

    // ---------------------------------------------------------------- data access (shared by DsgContext)
    static string Names(List<loadCase> l)
    {
        var n = new List<string>();
        foreach (var c in l) n.Add(c.Name);
        return n.Count <= 5 ? string.Join(", ", n) : string.Join(", ", n.GetRange(0, 5)) + "... (" + n.Count + ")";
    }

    // f'c [MPa] of the material (model stores kPa). The configured default when the material has none.
    static double FcOf(Material mat, List<string> w)
    {
        double fc = DsgContext.FcMPa(mat);
        if (!(mat != null && mat.fc > 1000.0)) w.Add(Tx.F("The section material does not define f'c: {0} MPa is used.", RcFmt.N(fc, 0)));
        return fc;
    }

    // fy [MPa] from an assignment value in kPa
    static double FyOf(double fyKPa) { return fyKPa > 0 ? fyKPa / 1000.0 : DsgCfg.Get("FyDefault"); }

    static string Dim(double a, double b) { return RcFmt.N(a * 100, 0) + "x" + RcFmt.N(b * 100, 0) + " cm"; }

    static double[] FrameOf(ModelDB m, Bar bar)
    {
        var f = new double[9];
        if (!BarAxes.getFrame(m, bar.startNode, bar.endNode, f)) return null;
        BarAxes.applyRoll(f, BarAxes.getRoll(bar));
        return f;
    }

    static RcElementResult Fail(int kindCode, int id, string label, string msg, RcMember mem = null)
    {
        var r = new RcElementResult { KindCode = kindCode, Id = id, Label = label, Ok = false, Ratio = double.NaN, Member = mem };
        r.Kind = DsgKind.Name(kindCode);
        r.Warnings.Add(msg); r.Report = label + "\n" + I18n.T("NOTE: ") + msg + "\n"; r.Summary = msg; r.FailText = msg;
        return r;
    }

    static bool Finite(params double[] v)
    {
        foreach (var x in v) if (double.IsNaN(x) || double.IsInfinity(x)) return false;
        return true;
    }

    // Exception type and the first stack frames (method and line when symbols exist) to make the failure traceable
    static string Where(Exception ex)
    {
        try
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(" (" + ex.GetType().Name + ")");
            var t = ex.StackTrace;
            if (!string.IsNullOrEmpty(t))
            {
                var lines = t.Split('\n');
                for (int i = 0; i < lines.Length && i < 5; i++) sb.Append("\n    " + lines[i].Trim());
            }
            return sb.ToString();
        }
        catch { return ""; }
    }

    static string FailSummary(List<RcCheck> checks)
    {
        var l = new List<string>();
        foreach (var c in checks) if (!c.Ok) l.Add(c.Name + (c.Combo.Length > 0 ? " [" + c.Combo + "]" : ""));
        if (l.Count == 0) return "";
        return l.Count <= 2 ? string.Join("; ", l) : l[0] + "; " + l[1] + "; +" + (l.Count - 2);
    }

    // ---------------------------------------------------------------- run all
    public static List<RcElementResult> RunAll(ModelDB m, AppDB app, List<string> msgs)
    {
        if (m == null) return new List<RcElementResult>();
        return RunAll(DsgContext.Build(m, app, msgs));
    }

    public static List<RcElementResult> RunAll(DsgContext ctx)
    {
        var res = new List<RcElementResult>();
        var m = ctx.M; var msgs = ctx.Msgs;
        if (m.designBars.Count == 0 && m.designFootings.Count == 0) return res;
        var code = ctx.Code;
        bool posBottom = ctx.MPosBottom;
        bool tensPos = ctx.NTensPos;

        // ---- load cases / combinations of the design
        var ult = new List<loadCase>(ctx.Ult);
        bool explicitUlt = ult.Count > 0;
        if (!explicitUlt) foreach (var lc in m.loadCases) if (lc.Type == (int)LoadCaseType.Combination) ult.Add(lc);
        if (ult.Count == 0)
        {
            msgs.Add(I18n.T("There are no load combinations or assigned load cases. Create the combinations (or assign load cases) first and then select them in Design > Design combinations."));
            return res;
        }
        var serv = ctx.Serv;
        msgs.Add(I18n.T("Strength: ") + Names(ult) + (explicitUlt ? "" : I18n.T(" (all combinations; assign them explicitly in Design > Design combinations)")));
        if (m.designFootings.Count > 0) msgs.Add(I18n.T("Service (footings): ") + (serv.Count > 0 ? Names(serv) : I18n.T("not assigned, factored / 1.4 is used")));

        var rows = ctx.Rows;
        bool haveBarResults = rows.Count > 0;
        if (m.designBars.Count > 0 && !haveBarResults)
            msgs.Add(I18n.T("There are no bar analysis results: run the analysis before designing beams and columns."));
        if (haveBarResults)
        {
            var present = new HashSet<int>();
            foreach (var byCase in rows.Values) foreach (var k in byCase.Keys) present.Add(k);
            var missing = new List<string>();
            foreach (var lc in ult) if (!present.Contains(lc.ID)) missing.Add(lc.Name);
            if (missing.Count > 0) msgs.Add(I18n.T("No bar results for: ") + string.Join(", ", missing) + I18n.T(" (was the analysis run with them?)"));
        }

        // ---- beams and columns: complete members
        var colAtNode = new Dictionary<int, RcElementResult>();   // columns by lowest node
        if (haveBarResults)
        {
            var members = RcMembers.Build(m, msgs);
            members.Sort((p, q) => p.Kind != q.Kind ? p.Kind.CompareTo(q.Kind) : p.FirstBarId.CompareTo(q.FirstBarId));
            foreach (var mem in members)
            {
                RcElementResult r;
                try { r = mem.Kind == 1 ? DesignColumn(m, rows, ult, mem, code, tensPos) : DesignBeam(m, rows, ult, mem, code, posBottom, tensPos); }
                catch (Exception ex) { r = Fail(mem.Kind == 1 ? 1 : 0, mem.FirstBarId, mem.Label, I18n.T("Design error: ") + ex.Message + Where(ex), mem); }
                res.Add(r);
                if (mem.Kind == 1 && r.Col != null && mem.Nodes.Count > 0) colAtNode[mem.Nodes[0]] = r;
            }
            StrongColumnWeakBeam(m, res, code);
            foreach (var r in res) if (r.Beam != null || r.Col != null) FillDetail(m, r);
        }
        foreach (var f in m.designFootings)
        {
            RcElementResult r;
            try { r = DesignFooting(m, ult, serv, f, code, colAtNode); }
            catch (Exception ex) { r = Fail(2, f.NodeID, I18n.T("Footing node ") + f.NodeID, I18n.T("Design error: ") + ex.Message + Where(ex)); }
            if (r.Foot != null) FillDetail(m, r);
            res.Add(r);
        }
        return res;
    }

    // ---------------------------------------------------------------- beams
    static void AddRows(List<Ent> ent, List<barInternForce> list, RcMemberBar mb, bool strong, double sM, bool tensPos)
    {
        foreach (var r in list)
        {
            double ml = strong ? r.Myi : r.Mzi, mr = strong ? r.Myj : r.Mzj;
            double vl = strong ? r.Fzi : r.Fyi, vr = strong ? r.Fzj : r.Fyj;
            double nl = tensPos ? -r.Fxi : r.Fxi, nr = tensPos ? -r.Fxj : r.Fxj;
            double p = Math.Max(0.0, Math.Min(mb.Len, r.Pos));
            var e = new Ent();
            if (mb.Fwd) { e.X = mb.X0 + p; e.ML = sM * ml; e.MR = sM * mr; e.VL = vl; e.VR = vr; e.NL = nl; e.NR = nr; }
            else { e.X = mb.X0 + mb.Len - p; e.ML = sM * mr; e.MR = sM * ml; e.VL = vr; e.VR = vl; e.NL = nr; e.NR = nl; }
            ent.Add(e);
        }
    }

    static RcStationSet MakeSet(string name, List<Ent> ent)
    {
        var sorted = ent.OrderBy(e => e.X).ToList();
        int n = sorted.Count;
        var s = new RcStationSet { Name = name };
        s.X = new double[n]; s.ML = new double[n]; s.MR = new double[n]; s.VL = new double[n]; s.VR = new double[n]; s.NL = new double[n]; s.NR = new double[n];
        for (int k = 0; k < n; k++)
        {
            var e = sorted[k];
            s.X[k] = e.X; s.ML[k] = e.ML; s.MR[k] = e.MR; s.VL[k] = e.VL; s.VR[k] = e.VR; s.NL[k] = e.NL; s.NR[k] = e.NR;
        }
        return s;
    }

    // Common validations of a member; returns an error message or "" and fills the shared data.
    // skip = true: the assignment is wrong (not concrete, not rectangular, no material): the element is omitted, not failed.
    static string Validate(ModelDB m, Dictionary<int, Dictionary<int, List<barInternForce>>> rows, RcMember mem, List<string> w,
        out Section sec, out Material mat, out bool skip)
    {
        sec = null; mat = null; skip = false;
        if (mem.Error.Length > 0) return mem.Error;
        var first = mem.Bars[0];
        int kind = mem.Kind == 1 ? DsgKind.Column : DsgKind.Beam;
        string why = DesignGate.ForBar(m, first.Bar, kind, out sec, out mat);
        if (why.Length > 0) { skip = true; return why; }
        bool diffSec = false, diffPar = false;
        foreach (var mb in mem.Bars)
        {
            Section s2; Material m2;
            string w2 = DesignGate.ForBar(m, mb.Bar, kind, out s2, out m2);
            if (w2.Length > 0) { skip = true; return Tx.F("Bar {0}: {1}", mb.Bar.ID, w2); }
            if (!rows.ContainsKey(mb.Bar.ID)) return Tx.F("Bar {0} has no analysis results.", mb.Bar.ID);
            if (Math.Abs(s2.b - sec.b) > 1e-6 || Math.Abs(s2.h - sec.h) > 1e-6) diffSec = true;
            var a = first.D; var b = mb.D;
            if (a.Cover != b.Cover || a.fy != b.fy || a.StirrupIdx != b.StirrupIdx || a.LongIdx != b.LongIdx || a.Ductility != b.Ductility || a.K != b.K) diffPar = true;
        }
        if (diffSec) w.Add(Tx.F("The bars of the member have different sections: the section of bar {0} is used.", first.Bar.ID));
        if (diffPar) w.Add(Tx.F("The bars of the member have different design parameters: those of bar {0} are used.", first.Bar.ID));
        return "";
    }

    static RcElementResult DesignBeam(ModelDB m, Dictionary<int, Dictionary<int, List<barInternForce>>> rows, List<loadCase> combos,
        RcMember mem, RcCode code, bool posBottom, bool tensPos)
    {
        string label = mem.Label;
        var w = new List<string>();
        Section sec; Material mat; bool skip;
        string err = Validate(m, rows, mem, w, out sec, out mat, out skip);
        if (skip) return RcElementResult.Skip(DsgKind.Beam, mem.FirstBarId, label, err);
        if (err.Length > 0) return Fail(0, mem.FirstBarId, label, err, mem);
        var first = mem.Bars[0]; var d = first.D;

        var f0 = FrameOf(m, first.Bar);
        bool strong = f0 == null || Math.Abs(f0[8]) >= Math.Abs(f0[5]);
        var inp = new RcBeamInput();
        inp.Bw = (strong ? sec.b : sec.h) * 1000.0;
        inp.H = (strong ? sec.h : sec.b) * 1000.0;
        inp.Fc = FcOf(mat, w);
        inp.Fy = FyOf(d.fy);
        inp.Cover = d.Cover * 1000.0;
        inp.StirIdx = d.StirrupIdx;
        inp.LongIdx = d.LongIdx;
        inp.Duct = (RcDuctility)Math.Max(0, Math.Min(2, d.Ductility));
        inp.L = mem.Length;
        double fb = d.SupportW > 0 ? d.SupportW * 1000.0 : 400.0;
        var back = new[] { -mem.Dir[0], -mem.Dir[1], -mem.Dir[2] };
        inp.SupportWL = RcMembers.SupportWidth(m, mem.Nodes[0], mem.Dir, fb);
        inp.SupportWR = RcMembers.SupportWidth(m, mem.Nodes[mem.Nodes.Count - 1], back, fb);
        mem.WStart = inp.SupportWL; mem.WEnd = inp.SupportWR;
        inp.PosBottom = posBottom;
        inp.Locate = mem.Describe;
        foreach (var lc in combos)
        {
            var ent = new List<Ent>();
            int have = 0;
            foreach (var mb in mem.Bars)
            {
                List<barInternForce> list;
                if (!rows[mb.Bar.ID].TryGetValue(lc.ID, out list) || list.Count == 0) continue;
                var fr = FrameOf(m, mb.Bar);
                double sM = strong && fr != null && fr[8] < 0 ? -1.0 : 1.0;     // local z pointing down: the sign of My is reversed
                AddRows(ent, list, mb, strong, sM, tensPos);
                have++;
            }
            if (have == 0) continue;
            if (have < mem.Bars.Count) w.Add(Tx.F("Combination {0} has results for only some bars of the member.", lc.Name));
            inp.Cases.Add(MakeSet(lc.Name, ent));
        }
        if (inp.Cases.Count == 0) return Fail(0, mem.FirstBarId, label, I18n.T("The member has no results for the selected combinations."), mem);

        var br = RcBeamDesign.Run(inp, code);
        var r = new RcElementResult { Kind = DsgKind.Name(0), KindCode = 0, Id = mem.FirstBarId, Label = label, Beam = br, Member = mem, Frame = f0 };
        r.Section = Dim(inp.Bw / 1000.0, inp.H / 1000.0);
        r.Ratio = br.Ratio; r.Ok = br.Ok; r.Report = br.Report; r.Checks = br.Checks;
        r.Warnings.AddRange(w); r.Warnings.AddRange(br.Warnings);
        if (!strong) r.Warnings.Add(I18n.T("The bending plane is the weak local axis (the bar has local y vertical)."));
        r.Summary = I18n.T("Bot ") + br.N1 + RcBars.Name(br.I1) + " | " + I18n.T("Top ") + br.N2 + RcBars.Name(br.I2)
            + (br.N3 > 0 ? "+" + br.N3 + RcBars.Name(br.I3) + I18n.T("/support") : "")
            + " | " + I18n.T("Stir ") + RcBars.Name(br.StirIdx) + " c/" + RcFmt.N(br.S1, 0) + "-" + RcFmt.N(br.S2, 0);
        r.FailText = FailSummary(r.Checks);
        if (w.Count > 0) r.Report += "\n" + string.Join("\n", w.ConvertAll(x => I18n.T("NOTE: ") + x));
        return r;
    }

    // ---------------------------------------------------------------- columns
    static RcElementResult DesignColumn(ModelDB m, Dictionary<int, Dictionary<int, List<barInternForce>>> rows, List<loadCase> combos,
        RcMember mem, RcCode code, bool tensPos)
    {
        string label = mem.Label;
        var w = new List<string>();
        Section sec; Material mat; bool skip;
        string err = Validate(m, rows, mem, w, out sec, out mat, out skip);
        if (skip) return RcElementResult.Skip(DsgKind.Column, mem.FirstBarId, label, err);
        if (err.Length > 0) return Fail(1, mem.FirstBarId, label, err, mem);
        var first = mem.Bars[0]; var d = first.D;

        var inp = new RcColumnInput();
        inp.B = sec.b * 1000.0; inp.H = sec.h * 1000.0;
        inp.Fc = FcOf(mat, w);
        inp.Fy = FyOf(d.fy);
        inp.Cover = d.Cover * 1000.0;
        inp.StirIdx = d.StirrupIdx; inp.LongIdx = d.LongIdx;
        inp.Duct = (RcDuctility)Math.Max(0, Math.Min(2, d.Ductility));
        inp.Height = mem.Length;
        mem.HStart = RcMembers.FramingDepth(m, mem.Nodes[0], mem.Dir, 0.0);
        mem.HEnd = RcMembers.FramingDepth(m, mem.Nodes[mem.Nodes.Count - 1], mem.Dir, 0.0);
        inp.Lu = Math.Max(0.5 * mem.Length, mem.Length - 0.5 * (mem.HStart + mem.HEnd) / 1000.0);
        inp.K = d.K > 0 ? d.K : 1.0;
        int nanRows = 0;
        foreach (var lc in combos)
        {
            foreach (var mb in mem.Bars)
            {
                List<barInternForce> list;
                if (!rows[mb.Bar.ID].TryGetValue(lc.ID, out list)) continue;
                foreach (var x in list)
                {
                    double p = Math.Max(0.0, Math.Min(mb.Len, x.Pos));
                    double xm = mb.Fwd ? mb.X0 + p : mb.X0 + mb.Len - p;
                    if (!Finite(x.Fxi, x.Myi, x.Myj, x.Mzi, x.Mzj, x.Fyi, x.Fyj, x.Fzi, x.Fzj)) { nanRows++; continue; }
                    var dm = new RcDemand { Case = lc.Name, Where = mem.Describe(xm) };
                    dm.Pu = tensPos ? -x.Fxi : x.Fxi;
                    dm.Muy = Math.Max(Math.Abs(x.Myi), Math.Abs(x.Myj));
                    dm.Muz = Math.Max(Math.Abs(x.Mzi), Math.Abs(x.Mzj));
                    dm.Vy = Math.Max(Math.Abs(x.Fyi), Math.Abs(x.Fyj));
                    dm.Vz = Math.Max(Math.Abs(x.Fzi), Math.Abs(x.Fzj));
                    inp.Demands.Add(dm);
                }
            }
        }
        if (nanRows > 0) w.Add(Tx.F("{0} result row(s) with non-numeric values were ignored.", nanRows));
        if (inp.Demands.Count == 0) return Fail(1, mem.FirstBarId, label, I18n.T("The member has no results for the selected combinations."), mem);

        var cr = RcColumnDesign.Run(inp, code);
        var r = new RcElementResult { Kind = DsgKind.Name(1), KindCode = 1, Id = mem.FirstBarId, Label = label, Col = cr, Member = mem, Frame = FrameOf(m, first.Bar) };
        r.Section = Dim(sec.b, sec.h);
        r.Ratio = cr.Ratio; r.Ok = cr.Ok; r.Report = cr.Report; r.Checks = cr.Checks;
        r.Warnings.AddRange(w); r.Warnings.AddRange(cr.Warnings);
        r.DowelN = cr.N; r.DowelDb = RcBars.D(cr.Idx); r.DowelLap = cr.LapMm;
        r.Summary = cr.N + RcBars.Name(cr.Idx) + " (rho " + RcFmt.N(cr.Rho * 100, 2) + "%) | " + I18n.T("Tie ") + RcBars.Name(cr.StirIdx)
            + " c/" + RcFmt.N(cr.SConf, 0) + "-" + RcFmt.N(cr.SMid, 0);
        r.FailText = FailSummary(r.Checks);
        if (w.Count > 0) r.Report += "\n" + string.Join("\n", w.ConvertAll(x => I18n.T("NOTE: ") + x));
        return r;
    }

    // ---------------------------------------------------------------- strong column - weak beam (NSR-10 C.21.3.6.2 DMO / C.21.6.2.2 DES)
    // sum Mnc >= ColBeamRatio * sum Mnb at every joint and in both planes. Mnc is taken with the factored axial load that gives the lowest
    // flexural strength (ends of the range PuMin..PuMax, the nominal curve is concave). DES: the check is mandatory. DMO: the columns that
    // support a joint that fails get confinement over their full height (C.21.3.6.3); at most DmoColFailMax of the columns of a story may do so.
    static double NodeZ(ModelDB m, int id)
    {
        var nd = m.nodes.FindByID(id);
        return nd != null ? nd.Z : 0.0;
    }

    static void StrongColumnWeakBeam(ModelDB m, List<RcElementResult> res, RcCode code)
    {
        var cols = new List<RcElementResult>(); var beams = new List<RcElementResult>();
        foreach (var r in res)
        {
            if (r.Col != null && r.Member != null && r.Frame != null && r.Member.Nodes.Count >= 2) cols.Add(r);
            else if (r.Beam != null && r.Member != null && r.Member.Nodes.Count >= 2) beams.Add(r);
        }
        double ratio = Math.Max(1.0, DsgCfg.Get("ColBeamRatio"));
        double failMax = Math.Max(0.0, DsgCfg.Get("DmoColFailMax"));
        var touched = new HashSet<RcElementResult>();

        // joints (nodes) that have at least one ductile column
        var nodeIds = new SortedSet<int>();
        foreach (var c in cols)
        {
            if (c.Col.Input.Duct == RcDuctility.DMI) continue;
            nodeIds.Add(c.Member.Nodes[0]);
            nodeIds.Add(c.Member.Nodes[c.Member.Nodes.Count - 1]);
        }

        // DMO pass 1: joints and planes that fail; the DES checks are added right away
        var dmoPending = new List<KeyValuePair<RcCheck, List<RcElementResult>>>();
        var failSupport = new HashSet<RcElementResult>();   // DMO columns that support a failing joint
        foreach (int node in nodeIds)
        {
            var atNode = new List<RcElementResult>();
            foreach (var c in cols)
                if (c.Member.Nodes[0] == node || c.Member.Nodes[c.Member.Nodes.Count - 1] == node) atNode.Add(c);
            double zNode = NodeZ(m, node);
            bool anyDes = false, anyDmo = false;
            foreach (var c in atNode)
            {
                if (c.Col.Input.Duct == RcDuctility.DES) anyDes = true;
                else if (c.Col.Input.Duct == RcDuctility.DMO) anyDmo = true;
            }
            if (!anyDes && !anyDmo) continue;
            var frameCol = atNode[0];
            for (int plane = 0; plane < 2; plane++)
            {
                // plane 0: bending about local y (beams along the local z axis); plane 1: bending about local z (beams along local y)
                int ax = plane == 0 ? 6 : 3;
                double sumA = 0, sumB = 0; int nb = 0;
                foreach (var bm in beams)
                {
                    var mem = bm.Member;
                    bool atStart = mem.Nodes[0] == node, atEnd = mem.Nodes[mem.Nodes.Count - 1] == node;
                    if (!atStart && !atEnd) continue;
                    double sg = atStart ? 1.0 : -1.0;
                    double ux = sg * mem.Dir[0], uy = sg * mem.Dir[1], uz = sg * mem.Dir[2];
                    double along = ux * frameCol.Frame[ax] + uy * frameCol.Frame[ax + 1] + uz * frameCol.Frame[ax + 2];
                    if (Math.Abs(along) < 0.7) continue;
                    int e = atStart ? 0 : 1;
                    double top = bm.Beam.MnTop[e], bot = bm.Beam.MnBot[e];
                    if (along > 0) { sumA += top; sumB += bot; } else { sumA += bot; sumB += top; }
                    nb++;
                }
                if (nb == 0) continue;
                double mnb = Math.Max(sumA, sumB);   // moment reversal: the larger of both senses
                double mnc = 0;
                foreach (var c2 in atNode)
                {
                    var curve = plane == 0 ? c2.Col.CurveY : c2.Col.CurveZ;
                    if (curve == null) continue;
                    double lo = Math.Min(c2.Col.PuMin, c2.Col.PuMax), hi = Math.Max(c2.Col.PuMin, c2.Col.PuMax);
                    double cap = Math.Min(curve.NominalMomentAt(lo), curve.NominalMomentAt(hi));
                    mnc += Math.Max(0.0, cap);
                }
                string nm = I18n.T("Strong column - weak beam (sum Mnc >= ") + RcFmt.N(ratio, 1) + I18n.T(" sum Mnb), ")
                    + (plane == 0 ? I18n.T("plane about y") : I18n.T("plane about z"));
                var ck = RcCheck.Make(nm, "", I18n.T("node ") + node, ratio * mnb, mnc, "kN·m");
                if (anyDes)
                {
                    foreach (var c2 in atNode)
                    {
                        if (c2.Col.Input.Duct == RcDuctility.DMI) continue;
                        c2.Checks.Add(ck);
                        touched.Add(c2);
                    }
                }
                else
                {
                    // DMO only: decided after the count per story
                    var lst = new List<RcElementResult>();
                    foreach (var c2 in atNode) if (c2.Col.Input.Duct == RcDuctility.DMO) lst.Add(c2);
                    dmoPending.Add(new KeyValuePair<RcCheck, List<RcElementResult>>(ck, lst));
                    if (!ck.Ok)
                    {
                        // columns that support the joint: their other end is below the node
                        foreach (var c2 in lst)
                        {
                            double zOther = NodeZ(m, c2.Member.Nodes[0] == node ? c2.Member.Nodes[c2.Member.Nodes.Count - 1] : c2.Member.Nodes[0]);
                            if (zOther <= zNode + 1e-6) failSupport.Add(c2);
                        }
                        if (lst.Count > 0 && !failSupport.Overlaps(lst))
                            foreach (var c2 in lst) failSupport.Add(c2);   // no column below the node (all above): they are the only ones that can confine
                    }
                }
            }
        }

        // DMO pass 2: count of failing columns per story (lower node elevation, rounded to 1 cm)
        var perStory = new Dictionary<long, int>(); var failStory = new Dictionary<long, int>();
        foreach (var c in cols)
        {
            if (c.Col.Input.Duct != RcDuctility.DMO) continue;
            long key = (long)Math.Round(Math.Min(NodeZ(m, c.Member.Nodes[0]), NodeZ(m, c.Member.Nodes[c.Member.Nodes.Count - 1])) * 100.0);
            int v; perStory.TryGetValue(key, out v); perStory[key] = v + 1;
            if (failSupport.Contains(c)) { failStory.TryGetValue(key, out v); failStory[key] = v + 1; }
        }
        foreach (var kv in dmoPending)
        {
            foreach (var c in kv.Value)
            {
                if (kv.Key.Ok) { c.Checks.Add(kv.Key); touched.Add(c); }
            }
        }
        foreach (var c in cols)
        {
            if (c.Col.Input.Duct != RcDuctility.DMO || !failSupport.Contains(c)) continue;
            long key = (long)Math.Round(Math.Min(NodeZ(m, c.Member.Nodes[0]), NodeZ(m, c.Member.Nodes[c.Member.Nodes.Count - 1])) * 100.0);
            double frac = (double)failStory[key] / Math.Max(1, perStory[key]);
            c.Col.FullHeight = true;
            c.Checks.Add(RcCheck.Make(I18n.T("Columns of the story that do not satisfy sum Mnc >= ") + RcFmt.N(ratio, 1) + I18n.T(" sum Mnb (C.21.3.6.3)"),
                "", I18n.T("story z = ") + RcFmt.N(key / 100.0, 2) + " m", frac, failMax, ""));
            c.Warnings.Add(I18n.T("DMO: this column supports a joint where sum Mnc < ") + RcFmt.N(ratio, 1) + I18n.T(" sum Mnb; ties of the confinement zone are placed over the full height (C.21.3.6.3) and the column is not counted in the lateral strength and stiffness."));
            touched.Add(c);
        }
        // failing joints whose columns are not all marked: report the joint check as a failure when the limit of the story is exceeded
        foreach (var kv in dmoPending)
        {
            if (kv.Key.Ok) continue;
            foreach (var c in kv.Value)
            {
                if (!failSupport.Contains(c)) { c.Checks.Add(kv.Key); touched.Add(c); }
            }
        }
        foreach (var c in touched)
        {
            RcColumnDesign.Refresh(c.Col, code);
            c.Ratio = c.Col.Ratio; c.Ok = c.Col.Ok; c.Report = c.Col.Report; c.FailText = FailSummary(c.Checks);
            c.Warnings.Add(I18n.T("Strong column - weak beam: Mnc nominal with the factored axial load of lowest strength; Mnb nominal with the provided steel."));
        }
    }

    // ---------------------------------------------------------------- footings
    static RcElementResult DesignFooting(ModelDB m, List<loadCase> combos, List<loadCase> serviceCases, designFooting f, RcCode code, Dictionary<int, RcElementResult> colAtNode)
    {
        string label = I18n.T("Footing node ") + f.NodeID;
        var node = m.nodes.FindByID(f.NodeID);
        if (node == null) return Fail(2, f.NodeID, label, I18n.T("The node no longer exists in the model."));
        var w = new List<string>();
        var inp = new RcFootingInput();
        inp.B = f.B; inp.L = f.L; inp.H = f.H;
        inp.Qa = f.Qa > 0 ? f.Qa : DsgCfg.Get("SoilQa");
        inp.Cover = f.Cover > 0 ? f.Cover : DsgCfg.Get("CoverFooting");
        inp.Fy = FyOf(f.fy);
        inp.FsOverturn = DsgCfg.Get("FsOverturn"); inp.FsSliding = DsgCfg.Get("FsSliding"); inp.ServiceDivisor = DsgCfg.Get("ServiceDivisor");
        inp.ColX = f.ColX > 0 ? f.ColX : 0.4; inp.ColY = f.ColY > 0 ? f.ColY : 0.4;
        inp.BarIdx = f.BarIdx;
        inp.Fric = f.Fric;

        // f'c from the bars that end at the node (a column first), and the kind of element that arrives
        double fc = 0.0; bool vertical = false; bool anyBar = false;
        foreach (var b in m.bars)
        {
            if (b.startNode != f.NodeID && b.endNode != f.NodeID) continue;
            anyBar = true;
            var a = m.nodes.FindByID(b.startNode); var c = m.nodes.FindByID(b.endNode);
            bool vert = false;
            if (a != null && c != null)
            {
                double dx = c.X - a.X, dy = c.Y - a.Y, dz = c.Z - a.Z, len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                vert = len > 1e-9 && Math.Abs(dz) / len > 0.7;
            }
            Section s; Material mt;
            if (DesignGate.ForBar(m, b, DsgKind.Column, out s, out mt).Length > 0) { if (s == null || mt == null || DesignGate.Class(mt) != DsgMat.Concrete) continue; }
            if (fc <= 0.0 || (vert && !vertical)) fc = FcOf(mt, w);
            if (vert) vertical = true;
        }
        if (!(fc > 1.0)) { fc = DsgCfg.Get("FcDefault"); w.Add(Tx.F("No concrete bars are connected to the node: f'c of {0} MPa is used.", RcFmt.N(fc, 0))); }
        inp.Fc = fc;
        if (anyBar && !vertical)
            w.Add(I18n.T("No vertical column arrives at this node (a beam is supported): the footing is designed with the node reactions and the support dimensions you entered."));
        RcElementResult colRes;
        if (colAtNode.TryGetValue(f.NodeID, out colRes) && colRes.Col != null) { inp.ColBars = colRes.DowelN; inp.ColDb = colRes.DowelDb; }

        var react = new Dictionary<int, nodalReaction>();
        foreach (var rr in m.nodalReactions) if (rr.NodeID == f.NodeID) react[rr.Case] = rr;
        foreach (var lc in combos)
        {
            nodalReaction rr;
            if (!react.TryGetValue(lc.ID, out rr)) continue;
            inp.Factored.Add(new RcFootingCase { Name = lc.Name, P = rr.Fz, Mx = rr.Mx, My = rr.My, Hx = Math.Abs(rr.Fx), Hy = Math.Abs(rr.Fy) });
        }
        if (inp.Factored.Count == 0) return Fail(2, f.NodeID, label, I18n.T("The node has no reactions for the selected combinations (is it a restrained node and was the analysis run?)."));

        // service cases: the combination named in the footing, otherwise the assigned service cases
        var servList = new List<loadCase>();
        if (!string.IsNullOrWhiteSpace(f.ServiceCombo))
        {
            string nm = f.ServiceCombo.Trim();
            foreach (var lc in m.loadCases) if (lc.Name == nm || lc.Name == "comb_" + nm) servList.Add(lc);
            if (servList.Count == 0) w.Add(Tx.F("The service combination '{0}' of this footing does not exist: the assigned service cases are used.", nm));
        }
        if (servList.Count == 0) servList = serviceCases;
        foreach (var lc in servList)
        {
            nodalReaction rr;
            if (!react.TryGetValue(lc.ID, out rr)) continue;
            inp.Service.Add(new RcFootingCase { Name = lc.Name, P = rr.Fz, Mx = rr.Mx, My = rr.My, Hx = Math.Abs(rr.Fx), Hy = Math.Abs(rr.Fy) });
        }
        if (servList.Count > 0 && inp.Service.Count == 0) w.Add(I18n.T("The service cases have no reactions at this node: factored / 1.4 is used."));

        var fr = RcFootingDesign.Run(inp, code);
        var r = new RcElementResult { Kind = DsgKind.Name(2), KindCode = 2, Id = f.NodeID, Label = label, Foot = fr };
        r.Section = RcFmt.N(fr.B, 2) + "x" + RcFmt.N(fr.L, 2) + "x" + RcFmt.N(fr.H, 2) + " m";
        r.Ratio = fr.Ratio; r.Ok = fr.Ok; r.Report = fr.Report; r.Checks = fr.Checks;
        r.Warnings.AddRange(w); r.Warnings.AddRange(fr.Warnings);
        r.DowelN = fr.DowelN; r.DowelDb = fr.DowelDb; r.DowelLap = fr.DowelLapMm;
        r.Summary = "X: " + RcBars.Name(fr.IdxX) + " c/" + RcFmt.N(fr.SX, 0) + " | Y: " + RcBars.Name(fr.IdxY) + " c/" + RcFmt.N(fr.SY, 0);
        r.FailText = FailSummary(r.Checks);
        if (w.Count > 0) r.Report += "\n" + string.Join("\n", w.ConvertAll(x => I18n.T("NOTE: ") + x));
        return r;
    }

    // ---------------------------------------------------------------- persisted detail (despiece data, SI) of a live result
    static void PutNode(ModelDB m, Kv kv, int nodeId, string kx, string ky, string kz)
    {
        var n = m.nodes.FindByID(nodeId);
        if (n == null) return;
        kv.Put(kx, n.X).Put(ky, n.Y).Put(kz, n.Z);
    }

    // Local axis angle about Z [deg] of the local y axis of a frame (ex, ey, ez)
    static double RotOf(double[] f) { return f == null ? 0.0 : Math.Atan2(f[4], f[3]) * 180.0 / Math.PI; }

    // Builds r.DetailTag / r.Dkv / r.Z from the live result so that the drawings and viewers work after the file is reloaded.
    public static void FillDetail(ModelDB m, RcElementResult r)
    {
        Kv kv = null;
        if (r.Beam != null && r.Beam.N1 > 0)
        {
            var b = r.Beam; var i = b.Input;
            var p = new RcBeamDetailParams();
            p.Ap = i.SupportWL; p.ApR = i.SupportWR;
            p.L = Math.Max(500.0, i.L * 1000.0 - 0.5 * (i.SupportWL + i.SupportWR));
            p.Bw = i.Bw; p.H = i.H; p.Rec = i.Cover;
            p.N1 = b.N1; p.I1 = b.I1; p.N2 = b.N2; p.I2 = b.I2; p.N3 = b.N3; p.I3 = b.I3;
            p.Lb = b.Lb * 1000.0; p.Is = b.StirIdx; p.S1 = b.S1; p.S2 = b.S2; p.Zs = b.ZoneLen * 1000.0;
            if (r.Member != null && r.Member.Nodes.Count >= 2)
            {
                var mem = r.Member;
                p.NodeL = Tx.F("Node {0}", mem.Nodes[0]);
                p.NodeR = Tx.F("Node {0}", mem.Nodes[mem.Nodes.Count - 1]);
                for (int k = 1; k + 1 < mem.Nodes.Count; k++)
                {
                    p.MidX.Add(mem.Bars[k].X0 * 1000.0);
                    p.MidLabels.Add(Tx.F("Node {0}", mem.Nodes[k]));
                }
            }
            kv = RcDetail.ToKv(p);
            r.DetailTag = "beam";
            kv.Put("fc", i.Fc * 1000.0).Put("fy", i.Fy * 1000.0).Put("duct", (int)i.Duct);
            if (r.Member != null && r.Member.Nodes.Count >= 2)
            {
                var mem = r.Member;
                int n0 = mem.Nodes[0], n1 = mem.Nodes[mem.Nodes.Count - 1];
                PutNode(m, kv, n0, "x0", "y0", "z0"); PutNode(m, kv, n1, "x1", "y1", "z1");
                kv.Put("n0", n0).Put("n1", n1);
                var a = m.nodes.FindByID(n0);
                r.Z = a != null ? a.Z : 0.0;
            }
        }
        else if (r.Col != null && r.Col.N > 0 && r.Col.CurveY != null && r.Col.CurveZ != null)
        {
            var c = r.Col; var i = c.Input;
            var p = new RcColumnDetailParams();
            p.H = i.Height * 1000.0; p.B = i.B; p.Hh = i.H; p.Rec = i.Cover;
            p.Nb = c.Nb; p.Nh = c.Nh; p.Ib = c.Idx; p.Lap = c.LapMm; p.Emb = c.EmbMm;
            p.Is = c.StirIdx; p.S1 = c.SConf; p.S2 = c.SMid; p.Lo = c.Lo * 1000.0;
            if (r.Member != null && r.Member.Nodes.Count >= 2)
            {
                p.HBase = r.Member.HStart; p.HHead = r.Member.HEnd;
                p.NodeBase = Tx.F("Node {0}", r.Member.Nodes[0]);
                p.NodeHead = Tx.F("Node {0}", r.Member.Nodes[r.Member.Nodes.Count - 1]);
            }
            kv = RcDetail.ToKv(p);
            r.DetailTag = "column";
            kv.Put("fc", i.Fc * 1000.0).Put("fy", i.Fy * 1000.0).Put("duct", (int)i.Duct).Put("rot", RotOf(r.Frame));
            kv.Put("k", i.K).Put("lu", i.Lu > 0 ? i.Lu : i.Height);
            // interaction data: section, adopted layout and the governing demand of each combination
            kv.Put("cb", i.B / 1000.0).Put("ch", i.H / 1000.0).Put("cnb", c.Nb).Put("cnh", c.Nh).Put("cidx", c.Idx);
            kv.Put("cstir", c.StirIdx).Put("ccover", i.Cover / 1000.0).Put("ccode", (int)c.Code);
            kv.Put("cdb", RcBars.D(c.Idx) / 1000.0).Put("cdp", (i.Cover + RcBars.D(c.StirIdx) + RcBars.D(c.Idx) / 2.0) / 1000.0);
            kv.PutList("dem", GoverningDemands(c, 60));
            if (r.Member != null && r.Member.Nodes.Count >= 2)
            {
                int n0 = r.Member.Nodes[0], n1 = r.Member.Nodes[r.Member.Nodes.Count - 1];
                PutNode(m, kv, n0, "x0", "y0", "z0"); PutNode(m, kv, n1, "x1", "y1", "z1");
                kv.Put("n0", n0).Put("n1", n1);
                var a = m.nodes.FindByID(n0);
                r.Z = a != null ? a.Z : 0.0;
            }
        }
        else if (r.Foot != null && r.Foot.B > 0)
        {
            var f = r.Foot; var i = f.Input;
            var p = new RcFootingDetailParams();
            p.B = f.B * 1000.0; p.L = f.L * 1000.0; p.H = f.H * 1000.0; p.Rec = i.Cover * 1000.0;
            p.Cx = i.ColX * 1000.0; p.Cy = i.ColY * 1000.0;
            p.Dbx = RcBars.D(f.IdxX); p.Sbx = f.SX; p.Dby = RcBars.D(f.IdxY); p.Sby = f.SY;
            p.Nd = r.DowelN; p.Dbd = r.DowelDb; p.Lap = r.DowelLap;
            p.DX = f.D * 1000.0; p.DY = f.D * 1000.0;
            kv = RcDetail.ToKv(p);
            r.DetailTag = "footing";
            kv.Put("fc", i.Fc * 1000.0).Put("fy", i.Fy * 1000.0).Put("n0", r.Id);
            PutNode(m, kv, r.Id, "x0", "y0", "z0");
            var a = m.nodes.FindByID(r.Id);
            r.Z = a != null ? a.Z : 0.0;
        }
        if (kv == null) return;
        kv.Put("lb", r.Label);
        r.Dkv = kv;
    }

    // Governing demand (largest load-contour ratio) of each combination, at most "max" entries (largest ratios first): "P|Muy|Muz|combo" in kN, kN-m
    static List<string> GoverningDemands(RcColumnResult c, int max)
    {
        var best = new Dictionary<string, KeyValuePair<double, RcDemand>>();
        foreach (var d in c.Input.Demands)
        {
            double rt = RcColumnDesign.Ratio(c.CurveY, c.CurveZ, d.Pu, d.Muy, d.Muz);
            KeyValuePair<double, RcDemand> cur;
            if (!best.TryGetValue(d.Case, out cur) || rt > cur.Key) best[d.Case] = new KeyValuePair<double, RcDemand>(rt, d);
        }
        var l = new List<KeyValuePair<double, RcDemand>>(best.Values);
        l.Sort((p, q) => q.Key.CompareTo(p.Key));
        var o = new List<string>();
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        for (int k = 0; k < l.Count && k < max; k++)
        {
            var d = l[k].Value;
            o.Add(d.Pu.ToString("R", inv) + "|" + d.Muy.ToString("R", inv) + "|" + d.Muz.ToString("R", inv) + "|" + d.Case.Replace('|', '/'));
        }
        return o;
    }

    // Plain-text report of all results (design memory)
    public static string FullReport(List<RcElementResult> res, RcCode code)
    {
        var sb = new StringBuilder();
        sb.AppendLine(I18n.T("CEF3D - Reinforced concrete design - ") + code.Name);
        sb.AppendLine(I18n.T("Units: kN, m, MPa, cm2, mm (unless stated otherwise)"));
        sb.AppendLine(new string('=', 70));
        sb.AppendLine(I18n.T("SUMMARY"));
        foreach (var r in res)
            sb.AppendLine(r.Label.PadRight(54) + (double.IsNaN(r.Ratio) ? "ERROR" : (r.Ok ? "OK    " : I18n.T("FAILS ")) + RcFmt.N(Math.Min(r.Ratio, 99.99), 2)) + (r.FailText.Length > 0 ? "   " + r.FailText : ""));
        foreach (var r in res)
        {
            sb.AppendLine();
            sb.AppendLine(new string('=', 70));
            sb.AppendLine(r.Label);
            sb.AppendLine(r.Report);
        }
        return sb.ToString();
    }
}
