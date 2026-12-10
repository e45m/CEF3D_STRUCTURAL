using System.Globalization;
using System.Text;
namespace CEF;

// Access to the generic design records (designRecs table) and persistence of the design results.
// Everything stored here is SI.
public static class DsgStore
{
    public const string TypeRes = "res", TypeMeta = "resmeta";

    public static IEnumerable<designRec> Of(ModelDB m, string type)
    {
        foreach (var r in m.designRecs) if (r.Type == type) yield return r;
    }

    public static Kv Get(ModelDB m, string type, int refId)
    {
        foreach (var r in m.designRecs) if (r.Type == type && r.Ref == refId) return new Kv(r.Data);
        return null;
    }

    static int MaxId(ModelDB m)
    {
        int mx = 0;
        foreach (var r in m.designRecs) if (r.ID > mx) mx = r.ID;
        return mx;
    }

    // Inserts or replaces one record
    public static void Set(ModelDB m, string type, int refId, Kv kv)
    {
        foreach (var r in m.designRecs)
            if (r.Type == type && r.Ref == refId) { r.Data = kv.ToString(); return; }
        m.designRecs.Add(new designRec { ID = MaxId(m) + 1, Type = type, Ref = refId, Data = kv.ToString() });
    }

    // Inserts or replaces many records of one type in one pass (use it instead of Set inside loops)
    public static void SetMany(ModelDB m, string type, IEnumerable<KeyValuePair<int, Kv>> recs)
    {
        var map = new Dictionary<int, designRec>();
        foreach (var r in m.designRecs) if (r.Type == type) map[r.Ref] = r;
        int id = MaxId(m);
        foreach (var p in recs)
        {
            designRec r;
            if (map.TryGetValue(p.Key, out r)) r.Data = p.Value.ToString();
            else m.designRecs.Add(new designRec { ID = ++id, Type = type, Ref = p.Key, Data = p.Value.ToString() });
        }
    }

    // Removes the records of one type whose Ref is in refs (all of them when refs is null)
    public static int Remove(ModelDB m, string type, ICollection<int> refs)
    {
        var keep = new List<designRec>(); int removed = 0;
        foreach (var r in m.designRecs.Items)
        {
            if (r.Type == type && (refs == null || refs.Contains(r.Ref))) removed++;
            else keep.Add(r);
        }
        if (removed == 0) return 0;
        m.designRecs.Clear();
        foreach (var r in keep) m.designRecs.Add(r);
        return removed;
    }

    // ---------------------------------------------------------------- results
    public static void SaveResults(ModelDB m, List<RcElementResult> res, RcCode code, List<string> msgs)
    {
        Remove(m, TypeRes, null);
        Remove(m, TypeMeta, null);
        int id = MaxId(m);
        for (int i = 0; i < res.Count; i++)
            m.designRecs.Add(new designRec { ID = ++id, Type = TypeRes, Ref = i, Data = res[i].ToKv().ToString() });
        var meta = new Kv();
        meta.Put("code", code == null ? 0 : (int)code.Kind).Put("stamp", ModelStamp(m)).Put("n", res.Count);
        meta.Put("date", DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
        meta.PutList("msgs", msgs ?? new List<string>());
        m.designRecs.Add(new designRec { ID = ++id, Type = TypeMeta, Ref = 0, Data = meta.ToString() });
    }

    // Loads the persisted results (null when there are none). stale = the model inputs changed after the design was run.
    public static List<RcElementResult> LoadResults(ModelDB m, out RcCode code, out List<string> msgs, out bool stale, out string date)
    {
        code = null; msgs = new List<string>(); stale = false; date = "";
        if (m == null || m.designRecs == null) return null;
        var meta = Get(m, TypeMeta, 0);
        var list = new List<KeyValuePair<int, RcElementResult>>();
        foreach (var r in m.designRecs)
            if (r.Type == TypeRes) list.Add(new KeyValuePair<int, RcElementResult>(r.Ref, RcElementResult.FromKv(new Kv(r.Data))));
        if (list.Count == 0 && meta == null) return null;
        list.Sort((a, b) => a.Key.CompareTo(b.Key));
        var res = new List<RcElementResult>();
        foreach (var p in list) res.Add(p.Value);
        if (meta != null)
        {
            code = new RcCode(meta.Int("code") == 1 ? RcCodeKind.ACI318 : RcCodeKind.NSR10);
            msgs = meta.StrList("msgs");
            date = meta.Str("date");
            stale = meta.Str("stamp") != ModelStamp(m);
        }
        else code = RcCode.FromModel(m);
        return res;
    }

    // Hash of the model data that defines the structure and the design assignments (not of the results)
    static readonly HashSet<string> StampTables = new HashSet<string> {
        "materials", "sections", "nodes", "bars", "nodalRestraints", "nodalConstraints", "loadCases", "loadCombs",
        "nodalLoads", "barDistrLoads", "barPunctLoads", "barThermalLoads", "areaSections", "areas", "designBars", "designFootings" };

    public static string ModelStamp(ModelDB m)
    {
        ulong h = 1469598103934665603UL;
        try
        {
            string txt = m.SaveToStream();
            bool take = false;
            foreach (var line in txt.Split('\n'))
            {
                string ln = line.TrimEnd('\r');
                if (ln.Length > 0 && ln.IndexOf('=') < 0 && ln.IndexOf('\t') < 0) { take = StampTables.Contains(ln); continue; }
                if (!take) continue;
                for (int i = 0; i < ln.Length; i++) { h ^= ln[i]; h *= 1099511628211UL; }
                h ^= 10; h *= 1099511628211UL;
            }
        }
        catch { return ""; }
        return h.ToString("x", CultureInfo.InvariantCulture);
    }
}
