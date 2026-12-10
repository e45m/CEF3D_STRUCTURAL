namespace CEF;

// Persistence of the despiece parameters (SI in the model file: m) and rebuild of the detail from a stored result.
public static partial class RcDetail
{
    const double MM = 1e-3;     // mm -> m

    static List<double> ScaleList(List<double> l, double f)
    {
        var o = new List<double>();
        foreach (var x in l) o.Add(x * f);
        return o;
    }

    // Parameters (mm) -> Kv (m)
    public static Kv ToKv(object p)
    {
        var kv = new Kv();
        var b = p as RcBeamDetailParams;
        if (b != null)
        {
            kv.Put("L", b.L * MM).Put("Ap", b.Ap * MM).Put("Bw", b.Bw * MM).Put("H", b.H * MM).Put("Rec", b.Rec * MM);
            kv.Put("N1", b.N1).Put("I1", b.I1).Put("N2", b.N2).Put("I2", b.I2).Put("N3", b.N3).Put("I3", b.I3);
            kv.Put("Lb", b.Lb * MM).Put("Is", b.Is).Put("S1", b.S1 * MM).Put("S2", b.S2 * MM).Put("Zs", b.Zs * MM).Put("ApR", b.ApR * MM);
            kv.Put("NodeL", b.NodeL).Put("NodeR", b.NodeR);
            kv.PutList("MidX", ScaleList(b.MidX, MM)).PutList("MidLabels", b.MidLabels);
            return kv;
        }
        var c = p as RcColumnDetailParams;
        if (c != null)
        {
            kv.Put("H", c.H * MM).Put("B", c.B * MM).Put("Hh", c.Hh * MM).Put("Rec", c.Rec * MM);
            kv.Put("Nb", c.Nb).Put("Nh", c.Nh).Put("Ib", c.Ib).Put("Lap", c.Lap * MM).Put("Emb", c.Emb * MM);
            kv.Put("Is", c.Is).Put("S1", c.S1 * MM).Put("S2", c.S2 * MM).Put("Lo", c.Lo * MM);
            kv.Put("HBase", c.HBase * MM).Put("HHead", c.HHead * MM).Put("NodeBase", c.NodeBase).Put("NodeHead", c.NodeHead);
            return kv;
        }
        var f = p as RcFootingDetailParams;
        if (f != null)
        {
            kv.Put("B", f.B * MM).Put("L", f.L * MM).Put("H", f.H * MM).Put("Rec", f.Rec * MM).Put("Cx", f.Cx * MM).Put("Cy", f.Cy * MM);
            kv.Put("Dbx", f.Dbx * MM).Put("Sbx", f.Sbx * MM).Put("Dby", f.Dby * MM).Put("Sby", f.Sby * MM);
            kv.Put("Nd", f.Nd).Put("Dbd", f.Dbd * MM).Put("Lap", f.Lap * MM).Put("DX", f.DX * MM).Put("DY", f.DY * MM);
        }
        return kv;
    }

    // Kv (m) -> parameters (mm). tag: "beam", "column" or "footing". Returns null for other tags.
    public static object FromKv(string tag, Kv kv)
    {
        double k = 1.0 / MM;
        if (tag == "beam")
        {
            var b = new RcBeamDetailParams();
            b.L = kv.Num("L") * k; b.Ap = kv.Num("Ap") * k; b.Bw = kv.Num("Bw") * k; b.H = kv.Num("H") * k; b.Rec = kv.Num("Rec") * k;
            b.N1 = kv.Int("N1"); b.I1 = kv.Int("I1"); b.N2 = kv.Int("N2"); b.I2 = kv.Int("I2"); b.N3 = kv.Int("N3"); b.I3 = kv.Int("I3");
            b.Lb = kv.Num("Lb") * k; b.Is = kv.Int("Is"); b.S1 = kv.Num("S1") * k; b.S2 = kv.Num("S2") * k; b.Zs = kv.Num("Zs") * k; b.ApR = kv.Num("ApR") * k;
            b.NodeL = kv.Str("NodeL"); b.NodeR = kv.Str("NodeR");
            b.Fc = kv.Num("fc", 25000) / 1000.0; b.Fy = kv.Num("fy", 420000) / 1000.0; b.Duct = kv.Int("duct");
            b.MidX = ScaleList(kv.NumList("MidX"), k); b.MidLabels = kv.StrList("MidLabels");
            return b;
        }
        if (tag == "column")
        {
            var c = new RcColumnDetailParams();
            c.H = kv.Num("H") * k; c.B = kv.Num("B") * k; c.Hh = kv.Num("Hh") * k; c.Rec = kv.Num("Rec") * k;
            c.Nb = kv.Int("Nb"); c.Nh = kv.Int("Nh"); c.Ib = kv.Int("Ib"); c.Lap = kv.Num("Lap") * k; c.Emb = kv.Num("Emb") * k;
            c.Is = kv.Int("Is"); c.S1 = kv.Num("S1") * k; c.S2 = kv.Num("S2") * k; c.Lo = kv.Num("Lo") * k;
            c.HBase = kv.Num("HBase") * k; c.HHead = kv.Num("HHead") * k; c.NodeBase = kv.Str("NodeBase"); c.NodeHead = kv.Str("NodeHead");
            c.Fc = kv.Num("fc", 25000) / 1000.0; c.Fy = kv.Num("fy", 420000) / 1000.0; c.Duct = kv.Int("duct");
            return c;
        }
        if (tag == "footing")
        {
            var f = new RcFootingDetailParams();
            f.B = kv.Num("B") * k; f.L = kv.Num("L") * k; f.H = kv.Num("H") * k; f.Rec = kv.Num("Rec") * k; f.Cx = kv.Num("Cx") * k; f.Cy = kv.Num("Cy") * k;
            f.Dbx = kv.Num("Dbx") * k; f.Sbx = kv.Num("Sbx") * k; f.Dby = kv.Num("Dby") * k; f.Sby = kv.Num("Sby") * k;
            f.Nd = kv.Int("Nd"); f.Dbd = kv.Num("Dbd") * k; f.Lap = kv.Num("Lap") * k; f.DX = kv.Num("DX") * k; f.DY = kv.Num("DY") * k;
            f.Fc = kv.Num("fc", 25000) / 1000.0; f.Fy = kv.Num("fy", 420000) / 1000.0;
            return f;
        }
        return null;
    }

    // True when the result has stored detail data that Build can draw
    public static bool CanBuild(RcElementResult r)
    {
        return r != null && !r.Skipped && r.Dkv != null && (r.DetailTag == "beam" || r.DetailTag == "column" || r.DetailTag == "footing" || r.DetailTag == "wall" || r.DetailTag == "slab");
    }

    // Detail (marks, drawing, schedule) of a result, from DetailTag and Dkv only (works after reloading the file)
    public static RcDetailResult Build(RcElementResult r)
    {
        if (r == null) return null;
        RcDetailResult d = null;
        if (r.DetailTag == "wall") d = Wall(r.Dkv);
        else if (r.DetailTag == "slab") d = Slab(r.Dkv);
        object p = d == null ? FromKv(r.DetailTag, r.Dkv) : null;
        var bp = p as RcBeamDetailParams; if (bp != null) d = Beam(bp);
        var cp = p as RcColumnDetailParams; if (cp != null) d = Column(cp);
        var fp = p as RcFootingDetailParams; if (fp != null) d = Footing(fp);
        if (d != null) d.Title = r.Label + " " + r.Section;
        return d;
    }
}
