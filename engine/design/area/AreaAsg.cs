namespace CEF;

// Design assignment of one shell area (designRec type "area", Ref = area ID). Stored in SI: m, kPa.
public sealed class AreaAsg
{
    public const string RecType = "area";
    public int Kind;          // 0 automatic (by orientation), 1 wall, 2 slab
    public double Cover;      // m, 0 = default of the settings
    public double fy;         // kPa, 0 = default of the settings
    public double fc;         // kPa, 0 = f'c of the material
    public int Ductility;     // 0 DMI, 1 DMO, 2 DES
    public int BarIdx = -1;   // main bar (walls: vertical, slabs: first direction), catalog index, -1 automatic
    public int BarIdx2 = -1;  // secondary bar (walls: horizontal, slabs: second direction), -1 automatic
    public int Curtains;      // walls: 0 automatic, 1, 2
    public int Boundary;      // walls: 0 automatic, 1 always, 2 never
    public double Angle;      // slabs: direction of the design axis x [deg] from global X

    public Kv ToKv()
    {
        var kv = new Kv();
        kv.Put("kind", Kind).Put("cov", Cover).Put("fy", fy).Put("fc", fc).Put("duct", Ductility);
        kv.Put("b1", BarIdx).Put("b2", BarIdx2).Put("cur", Curtains).Put("be", Boundary).Put("ang", Angle);
        return kv;
    }

    public static AreaAsg FromKv(Kv kv)
    {
        var a = new AreaAsg();
        a.Kind = kv.Int("kind"); a.Cover = kv.Num("cov"); a.fy = kv.Num("fy"); a.fc = kv.Num("fc"); a.Ductility = kv.Int("duct");
        a.BarIdx = kv.Int("b1", -1); a.BarIdx2 = kv.Int("b2", -1); a.Curtains = kv.Int("cur"); a.Boundary = kv.Int("be"); a.Angle = kv.Num("ang");
        return a;
    }

    public static AreaAsg Get(ModelDB m, int areaId)
    {
        var kv = DsgStore.Get(m, RecType, areaId);
        return kv == null ? null : FromKv(kv);
    }

    // All the assignments by area ID
    public static Dictionary<int, AreaAsg> All(ModelDB m)
    {
        var d = new Dictionary<int, AreaAsg>();
        foreach (var r in DsgStore.Of(m, RecType)) d[r.Ref] = FromKv(new Kv(r.Data));
        return d;
    }

    public static void SetMany(ModelDB m, IEnumerable<int> areaIds, AreaAsg a)
    {
        var l = new List<KeyValuePair<int, Kv>>();
        foreach (int id in areaIds) l.Add(new KeyValuePair<int, Kv>(id, a.ToKv()));
        DsgStore.SetMany(m, RecType, l);
    }

    // Reinforcement yield strength [MPa] / clear cover [mm] with the defaults of the settings
    public double FyMPa { get { return fy > 0 ? fy / 1000.0 : DsgCfg.Get("FyDefault"); } }
    public double CoverMm(bool wall) { return (Cover > 0 ? Cover * 1000.0 : DsgCfg.Get(wall ? "CoverWall" : "CoverSlab") * 1000.0); }
}
