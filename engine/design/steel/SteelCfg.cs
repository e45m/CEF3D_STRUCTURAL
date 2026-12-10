namespace CEF;

// Configurable numbers of the steel module (members, base plates, bolts, welds). Display units: mm, MPa; stored in SI by DsgCfg.
public static class SteelCfg
{
    public static void Register()
    {
        const string g = "Steel members";
        DsgCfg.Def(g, "PhiT", 0.90, "", "Strength factor, tension yielding");
        DsgCfg.Def(g, "PhiTr", 0.75, "", "Strength factor, tension rupture");
        DsgCfg.Def(g, "PhiC", 0.90, "", "Strength factor, compression");
        DsgCfg.Def(g, "PhiB", 0.90, "", "Strength factor, flexure");
        DsgCfg.Def(g, "PhiV", 0.90, "", "Strength factor, shear");
        DsgCfg.Def(g, "SlendComp", 200, "", "Maximum slenderness KL/r, compression");
        DsgCfg.Def(g, "SlendTens", 300, "", "Maximum slenderness L/r, tension");
        DsgCfg.Def(g, "PhiVWeb", 1.00, "", "Strength factor, shear of rolled webs");
        DsgCfg.Def(g, "HssTFactor", 0.93, "", "Design thickness factor of rectangular and circular tubes");
        DsgCfg.Def(g, "SteelCm", 1.0, "", "Moment gradient factor Cm of the amplification B1");
        DsgCfg.Def(g, "ShearLagU", 1.0, "", "Shear lag factor U (default)");
        DsgCfg.Def(g, "NetAreaRatio", 1.0, "", "Net area / gross area (default)");
        DsgCfg.Def(g, "SteelEDefault", 200000, "MPa", "Elastic modulus when the material has none", 1e3);
        DsgCfg.Def(g, "SteelAutoAll", 0, "", "Design steel bars without assignment (0: no, 1: yes)");
        DsgCfg.Def(g, "TorsionWarn", 0.5, "kN-m", "Torsion above this value is reported as not checked");

        const string b = "Base plates";
        DsgCfg.Def(b, "BasePlateAuto", 1, "", "Design base plates of steel columns on supports (0: no, 1: yes)");
        DsgCfg.Def(b, "BPPlatefy", 250, "MPa", "Plate yield stress fy", 1e3);
        DsgCfg.Def(b, "BPPedestalfc", 21, "MPa", "Concrete f'c of the pedestal", 1e3);
        DsgCfg.Def(b, "BPPedestalExtra", 150, "mm", "Pedestal extension beyond the plate", 1e-3);
        DsgCfg.Def(b, "BPOverhang", 75, "mm", "Minimum plate overhang beyond the column", 1e-3);
        DsgCfg.Def(b, "BPRound", 25, "mm", "Rounding of the plate plan dimensions", 1e-3);
        DsgCfg.Def(b, "BPThickStep", 2, "mm", "Rounding of the plate thickness", 1e-3);
        DsgCfg.Def(b, "BPAnchorN", 4, "", "Number of anchor rods");
        DsgCfg.Def(b, "BPAnchorDia", 19, "mm", "Initial anchor rod diameter", 1e-3);
        DsgCfg.Def(b, "BPAnchorfu", 400, "MPa", "Anchor rod tensile stress fu", 1e3);
        DsgCfg.Def(b, "BPAnchorEdge", 60, "mm", "Anchor rod distance to the plate edge", 1e-3);
        DsgCfg.Def(b, "BPHef", 300, "mm", "Anchor embedment depth", 1e-3);
        DsgCfg.Def(b, "BPFriction", 0.55, "", "Friction coefficient plate-grout");
        DsgCfg.Def(b, "BPPhiBear", 0.65, "", "Strength factor, concrete bearing");
        DsgCfg.Def(b, "BPPhiAnchor", 0.65, "", "Strength factor, anchor rod steel in shear (C-D.4.4, ductile steel element)");
        DsgCfg.Def(b, "BPPhiConc", 0.70, "", "Strength factor, concrete breakout");
        DsgCfg.Def(b, "BPPhiFric", 0.75, "", "Strength factor, friction");
        DsgCfg.Def(b, "BPPhiPlate", 0.90, "", "Strength factor, plate bending");

        const string t = "Bolts";
        DsgCfg.Def(t, "BoltD0", 16, "mm", "Bolt diameter 1", 1e-3);
        DsgCfg.Def(t, "BoltD1", 20, "mm", "Bolt diameter 2", 1e-3);
        DsgCfg.Def(t, "BoltD2", 22, "mm", "Bolt diameter 3", 1e-3);
        DsgCfg.Def(t, "BoltD3", 24, "mm", "Bolt diameter 4", 1e-3);
        DsgCfg.Def(t, "BoltD4", 27, "mm", "Bolt diameter 5", 1e-3);
        DsgCfg.Def(t, "BoltD5", 30, "mm", "Bolt diameter 6", 1e-3);
        DsgCfg.Def(t, "Boltfnt0", 310, "MPa", "Nominal tensile stress fnt, A307", 1e3);
        DsgCfg.Def(t, "BoltfnvN0", 188, "MPa", "Nominal shear stress fnv, threads included, A307", 1e3);
        DsgCfg.Def(t, "BoltfnvX0", 188, "MPa", "Nominal shear stress fnv, threads excluded, A307", 1e3);
        DsgCfg.Def(t, "Boltfu0", 0, "MPa", "Bolt tensile strength fu, A307 (0: no pretension)", 1e3);
        DsgCfg.Def(t, "Boltfnt1", 620, "MPa", "Nominal tensile stress fnt, A325", 1e3);
        DsgCfg.Def(t, "BoltfnvN1", 372, "MPa", "Nominal shear stress fnv, threads included, A325", 1e3);
        DsgCfg.Def(t, "BoltfnvX1", 457, "MPa", "Nominal shear stress fnv, threads excluded, A325", 1e3);
        DsgCfg.Def(t, "Boltfu1", 830, "MPa", "Bolt tensile strength fu, A325 (0: no pretension)", 1e3);
        DsgCfg.Def(t, "Boltfnt2", 780, "MPa", "Nominal tensile stress fnt, A490", 1e3);
        DsgCfg.Def(t, "BoltfnvN2", 457, "MPa", "Nominal shear stress fnv, threads included, A490", 1e3);
        DsgCfg.Def(t, "BoltfnvX2", 579, "MPa", "Nominal shear stress fnv, threads excluded, A490", 1e3);
        DsgCfg.Def(t, "Boltfu2", 1040, "MPa", "Bolt tensile strength fu, A490 (0: no pretension)", 1e3);
        DsgCfg.Def(t, "BoltHoleExtra", 2, "mm", "Standard hole clearance over the diameter", 1e-3);
        DsgCfg.Def(t, "BoltPhi", 0.75, "", "Strength factor, bolts and bearing");
        DsgCfg.Def(t, "SlipMu", 0.30, "", "Slip coefficient (class A)");
        DsgCfg.Def(t, "SlipDu", 1.13, "", "Slip factor Du");
        DsgCfg.Def(t, "SlipHf", 1.0, "", "Filler factor hf");
        DsgCfg.Def(t, "SlipPhi", 1.0, "", "Strength factor, slip resistance");
        DsgCfg.Def(t, "BoltMinEdgeK", 1.25, "d", "Minimum edge distance for bolts larger than 36 mm (Table F.2.10.3-4M)");
        DsgCfg.Def(t, "BoltMinSpaceK", 2.667, "d", "Minimum bolt spacing");

        const string w = "Welds";
        DsgCfg.Def(w, "Weldfexx", 490, "MPa", "Electrode stress fexx", 1e3);
        DsgCfg.Def(w, "WeldPhi", 0.75, "", "Strength factor, welds");
        DsgCfg.Def(w, "WeldDirInc", 1, "", "Directional strength increase (0: no, 1: yes)");
        DsgCfg.Def(w, "Platefy", 250, "MPa", "Connected plate yield stress fy", 1e3);
        DsgCfg.Def(w, "Platefu", 400, "MPa", "Connected plate tensile stress fu", 1e3);
    }

    // Table F.2.10.3-4M: minimum distance from the center of a standard hole to the edge of the connected part [mm]
    public static double BoltMinEdge(double d)
    {
        double[] dia = { 16, 20, 22, 24, 27, 30, 36 };
        double[] edge = { 22, 26, 28, 30, 34, 38, 46 };
        for (int k = 0; k < dia.Length; k++)
            if (d <= dia[k] + 1e-9) return edge[k];
        return DsgCfg.Get("BoltMinEdgeK") * d;
    }

    public static double BoltD(int i) { return DsgCfg.Get("BoltD" + Math.Max(0, Math.Min(5, i))); }
    public static string[] BoltGrades { get { return new[] { "A307", "A325", "A490" }; } }
}
