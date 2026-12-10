namespace CEF;

/// <summary>
/// Metodo de la fuerza horizontal equivalente segun NSR-10 Titulo A (A.2.6, A.4).
/// Los coeficientes de las tablas se dejan como datos editables; verificar contra el texto vigente
/// (NSR-10 con las modificaciones posteriores a 2017) antes de usarlos en un proyecto.
/// </summary>
public static class FheNsr10
{
    // Perfil de suelo: indice 0..4 = A, B, C, D, E
    public static readonly string[] SoilNames = { "A", "B", "C", "D", "E" };
    // Columnas: Aa (o Av) <= 0.1, 0.2, 0.3, 0.4, >= 0.5
    public static readonly double[] Levels = { 0.1, 0.2, 0.3, 0.4, 0.5 };
    public static readonly double[][] FaTable =
    {
        new[]{0.8,0.8,0.8,0.8,0.8},
        new[]{1.0,1.0,1.0,1.0,1.0},
        new[]{1.2,1.2,1.1,1.0,1.0},
        new[]{1.6,1.4,1.2,1.1,1.0},
        new[]{2.5,1.7,1.2,0.9,0.9},
    };
    public static readonly double[][] FvTable =
    {
        new[]{0.8,0.8,0.8,0.8,0.8},
        new[]{1.0,1.0,1.0,1.0,1.0},
        new[]{1.7,1.6,1.5,1.4,1.3},
        new[]{2.4,2.0,1.8,1.6,1.5},
        new[]{3.5,3.2,2.8,2.4,2.4},
    };

    // Tabla A.4.2-1 : Ct y alfa (Ta = Ct h^alfa)
    public static readonly (string name, double ct, double alpha)[] PeriodSystems =
    {
        ("Concrete moment frames", 0.047, 0.90),
        ("Steel moment frames", 0.072, 0.80),
        ("Steel braced frames (eccentric, BRB)", 0.073, 0.75),
        ("Other systems (walls, dual, braced)", 0.049, 0.75),
    };

    public static readonly double[] ImportanceByGroup = { 1.0, 1.0, 1.1, 1.25, 1.5 }; // indice 1..4 = grupo I..IV

    static double Interp(double[] row, double x)
    {
        if (x <= Levels[0]) return row[0];
        for (int i = 1; i < Levels.Length; i++)
            if (x <= Levels[i])
            {
                double t = (x - Levels[i - 1]) / (Levels[i] - Levels[i - 1]);
                return row[i - 1] + t * (row[i] - row[i - 1]);
            }
        return row[row.Length - 1];
    }

    public static double Fa(int soilIndex, double Aa) => Interp(FaTable[Math.Clamp(soilIndex, 0, 4)], Aa);
    public static double Fv(int soilIndex, double Av) => Interp(FvTable[Math.Clamp(soilIndex, 0, 4)], Av);

    public static double Tc(FheSeismic p) => 0.48 * p.Av * p.Fv / (p.Aa * p.Fa);
    public static double T0(FheSeismic p) => 0.10 * p.Av * p.Fv / (p.Aa * p.Fa);
    public static double TL(FheSeismic p) => 2.4 * p.Fv;

    /// <summary>Aceleracion espectral Sa en unidades de g (A.2.6).</summary>
    public static double Sa(double T, FheSeismic p)
    {
        double plateau = 2.5 * p.Aa * p.Fa * p.I;
        double t0 = T0(p), tc = Tc(p), tl = TL(p);
        if (T < t0) return plateau * (0.4 + 0.6 * T / t0);
        if (T <= tc) return plateau;
        if (T <= tl) return 1.2 * p.Av * p.Fv * p.I / T;
        return 1.2 * p.Av * p.Fv * tl * p.I / (T * T);
    }

    /// <summary>Coeficiente Cu del limite superior del periodo (A.4.2.1): Cu = 1.75 - 1.2 Av Fv, no menor que 1.2.</summary>
    public static double Cu(FheSeismic p) => Math.Max(1.2, 1.75 - 1.2 * p.Av * p.Fv);

    /// <summary>Exponente k de la distribucion vertical (A.4.3.2).</summary>
    public static double K(double T)
    {
        if (T <= 0.5) return 1.0;
        if (T >= 2.5) return 2.0;
        return 0.75 + 0.5 * T;
    }
}
