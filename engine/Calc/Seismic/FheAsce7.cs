namespace CEF;

/// <summary>
/// Procedimiento de fuerza lateral equivalente (Equivalent Lateral Force, ASCE 7 seccion 12.8).
/// Implementa las ecuaciones de ASCE 7-16; las diferencias de ASCE 7-22 en los limites inferiores de Cs
/// deben revisarse contra la edicion usada en el proyecto.
/// </summary>
public static class FheAsce7
{
    // Tabla 12.8-2: Ct (SI) y x
    public static readonly (string name, double ct, double x)[] PeriodSystems =
    {
        ("Concrete moment frames", 0.0466, 0.90),
        ("Steel moment frames", 0.0724, 0.80),
        ("Steel EBF and BRBF", 0.0731, 0.75),
        ("All other systems", 0.0488, 0.75),
    };

    /// <summary>Tabla 12.8-1: coeficiente Cu en funcion de SD1.</summary>
    public static double Cu(double SD1)
    {
        double[] sd = { 0.1, 0.15, 0.2, 0.3, 0.4 };
        double[] cu = { 1.7, 1.6, 1.5, 1.4, 1.4 };
        if (SD1 <= sd[0]) return cu[0];
        for (int i = 1; i < sd.Length; i++)
            if (SD1 <= sd[i])
            {
                double t = (SD1 - sd[i - 1]) / (sd[i] - sd[i - 1]);
                return cu[i - 1] + t * (cu[i] - cu[i - 1]);
            }
        return cu[cu.Length - 1];
    }

    /// <summary>Coeficiente de respuesta sismica Cs (12.8-2 a 12.8-6).</summary>
    public static double Cs(double T, FheSeismic p, double R)
    {
        double rI = R / p.Ie;
        double cs = p.SDS / rI;
        double upper = T <= p.TL ? p.SD1 / (T * rI) : p.SD1 * p.TL / (T * T * rI);
        cs = Math.Min(cs, upper);
        double min = Math.Max(0.044 * p.SDS * p.Ie, 0.01);
        if (p.S1 >= 0.6) min = Math.Max(min, 0.5 * p.S1 / rI);
        return Math.Max(cs, min);
    }

    /// <summary>Exponente k de la distribucion vertical (12.8.3).</summary>
    public static double K(double T)
    {
        if (T <= 0.5) return 1.0;
        if (T >= 2.5) return 2.0;
        return 1.0 + (T - 0.5) / 2.0;
    }
}
