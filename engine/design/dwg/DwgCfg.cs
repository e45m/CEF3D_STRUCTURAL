namespace CEF;

// Configurable numbers of the drawing module. Lengths of the drawing are in meters (model coordinates), sizes on paper in mm.
public static class DwgCfg
{
    // Layer names (fixed, Colombian practice), default ACI colors and line types (0 continuous, 1 dashed, 2 center)
    public static readonly string[] Layers = { "EJES", "COLUMNAS", "VIGAS", "MUROS", "LOSAS", "ZAPATAS", "APOYOS", "ACERO", "ESTRIBOS", "TRASLAPO", "COTAS", "TEXTO", "NIVELES", "CORTES", "CONCRETO", "SUELO" };
    static readonly int[] DefColor = { 6, 7, 3, 5, 8, 30, 2, 1, 3, 4, 4, 2, 6, 1, 7, 8 };
    static readonly int[] DefLine = { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 0, 1 };

    public static int LayerIndex(string name)
    {
        for (int i = 0; i < Layers.Length; i++) if (Layers[i] == name) return i;
        return 11;
    }
    public static int Color(string name) { int i = LayerIndex(name); return (int)DsgCfg.Get("DwgColor" + Layers[i]); }

    public static void Register()
    {
        const string g = "Drawings";
        DsgCfg.Def(g, "DwgScale", 100, "", "Drawing scale: 1 to");
        DsgCfg.Def(g, "DwgTextMm", 2.5, "mm", "Text height on paper", 1e-3);
        DsgCfg.Def(g, "DwgLabelMm", 1.8, "mm", "Height of the element labels on paper", 1e-3);
        DsgCfg.Def(g, "DwgLabelWrap", 22, "", "Characters per line in the element labels");
        DsgCfg.Def(g, "DwgBubbleMm", 8, "mm", "Axis bubble diameter on paper", 1e-3);
        DsgCfg.Def(g, "DwgAxisTol", 0.05, "m", "Tolerance to group coordinates into axes");
        DsgCfg.Def(g, "DwgAxisExtend", 1.5, "m", "Axis extension beyond the outer elements");
        DsgCfg.Def(g, "DwgLettersOnY", 1, "", "Letters on the Y axes and numbers on the X axes (0: the opposite)");
        DsgCfg.Def(g, "DwgBubbleBoth", 1, "", "Axis bubbles at both ends (0: one end)");
        DsgCfg.Def(g, "DwgDimOffsetMm", 14, "mm", "Offset of the first dimension line on paper", 1e-3);
        DsgCfg.Def(g, "DwgDimStepMm", 8, "mm", "Spacing between dimension lines on paper", 1e-3);
        DsgCfg.Def(g, "DwgBeamMinWidth", 0.15, "m", "Beam width drawn when the section has none");
        DsgCfg.Def(g, "DwgSupportMm", 4, "mm", "Support symbol size on paper", 1e-3);
        DsgCfg.Def(g, "DwgBarLength", 12, "m", "Commercial length of the bars");
        DsgCfg.Def(g, "DwgLapClass", 1, "", "Splice class (0: A, 1: B)");
        DsgCfg.Def(g, "LapPsiTop", 1.3, "", "Top bar factor of the development length");
        DsgCfg.Def(g, "LapPsiE", 1.0, "", "Coating factor of the development length");
        DsgCfg.Def(g, "LapMin", 300, "mm", "Minimum splice and development length", 1e-3);
        DsgCfg.Def(g, "LapDesForbid", 2, "h", "Splices not allowed within this multiple of the depth from the support faces (DES beams)");
        DsgCfg.Def(g, "DwgSheetGap", 3, "", "Gap between sections on the sheet in text heights");

        const string c = "Drawing layers";
        DsgCfg.Def(c, "DwgColorEJES", DefColor[0], "", "Layer color: axes");
        DsgCfg.Def(c, "DwgColorCOLUMNAS", DefColor[1], "", "Layer color: columns");
        DsgCfg.Def(c, "DwgColorVIGAS", DefColor[2], "", "Layer color: beams");
        DsgCfg.Def(c, "DwgColorMUROS", DefColor[3], "", "Layer color: walls");
        DsgCfg.Def(c, "DwgColorLOSAS", DefColor[4], "", "Layer color: slabs");
        DsgCfg.Def(c, "DwgColorZAPATAS", DefColor[5], "", "Layer color: footings");
        DsgCfg.Def(c, "DwgColorAPOYOS", DefColor[6], "", "Layer color: supports");
        DsgCfg.Def(c, "DwgColorACERO", DefColor[7], "", "Layer color: reinforcement");
        DsgCfg.Def(c, "DwgColorESTRIBOS", DefColor[8], "", "Layer color: stirrups and ties");
        DsgCfg.Def(c, "DwgColorTRASLAPO", DefColor[9], "", "Layer color: splices");
        DsgCfg.Def(c, "DwgColorCOTAS", DefColor[10], "", "Layer color: dimensions");
        DsgCfg.Def(c, "DwgColorTEXTO", DefColor[11], "", "Layer color: texts");
        DsgCfg.Def(c, "DwgColorNIVELES", DefColor[12], "", "Layer color: levels");
        DsgCfg.Def(c, "DwgColorCORTES", DefColor[13], "", "Layer color: cut marks");
        DsgCfg.Def(c, "DwgColorCONCRETO", DefColor[14], "", "Layer color: concrete outlines of the details");
        DsgCfg.Def(c, "DwgColorSUELO", DefColor[15], "", "Layer color: soil");
        DsgCfg.Def(c, "DwgLineEJES", DefLine[0], "", "Line type of the axes (0: continuous, 1: dashed, 2: center)");
        DsgCfg.Def(c, "DwgLineCORTES", DefLine[13], "", "Line type of the cut marks (0: continuous, 1: dashed, 2: center)");
        DsgCfg.Def(c, "DwgLineLOSAS", DefLine[4], "", "Line type of the slabs (0: continuous, 1: dashed, 2: center)");
        DsgCfg.Def(c, "DwgLineACERO", DefLine[7], "", "Line type of the reinforcement (0: continuous, 1: dashed, 2: center)");
    }

    // Line types of the layers without their own key are continuous
    public static int LineOf(string name)
    {
        switch (name)
        {
            case "EJES": case "CORTES": case "LOSAS": case "ACERO": return (int)DsgCfg.Get("DwgLine" + name);
            case "SUELO": return 1;
            default: return 0;
        }
    }
}
