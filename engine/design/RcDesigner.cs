using System.Text;
namespace CEF;

// Result of the design of one element (beam, column or footing), ready for the UI.
public sealed class RcElementResult
{
    public string Kind = "";        // Beam / Column / Footing (localized text is built by the UI)
    public int KindCode;            // 0 beam, 1 column, 2 footing
    public int Id;                  // bar ID or node ID
    public string Label = "";
    public string Section = "";
    public string Summary = "";     // reinforcement in one line
    public double Ratio;
    public bool Ok;
    public string Report = "";
    public List<string> Warnings = new List<string>();
    public RcBeamResult Beam;
    public RcColumnResult Col;
    public RcFootingResult Foot;
    public int DowelN = 4;          // column bars that end in the footing (for the footing detail)
    public double DowelDb = 15.9;
    public double DowelLap = 600;
}

// Orchestrates the design: reads the analysis results from ModelDB / AppDB, calls the design core and builds the details.
public static class RcDesigner
{
    // ---------------------------------------------------------------- data access
    static List<loadCase> Combos(ModelDB m, List<string> msgs)
    {
        var l = new List<loadCase>();
        foreach (var lc in m.loadCases) if (lc.Type == (int)LoadCaseType.Combination) l.Add(lc);
        if (l.Count == 0)
        {
            foreach (var lc in m.loadCases) l.Add(lc);
            msgs.Add("No hay combinaciones de carga: se diseña con los casos simples sin mayorar.");
        }
        return l;
    }

    static Dictionary<int, Dictionary<int, List<barInternForce>>> IndexRows(AppDB app)
    {
        var d = new Dictionary<int, Dictionary<int, List<barInternForce>>>();
        if (app == null || app.barStatiosForces == null) return d;
        foreach (var r in app.barStatiosForces)
        {
            Dictionary<int, List<barInternForce>> byCase;
            if (!d.TryGetValue(r.BarID, out byCase)) { byCase = new Dictionary<int, List<barInternForce>>(); d[r.BarID] = byCase; }
            List<barInternForce> list;
            if (!byCase.TryGetValue(r.Case, out list)) { list = new List<barInternForce>(); byCase[r.Case] = list; }
            list.Add(r);
        }
        foreach (var byCase in d.Values)
            foreach (var list in byCase.Values)
                list.Sort((p, q) => p.Pos.CompareTo(q.Pos));
        return d;
    }

    static double BarLength(ModelDB m, Bar b)
    {
        var a = m.nodes.FindByID(b.startNode); var c = m.nodes.FindByID(b.endNode);
        if (a == null || c == null) return 0.0;
        double dx = c.X - a.X, dy = c.Y - a.Y, dz = c.Z - a.Z;
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    // f'c [MPa] of the material of a section (model stores kPa). 21 MPa when it is missing.
    static double FcOf(ModelDB m, Section s, List<string> w)
    {
        Material mat = s.MaterialID > 0 ? m.materials.FindByID(s.MaterialID) : null;
        if (mat == null) foreach (var x in m.materials) if (x.Name == s.MaterialName) { mat = x; break; }
        double fc = mat != null ? mat.fc / 1000.0 : 0.0;
        if (!(fc > 1.0)) { w.Add("El material de la sección no define f'c: se usa 21 MPa."); fc = 21.0; }
        return fc;
    }

    static string BarLabel(Bar b) { return "Barra " + b.ID; }
    static string Dim(double a, double b) { return RcFmt.N(a * 100, 0) + "x" + RcFmt.N(b * 100, 0) + " cm"; }

    static RcElementResult Fail(int kindCode, int id, string label, string msg)
    {
        var r = new RcElementResult { KindCode = kindCode, Id = id, Label = label, Ok = false, Ratio = double.NaN };
        r.Warnings.Add(msg); r.Report = label + "\nAVISO: " + msg + "\n"; r.Summary = msg;
        return r;
    }

    // ---------------------------------------------------------------- run all
    public static List<RcElementResult> RunAll(ModelDB m, AppDB app, List<string> msgs)
    {
        var res = new List<RcElementResult>();
        if (m == null) return res;
        if (app == null || app.barStatiosForces == null || app.barStatiosForces.Count == 0)
        {
            msgs.Add("No hay resultados de análisis: ejecute el análisis antes de diseñar.");
            return res;
        }
        var code = RcCode.FromModel(m);
        int pb = m.getParamValue(RcParams.MomentPositiveBottom);
        int tp = m.getParamValue(RcParams.AxialTensionPositive);
        bool posBottom = pb != 0, tensPos = tp != 0;
        var combos = Combos(m, msgs);
        var rows = IndexRows(app);

        var colAtNode = new Dictionary<int, RcElementResult>();   // columns by lowest node
        foreach (var d in m.designBars)
        {
            RcElementResult r;
            try { r = d.Kind == 1 ? DesignColumn(m, rows, combos, d, code, tensPos) : DesignBeam(m, rows, combos, d, code, posBottom, tensPos); }
            catch (Exception ex) { r = Fail(d.Kind == 1 ? 1 : 0, d.BarID, "Barra " + d.BarID, "Error de diseño: " + ex.Message); }
            res.Add(r);
            if (d.Kind == 1 && r.Col != null)
            {
                var bar = m.bars.FindByID(d.BarID);
                if (bar != null)
                {
                    var a = m.nodes.FindByID(bar.startNode); var c = m.nodes.FindByID(bar.endNode);
                    if (a != null && c != null)
                    {
                        int low = a.Z <= c.Z ? a.ID : c.ID;
                        colAtNode[low] = r;
                    }
                }
            }
        }
        foreach (var f in m.designFootings)
        {
            RcElementResult r;
            try { r = DesignFooting(m, combos, f, code, colAtNode); }
            catch (Exception ex) { r = Fail(2, f.NodeID, "Nodo " + f.NodeID, "Error de diseño: " + ex.Message); }
            res.Add(r);
        }
        return res;
    }

    // ---------------------------------------------------------------- beams
    static RcStationSet MakeSet(string name, List<barInternForce> rows, bool strong, bool tensPos)
    {
        int n = rows.Count;
        var s = new RcStationSet { Name = name };
        s.X = new double[n]; s.ML = new double[n]; s.MR = new double[n]; s.VL = new double[n]; s.VR = new double[n]; s.NL = new double[n]; s.NR = new double[n];
        for (int k = 0; k < n; k++)
        {
            var r = rows[k];
            s.X[k] = r.Pos;
            if (strong) { s.ML[k] = r.Myi; s.MR[k] = r.Myj; s.VL[k] = r.Fzi; s.VR[k] = r.Fzj; }
            else { s.ML[k] = r.Mzi; s.MR[k] = r.Mzj; s.VL[k] = r.Fyi; s.VR[k] = r.Fyj; }
            s.NL[k] = tensPos ? -r.Fxi : r.Fxi;
            s.NR[k] = tensPos ? -r.Fxj : r.Fxj;
        }
        return s;
    }

    static RcElementResult DesignBeam(ModelDB m, Dictionary<int, Dictionary<int, List<barInternForce>>> rows, List<loadCase> combos,
        designBar d, RcCode code, bool posBottom, bool tensPos)
    {
        var bar = m.bars.FindByID(d.BarID);
        if (bar == null) return Fail(0, d.BarID, "Barra " + d.BarID, "La barra ya no existe en el modelo.");
        string label = BarLabel(bar);
        var sec = m.sections.FindByID(bar.SectionID);
        if (sec == null) return Fail(0, d.BarID, label, "Sección no encontrada.");
        if (sec.Type != (int)sectType.Rect) return Fail(0, d.BarID, label, "Solo se diseñan secciones rectangulares.");
        Dictionary<int, List<barInternForce>> byCase;
        if (!rows.TryGetValue(bar.ID, out byCase)) return Fail(0, d.BarID, label, "La barra no tiene resultados de análisis.");

        var w = new List<string>();
        var f = new double[9];
        bool okF = BarAxes.getFrame(m, bar.startNode, bar.endNode, f);
        if (okF) BarAxes.applyRoll(f, BarAxes.getRoll(bar));
        bool strong = !okF || Math.Abs(f[8]) >= Math.Abs(f[5]);

        var inp = new RcBeamInput();
        inp.Bw = (strong ? sec.b : sec.h) * 1000.0;
        inp.H = (strong ? sec.h : sec.b) * 1000.0;
        inp.Fc = FcOf(m, sec, w);
        inp.Fy = d.Fy > 0 ? d.Fy : 420.0;
        inp.Cover = d.Cover * 1000.0;
        inp.StirIdx = d.StirrupIdx;
        inp.LongIdx = d.LongIdx;
        inp.Duct = (RcDuctility)Math.Max(0, Math.Min(2, d.Ductility));
        inp.L = BarLength(m, bar);
        inp.SupportW = d.SupportW > 0 ? d.SupportW * 1000.0 : 400.0;
        inp.PosBottom = posBottom;
        foreach (var lc in combos)
        {
            List<barInternForce> list;
            if (byCase.TryGetValue(lc.ID, out list) && list.Count > 0) inp.Cases.Add(MakeSet(lc.Name, list, strong, tensPos));
        }
        if (inp.Cases.Count == 0) return Fail(0, d.BarID, label, "La barra no tiene resultados para las combinaciones.");

        var br = RcBeamDesign.Run(inp, code);
        var r = new RcElementResult { Kind = "Viga", KindCode = 0, Id = d.BarID, Label = label, Beam = br };
        r.Section = Dim(inp.Bw / 1000.0, inp.H / 1000.0);
        r.Ratio = br.Ratio; r.Ok = br.Ok; r.Report = br.Report;
        r.Warnings.AddRange(w); r.Warnings.AddRange(br.Warnings);
        if (!strong) r.Warnings.Add("El plano de flexión es el eje débil local (la barra tiene el eje local y vertical).");
        r.Summary = "Inf " + br.N1 + RcBars.Name(br.I1) + " | Sup " + br.N2 + RcBars.Name(br.I2)
            + (br.N3 > 0 ? "+" + br.N3 + RcBars.Name(br.I3) + "/apoyo" : "")
            + " | Est " + RcBars.Name(br.StirIdx) + " c/" + RcFmt.N(br.S1, 0) + "-" + RcFmt.N(br.S2, 0);
        if (w.Count > 0) r.Report += "\n" + string.Join("\n", w.ConvertAll(x => "AVISO: " + x));
        return r;
    }

    // ---------------------------------------------------------------- columns
    static RcElementResult DesignColumn(ModelDB m, Dictionary<int, Dictionary<int, List<barInternForce>>> rows, List<loadCase> combos,
        designBar d, RcCode code, bool tensPos)
    {
        var bar = m.bars.FindByID(d.BarID);
        if (bar == null) return Fail(1, d.BarID, "Barra " + d.BarID, "La barra ya no existe en el modelo.");
        string label = BarLabel(bar);
        var sec = m.sections.FindByID(bar.SectionID);
        if (sec == null) return Fail(1, d.BarID, label, "Sección no encontrada.");
        if (sec.Type != (int)sectType.Rect) return Fail(1, d.BarID, label, "Solo se diseñan secciones rectangulares.");
        Dictionary<int, List<barInternForce>> byCase;
        if (!rows.TryGetValue(bar.ID, out byCase)) return Fail(1, d.BarID, label, "La barra no tiene resultados de análisis.");

        var w = new List<string>();
        var inp = new RcColumnInput();
        inp.B = sec.b * 1000.0; inp.H = sec.h * 1000.0;
        inp.Fc = FcOf(m, sec, w);
        inp.Fy = d.Fy > 0 ? d.Fy : 420.0;
        inp.Cover = d.Cover * 1000.0;
        inp.StirIdx = d.StirrupIdx; inp.LongIdx = d.LongIdx;
        inp.Duct = (RcDuctility)Math.Max(0, Math.Min(2, d.Ductility));
        inp.Height = BarLength(m, bar);
        inp.K = d.K > 0 ? d.K : 1.0;
        foreach (var lc in combos)
        {
            List<barInternForce> list;
            if (!byCase.TryGetValue(lc.ID, out list)) continue;
            foreach (var x in list)
            {
                var dm = new RcDemand { Case = lc.Name };
                dm.Pu = tensPos ? -x.Fxi : x.Fxi;
                dm.Muy = Math.Max(Math.Abs(x.Myi), Math.Abs(x.Myj));
                dm.Muz = Math.Max(Math.Abs(x.Mzi), Math.Abs(x.Mzj));
                dm.Vy = Math.Max(Math.Abs(x.Fyi), Math.Abs(x.Fyj));
                dm.Vz = Math.Max(Math.Abs(x.Fzi), Math.Abs(x.Fzj));
                inp.Demands.Add(dm);
            }
        }
        if (inp.Demands.Count == 0) return Fail(1, d.BarID, label, "La barra no tiene resultados para las combinaciones.");

        var cr = RcColumnDesign.Run(inp, code);
        var r = new RcElementResult { Kind = "Columna", KindCode = 1, Id = d.BarID, Label = label, Col = cr };
        r.Section = Dim(sec.b, sec.h);
        r.Ratio = cr.Ratio; r.Ok = cr.Ok; r.Report = cr.Report;
        r.Warnings.AddRange(w); r.Warnings.AddRange(cr.Warnings);
        r.DowelN = cr.N; r.DowelDb = RcBars.D(cr.Idx); r.DowelLap = cr.LapMm;
        r.Summary = cr.N + RcBars.Name(cr.Idx) + " (rho " + RcFmt.N(cr.Rho * 100, 2) + "%) | Est " + RcBars.Name(cr.StirIdx)
            + " c/" + RcFmt.N(cr.SConf, 0) + "-" + RcFmt.N(cr.SMid, 0);
        if (w.Count > 0) r.Report += "\n" + string.Join("\n", w.ConvertAll(x => "AVISO: " + x));
        return r;
    }

    // ---------------------------------------------------------------- footings
    static RcElementResult DesignFooting(ModelDB m, List<loadCase> combos, designFooting f, RcCode code, Dictionary<int, RcElementResult> colAtNode)
    {
        string label = "Nodo " + f.NodeID;
        var node = m.nodes.FindByID(f.NodeID);
        if (node == null) return Fail(2, f.NodeID, label, "El nodo ya no existe en el modelo.");
        var w = new List<string>();
        var inp = new RcFootingInput();
        inp.B = f.B; inp.L = f.L; inp.H = f.H;
        inp.Qa = f.Qa > 0 ? f.Qa : 150.0;
        inp.Cover = f.Cover > 0 ? f.Cover : 0.075;
        inp.Fy = f.Fy > 0 ? f.Fy : 420.0;
        inp.ColX = f.ColX > 0 ? f.ColX : 0.4; inp.ColY = f.ColY > 0 ? f.ColY : 0.4;
        inp.BarIdx = f.BarIdx;

        // f'c from any bar that ends at the node
        double fc = 0.0;
        foreach (var b in m.bars)
        {
            if (b.startNode != f.NodeID && b.endNode != f.NodeID) continue;
            var s = m.sections.FindByID(b.SectionID);
            if (s == null) continue;
            fc = FcOf(m, s, w);
            break;
        }
        if (!(fc > 1.0)) { fc = 21.0; w.Add("No hay barras conectadas al nodo: se usa f'c = 21 MPa."); }
        inp.Fc = fc;

        var react = new Dictionary<int, nodalReaction>();
        foreach (var rr in m.nodalReactions) if (rr.NodeID == f.NodeID) react[rr.Case] = rr;
        foreach (var lc in combos)
        {
            nodalReaction rr;
            if (!react.TryGetValue(lc.ID, out rr)) continue;
            inp.Factored.Add(new RcFootingCase { Name = lc.Name, P = rr.Fz, Mx = rr.Mx, My = rr.My });
        }
        if (inp.Factored.Count == 0) return Fail(2, f.NodeID, label, "El nodo no tiene reacciones para las combinaciones.");
        if (!string.IsNullOrWhiteSpace(f.ServiceCombo))
        {
            string nm = f.ServiceCombo.Trim();
            bool found = false;
            foreach (var lc in m.loadCases)
            {
                if (lc.Name != nm && lc.Name != "comb_" + nm) continue;
                nodalReaction rr;
                if (!react.TryGetValue(lc.ID, out rr)) continue;
                inp.Service.Add(new RcFootingCase { Name = lc.Name, P = rr.Fz, Mx = rr.Mx, My = rr.My });
                found = true;
            }
            if (!found) w.Add("No se encontró la combinación de servicio '" + nm + "': se usa el envolvente mayorado / 1.4.");
        }

        var fr = RcFootingDesign.Run(inp, code);
        var r = new RcElementResult { Kind = "Zapata", KindCode = 2, Id = f.NodeID, Label = label, Foot = fr };
        r.Section = RcFmt.N(fr.B, 2) + "x" + RcFmt.N(fr.L, 2) + "x" + RcFmt.N(fr.H, 2) + " m";
        r.Ratio = fr.Ratio; r.Ok = fr.Ok; r.Report = fr.Report;
        r.Warnings.AddRange(w); r.Warnings.AddRange(fr.Warnings);
        RcElementResult col;
        if (colAtNode.TryGetValue(f.NodeID, out col)) { r.DowelN = col.DowelN; r.DowelDb = col.DowelDb; r.DowelLap = col.DowelLap; }
        else r.Warnings.Add("No hay una columna diseñada que arranque en este nodo: el despiece asume 4 barras #5 de arranque.");
        r.Summary = "X: " + RcBars.Name(fr.IdxX) + " c/" + RcFmt.N(fr.SX, 0) + " | Y: " + RcBars.Name(fr.IdxY) + " c/" + RcFmt.N(fr.SY, 0);
        if (w.Count > 0) r.Report += "\n" + string.Join("\n", w.ConvertAll(x => "AVISO: " + x));
        return r;
    }

    // ---------------------------------------------------------------- details (despiece)
    public static RcDetailResult BuildDetail(RcElementResult r)
    {
        RcDetailResult d;
        if (r.Beam != null)
        {
            var b = r.Beam; var i = b.Input;
            var p = new RcBeamDetailParams();
            p.Ap = i.SupportW;
            p.L = Math.Max(500.0, i.L * 1000.0 - i.SupportW);
            p.Bw = i.Bw; p.H = i.H; p.Rec = i.Cover;
            p.N1 = b.N1; p.I1 = b.I1; p.N2 = b.N2; p.I2 = b.I2; p.N3 = b.N3; p.I3 = b.I3;
            p.Lb = b.Lb * 1000.0; p.Is = b.StirIdx; p.S1 = b.S1; p.S2 = b.S2; p.Zs = b.ZoneLen * 1000.0;
            d = RcDetail.Beam(p);
            d.Title = "Viga " + r.Label + " " + r.Section;
        }
        else if (r.Col != null)
        {
            var c = r.Col; var i = c.Input;
            var p = new RcColumnDetailParams();
            p.H = i.Height * 1000.0; p.B = i.B; p.Hh = i.H; p.Rec = i.Cover;
            p.Nb = c.Nb; p.Nh = c.Nh; p.Ib = c.Idx; p.Lap = c.LapMm; p.Emb = c.EmbMm;
            p.Is = c.StirIdx; p.S1 = c.SConf; p.S2 = c.SMid; p.Lo = c.Lo * 1000.0;
            d = RcDetail.Column(p);
            d.Title = "Columna " + r.Label + " " + r.Section;
        }
        else if (r.Foot != null)
        {
            var f = r.Foot; var i = f.Input;
            var p = new RcFootingDetailParams();
            p.B = f.B * 1000.0; p.L = f.L * 1000.0; p.H = f.H * 1000.0; p.Rec = i.Cover * 1000.0;
            p.Cx = i.ColX * 1000.0; p.Cy = i.ColY * 1000.0;
            p.Dbx = RcBars.D(f.IdxX); p.Sbx = f.SX; p.Dby = RcBars.D(f.IdxY); p.Sby = f.SY;
            p.Nd = r.DowelN; p.Dbd = r.DowelDb; p.Lap = r.DowelLap;
            p.DX = f.D * 1000.0; p.DY = f.D * 1000.0;
            d = RcDetail.Footing(p);
            d.Title = "Zapata " + r.Label + " " + r.Section;
        }
        else
        {
            d = new RcDetailResult();
            d.Title = r.Label;
        }
        return d;
    }

    // Plain-text report of all results (design memory)
    public static string FullReport(List<RcElementResult> res, RcCode code)
    {
        var sb = new StringBuilder();
        sb.AppendLine("CEF3D - Diseño de concreto reforzado - " + code.Name);
        sb.AppendLine("Unidades: kN, m, MPa, cm2, mm (salvo que se indique otra cosa)");
        sb.AppendLine(new string('=', 70));
        foreach (var r in res)
        {
            sb.AppendLine();
            sb.AppendLine(r.Report);
            sb.AppendLine(new string('-', 70));
        }
        return sb.ToString();
    }
}
