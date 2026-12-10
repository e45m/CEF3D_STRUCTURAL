using System.Globalization;
using System.Text;
namespace CEF;

public enum FheMethod { Nsr10 = 0, Asce7 = 1 }

/// <summary>Torsion accidental: ninguna, un caso (+e) o dos casos (+e y -e).</summary>
public enum FheTorsion { None = 0, Plus = 1, Both = 2 }

/// <summary>Parametros de una direccion (X o Y).</summary>
public class FheDirection
{
    public bool Enabled = true;
    public double R = 1.0;           // NSR-10: R = R0*phia*phip*phir ; ASCE 7: R
    public bool UseManualT = false;
    public double ManualT = 0.0;     // s (se limita con Cu*Ta)
    public double Ct = 0.047;        // Ta = Ct * hn^Alpha  (hn en m)
    public double Alpha = 0.90;
    public double Ecc = 0.05;        // excentricidad accidental, fraccion de la dimension perpendicular
}

/// <summary>Datos de entrada del calculo de FHE.</summary>
public class FheSeismic
{
    public FheMethod Method = FheMethod.Nsr10;
    // NSR-10
    public double Aa = 0.25, Av = 0.25, Fa = 1.0, Fv = 1.0, I = 1.0;
    // ASCE 7
    public double SDS = 1.0, SD1 = 0.6, TL = 6.0, S1 = 0.0, Ie = 1.0;
    public double BaseZ = double.NaN;     // NaN: cota minima de los nodos con apoyo
    public double LevelTol = 1e-3;        // m
    public FheDirection X = new FheDirection();
    public FheDirection Y = new FheDirection();
    public FheTorsion Torsion = FheTorsion.Both;

    public const string ParamName = "FHE Params";

    static string F(double v) => v.ToString("R", CultureInfo.InvariantCulture);
    static double P(string s, double d) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : d;

    static void DirTo(StringBuilder sb, string k, FheDirection d)
    {
        sb.Append($"{k}.on={(d.Enabled ? 1 : 0)};{k}.R={F(d.R)};{k}.man={(d.UseManualT ? 1 : 0)};{k}.T={F(d.ManualT)};");
        sb.Append($"{k}.Ct={F(d.Ct)};{k}.al={F(d.Alpha)};{k}.e={F(d.Ecc)};");
    }

    static void DirFrom(Dictionary<string, string> kv, string k, FheDirection d)
    {
        if (kv.TryGetValue(k + ".on", out var s)) d.Enabled = s == "1";
        if (kv.TryGetValue(k + ".R", out s)) d.R = P(s, d.R);
        if (kv.TryGetValue(k + ".man", out s)) d.UseManualT = s == "1";
        if (kv.TryGetValue(k + ".T", out s)) d.ManualT = P(s, d.ManualT);
        if (kv.TryGetValue(k + ".Ct", out s)) d.Ct = P(s, d.Ct);
        if (kv.TryGetValue(k + ".al", out s)) d.Alpha = P(s, d.Alpha);
        if (kv.TryGetValue(k + ".e", out s)) d.Ecc = P(s, d.Ecc);
    }

    public string ToText()
    {
        var sb = new StringBuilder();
        sb.Append($"method={(int)Method};Aa={F(Aa)};Av={F(Av)};Fa={F(Fa)};Fv={F(Fv)};I={F(I)};");
        sb.Append($"SDS={F(SDS)};SD1={F(SD1)};TL={F(TL)};S1={F(S1)};Ie={F(Ie)};");
        sb.Append($"baseZ={(double.IsNaN(BaseZ) ? "auto" : F(BaseZ))};tol={F(LevelTol)};tors={(int)Torsion};");
        DirTo(sb, "X", X);
        DirTo(sb, "Y", Y);
        return sb.ToString();
    }

    public static FheSeismic FromText(string text)
    {
        var p = new FheSeismic();
        if (string.IsNullOrWhiteSpace(text)) return p;
        var kv = new Dictionary<string, string>();
        foreach (var tok in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int i = tok.IndexOf('=');
            if (i > 0) kv[tok.Substring(0, i).Trim()] = tok.Substring(i + 1).Trim();
        }
        if (kv.TryGetValue("method", out var s)) p.Method = (FheMethod)(int)P(s, 0);
        if (kv.TryGetValue("Aa", out s)) p.Aa = P(s, p.Aa);
        if (kv.TryGetValue("Av", out s)) p.Av = P(s, p.Av);
        if (kv.TryGetValue("Fa", out s)) p.Fa = P(s, p.Fa);
        if (kv.TryGetValue("Fv", out s)) p.Fv = P(s, p.Fv);
        if (kv.TryGetValue("I", out s)) p.I = P(s, p.I);
        if (kv.TryGetValue("SDS", out s)) p.SDS = P(s, p.SDS);
        if (kv.TryGetValue("SD1", out s)) p.SD1 = P(s, p.SD1);
        if (kv.TryGetValue("TL", out s)) p.TL = P(s, p.TL);
        if (kv.TryGetValue("S1", out s)) p.S1 = P(s, p.S1);
        if (kv.TryGetValue("Ie", out s)) p.Ie = P(s, p.Ie);
        if (kv.TryGetValue("baseZ", out s)) p.BaseZ = s == "auto" ? double.NaN : P(s, double.NaN);
        if (kv.TryGetValue("tol", out s)) p.LevelTol = P(s, p.LevelTol);
        if (kv.TryGetValue("tors", out s)) p.Torsion = (FheTorsion)(int)P(s, 2);
        DirFrom(kv, "X", p.X);
        DirFrom(kv, "Y", p.Y);
        return p;
    }

    public static FheSeismic Load(ModelDB m) => FromText(m.getParamText(ParamName));
    public void Save(ModelDB m) => m.setParamText(ParamName, ToText(), true);
}

/// <summary>Conjunto de nodos de un nivel que forman un diafragma.</summary>
public class FheBlock
{
    public List<int> NodeIDs = new List<int>();
    public double Mass;                 // kN.s2/m
    public double Xcm, Ycm;
    public bool NeedsMfc;               // false: bloque de un solo nodo o diafragma ya definido por el usuario
    public int MasterNodeID = -1;       // ya existente (diafragma del usuario o nodo unico); -1: se crea
}

public class FheLevel
{
    public int Number;                  // 1 = primer nivel sobre la base
    public double Z, H;                 // cota y altura sobre la base (m)
    public double Mass, Weight;         // kN.s2/m ; kN
    public double Xcm, Ycm;
    public double Xmin, Xmax, Ymin, Ymax;
    public List<FheBlock> Blocks = new List<FheBlock>();
    public double Bx => Xmax - Xmin;
    public double By => Ymax - Ymin;
}

/// <summary>Resultado de una direccion.</summary>
public class FheDirResult
{
    public bool Enabled;
    public double Hn, Ta, Cu, Tmax, T, K;
    public double Spectral;             // NSR-10: Sa (g) ; ASCE 7: Cs
    public double Vunreduced;           // NSR-10: Vs (sin dividir por R). ASCE 7: V
    public double Vbase;                // cortante basal usado para las cargas (kN)
    public double R;
    public double[] F = Array.Empty<double>();         // fuerza por nivel
    public double[] Shear = Array.Empty<double>();     // cortante de piso
    public double[] Overturn = Array.Empty<double>();  // momento de volcamiento por nivel
}

public class FheResult
{
    public FheMethod Method;
    public double TotalMass, TotalWeight, Hn;
    public FheDirResult X = new FheDirResult(), Y = new FheDirResult();
    public List<string> Warnings = new List<string>();

    public string ToCsv(List<FheLevel> levels)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("Level;Z(m);H(m);Mass(kN.s2/m);Weight(kN);Xcm;Ycm;Fx(kN);Vx(kN);Mx(kN.m);Fy(kN);Vy(kN);My(kN.m)");
        for (int i = 0; i < levels.Count; i++)
        {
            var L = levels[i];
            string fx = X.Enabled ? X.F[i].ToString("F3", inv) : "";
            string vx = X.Enabled ? X.Shear[i].ToString("F3", inv) : "";
            string mx = X.Enabled ? X.Overturn[i].ToString("F3", inv) : "";
            string fy = Y.Enabled ? Y.F[i].ToString("F3", inv) : "";
            string vy = Y.Enabled ? Y.Shear[i].ToString("F3", inv) : "";
            string my = Y.Enabled ? Y.Overturn[i].ToString("F3", inv) : "";
            sb.AppendLine(string.Join(";", L.Number, L.Z.ToString("F3", inv), L.H.ToString("F3", inv),
                L.Mass.ToString("F4", inv), L.Weight.ToString("F2", inv), L.Xcm.ToString("F3", inv), L.Ycm.ToString("F3", inv),
                fx, vx, mx, fy, vy, my));
        }
        return sb.ToString();
    }
}

public static class FheEngine
{
    public const string PrefixMaster = "FHE_M";
    public const string PrefixDiaphragm = "FHE_D";
    public const string PrefixCase = "FHE_";

    // ---------------------------------------------------------------- niveles

    sealed class Dsu
    {
        readonly Dictionary<int, int> parent = new Dictionary<int, int>();
        public void Add(int a) { if (!parent.ContainsKey(a)) parent[a] = a; }
        public int Find(int a)
        {
            while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; }
            return a;
        }
        public void Union(int a, int b)
        {
            Add(a); Add(b);
            int ra = Find(a), rb = Find(b);
            if (ra != rb) parent[ra] = rb;
        }
    }

    static bool IsGeneratedNode(Node n) => n.label != null && n.label.StartsWith(PrefixMaster, StringComparison.Ordinal);
    static bool IsGeneratedMfc(nodalConstraint c) => c.label != null && c.label.StartsWith(PrefixDiaphragm, StringComparison.Ordinal);

    static double ResolveBaseZ(ModelDB m, FheSeismic p)
    {
        if (!double.IsNaN(p.BaseZ)) return p.BaseZ;
        double zmin = double.MaxValue;
        foreach (var r in m.nodalRestraints)
        {
            if (r.ux + r.uy + r.uz + r.rx + r.ry + r.rz == 0) continue;
            var n = m.nodes.FindByID(r.ID);
            if (n != null && n.Z < zmin) zmin = n.Z;
        }
        if (zmin == double.MaxValue)
            foreach (var n in m.nodes)
                if (!IsGeneratedNode(n) && n.Z < zmin) zmin = n.Z;
        return zmin == double.MaxValue ? 0.0 : zmin;
    }

    /// <summary>
    /// Detecta niveles (cotas con elementos horizontales), masas, centros de masa y bloques de diafragma.
    /// No modifica el modelo. Ignora los nodos y restricciones generados antes por esta herramienta.
    /// </summary>
    public static List<FheLevel> DetectLevels(ModelDB m, FheSeismic p, List<string> warnings)
    {
        double tol = Math.Max(p.LevelTol, 1e-9);
        double baseZ = ResolveBaseZ(m, p);
        var nodes = m.nodes.Where(n => !IsGeneratedNode(n)).ToList();
        var byId = new Dictionary<int, Node>();
        foreach (var n in nodes) byId[n.ID] = n;

        // nodos que no pueden ser esclavos de un diafragma (restringidos en UX, UY o RZ)
        var fixedXY = new HashSet<int>();
        foreach (var r in m.nodalRestraints)
            if (r.ux != 0 || r.uy != 0 || r.rz != 0) fixedXY.Add(r.ID);

        // elementos horizontales
        var horizBars = new List<(int a, int b)>();
        foreach (var bar in m.bars)
        {
            if (!byId.TryGetValue(bar.startNode, out var a) || !byId.TryGetValue(bar.endNode, out var b)) continue;
            double dx = b.X - a.X, dy = b.Y - a.Y;
            if (Math.Abs(b.Z - a.Z) <= tol && (dx * dx + dy * dy) > tol * tol) horizBars.Add((a.ID, b.ID));
        }
        var horizAreas = new List<int[]>();
        foreach (var ar in m.areas)
        {
            SelfWeight.AreaOf(m, ar, out var ids);
            if (ids.Length < 3 || ids.Any(i => !byId.ContainsKey(i))) continue;
            double z0 = byId[ids[0]].Z;
            if (ids.All(i => Math.Abs(byId[i].Z - z0) <= tol)) horizAreas.Add(ids);
        }

        // cotas de nivel
        var zc = new List<double>();
        foreach (var (a, b) in horizBars) { zc.Add(byId[a].Z); }
        foreach (var ids in horizAreas) zc.Add(byId[ids[0]].Z);
        zc = zc.Where(z => z > baseZ + tol).OrderBy(z => z).ToList();
        var zLevels = new List<double>();
        foreach (var z in zc)
            if (zLevels.Count == 0 || z - zLevels[zLevels.Count - 1] > tol) zLevels.Add(z);
        if (zLevels.Count == 0)
        {
            warnings?.Add("No horizontal members above the base were found.");
            return new List<FheLevel>();
        }

        var levels = new List<FheLevel>();
        for (int i = 0; i < zLevels.Count; i++)
            levels.Add(new FheLevel { Number = i + 1, Z = zLevels[i], H = zLevels[i] - baseZ });

        int LevelOfZ(double z)
        {
            for (int i = 0; i < levels.Count; i++)
                if (levels[i].Z >= z - tol) return i;
            return levels.Count - 1;
        }
        bool AtLevel(Node n, FheLevel L) => Math.Abs(n.Z - L.Z) <= tol;

        // diafragmas definidos por el usuario
        var userMfc = new List<nodalConstraint>();
        foreach (var c in m.nodalConstraints)
            if (c.Type == (int)MFCType.diaphragm && !IsGeneratedMfc(c)) userMfc.Add(c);

        // bloques por nivel
        var levelCand = new List<List<(int id, double x, double y)>>();
        foreach (var L in levels)
        {
            var usedByUser = new HashSet<int>();
            foreach (var c in userMfc)
            {
                var ids = c.nodesIDList.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => int.TryParse(s, out int v) ? v : -1).Where(v => byId.ContainsKey(v)).ToList();
                if (!byId.ContainsKey(c.masterNodeID)) continue;
                if (!AtLevel(byId[c.masterNodeID], L)) continue;
                var blk = new FheBlock { NeedsMfc = false, MasterNodeID = c.masterNodeID };
                blk.NodeIDs.Add(c.masterNodeID);
                foreach (int id in ids) if (id != c.masterNodeID && AtLevel(byId[id], L)) blk.NodeIDs.Add(id);
                foreach (int id in blk.NodeIDs) usedByUser.Add(id);
                L.Blocks.Add(blk);
                warnings?.Add($"Level {L.Number}: an existing user diaphragm (master node {c.masterNodeID}) is used.");
            }

            var free = nodes.Where(n => AtLevel(n, L) && !fixedXY.Contains(n.ID) && !usedByUser.Contains(n.ID)).Select(n => n.ID).ToList();
            var dsu = new Dsu();
            foreach (int id in free) dsu.Add(id);
            var freeSet = new HashSet<int>(free);
            foreach (var (a, b) in horizBars)
                if (freeSet.Contains(a) && freeSet.Contains(b)) dsu.Union(a, b);
            foreach (var ids in horizAreas)
            {
                if (!AtLevel(byId[ids[0]], L)) continue;
                for (int k = 1; k < ids.Length; k++)
                    if (freeSet.Contains(ids[0]) && freeSet.Contains(ids[k])) dsu.Union(ids[0], ids[k]);
            }
            var groups = new Dictionary<int, List<int>>();
            foreach (int id in free)
            {
                int r = dsu.Find(id);
                if (!groups.TryGetValue(r, out var g)) groups[r] = g = new List<int>();
                g.Add(id);
            }
            foreach (var g in groups.Values.OrderByDescending(g => g.Count))
            {
                var blk = new FheBlock { NeedsMfc = g.Count >= 2 };
                blk.NodeIDs.AddRange(g);
                if (g.Count == 1) blk.MasterNodeID = g[0];
                L.Blocks.Add(blk);
            }

            var cand = new List<(int, double, double)>();
            foreach (var b in L.Blocks) foreach (int id in b.NodeIDs) cand.Add((id, byId[id].X, byId[id].Y));
            levelCand.Add(cand);
        }

        // masas nodales -> bloques
        var nodeMass = new Dictionary<int, double>();
        foreach (var kv in MassTable.NodalMasses(m))
        {
            if (!byId.TryGetValue(kv.Key, out var n)) continue;
            if (n.Z <= baseZ + tol) continue;
            int li = LevelOfZ(n.Z);
            var L = levels[li];
            int target = -1;
            if (AtLevel(n, L) && levelCand[li].Any(c => c.id == n.ID)) target = n.ID;
            else
            {
                double best = double.MaxValue;
                foreach (var c in levelCand[li])
                {
                    double d = (c.x - n.X) * (c.x - n.X) + (c.y - n.Y) * (c.y - n.Y);
                    if (d < best) { best = d; target = c.id; }
                }
            }
            if (target < 0) { warnings?.Add($"Mass at node {n.ID} could not be assigned to a level."); continue; }
            nodeMass.TryGetValue(target, out double cur);
            nodeMass[target] = cur + kv.Value;
        }

        foreach (var L in levels)
        {
            foreach (var b in L.Blocks)
            {
                double mx = 0, my = 0, mm = 0, gx = 0, gy = 0;
                foreach (int id in b.NodeIDs)
                {
                    var n = byId[id];
                    nodeMass.TryGetValue(id, out double mi);
                    mm += mi; mx += mi * n.X; my += mi * n.Y; gx += n.X; gy += n.Y;
                }
                b.Mass = mm;
                b.Xcm = mm > 0 ? mx / mm : gx / b.NodeIDs.Count;
                b.Ycm = mm > 0 ? my / mm : gy / b.NodeIDs.Count;
            }
            L.Mass = L.Blocks.Sum(b => b.Mass);
            L.Weight = L.Mass * SelfWeight.G;
            if (L.Mass > 0)
            {
                L.Xcm = L.Blocks.Sum(b => b.Mass * b.Xcm) / L.Mass;
                L.Ycm = L.Blocks.Sum(b => b.Mass * b.Ycm) / L.Mass;
            }
            var allIds = L.Blocks.SelectMany(b => b.NodeIDs).ToList();
            if (allIds.Count > 0)
            {
                L.Xmin = allIds.Min(i => byId[i].X); L.Xmax = allIds.Max(i => byId[i].X);
                L.Ymin = allIds.Min(i => byId[i].Y); L.Ymax = allIds.Max(i => byId[i].Y);
            }
        }
        var res = levels.Where(L => L.Mass > 0.0).ToList();
        for (int i = 0; i < res.Count; i++) res[i].Number = i + 1;
        if (res.Count < levels.Count) warnings?.Add("Levels without mass were discarded.");
        return res;
    }

    // ---------------------------------------------------------------- calculo

    /// <summary>Calcula periodo, cortante basal y fuerzas por nivel. No modifica el modelo.</summary>
    public static FheResult Compute(FheSeismic p, List<FheLevel> levels)
    {
        var res = new FheResult { Method = p.Method };
        if (levels.Count == 0) { res.Warnings.Add("No levels."); return res; }
        res.TotalMass = levels.Sum(l => l.Mass);
        res.TotalWeight = res.TotalMass * SelfWeight.G;
        res.Hn = levels.Max(l => l.H);
        res.X = ComputeDir(p, p.X, levels, res);
        res.Y = ComputeDir(p, p.Y, levels, res);
        return res;
    }

    static FheDirResult ComputeDir(FheSeismic p, FheDirection d, List<FheLevel> levels, FheResult res)
    {
        var r = new FheDirResult { Enabled = d.Enabled };
        if (!d.Enabled) return r;
        if (d.R <= 0.0) { res.Warnings.Add("R must be positive."); r.Enabled = false; return r; }
        r.R = d.R;
        r.Hn = res.Hn;
        r.Ta = d.Ct * Math.Pow(r.Hn, d.Alpha);
        r.Cu = p.Method == FheMethod.Nsr10 ? FheNsr10.Cu(p) : FheAsce7.Cu(p.SD1);
        r.Tmax = r.Cu * r.Ta;
        r.T = d.UseManualT && d.ManualT > 0.0 ? Math.Min(d.ManualT, r.Tmax) : r.Ta;
        if (d.UseManualT && d.ManualT > r.Tmax) res.Warnings.Add("Manual period limited to Cu*Ta.");
        double W = res.TotalWeight;
        if (p.Method == FheMethod.Nsr10)
        {
            if (p.Aa <= 0.0 || p.Fa <= 0.0) { res.Warnings.Add("Aa and Fa must be positive."); r.Enabled = false; return r; }
            r.Spectral = FheNsr10.Sa(r.T, p);
            r.Vunreduced = r.Spectral * W;
            r.Vbase = r.Vunreduced / d.R;
            r.K = FheNsr10.K(r.T);
        }
        else
        {
            r.Spectral = FheAsce7.Cs(r.T, p, d.R);
            r.Vunreduced = r.Spectral * W;
            r.Vbase = r.Vunreduced;
            r.K = FheAsce7.K(r.T);
        }
        int n = levels.Count;
        var w = new double[n];
        double sum = 0;
        for (int i = 0; i < n; i++) { w[i] = levels[i].Mass * Math.Pow(levels[i].H, r.K); sum += w[i]; }
        r.F = new double[n]; r.Shear = new double[n]; r.Overturn = new double[n];
        for (int i = 0; i < n; i++) r.F[i] = sum > 0 ? r.Vbase * w[i] / sum : 0.0;
        for (int i = 0; i < n; i++)
        {
            double v = 0, mo = 0;
            for (int j = i; j < n; j++) { v += r.F[j]; mo += r.F[j] * (levels[j].H - levels[i].H); }
            r.Shear[i] = v; r.Overturn[i] = mo;
        }
        return r;
    }

    // ---------------------------------------------------------------- modelo

    static void RemoveWhere<T>(DtaTable<T> t, Func<T, bool> pred) where T : class, IHasID, new()
    {
        var keep = t.Where(x => !pred(x)).ToList();
        if (keep.Count == t.Count) return;
        t.Items = keep;
        t.ReSyncMap();
    }

    /// <summary>Elimina los diafragmas, nodos maestros y cargas generados antes por esta herramienta.</summary>
    public static void ClearGenerated(ModelDB m)
    {
        var caseIds = new HashSet<int>(m.loadCases.Where(c => c.Name != null && c.Name.StartsWith(PrefixCase, StringComparison.Ordinal)
            && c.Type == (int)LoadCaseType.Quake).Select(c => c.ID));
        RemoveWhere(m.nodalLoads, l => caseIds.Contains(l.Case));
        RemoveWhere(m.nodalConstraints, IsGeneratedMfc);
        RemoveWhere(m.nodes, IsGeneratedNode);
    }

    /// <summary>Malla barras y areas igual que el analisis (segun los parametros del modelo).</summary>
    public static void MeshLikeAnalysis(ModelDB m)
    {
        bool a = m.getParamValue(paramDefaults.AreaAutoMeh) == 1;
        bool b = m.getParamValue(paramDefaults.BarAutoMesh) == 1;
        if (!a && !b) return;
        Mesh.setModel(m);
        if (b) Mesh.MeshFrames();
        if (a) Mesh.MeshAreas();
    }

    static int EnsureCase(ModelDB m, string name)
    {
        foreach (var c in m.loadCases)
            if (c.Name == name && c.Type != (int)LoadCaseType.Combination) return c.ID;
        var lc = new loadCase { ID = m.loadCases.NextID(), Name = name, Type = (int)LoadCaseType.Quake };
        m.loadCases.Add(lc);
        return lc.ID;
    }

    /// <summary>
    /// Crea nodos maestros, diafragmas rigidos (MFC) y los casos FHE_X / FHE_Y (con sufijos + y -).
    /// Reemplaza lo generado antes. Los niveles deben venir de DetectLevels sobre el mismo modelo.
    /// </summary>
    public static void ApplyToModel(ModelDB m, FheSeismic p, List<FheLevel> levels, FheResult r)
    {
        var masters = new Dictionary<FheBlock, int>();
        foreach (var L in levels)
        {
            int bi = 0;
            foreach (var b in L.Blocks)
            {
                bi++;
                if (b.MasterNodeID >= 0) { masters[b] = b.MasterNodeID; continue; }
                int master = -1;
                foreach (int id in b.NodeIDs)
                {
                    var n = m.nodes.FindByID(id);
                    if (n != null && Math.Abs(n.X - b.Xcm) < 1e-6 && Math.Abs(n.Y - b.Ycm) < 1e-6) { master = id; break; }
                }
                if (master < 0)
                {
                    var nn = new Node { ID = m.nodes.NextID(), label = $"{PrefixMaster}{L.Number}_{bi}", X = b.Xcm, Y = b.Ycm, Z = L.Z };
                    m.nodes.Add(nn);
                    master = nn.ID;
                }
                masters[b] = master;
                var ids = new List<int>(b.NodeIDs);
                if (!ids.Contains(master)) ids.Add(master);
                m.nodalConstraints.Add(new nodalConstraint
                {
                    ID = m.nodalConstraints.NextID(),
                    label = $"{PrefixDiaphragm}{L.Number}_{bi}",
                    Type = (int)MFCType.diaphragm,
                    nodesIDList = string.Join(",", ids),
                    masterNodeID = master
                });
            }
        }

        void Dir(char axis, FheDirection d, FheDirResult dr)
        {
            if (!d.Enabled || !dr.Enabled) return;
            var variants = new List<(string suffix, int sign)>();
            switch (p.Torsion)
            {
                case FheTorsion.None: variants.Add(("", 0)); break;
                case FheTorsion.Plus: variants.Add(("+", 1)); break;
                default: variants.Add(("+", 1)); variants.Add(("-", -1)); break;
            }
            foreach (var (suffix, sign) in variants)
            {
                int cs = EnsureCase(m, $"{PrefixCase}{axis}{suffix}");
                RemoveWhere(m.nodalLoads, l => l.Case == cs);
                for (int i = 0; i < levels.Count; i++)
                {
                    var L = levels[i];
                    if (L.Mass <= 0) continue;
                    foreach (var b in L.Blocks)
                    {
                        double f = dr.F[i] * b.Mass / L.Mass;
                        if (f == 0.0) continue;
                        var ld = new nodalLoad { ID = m.nodalLoads.NextID(), NodeID = masters[b], Case = cs };
                        if (axis == 'X')
                        {
                            ld.Fx = f;
                            ld.Mz = -sign * f * d.Ecc * L.By;   // fuerza desplazada +e en Y
                        }
                        else
                        {
                            ld.Fy = f;
                            ld.Mz = sign * f * d.Ecc * L.Bx;    // fuerza desplazada +e en X
                        }
                        m.nodalLoads.Add(ld);
                    }
                }
            }
        }
        Dir('X', p.X, r.X);
        Dir('Y', p.Y, r.Y);
        p.Save(m);
    }

    /// <summary>Flujo completo: limpia lo generado, malla, detecta niveles, calcula y escribe en el modelo.</summary>
    public static FheResult Generate(ModelDB m, FheSeismic p, bool mesh, out List<FheLevel> levels)
    {
        ClearGenerated(m);
        if (mesh) MeshLikeAnalysis(m);
        var warnings = new List<string>();
        levels = DetectLevels(m, p, warnings);
        var r = Compute(p, levels);
        r.Warnings.InsertRange(0, warnings);
        if (levels.Count > 0) ApplyToModel(m, p, levels, r);
        return r;
    }

    /// <summary>Calculo sin modificar el modelo (vista previa).</summary>
    public static FheResult Preview(ModelDB m, FheSeismic p, out List<FheLevel> levels)
    {
        var warnings = new List<string>();
        levels = DetectLevels(m, p, warnings);
        var r = Compute(p, levels);
        r.Warnings.InsertRange(0, warnings);
        return r;
    }
}
