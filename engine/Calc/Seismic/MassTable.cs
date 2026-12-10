using CEF.BarrElement;
namespace CEF;

/// <summary>
/// Masas nodales derivadas de casos de carga (parametro "MassSourceCases" = {id1,id2,...}, factor 1).
/// Se calculan bajo demanda a partir de las cargas gravitacionales; no se guardan en el modelo.
/// Masa = peso / g en kN.s2/m (= tonelada).
/// </summary>
public static class MassTable
{
    public const string ParamName = paramDefaults.massSourceCases;

    public static List<int> SourceCases(ModelDB m)
    {
        var res = new List<int>();
        var txt = m.getParamText(ParamName);
        if (string.IsNullOrWhiteSpace(txt)) return res;
        foreach (var tok in txt.Split(new[] { '{', '}', ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            if (int.TryParse(tok, out int id) && !res.Contains(id)) res.Add(id);
        return res;
    }

    public static void SetSourceCases(ModelDB m, IEnumerable<int> ids)
    {
        m.setParamText(ParamName, "{" + string.Join(",", ids.Distinct()) + "}", true);
    }

    static void Add(Dictionary<int, double> d, int node, double w)
    {
        d.TryGetValue(node, out double cur);
        d[node] = cur + w;
    }

    /// <summary>Pesos nodales (kN, positivo hacia abajo) de los casos dados.</summary>
    public static Dictionary<int, double> NodalWeights(ModelDB m, IEnumerable<int> cases)
    {
        var W = new Dictionary<int, double>();
        int swCase = SelfWeight.CaseId(m);
        var trans = new double[12, 12];
        var dByBar = new Dictionary<int, List<barDistrLoad>>();
        foreach (var l in m.barDistrLoads)
        {
            if (!dByBar.TryGetValue(l.BarID, out var lst)) dByBar[l.BarID] = lst = new List<barDistrLoad>();
            lst.Add(l);
        }
        var pByBar = new Dictionary<int, List<barPunctLoad>>();
        foreach (var l in m.barPunctLoads)
        {
            if (!pByBar.TryGetValue(l.BarID, out var lst)) pByBar[l.BarID] = lst = new List<barPunctLoad>();
            lst.Add(l);
        }
        foreach (int cs in cases.Distinct())
        {
            if (m.loadCases.FindIndexByID(cs) < 0) continue;

            if (cs == swCase)
            {
                foreach (var kv in SelfWeight.BarNodalWeights(m)) Add(W, kv.Key, kv.Value);
                foreach (var kv in SelfWeight.AreaNodalForces(m)) Add(W, kv.Key, -kv.Value);
            }

            foreach (var l in m.nodalLoads)
                if (l.Case == cs) Add(W, l.NodeID, -l.Fz);

            foreach (var bar in m.bars)
            {
                var ni = m.nodes.FindByID(bar.startNode);
                var nj = m.nodes.FindByID(bar.endNode);
                if (ni == null || nj == null) continue;
                double L = SelfWeight.BarLength(m, bar);
                if (L <= 0.0) continue;
                bool trReady = false;

                dByBar.TryGetValue(bar.ID, out var dl);
                foreach (var l in dl ?? new List<barDistrLoad>())
                {
                    if (l.Case != cs) continue;
                    double fz = l.Flz;
                    if (l.Type != 0)
                    {
                        if (!trReady) { Array.Clear(trans, 0, trans.Length); barrElement.getTransMatrix(bar, trans, m); trReady = true; }
                        fz = trans[2, 0] * l.Flx + trans[2, 1] * l.Fly + trans[2, 2] * l.Flz;
                    }
                    double total = -fz * (l.l2 - l.l1) * L;
                    double c = 0.5 * (l.l1 + l.l2);
                    Add(W, bar.startNode, total * (1.0 - c));
                    Add(W, bar.endNode, total * c);
                }
                pByBar.TryGetValue(bar.ID, out var pl);
                foreach (var l in pl ?? new List<barPunctLoad>())
                {
                    if (l.Case != cs) continue;
                    double fz = l.Fz;
                    if (l.Type != 0)
                    {
                        if (!trReady) { Array.Clear(trans, 0, trans.Length); barrElement.getTransMatrix(bar, trans, m); trReady = true; }
                        fz = trans[2, 0] * l.Fx + trans[2, 1] * l.Fy + trans[2, 2] * l.Fz;
                    }
                    Add(W, bar.startNode, -fz * (1.0 - l.l1));
                    Add(W, bar.endNode, -fz * l.l1);
                }
            }
        }
        return W;
    }

    /// <summary>Masas nodales (kN.s2/m) de los casos de MassSourceCases; no se incluyen valores negativos.</summary>
    public static Dictionary<int, double> NodalMasses(ModelDB m)
    {
        return NodalMasses(m, SourceCases(m));
    }

    public static Dictionary<int, double> NodalMasses(ModelDB m, IEnumerable<int> cases)
    {
        var res = new Dictionary<int, double>();
        foreach (var kv in NodalWeights(m, cases))
            if (kv.Value > 0.0) res[kv.Key] = kv.Value / SelfWeight.G;
        return res;
    }
}
