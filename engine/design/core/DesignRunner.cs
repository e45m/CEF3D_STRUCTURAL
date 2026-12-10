namespace CEF;

// Runs every design engine with the current analysis results and returns all the results in one list.
// A failure of one stage never hides the others: it becomes a visible result row (Design error).
public static class DesignRunner
{
    static RcElementResult ErrorRow(int kind, string stage, Exception ex)
    {
        var r = new RcElementResult { KindCode = kind, Kind = DsgKind.Name(kind), Id = 0, Label = stage, Ok = false, Ratio = double.NaN };
        r.FailText = ex.Message; r.Summary = ex.Message;
        r.Report = stage + "\n" + I18n.T("Design error: ") + ex.Message + "\n";
        return r;
    }

    static List<RcElementResult> Stage(DsgContext ctx, int kind, string stage, Func<List<RcElementResult>> f)
    {
        try { return f() ?? new List<RcElementResult>(); }
        catch (Exception ex)
        {
            if (ctx.Msgs != null) ctx.Msgs.Add(stage + ": " + ex.Message);
            return new List<RcElementResult> { ErrorRow(kind, stage, ex) };
        }
    }

    public static List<RcElementResult> RunAll(ModelDB m, AppDB app, List<string> msgs)
    {
        var res = new List<RcElementResult>();
        if (m == null) return res;
        var ctx = DsgContext.Build(m, app, msgs);
        var rc = Stage(ctx, DsgKind.Beam, I18n.T("Reinforced concrete"), () => RcDesigner.RunAll(ctx));
        res.AddRange(rc);
        res.AddRange(Stage(ctx, DsgKind.Joint, I18n.T("Beam-column joints"), () => RcJoint.RunAll(ctx, rc)));
        var st = Stage(ctx, DsgKind.SteelMember, I18n.T("Steel members"), () => SteelDesigner.RunAll(ctx));
        res.AddRange(st);
        res.AddRange(Stage(ctx, DsgKind.BasePlate, I18n.T("Base plates"), () => BasePlateDesigner.RunAll(ctx, st)));
        var ar = Stage(ctx, DsgKind.Wall, I18n.T("Walls and slabs"), () => AreaDesigner.RunAll(ctx));
        res.AddRange(ar);
        // Areas assigned but nothing came out: say it as a row, so the summary is never silently empty.
        bool any = false;
        foreach (var r in ar) if (r.KindCode == DsgKind.Wall || r.KindCode == DsgKind.Slab) { any = true; break; }
        if (!any)
        {
            int n = AreaAsg.All(m).Count;
            if (n > 0)
            {
                var r = RcElementResult.Skip(DsgKind.Slab, 0, I18n.T("Areas"), Tx.F("{0} areas assigned, but no result was produced. Check the shell results and the assignment.", n));
                res.Add(r);
            }
        }
        return res;
    }
}
