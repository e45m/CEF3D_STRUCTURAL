namespace CEF;

// Axes of the plans: from a coordinate system of the model, or grouped from columns, walls and supports
public sealed class DwgAxes
{
    public List<double> X = new List<double>(), Y = new List<double>();
    public List<string> LabX = new List<string>(), LabY = new List<string>();
    public string Source = "";

    public const string Auto = "*auto";

    // Names of the coordinate systems that have grid coordinates
    public static List<string> Systems(ModelDB m)
    {
        var l = new List<string>();
        foreach (var c in m.gridCoordsX) if (c.coordSys != null && !l.Contains(c.coordSys)) l.Add(c.coordSys);
        foreach (var c in m.gridCoordsY) if (c.coordSys != null && !l.Contains(c.coordSys)) l.Add(c.coordSys);
        return l;
    }

    // system: name of a coordinate system, "" or Auto. A direction with fewer than two distinct coordinates (only the origin) is grouped from the elements.
    public static DwgAxes Build(ModelDB m, string system, double tol)
    {
        var ax = new DwgAxes();
        var gx = new List<double>(); var gy = new List<double>();
        if (!string.IsNullOrEmpty(system) && system != Auto)
        {
            foreach (var c in m.gridCoordsX) if (c.coordSys == system) gx.Add(c.Coord);
            foreach (var c in m.gridCoordsY) if (c.coordSys == system) gy.Add(c.Coord);
            gx = Group(gx, tol); gy = Group(gy, tol);
        }
        bool fromX = gx.Count >= 2, fromY = gy.Count >= 2;
        List<double> ex = new List<double>(), ey = new List<double>();
        if (!fromX || !fromY) Elements(m, ex, ey);
        ax.X = fromX ? gx : Group(ex, tol);
        ax.Y = fromY ? gy : Group(ey, tol);
        ax.Source = (fromX && fromY) ? I18n.T("Coordinate system") + " " + system : (fromX || fromY ? I18n.T("Coordinate system and elements") : I18n.T("Columns, walls and supports"));
        bool lettersY = DsgCfg.GetInt("DwgLettersOnY") != 0;
        for (int i = 0; i < ax.X.Count; i++) ax.LabX.Add(lettersY ? (i + 1).ToString() : Letters(i));
        for (int i = 0; i < ax.Y.Count; i++) ax.LabY.Add(lettersY ? Letters(i) : (i + 1).ToString());
        return ax;
    }

    public static string Letters(int i)
    {
        string s = "";
        i++;
        while (i > 0) { int r = (i - 1) % 26; s = (char)('A' + r) + s; i = (i - 1) / 26; }
        return s;
    }

    // Plan coordinates of the columns, wall ends and supports
    static void Elements(ModelDB m, List<double> xs, List<double> ys)
    {
        double ltol = DsgCfg.Get("AreaLevelTol");
        foreach (var b in m.bars)
        {
            var n1 = m.nodes.FindByID(b.startNode); var n2 = m.nodes.FindByID(b.endNode);
            if (n1 == null || n2 == null) continue;
            double dx = n2.X - n1.X, dy = n2.Y - n1.Y, dz = n2.Z - n1.Z;
            if (Math.Abs(dz) > Math.Sqrt(dx * dx + dy * dy)) { xs.Add(n1.X); ys.Add(n1.Y); }
        }
        foreach (var a in m.areas)
        {
            var n = new[] { m.nodes.FindByID(a.Node1), m.nodes.FindByID(a.Node2), m.nodes.FindByID(a.Node3), m.nodes.FindByID(a.Node4) };
            if (n[0] == null || n[1] == null || n[2] == null || n[3] == null) continue;
            double zmin = Math.Min(Math.Min(n[0].Z, n[1].Z), Math.Min(n[2].Z, n[3].Z)), zmax = Math.Max(Math.Max(n[0].Z, n[1].Z), Math.Max(n[2].Z, n[3].Z));
            if (zmax - zmin <= ltol) continue;
            // wall: the plan trace is the segment between the end nodes; its ends are axes only for the direction that changes
            double x0 = Math.Min(Math.Min(n[0].X, n[1].X), Math.Min(n[2].X, n[3].X)), x1 = Math.Max(Math.Max(n[0].X, n[1].X), Math.Max(n[2].X, n[3].X));
            double y0 = Math.Min(Math.Min(n[0].Y, n[1].Y), Math.Min(n[2].Y, n[3].Y)), y1 = Math.Max(Math.Max(n[0].Y, n[1].Y), Math.Max(n[2].Y, n[3].Y));
            bool alongX = (x1 - x0) > (y1 - y0);
            if (alongX) { ys.Add((y0 + y1) / 2.0); xs.Add(x0); xs.Add(x1); }
            else { xs.Add((x0 + x1) / 2.0); ys.Add(y0); ys.Add(y1); }
        }
        foreach (var r in m.nodalRestraints)
        {
            if (r.ux + r.uy + r.uz == 0) continue;
            var nd = m.nodes.FindByID(r.ID);
            if (nd != null) { xs.Add(nd.X); ys.Add(nd.Y); }
        }
    }

    // Sorted values grouped when they are closer than tol (mean of each group)
    public static List<double> Group(List<double> v, double tol)
    {
        var res = new List<double>();
        if (v.Count == 0) return res;
        var s = new List<double>(v);
        s.Sort();
        double sum = s[0]; int n = 1;
        for (int i = 1; i < s.Count; i++)
        {
            if (s[i] - s[i - 1] <= tol) { sum += s[i]; n++; }
            else { res.Add(sum / n); sum = s[i]; n = 1; }
        }
        res.Add(sum / n);
        return res;
    }

    // Draws the axes (lines, bubbles) and the partial and total dimensions. ext: axis extension [m]
    public void Draw(DwgDoc d, double ext)
    {
        if (X.Count == 0 && Y.Count == 0) return;
        double xmin = X.Count > 0 ? X[0] : 0, xmax = X.Count > 0 ? X[X.Count - 1] : 1, ymin = Y.Count > 0 ? Y[0] : 0, ymax = Y.Count > 0 ? Y[Y.Count - 1] : 1;
        double r = DsgCfg.Get("DwgBubbleMm") / 1000.0 * d.Scale / 2.0, h = d.TextH;
        bool both = DsgCfg.GetInt("DwgBubbleBoth") != 0;
        double ya = ymin - ext, yb = ymax + ext, xa = xmin - ext, xb = xmax + ext;
        for (int i = 0; i < X.Count; i++)
        {
            d.Line("EJES", X[i], ya, X[i], yb);
            d.Circle("EJES", X[i], ya - r, r); d.Text("EJES", X[i], ya - r - h * 0.35, LabX[i], h, 0, 'c');
            if (both) { d.Circle("EJES", X[i], yb + r, r); d.Text("EJES", X[i], yb + r - h * 0.35, LabX[i], h, 0, 'c'); }
        }
        for (int i = 0; i < Y.Count; i++)
        {
            d.Line("EJES", xa, Y[i], xb, Y[i]);
            d.Circle("EJES", xa - r, Y[i], r); d.Text("EJES", xa - r, Y[i] - h * 0.35, LabY[i], h, 0, 'c');
            if (both) { d.Circle("EJES", xb + r, Y[i], r); d.Text("EJES", xb + r, Y[i] - h * 0.35, LabY[i], h, 0, 'c'); }
        }
        double off = DsgCfg.Get("DwgDimOffsetMm") / 1000.0 * d.Scale, step = DsgCfg.Get("DwgDimStepMm") / 1000.0 * d.Scale;
        double yBase = ya - 2.0 * r;
        if (X.Count >= 2)
        {
            double yl = yBase - off;
            for (int i = 0; i + 1 < X.Count; i++) d.DimH(X[i], X[i + 1], yl, yBase, RcFmt.N(X[i + 1] - X[i], 2));
            if (X.Count > 2) d.DimH(xmin, xmax, yl - step, yBase, RcFmt.N(xmax - xmin, 2));
        }
        double xBase = xa - 2.0 * r;
        if (Y.Count >= 2)
        {
            double xl = xBase - off;
            for (int i = 0; i + 1 < Y.Count; i++) d.DimV(Y[i], Y[i + 1], xl, xBase, RcFmt.N(Y[i + 1] - Y[i], 2));
            if (Y.Count > 2) d.DimV(ymin, ymax, xl - step, xBase, RcFmt.N(ymax - ymin, 2));
        }
    }
}
