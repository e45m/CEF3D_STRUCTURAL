using System.Globalization;
namespace CEF;

// One reinforcement bar of the catalog. Db [mm], Area [mm2]. The catalog position is the index stored in the design assignments.
public sealed class DsgBar
{
    public string Name = "";
    public double Db, Area;
    public double MassKgM { get { return Area * 7.85e-3; } }
}

// One configurable number of the design module. Desc is the English text (the key of I18n.T).
public sealed class DsgParam
{
    public string Group = "", Key = "", Unit = "", Desc = "";
    public double Def;
    public double ToSi = 1.0;   // value in the display unit x ToSi = value stored in the model (SI)
}

// Design configuration: reinforcement catalog and numeric parameters. Stored in the model file (designRec rows) and
// editable from Design > Design settings. Every engine reads its numbers here, so nothing is hard coded in the engines.
public static class DsgCfg
{
    static readonly List<DsgParam> defs = new List<DsgParam>();
    static readonly Dictionary<string, double> vals = new Dictionary<string, double>();
    static bool registered;

    public static List<DsgBar> Bars = DefaultBars();
    public static IReadOnlyList<DsgParam> Defs { get { EnsureRegistered(); return defs; } }

    public static List<DsgBar> DefaultBars()
    {
        string[] n = { "#3", "#4", "#5", "#6", "#7", "#8", "#9", "#10" };
        double[] d = { 9.5, 12.7, 15.9, 19.1, 22.2, 25.4, 28.7, 32.3 };
        double[] a = { 71, 129, 199, 284, 387, 510, 645, 819 };
        var l = new List<DsgBar>();
        for (int i = 0; i < n.Length; i++) l.Add(new DsgBar { Name = n[i], Db = d[i], Area = a[i] });
        return l;
    }

    // Registers a parameter (once). Called by the Register methods of each module.
    // def and the values returned by Get are in the display / engine unit (mm, MPa, ...); toSi converts them to the SI unit stored in the model.
    public static void Def(string group, string key, double def, string unit, string desc, double toSi = 1.0)
    {
        foreach (var p in defs) if (p.Key == key) return;
        defs.Add(new DsgParam { Group = group, Key = key, Def = def, Unit = unit, Desc = desc, ToSi = toSi });
    }

    static void EnsureRegistered()
    {
        if (registered) return;
        registered = true;
        RegisterCore();
        RcCfg.Register();
        SteelCfg.Register();
        AreaCfg.Register();
        DwgCfg.Register();
    }

    static void RegisterCore()
    {
        const string g = "Concrete";
        Def(g, "PhiFlex", 0.90, "", "Strength factor, flexure (tension controlled)");
        Def(g, "PhiShear", 0.75, "", "Strength factor, shear");
        Def(g, "PhiTied", 0.65, "", "Strength factor, compression (ties)");
        Def(g, "PhiSpiral", 0.75, "", "Strength factor, compression (spiral)");
        Def(g, "ColRhoMin", 0.01, "", "Column minimum ratio of reinforcement");
        Def(g, "CoverBeam", 0.040, "m", "Default clear cover, beams");
        Def(g, "CoverColumn", 0.040, "m", "Default clear cover, columns");
        Def(g, "CoverFooting", 0.075, "m", "Default clear cover, footings");
        Def(g, "CoverWall", 0.025, "m", "Default clear cover, walls");
        Def(g, "CoverSlab", 0.020, "m", "Default clear cover, slabs");
        Def(g, "FyDefault", 420, "MPa", "Default yield strength of the reinforcement", 1e3);
        Def(g, "FcDefault", 21, "MPa", "f'c used when the material has none", 1e3);
        Def(g, "StirrupIdxBeam", 0, "", "Default stirrup bar index, beams (0: first bar of the catalog)");
        Def(g, "StirrupIdxColumn", 0, "", "Default tie bar index, columns");
        Def(g, "DowelIdx", 2, "", "Footing dowel bar index when no column continues");
        Def(g, "SoilQa", 150, "kPa", "Default allowable bearing pressure");
        Def(g, "SoilFric", 0.4, "", "Default soil-concrete friction");
        Def(g, "ConcreteUnitWeight", 24, "kN/m3", "Concrete unit weight");
        const string l = "Splices";
        Def(l, "LapClass", 1, "", "Tension lap class (0: A, 1: B)");
        Def(l, "BarLength", 12000, "mm", "Commercial bar length", 1e-3);
        Def(l, "HookExt", 12, "db", "Standard hook extension");
        Def(l, "PsiT", 1.0, "", "Casting position factor");
        Def(l, "PsiE", 1.0, "", "Coating factor");
        Def(l, "Lambda", 1.0, "", "Lightweight concrete factor");
        Def(l, "NoLapZone", 2.0, "h", "Beam zone from the support face without laps (DES)");
    }

    // ------------------------------------------------------------------ values
    public static double Get(string key)
    {
        EnsureRegistered();
        double v;
        if (vals.TryGetValue(key, out v)) return v;
        foreach (var p in defs) if (p.Key == key) return p.Def;
        return 0.0;
    }
    public static int GetInt(string key) { return (int)Math.Round(Get(key)); }
    public static void Set(string key, double v) { vals[key] = v; }
    public static bool IsSet(string key) { return vals.ContainsKey(key); }

    public static void Reset()
    {
        vals.Clear();
        Bars = DefaultBars();
    }

    // ------------------------------------------------------------------ persistence (designRec rows of type "cfg"), SI units
    public const string RecType = "cfg";

    static double Factor(string key)
    {
        foreach (var p in defs) if (p.Key == key) return p.ToSi;
        return 1.0;
    }

    public static void Load(ModelDB m)
    {
        EnsureRegistered();
        Reset();
        if (m == null || m.designRecs == null) return;
        foreach (var r in m.designRecs)
        {
            if (r.Type != RecType) continue;
            var kv = new Kv(r.Data);
            if (r.Ref == 0)
            {
                foreach (var k in kv.Keys) vals[k] = kv.Num(k) / Factor(k);
            }
            else if (r.Ref == 1)
            {
                var names = kv.StrList("n"); var db = kv.NumList("d"); var ar = kv.NumList("a");
                var l = new List<DsgBar>();
                for (int i = 0; i < names.Count && i < db.Count && i < ar.Count; i++)
                    l.Add(new DsgBar { Name = names[i], Db = db[i] * 1e3, Area = ar[i] * 1e6 });   // m, m2 -> mm, mm2
                if (l.Count >= 2) Bars = l;
            }
        }
    }

    public static void Save(ModelDB m)
    {
        EnsureRegistered();
        if (m == null || m.designRecs == null) return;
        var kv = new Kv();
        foreach (var p in vals) kv.Put(p.Key, p.Value * Factor(p.Key));
        var b = new Kv();
        var n = new List<string>(); var d = new List<double>(); var a = new List<double>();
        foreach (var x in Bars) { n.Add(x.Name); d.Add(x.Db * 1e-3); a.Add(x.Area * 1e-6); }
        b.PutList("n", n); b.PutList("d", d); b.PutList("a", a);
        DsgStore.Set(m, RecType, 0, kv);
        DsgStore.Set(m, RecType, 1, b);
    }
}
