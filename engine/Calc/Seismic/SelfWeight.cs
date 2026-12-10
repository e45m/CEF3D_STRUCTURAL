using CEF.BarrElement;
namespace CEF;

/// <summary>
/// Peso propio calculado bajo demanda. No se escribe en las tablas de cargas del modelo:
/// se suma al caso indicado en el parametro "SelfWeight Case" en el momento de calcular
/// (vector de cargas, estaciones de barra) y en el calculo de masas.
/// Un valor negativo (o un caso inexistente) desactiva el peso propio.
/// Unidades: kN, m. W (peso unitario del material) en kN/m3.
/// </summary>
public static class SelfWeight
{
    public const double G = 9.80665;   // m/s2

    /// <summary>ID del caso de peso propio, o -1 si esta desactivado.</summary>
    public static int CaseId(ModelDB m)
    {
        var txt = m.getParamText(paramDefaults.selfWeight);
        if (!int.TryParse(txt?.Trim(), out int id) || id < 0) return -1;
        return m.loadCases.FindIndexByID(id) >= 0 ? id : -1;
    }

    public static bool IsSelfWeightCase(ModelDB m, int caseId)
    {
        int id = CaseId(m);
        return id >= 0 && id == caseId;
    }

    public static void SetCase(ModelDB m, int caseId)
    {
        m.setParamText(paramDefaults.selfWeight, caseId.ToString(), true);
    }

    static double UnitWeight(ModelDB m, int materialId, string materialName)
    {
        var mat = m.materials.FindByID(materialId);
        if (mat == null && !string.IsNullOrEmpty(materialName))
            mat = m.materials.FirstOrDefault(x => x.Name == materialName);
        return mat == null ? 0.0 : mat.W;
    }

    /// <summary>Peso por unidad de longitud de la barra, kN/m (W * Ag).</summary>
    public static double BarLineWeight(ModelDB m, Bar bar)
    {
        if (bar.SectionID < 0) return 0.0;
        var sec = m.sections.FindByID(bar.SectionID);
        if (sec == null) return 0.0;
        return UnitWeight(m, sec.MaterialID, sec.MaterialName) * sec.Ag;
    }

    public static double BarLength(ModelDB m, Bar bar)
    {
        var a = m.nodes.FindByID(bar.startNode);
        var b = m.nodes.FindByID(bar.endNode);
        if (a == null || b == null) return 0.0;
        double dx = b.X - a.X, dy = b.Y - a.Y, dz = b.Z - a.Z;
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    /// <summary>Carga distribuida virtual (global, -Z) con el peso propio de la barra; null si es cero.</summary>
    public static barDistrLoad BarLoad(ModelDB m, Bar bar, int caseId)
    {
        double w = BarLineWeight(m, bar);
        if (w == 0.0) return null;
        return new barDistrLoad
        {
            ID = -1,
            BarID = bar.ID,
            Case = caseId,
            Type = 0,
            l1 = 0.0,
            l2 = 1.0,
            Flx = 0.0,
            Fly = 0.0,
            Flz = -w
        };
    }

    /// <summary>
    /// Devuelve la lista de cargas distribuidas de la barra para el caso: las del modelo mas, si es el caso de
    /// peso propio, la carga virtual. La lista recibida no se modifica.
    /// </summary>
    public static bool MergeBarLoads(ModelDB m, int barId, int caseId, bool hasList, ref List<barDistrLoad> list)
    {
        if (!IsSelfWeightCase(m, caseId)) return hasList;
        var bar = m.bars.FindByID(barId);
        if (bar == null) return hasList;
        var v = BarLoad(m, bar, caseId);
        if (v == null) return hasList;
        var merged = hasList && list != null ? new List<barDistrLoad>(list) : new List<barDistrLoad>();
        merged.Add(v);
        list = merged;
        return true;
    }

    /// <summary>Agrega las cargas virtuales de peso propio a un mapa (barra, caso) usado por el postproceso.</summary>
    public static void AddToBarLoadMap(ModelDB m, Dictionary<long, List<barDistrLoad>> map, Func<int, int, long> key)
    {
        int caseId = CaseId(m);
        if (caseId < 0) return;
        foreach (var bar in m.bars)
        {
            var v = BarLoad(m, bar, caseId);
            if (v == null) continue;
            long k = key(bar.ID, caseId);
            if (!map.TryGetValue(k, out var lst)) map[k] = lst = new List<barDistrLoad>();
            lst.Add(v);
        }
    }

    /// <summary>Area (m2) de un elemento de 4 nodos (diagonales) o de 3 nodos.</summary>
    public static double AreaOf(ModelDB m, Area a, out int[] nodeIds)
    {
        var ids = new List<int> { a.Node1, a.Node2, a.Node3 };
        if (a.Node4 >= 0 && a.Node4 != a.Node3 && a.Node4 != a.Node1) ids.Add(a.Node4);
        nodeIds = ids.ToArray();
        var p = new Node[ids.Count];
        for (int i = 0; i < ids.Count; i++)
        {
            p[i] = m.nodes.FindByID(ids[i]);
            if (p[i] == null) return 0.0;
        }
        double ux, uy, uz, vx, vy, vz;
        if (p.Length == 4)
        {
            ux = p[2].X - p[0].X; uy = p[2].Y - p[0].Y; uz = p[2].Z - p[0].Z;
            vx = p[3].X - p[1].X; vy = p[3].Y - p[1].Y; vz = p[3].Z - p[1].Z;
        }
        else
        {
            ux = p[1].X - p[0].X; uy = p[1].Y - p[0].Y; uz = p[1].Z - p[0].Z;
            vx = p[2].X - p[0].X; vy = p[2].Y - p[0].Y; vz = p[2].Z - p[0].Z;
        }
        double cx = uy * vz - uz * vy, cy = uz * vx - ux * vz, cz = ux * vy - uy * vx;
        return 0.5 * Math.Sqrt(cx * cx + cy * cy + cz * cz);
    }

    /// <summary>Peso (kN, positivo) del area y nodos a los que se reparte en partes iguales.</summary>
    public static double AreaWeight(ModelDB m, Area a, out int[] nodeIds)
    {
        double A = AreaOf(m, a, out nodeIds);
        if (A <= 0.0) return 0.0;
        var asec = m.areaSections.FindByID(a.SectionID);
        if (asec == null) return 0.0;
        return UnitWeight(m, asec.MaterialID, asec.MaterialName) * asec.Thickness * A;
    }

    /// <summary>Fuerzas nodales verticales (kN, negativas) por el peso de las areas.</summary>
    public static Dictionary<int, double> AreaNodalForces(ModelDB m)
    {
        var res = new Dictionary<int, double>();
        foreach (var a in m.areas)
        {
            double w = AreaWeight(m, a, out var ids);
            if (w <= 0.0) continue;
            double share = w / ids.Length;
            foreach (int id in ids)
            {
                res.TryGetValue(id, out double cur);
                res[id] = cur - share;
            }
        }
        return res;
    }

    /// <summary>Reparte el peso de las barras (kN, positivo) a sus nodos extremos, mitad y mitad.</summary>
    public static Dictionary<int, double> BarNodalWeights(ModelDB m)
    {
        var res = new Dictionary<int, double>();
        foreach (var bar in m.bars)
        {
            double w = BarLineWeight(m, bar) * BarLength(m, bar) * 0.5;
            if (w <= 0.0) continue;
            res.TryGetValue(bar.startNode, out double a); res[bar.startNode] = a + w;
            res.TryGetValue(bar.endNode, out double b); res[bar.endNode] = b + w;
        }
        return res;
    }

    /// <summary>Peso total (kN) de barras y de areas.</summary>
    public static void Totals(ModelDB m, out double barsWeight, out double areasWeight)
    {
        barsWeight = 0.0;
        areasWeight = 0.0;
        foreach (var bar in m.bars) barsWeight += BarLineWeight(m, bar) * BarLength(m, bar);
        foreach (var a in m.areas) areasWeight += AreaWeight(m, a, out _);
    }
}
