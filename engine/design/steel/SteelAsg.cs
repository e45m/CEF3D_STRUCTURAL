namespace CEF;

// Steel design assignment of one bar (designRec type "steel", Ref = bar ID). Stored in SI: lengths in m.
public sealed class SteelAsg
{
    public const string RecType = "steel";
    public double Ky = 1.0, Kz = 1.0;   // effective length factors, buckling about local y (strong) / local z (weak)
    public double Ly, Lz, Lb, Lt;       // m, unbraced lengths (0: bar length): buckling y, buckling z, lateral-torsional, torsional
    public double Cb;                   // 0: computed from the moment diagram
    public double U;                    // shear lag factor, 0: default of the settings
    public double NetRatio;             // An / Ag, 0: default of the settings
    public bool PDelta;                 // the analysis already includes second order effects (no B1 amplification)
    public int BasePlate = -1;          // columns on supports: -1 settings, 0 no, 1 yes

    public Kv ToKv()
    {
        var kv = new Kv();
        kv.Put("ky", Ky).Put("kz", Kz).Put("ly", Ly).Put("lz", Lz).Put("lb", Lb).Put("lt", Lt).Put("cb", Cb);
        kv.Put("u", U).Put("an", NetRatio).Put("pd", PDelta).Put("bp", BasePlate);
        return kv;
    }

    public static SteelAsg FromKv(Kv kv)
    {
        var a = new SteelAsg();
        a.Ky = kv.Num("ky", 1.0); a.Kz = kv.Num("kz", 1.0);
        a.Ly = kv.Num("ly"); a.Lz = kv.Num("lz"); a.Lb = kv.Num("lb"); a.Lt = kv.Num("lt"); a.Cb = kv.Num("cb");
        a.U = kv.Num("u"); a.NetRatio = kv.Num("an"); a.PDelta = kv.Bool("pd"); a.BasePlate = kv.Int("bp", -1);
        return a;
    }

    public static Dictionary<int, SteelAsg> LoadAll(ModelDB m)
    {
        var d = new Dictionary<int, SteelAsg>();
        if (m == null || m.designRecs == null) return d;
        foreach (var r in m.designRecs)
            if (r.Type == RecType) d[r.Ref] = FromKv(new Kv(r.Data));
        return d;
    }

    public static SteelAsg Get(ModelDB m, int barId)
    {
        var kv = DsgStore.Get(m, RecType, barId);
        return kv == null ? null : FromKv(kv);
    }
}
