using System.Text;
namespace CEF;

// Element kinds of the design module
public static class DsgKind
{
    public const int Beam = 0, Column = 1, Footing = 2, SteelMember = 3, Wall = 4, Slab = 5, Joint = 6, BasePlate = 7;
    public static string Name(int k)
    {
        switch (k)
        {
            case Beam: return I18n.T("Beam");
            case Column: return I18n.T("Column");
            case Footing: return I18n.T("Footing");
            case SteelMember: return I18n.T("Steel member");
            case Wall: return I18n.T("Wall");
            case Slab: return I18n.T("Slab");
            case Joint: return I18n.T("Joint");
            case BasePlate: return I18n.T("Base plate");
            default: return I18n.T("Element");
        }
    }
}

// Result of the design of one element (a complete beam, column, footing, steel member, wall, slab...), ready for the UI.
// Everything needed to show it again (report, checks, detail data) is persisted in the model file by DsgStore (SI units).
public sealed class RcElementResult
{
    public string Kind = "";        // localized kind name (set from KindCode)
    public int KindCode;            // see DsgKind
    public int Id;                  // first bar ID / node ID / area ID
    public string Label = "";
    public string Section = "";
    public string Summary = "";     // reinforcement / profile in one line
    public double Ratio;            // governing demand / capacity (NaN when skipped or failed to run)
    public bool Ok;
    public string Report = "";
    public string FailText = "";    // short description of what fails (empty when it passes)
    public bool Skipped;            // the element was omitted (wrong assignment, unsupported section or material)
    public string SkipReason = "";
    public double Z;                // m, elevation of the element (reference point), used to sort by level and to draw plans
    public List<string> Warnings = new List<string>();
    public List<RcCheck> Checks = new List<RcCheck>();

    // Detail data persisted with the result (SI). DetailTag: "beam", "column", "footing", "steel", "wall", "slab", "joint", "baseplate".
    public string DetailTag = "";
    public Kv Dkv = new Kv();

    // Live objects (only while the design was just run; null after the file is reloaded)
    public RcMember Member;         // beams and columns: bars that form the element
    public double[] Frame;          // first bar local frame (ex, ey, ez), for the framing relations
    public RcBeamResult Beam;
    public RcColumnResult Col;
    public RcFootingResult Foot;
    public int DowelN = 4;          // column bars that end in the footing (for the footing detail)
    public double DowelDb = 15.9;   // mm
    public double DowelLap = 600;   // mm

    public static RcElementResult Skip(int kindCode, int id, string label, string reason)
    {
        var r = new RcElementResult { KindCode = kindCode, Kind = DsgKind.Name(kindCode), Id = id, Label = label, Skipped = true, SkipReason = reason, Ok = true, Ratio = double.NaN };
        r.Summary = I18n.T("Omitted") + ": " + reason;
        r.Report = label + "\n" + I18n.T("Omitted") + ": " + reason + "\n";
        return r;
    }

    // ---------------------------------------------------------------- persistence
    static string Chk(RcCheck c)
    {
        string si; double f;
        DsgUnits.ToSi(c.Unit, out si, out f);
        string[] p = { c.Name.Replace('|', '/'), c.Combo.Replace('|', '/'), c.Where.Replace('|', '/'),
            (c.Demand * f).ToString("R", System.Globalization.CultureInfo.InvariantCulture),
            (c.Capacity * f).ToString("R", System.Globalization.CultureInfo.InvariantCulture), c.Unit };
        return string.Join("|", p);
    }

    static RcCheck UnChk(string s)
    {
        var p = s.Split('|');
        if (p.Length < 6) return null;
        double d, c;
        double.TryParse(p[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d);
        double.TryParse(p[4], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out c);
        return RcCheck.Make(p[0], p[1], p[2], DsgUnits.FromSi(p[5], d), DsgUnits.FromSi(p[5], c), p[5]);
    }

    public Kv ToKv()
    {
        var kv = new Kv();
        kv.Put("k", KindCode).Put("id", Id).Put("lb", Label).Put("sc", Section).Put("sm", Summary);
        kv.Put("ra", double.IsNaN(Ratio) ? -1.0 : Ratio).Put("ok", Ok).Put("rp", Report).Put("ft", FailText);
        kv.Put("sk", Skipped).Put("sr", SkipReason).Put("z", Z).Put("dt", DetailTag).Put("dk", Dkv == null ? "" : Dkv.ToString());
        kv.PutList("wn", Warnings);
        var cl = new List<string>();
        foreach (var c in Checks) cl.Add(Chk(c));
        kv.PutList("ck", cl);
        return kv;
    }

    public static RcElementResult FromKv(Kv kv)
    {
        var r = new RcElementResult();
        r.KindCode = kv.Int("k"); r.Kind = DsgKind.Name(r.KindCode); r.Id = kv.Int("id");
        r.Label = kv.Str("lb"); r.Section = kv.Str("sc"); r.Summary = kv.Str("sm");
        double ra = kv.Num("ra", -1.0); r.Ratio = ra < 0 ? double.NaN : ra;
        r.Ok = kv.Bool("ok"); r.Report = kv.Str("rp"); r.FailText = kv.Str("ft");
        r.Skipped = kv.Bool("sk"); r.SkipReason = kv.Str("sr"); r.Z = kv.Num("z");
        r.DetailTag = kv.Str("dt"); r.Dkv = new Kv(kv.Str("dk"));
        r.Warnings = kv.StrList("wn");
        foreach (var s in kv.StrList("ck")) { var c = UnChk(s); if (c != null) r.Checks.Add(c); }
        return r;
    }
}
