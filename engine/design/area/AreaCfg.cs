namespace CEF;

// Configurable numbers of the wall / slab design. Display / engine units: mm, MPa, m (stored in the model as SI by DsgCfg).
public static class AreaCfg
{
    public static void Register()
    {
        const string s = "Shell areas";
        DsgCfg.Def(s, "AreaWallTol", 0.30, "", "Wall if the normal vertical component is below");
        DsgCfg.Def(s, "AreaSlabTol", 0.95, "", "Slab if the normal vertical component is above");
        DsgCfg.Def(s, "AreaRecovery", 0, "", "Shell forces (0: Gauss points from displacements, 1: element mean from nodal forces)");
        DsgCfg.Def(s, "AreaSmooth", 1, "", "Smoothing of slab moments (0: Gauss points, 1: element mean, 2: strip mean)");
        DsgCfg.Def(s, "AreaStrip", 1.0, "m", "Strip width for the smoothing");
        DsgCfg.Def(s, "AreaPlaneTol", 0.02, "m", "Tolerance to join coplanar areas");
        DsgCfg.Def(s, "AreaLevelTol", 0.02, "m", "Tolerance to join elevations");
        DsgCfg.Def(s, "AreaSpacingStep", 25, "mm", "Spacing step of the bars", 1e-3);
        DsgCfg.Def(s, "AreaMinSpacing", 100, "mm", "Minimum bar spacing", 1e-3);
        DsgCfg.Def(s, "AreaMaxSpacing", 450, "mm", "Maximum bar spacing", 1e-3);

        const string w = "Walls";
        DsgCfg.Def(w, "WallRhoLMin", 0.0012, "", "Minimum vertical ratio");
        DsgCfg.Def(w, "WallRhoTMin", 0.0020, "", "Minimum horizontal ratio");
        DsgCfg.Def(w, "WallRhoLMinBig", 0.0015, "", "Minimum vertical ratio for bars larger than #5 or fy below 420 MPa (C.14.3.2)");
        DsgCfg.Def(w, "WallRhoTMinBig", 0.0025, "", "Minimum horizontal ratio for bars larger than #5 or fy below 420 MPa (C.14.3.3)");
        DsgCfg.Def(w, "WallRhoShear", 0.0025, "", "Minimum ratios of DES walls when Vu is above 0.083 sqrt(f'c) Acv (C.21.9.2.1)");
        DsgCfg.Def(w, "WallTwoCurtainT", 250, "mm", "Two curtains when the thickness is above", 1e-3);
        DsgCfg.Def(w, "WallBarMinIdx", 1, "", "Smallest bar of the mesh (catalog index)");
        DsgCfg.Def(w, "WallBarMaxIdx", 5, "", "Largest bar of the mesh (catalog index)");
        DsgCfg.Def(w, "WallDepth", 0.8, "", "Shear depth as a fraction of the wall length");
        DsgCfg.Def(w, "WallBEStress", 0.20, "", "Boundary elements when the compression stress exceeds f'c times");
        DsgCfg.Def(w, "WallBEBarMinIdx", 2, "", "Smallest boundary bar (catalog index)");
        DsgCfg.Def(w, "WallBEBarMaxIdx", 6, "", "Largest boundary bar (catalog index)");
        DsgCfg.Def(w, "WallBEMaxN", 16, "", "Maximum boundary bars at each end");
        DsgCfg.Def(w, "WallBETieIdx", 1, "", "Boundary tie bar (catalog index)");
        DsgCfg.Def(w, "WallBEMinLen", 300, "mm", "Minimum boundary element length", 1e-3);
        DsgCfg.Def(w, "WallSplitLevels", 1, "", "Split the walls into piers at the floor levels (0: no, 1: yes)");
        DsgCfg.Def(w, "WallBELenFactor", 0.15, "", "Boundary element length as a fraction of the wall length");
        DsgCfg.Def(w, "WallBETieMaxS", 150, "mm", "Maximum tie spacing in the boundary elements", 1e-3);
        DsgCfg.Def(w, "WallBEMinSpacingDb", 2.5, "", "Minimum spacing of the boundary bars in bar diameters");
        DsgCfg.Def(w, "WallPreferSpacing", 200, "mm", "Preferred minimum spacing of the mesh bars", 1e-3);
        DsgCfg.Def(w, "WallMaxSpacingT", 3, "h", "Maximum mesh spacing as a multiple of the thickness");
        DsgCfg.Def(w, "WallAlphaCLow", 0.25, "", "Concrete shear coefficient for hw/lw not above 1.5");
        DsgCfg.Def(w, "WallAlphaCHigh", 0.17, "", "Concrete shear coefficient for hw/lw not below 2");
        DsgCfg.Def(w, "WallVnMax", 0.83, "", "Maximum shear strength as a multiple of the root of f'c times the area");
        DsgCfg.Def(w, "WallTwoCurtainV", 0.17, "", "Two curtains when the shear exceeds this multiple of the root of f'c times the area");
        DsgCfg.Def(w, "WallRhoLEqualT", 2.0, "", "Vertical ratio not below the horizontal one when hw/lw is not above");
        DsgCfg.Def(w, "WallMaxDemands", 24, "", "Maximum number of governing axial-moment pairs checked");
        DsgCfg.Def(w, "WallOop", 1, "", "Check the out of plane bending (0: no, 1: yes)");

        const string f = "Slabs";
        DsgCfg.Def(f, "SlabRhoMin", 0.0018, "", "Minimum ratio of reinforcement");
        DsgCfg.Def(f, "SlabBarMinIdx", 0, "", "Smallest bar (catalog index)");
        DsgCfg.Def(f, "SlabBarMaxIdx", 5, "", "Largest bar (catalog index)");
        DsgCfg.Def(f, "SlabMaxSpacingH", 3, "h", "Maximum spacing as a multiple of the thickness");
        DsgCfg.Def(f, "SlabMinThickness", 100, "mm", "Minimum thickness", 1e-3);
        DsgCfg.Def(f, "SlabPunch", 1, "", "Check punching at the columns (0: no, 1: yes)");
        DsgCfg.Def(f, "SlabShearSkip", 1, "", "Skip the shear of elements touching columns (0: no, 1: yes)");
        DsgCfg.Def(f, "SlabPreferSpacing", 150, "mm", "Preferred minimum spacing of the bars", 1e-3);
        DsgCfg.Def(f, "SlabMinEpsT", 0.004, "", "Minimum net tensile strain in flexure");
        DsgCfg.Def(f, "SlabMaxZones", 400, "", "Maximum number of top reinforcement zones");
        DsgCfg.Def(f, "SlabTopMinFactor", 1.0, "", "Top mesh: fraction of the minimum ratio");
    }
}
