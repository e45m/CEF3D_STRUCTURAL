using System.Text;
namespace CEF;

// A complete design member: one or more collinear bars that form a single beam (support to support) or a single column (one storey).
public sealed class RcMemberBar
{
    public Bar Bar;
    public designBar D;
    public bool Fwd = true;      // true when the bar runs in the same direction as the member
    public double X0;            // m, member abscissa of the bar's first point (in member direction)
    public double Len;           // m
}

public sealed class RcMember
{
    public int Kind;                                         // 0 beam, 1 column
    public List<RcMemberBar> Bars = new List<RcMemberBar>();
    public List<int> Nodes = new List<int>();                // Bars.Count + 1 node IDs in member order
    public double Length;                                    // m, axis to axis
    public bool Explicit;                                    // formed by the user (group) and not detected
    public string Error = "";                                // non-empty when the group is not a continuous straight chain
    public double[] Dir = new double[3];                     // unit vector of the member direction
    public double WStart, WEnd;                              // mm: support width at each end, along the member (beams)
    public double HStart, HEnd;                              // mm: depth of the framing members at each end (columns: beams)

    public int FirstBarId { get { return Bars.Count > 0 ? Bars[0].Bar.ID : -1; } }

    public string BarsText()
    {
        var ids = new List<string>();
        foreach (var b in Bars) ids.Add(b.Bar.ID.ToString());
        if (ids.Count <= 4) return string.Join("+", ids);
        return ids[0] + "+" + ids[1] + "..." + ids[ids.Count - 1] + " (" + ids.Count + ")";
    }

    public string Label
    {
        get
        {
            string kind = Kind == 1 ? I18n.T("Column") : I18n.T("Beam");
            if (Nodes.Count < 2) return kind;
            return kind + " " + I18n.T("bar") + (Bars.Count > 1 ? "s " : " ") + BarsText() + " (" + I18n.T("nodes") + " " + Nodes[0] + "->" + Nodes[Nodes.Count - 1] + ")";
        }
    }

    // Text for a member abscissa x [m]: member position and the bar / node it falls on
    public string Describe(double x)
    {
        string s = "x = " + RcFmt.N(x, 2) + " m";
        if (Bars.Count == 0) return s;
        if (Math.Abs(x) < 0.005) return s + " (" + I18n.T("node ") + Nodes[0] + ")";
        if (Math.Abs(x - Length) < 0.005) return s + " (" + I18n.T("node ") + Nodes[Nodes.Count - 1] + ")";
        for (int i = 0; i < Bars.Count; i++)
        {
            double a = Bars[i].X0, b = a + Bars[i].Len;
            if (Math.Abs(x - a) < 0.005) return s + " (" + I18n.T("node ") + Nodes[i] + ")";
            if (x > a && x <= b + 1e-9 && Bars.Count > 1) return s + " (" + I18n.T("bar ") + Bars[i].Bar.ID + ", " + RcFmt.N(x - a, 2) + " m " + I18n.T("from node ") + Nodes[i] + ")";
        }
        return s;
    }
}

public static class RcMembers
{
    const double CollinearCos = 0.9976;     // about 4 degrees

    static double[] Vec(ModelDB m, Bar b)
    {
        var a = m.nodes.FindByID(b.startNode); var c = m.nodes.FindByID(b.endNode);
        if (a == null || c == null) return null;
        double dx = c.X - a.X, dy = c.Y - a.Y, dz = c.Z - a.Z, l = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        if (l < 1e-9) return null;
        return new[] { dx / l, dy / l, dz / l, l };
    }

    static bool IsVertical(double[] v) { return Math.Abs(v[2]) > 0.7; }

    // Bars of the model that arrive at each node
    static Dictionary<int, List<Bar>> NodeBars(ModelDB m)
    {
        var d = new Dictionary<int, List<Bar>>();
        foreach (var b in m.bars)
        {
            List<Bar> l;
            if (!d.TryGetValue(b.startNode, out l)) { l = new List<Bar>(); d[b.startNode] = l; }
            l.Add(b);
            if (!d.TryGetValue(b.endNode, out l)) { l = new List<Bar>(); d[b.endNode] = l; }
            l.Add(b);
        }
        return d;
    }

    static bool Restrained(ModelDB m, int nodeId)
    {
        var r = m.nodalRestraints.FindByID(nodeId);
        return r != null && (r.ux != 0 || r.uy != 0 || r.uz != 0);
    }

    // True when the chain of kind "kind" must stop at the node: a column stops a beam, a beam stops a column, supports stop both
    static bool BreakAt(ModelDB m, Dictionary<int, List<Bar>> nb, int nodeId, int kind)
    {
        if (Restrained(m, nodeId)) return true;
        List<Bar> l;
        if (!nb.TryGetValue(nodeId, out l)) return false;
        foreach (var b in l)
        {
            var v = Vec(m, b);
            if (v == null) continue;
            if (kind == 0 && IsVertical(v)) return true;
            if (kind == 1 && !IsVertical(v)) return true;
        }
        return false;
    }

    // Detects (and builds from explicit groups) all the members of the model
    public static List<RcMember> Build(ModelDB m, List<string> msgs)
    {
        var res = new List<RcMember>();
        var nb = NodeBars(m);
        var byBar = new Dictionary<int, designBar>();
        foreach (var d in m.designBars) byBar[d.BarID] = d;

        // ---- explicit groups
        var groups = new SortedDictionary<int, List<designBar>>();
        var auto = new List<designBar>();
        foreach (var d in m.designBars)
        {
            if (m.bars.FindByID(d.BarID) == null) continue;
            if (d.Group > 0) { List<designBar> g; if (!groups.TryGetValue(d.Group, out g)) { g = new List<designBar>(); groups[d.Group] = g; } g.Add(d); }
            else if (d.Group == 0) auto.Add(d);
            else res.Add(Chain(m, new List<designBar> { d }, false));
        }
        foreach (var g in groups.Values) res.Add(Chain(m, g, true));

        // ---- automatic detection: union of collinear bars of the same kind and section that meet at a node without a break
        var parent = new Dictionary<int, int>();
        foreach (var d in auto) parent[d.BarID] = d.BarID;
        Func<int, int> find = null;
        find = x => { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; };
        var perNode = new Dictionary<int, List<designBar>>();
        foreach (var d in auto)
        {
            var b = m.bars.FindByID(d.BarID);
            foreach (int n in new[] { b.startNode, b.endNode })
            {
                List<designBar> l;
                if (!perNode.TryGetValue(n, out l)) { l = new List<designBar>(); perNode[n] = l; }
                l.Add(d);
            }
        }
        foreach (var kv in perNode)
        {
            var list = kv.Value;
            if (list.Count < 2) continue;
            int kind = list[0].Kind;
            if (BreakAt(m, nb, kv.Key, kind)) continue;
            // pairs that continue straight through the node
            var pairs = new List<designBar[]>();
            for (int i = 0; i < list.Count; i++)
                for (int j = i + 1; j < list.Count; j++)
                {
                    if (list[i].Kind != list[j].Kind) continue;
                    var bi = m.bars.FindByID(list[i].BarID); var bj = m.bars.FindByID(list[j].BarID);
                    if (bi.SectionID != bj.SectionID) continue;
                    var vi = Vec(m, bi); var vj = Vec(m, bj);
                    if (vi == null || vj == null) continue;
                    // directions leaving the node
                    double si = bi.startNode == kv.Key ? 1 : -1, sj = bj.startNode == kv.Key ? 1 : -1;
                    double dot = si * vi[0] * sj * vj[0] + si * vi[1] * sj * vj[1] + si * vi[2] * sj * vj[2];
                    if (dot < -CollinearCos) pairs.Add(new[] { list[i], list[j] });
                }
            if (pairs.Count == 1)
            {
                int ra = find(pairs[0][0].BarID), rb = find(pairs[0][1].BarID);
                if (ra != rb) parent[ra] = rb;
            }
        }
        var comps = new Dictionary<int, List<designBar>>();
        foreach (var d in auto)
        {
            int r = find(d.BarID);
            List<designBar> l;
            if (!comps.TryGetValue(r, out l)) { l = new List<designBar>(); comps[r] = l; }
            l.Add(d);
        }
        foreach (var l in comps.Values) res.Add(Chain(m, l, false));
        if (msgs != null)
            foreach (var r in res) if (r.Error.Length > 0) msgs.Add(r.Label + ": " + r.Error);
        return res;
    }

    // Orders a set of bars as a straight chain and fills geometry; Error is set when it is not a simple chain.
    static RcMember Chain(ModelDB m, List<designBar> bars, bool isExplicit)
    {
        var mem = new RcMember { Kind = bars[0].Kind, Explicit = isExplicit };
        var list = new List<Bar>();
        foreach (var d in bars) list.Add(m.bars.FindByID(d.BarID));
        var dOf = new Dictionary<int, designBar>();
        foreach (var d in bars) dOf[d.BarID] = d;

        // node degree inside the set
        var deg = new Dictionary<int, int>();
        foreach (var b in list)
        {
            deg[b.startNode] = (deg.ContainsKey(b.startNode) ? deg[b.startNode] : 0) + 1;
            deg[b.endNode] = (deg.ContainsKey(b.endNode) ? deg[b.endNode] : 0) + 1;
        }
        var ends = new List<int>();
        bool simple = true;
        foreach (var kv in deg) { if (kv.Value == 1) ends.Add(kv.Key); else if (kv.Value > 2) simple = false; }
        if (!simple || ends.Count != 2)
        {
            mem.Error = I18n.T("the selected bars do not form a single continuous chain (branches, loops or gaps).");
            foreach (var b in list) mem.Bars.Add(new RcMemberBar { Bar = b, D = dOf[b.ID], Len = 0 });
            return mem;
        }
        // start: beams from the lower X (then Y), columns from the lowest Z
        var n0 = m.nodes.FindByID(ends[0]); var n1 = m.nodes.FindByID(ends[1]);
        int start = ends[0];
        if (n0 != null && n1 != null)
        {
            if (mem.Kind == 1) start = n0.Z <= n1.Z ? ends[0] : ends[1];
            else
            {
                if (Math.Abs(n0.X - n1.X) > 1e-6) start = n0.X < n1.X ? ends[0] : ends[1];
                else if (Math.Abs(n0.Y - n1.Y) > 1e-6) start = n0.Y < n1.Y ? ends[0] : ends[1];
                else start = n0.Z <= n1.Z ? ends[0] : ends[1];
            }
        }
        var used = new HashSet<int>();
        int cur = start; double x = 0;
        mem.Nodes.Add(cur);
        while (used.Count < list.Count)
        {
            Bar next = null;
            foreach (var b in list)
                if (!used.Contains(b.ID) && (b.startNode == cur || b.endNode == cur)) { next = b; break; }
            if (next == null) { mem.Error = I18n.T("the bars are not connected in sequence."); break; }
            used.Add(next.ID);
            var v = Vec(m, next);
            double len = v == null ? 0 : v[3];
            bool fwd = next.startNode == cur;
            mem.Bars.Add(new RcMemberBar { Bar = next, D = dOf[next.ID], Fwd = fwd, X0 = x, Len = len });
            x += len;
            cur = fwd ? next.endNode : next.startNode;
            mem.Nodes.Add(cur);
        }
        mem.Length = x;
        // straightness check
        var first = mem.Bars.Count > 0 ? Vec(m, mem.Bars[0].Bar) : null;
        if (first != null)
        {
            double s0 = mem.Bars[0].Fwd ? 1 : -1;
            mem.Dir = new[] { s0 * first[0], s0 * first[1], s0 * first[2] };
            foreach (var mb in mem.Bars)
            {
                var v = Vec(m, mb.Bar);
                if (v == null) continue;
                double s = mb.Fwd ? 1 : -1;
                double dot = s * v[0] * mem.Dir[0] + s * v[1] * mem.Dir[1] + s * v[2] * mem.Dir[2];
                if (dot < CollinearCos && mem.Error.Length == 0)
                    mem.Error = I18n.T("the bars are not collinear (the member would not be straight).");
            }
        }
        return mem;
    }

    // Width [mm] of the support at an end node of a beam, measured along the beam: section of the column(s) that arrive at the node
    public static double SupportWidth(ModelDB m, int nodeId, double[] dirAwayFromNode, double fallbackMm)
    {
        double w = 0;
        foreach (var b in m.bars)
        {
            if (b.startNode != nodeId && b.endNode != nodeId) continue;
            var v = Vec(m, b);
            if (v == null || !IsVertical(v)) continue;
            var s = m.sections.FindByID(b.SectionID);
            if (s == null || s.Type != (int)sectType.Rect) continue;
            var f = new double[9];
            if (!BarAxes.getFrame(m, b.startNode, b.endNode, f)) continue;
            BarAxes.applyRoll(f, BarAxes.getRoll(b));
            double ay = Math.Abs(dirAwayFromNode[0] * f[3] + dirAwayFromNode[1] * f[4] + dirAwayFromNode[2] * f[5]);
            double az = Math.Abs(dirAwayFromNode[0] * f[6] + dirAwayFromNode[1] * f[7] + dirAwayFromNode[2] * f[8]);
            double dim = (ay >= az ? s.b : s.h) * 1000.0;     // b is along local y, h along local z
            w = Math.Max(w, dim);
        }
        return w > 0 ? w : fallbackMm;
    }

    // Depth [mm] of the deepest non-vertical bar at a node (framing beams seen from a column)
    public static double FramingDepth(ModelDB m, int nodeId, double[] columnDir, double fallbackMm)
    {
        double h = 0;
        foreach (var b in m.bars)
        {
            if (b.startNode != nodeId && b.endNode != nodeId) continue;
            var v = Vec(m, b);
            if (v == null || IsVertical(v)) continue;
            var s = m.sections.FindByID(b.SectionID);
            if (s == null || s.Type != (int)sectType.Rect) continue;
            h = Math.Max(h, s.h * 1000.0);
        }
        return h > 0 ? h : fallbackMm;
    }

    // True when the member is connected at node n to another member (used for the framing relations)
    public static bool HasNode(RcMember mem, int n) { return mem.Nodes.Count > 0 && (mem.Nodes[0] == n || mem.Nodes[mem.Nodes.Count - 1] == n); }
}
