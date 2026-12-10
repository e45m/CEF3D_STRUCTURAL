using System.Globalization;
using System.Text;
namespace CEF;

// Small key/value bag serialized in one line ("k=v;k=v"), used to persist design data without reflection.
// Values are escaped so that they never contain tab, new line, ';' or '='.
public sealed class Kv
{
    readonly Dictionary<string, string> d = new Dictionary<string, string>();
    readonly List<string> order = new List<string>();
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public Kv() { }
    public Kv(string s) { Parse(s); }

    public bool Has(string k) { return d.ContainsKey(k); }
    public IEnumerable<string> Keys { get { return order; } }

    public Kv Put(string k, string v)
    {
        if (!d.ContainsKey(k)) order.Add(k);
        d[k] = v ?? "";
        return this;
    }
    public Kv Put(string k, double v) { return Put(k, v.ToString("R", Inv)); }
    public Kv Put(string k, int v) { return Put(k, v.ToString(Inv)); }
    public Kv Put(string k, bool v) { return Put(k, v ? "1" : "0"); }
    public Kv PutList(string k, IEnumerable<double> v)
    {
        var l = new List<string>();
        foreach (var x in v) l.Add(x.ToString("R", Inv));
        return Put(k, string.Join(",", l));
    }
    public Kv PutList(string k, IEnumerable<string> v)
    {
        var l = new List<string>();
        foreach (var x in v) l.Add(Esc(x));
        return Put(k, string.Join(",", l));
    }

    public string Str(string k, string def = "") { string v; return d.TryGetValue(k, out v) ? v : def; }
    public double Num(string k, double def = 0.0)
    {
        string v; double r;
        if (d.TryGetValue(k, out v) && double.TryParse(v, NumberStyles.Float, Inv, out r)) return r;
        return def;
    }
    public int Int(string k, int def = 0)
    {
        string v; int r;
        if (d.TryGetValue(k, out v) && int.TryParse(v, NumberStyles.Integer, Inv, out r)) return r;
        return def;
    }
    public bool Bool(string k, bool def = false) { return Int(k, def ? 1 : 0) != 0; }
    public List<double> NumList(string k)
    {
        var l = new List<double>();
        string v;
        if (!d.TryGetValue(k, out v) || v.Length == 0) return l;
        foreach (var s in v.Split(','))
        {
            double r;
            if (double.TryParse(s, NumberStyles.Float, Inv, out r)) l.Add(r);
        }
        return l;
    }
    public List<string> StrList(string k)
    {
        var l = new List<string>();
        string v;
        if (!d.TryGetValue(k, out v) || v.Length == 0) return l;
        foreach (var s in v.Split(',')) l.Add(Unesc(s));
        return l;
    }

    public static string Esc(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new StringBuilder(s.Length + 8);
        foreach (char c in s)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': break;
                case '\t': sb.Append("\\t"); break;
                case ';': sb.Append("\\s"); break;
                case '=': sb.Append("\\e"); break;
                case ',': sb.Append("\\c"); break;
                default: sb.Append(c); break;
            }
        }
        return sb.ToString();
    }

    public static string Unesc(string s)
    {
        if (string.IsNullOrEmpty(s) || s.IndexOf('\\') < 0) return s ?? "";
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c != '\\' || i + 1 >= s.Length) { sb.Append(c); continue; }
            char n = s[++i];
            switch (n)
            {
                case 'n': sb.Append('\n'); break;
                case 't': sb.Append('\t'); break;
                case 's': sb.Append(';'); break;
                case 'e': sb.Append('='); break;
                case 'c': sb.Append(','); break;
                default: sb.Append(n); break;
            }
        }
        return sb.ToString();
    }

    public override string ToString()
    {
        var sb = new StringBuilder();
        foreach (var k in order)
        {
            if (sb.Length > 0) sb.Append(';');
            sb.Append(k).Append('=').Append(Esc(d[k]));
        }
        return sb.ToString();
    }

    public void Parse(string s)
    {
        d.Clear(); order.Clear();
        if (string.IsNullOrEmpty(s)) return;
        foreach (var part in s.Split(';'))
        {
            if (part.Length == 0) continue;
            int i = part.IndexOf('=');
            if (i <= 0) continue;
            string k = part.Substring(0, i);
            if (!d.ContainsKey(k)) order.Add(k);
            d[k] = Unesc(part.Substring(i + 1));
        }
    }
}
