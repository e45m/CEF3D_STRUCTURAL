namespace CEF;

// Material class of a section / area section for design purposes
public enum DsgMat { None = 0, Concrete = 1, Steel = 2, Other = 3 }

// One gate for every engine: steel elements are designed with steel, concrete elements with concrete.
// Any wrong assignment (missing material, other material type, unsupported section) returns a reason and the element is omitted.
public static class DesignGate
{
    public static Material MaterialOf(ModelDB m, int materialId, string materialName)
    {
        Material mat = materialId > 0 ? m.materials.FindByID(materialId) : null;
        if (mat == null && !string.IsNullOrEmpty(materialName))
            foreach (var x in m.materials) if (x.Name == materialName) { mat = x; break; }
        return mat;
    }

    public static DsgMat Class(Material mat)
    {
        if (mat == null) return DsgMat.None;
        if (mat.Type == (int)materialType.Concrete) return DsgMat.Concrete;
        if (mat.Type == (int)materialType.Steel) return DsgMat.Steel;
        return DsgMat.Other;
    }

    static bool SteelSection(int t)
    {
        return t == (int)sectType.IShape || t == (int)sectType.WShape || t == (int)sectType.CProfile || t == (int)sectType.Angle
            || t == (int)sectType.HolRec || t == (int)sectType.HolCirc || t == (int)sectType.Circ || t == (int)sectType.Rect;
    }

    // kindCode: DsgKind.Beam / Column (concrete, rectangular) or DsgKind.SteelMember. Returns "" when the bar can be designed.
    public static string ForBar(ModelDB m, Bar b, int kindCode, out Section sec, out Material mat)
    {
        mat = null; sec = null;
        if (b == null) return I18n.T("The bar does not exist.");
        sec = m.sections.FindByID(b.SectionID);
        if (sec == null) return I18n.T("The bar has no section.");
        mat = MaterialOf(m, sec.MaterialID, sec.MaterialName);
        if (mat == null) return I18n.T("The section has no material.");
        var cls = Class(mat);
        if (kindCode == DsgKind.SteelMember)
        {
            if (cls != DsgMat.Steel) return I18n.T("The material is not steel.");
            if (!SteelSection(sec.Type)) return I18n.T("Section type not supported for steel design.");
            return "";
        }
        if (cls != DsgMat.Concrete) return I18n.T("The material is not concrete.");
        if (sec.Type != (int)sectType.Rect) return I18n.T("The section is not rectangular.");
        return "";
    }

    // kindCode: DsgKind.Wall / Slab (concrete shell areas). Returns "" when the area can be designed.
    public static string ForArea(ModelDB m, Area a, int kindCode, out areaSection sec, out Material mat)
    {
        mat = null; sec = null;
        if (a == null) return I18n.T("The area does not exist.");
        sec = m.areaSections.FindByID(a.SectionID);
        if (sec == null) foreach (var x in m.areaSections) if (x.Name == a.SectionName) { sec = x; break; }
        if (sec == null) return I18n.T("The area has no section.");
        if (sec.Kind != (int)areaKind.Shell) return I18n.T("The area is not a shell.");
        if (!(sec.Thickness > 0)) return I18n.T("The thickness is not defined.");
        mat = MaterialOf(m, sec.MaterialID, sec.MaterialName);
        if (mat == null) return I18n.T("The section has no material.");
        if (Class(mat) != DsgMat.Concrete) return I18n.T("The material is not concrete.");
        return "";
    }
}
