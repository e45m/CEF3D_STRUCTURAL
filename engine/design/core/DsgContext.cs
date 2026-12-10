namespace CEF;

// Everything an engine needs to read from the analysis. Built once per design run and shared by all the engines.
public sealed class DsgContext
{
    public ModelDB M;
    public AppDB App;
    public RcCode Code;
    public List<string> Msgs;
    public List<loadCase> Ult = new List<loadCase>();     // strength combinations (Design > Design combinations)
    public List<loadCase> Serv = new List<loadCase>();    // service combinations
    public Dictionary<int, Dictionary<int, List<barInternForce>>> Rows = new Dictionary<int, Dictionary<int, List<barInternForce>>>();  // bar ID -> case ID -> stations sorted by Pos
    public bool MPosBottom = true;    // positive bending moment puts tension at the bottom
    public bool NTensPos = true;      // positive axial force is tension

    public static DsgContext Build(ModelDB m, AppDB app, List<string> msgs)
    {
        var c = new DsgContext { M = m, App = app, Msgs = msgs ?? new List<string>(), Code = RcCode.FromModel(m) };
        c.Ult = Pick(m, RcParams.CombosUlt);
        c.Serv = Pick(m, RcParams.CombosServ);
        c.MPosBottom = m.getParamValue(RcParams.MomentPositiveBottom) != 0;
        c.NTensPos = m.getParamValue(RcParams.AxialTensionPositive) != 0;
        c.Rows = IndexRows(app);
        return c;
    }

    static List<loadCase> Pick(ModelDB m, string param)
    {
        var l = new List<loadCase>();
        foreach (int id in RcParams.GetIds(m, param))
        {
            var lc = m.loadCases.FindByID(id);
            if (lc != null && !l.Contains(lc)) l.Add(lc);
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

    // Base cases and factors that form a combination (empty list = the case is a base case).
    // Verified against CalcPostprocess.SetSuperpositionCombosResults: the combination case is named "comb_" + loadComb.Name,
    // loadComb.Case = base case ID, loadComb.Type = 0 for linear superposition. The combination case also has its own
    // nodal displacements / reactions / area forces (summed), so engines may read the combination case directly.
    public const string ComboPrefix = "comb_";
    public List<KeyValuePair<int, double>> ComboTerms(loadCase lc)
    {
        var l = new List<KeyValuePair<int, double>>();
        if (lc == null || lc.Type != (int)LoadCaseType.Combination || lc.Name == null) return l;
        if (!lc.Name.StartsWith(ComboPrefix, StringComparison.Ordinal)) return l;
        string name = lc.Name.Substring(ComboPrefix.Length);
        foreach (var c in M.loadCombs)
            if (c.Type == 0 && c.Name == name) l.Add(new KeyValuePair<int, double>(c.Case, c.Factor));
        return l;
    }

    // f'c [MPa] of a material (model stores kPa); the configured default when the material has none
    public static double FcMPa(Material mat) { return mat != null && mat.fc > 1000.0 ? mat.fc / 1000.0 : DsgCfg.Get("FcDefault"); }
    // Fy / Fu [MPa] of a steel material (model stores kPa)
    public static double FyMPa(Material mat) { return mat != null ? mat.fy / 1000.0 : 0.0; }
    public static double FuMPa(Material mat) { return mat != null ? mat.fu / 1000.0 : 0.0; }
}
