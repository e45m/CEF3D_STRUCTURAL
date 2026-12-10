namespace CEF;

// Design of the shell areas assigned in Design > Assign walls / slabs. Walls: WallDesigner (H06). Slabs: SlabDesigner (H07).
public static class AreaDesigner
{
    public static List<RcElementResult> RunAll(DsgContext ctx)
    {
        var res = new List<RcElementResult>();
        try { res.AddRange(WallDesigner.RunAll(ctx)); }
        catch (Exception ex) { if (ctx.Msgs != null) ctx.Msgs.Add(I18n.T("Wall design failed: ") + ex.Message); }
        try { res.AddRange(SlabDesigner.RunAll(ctx)); }
        catch (Exception ex) { if (ctx.Msgs != null) ctx.Msgs.Add(I18n.T("Slab design failed: ") + ex.Message); }
        return res;
    }
}
