namespace CEF;

// Design data stored in the model file. ALL VALUES ARE SI (kg, m, kN, s, degC): lengths in m, stresses in kPa, forces in kN.
// Tables designBars / designFootings hold the concrete assignments; designRecs is a generic record table
// (configuration, steel / area assignments, persisted results; see DsgStore).

// Design parameters of one frame member (beam or column). Rectangular sections only.
public class designBar : IHasID
{
    int IHasID.ID { get => ID; }
    public int ID;
    public int BarID;
    public int Kind;          // 0 = beam, 1 = column
    public double Cover;      // clear cover to the stirrup [m]
    public double fy;         // yield strength of the reinforcement [kPa]
    public int StirrupIdx;    // position in the reinforcement catalog (DsgCfg.Bars)
    public int LongIdx;       // longitudinal bar size (catalog position), -1 = automatic
    public int Ductility;     // 0 = DMI, 1 = DMO, 2 = DES
    public double SupportW;   // beams: width of the supports used in the detail drawing [m]
    public double K;          // columns: effective length factor
    public int Group;         // 0 = detect the complete member automatically, >0 = explicit group (all bars with the same number form one member), -1 = this bar alone
}

// Isolated rectangular footing under a supported node.
public class designFooting : IHasID
{
    int IHasID.ID { get => ID; }
    public int ID;
    public int NodeID;
    public double B;          // plan dimension along global X [m], 0 = automatic
    public double L;          // plan dimension along global Y [m], 0 = automatic
    public double H;          // thickness [m], 0 = automatic
    public double Qa;         // net allowable bearing pressure [kPa]
    public double Cover;      // clear cover to the soil [m]
    public double fy;         // yield strength of the reinforcement [kPa]
    public double ColX;       // column dimension along X [m]
    public double ColY;       // column dimension along Y [m]
    public string ServiceCombo; // name of the service combination (empty = factored envelope / 1.4)
    public int BarIdx;        // bar size (catalog position), -1 = automatic
    public double Fric;       // soil-concrete friction coefficient for the sliding check (0 = not checked)
}

// Generic design record. Type: "cfg" configuration, "steel" steel member assignment (Ref = bar ID), "area" area assignment (Ref = area ID),
// "res" persisted result, "resmeta" metadata of the persisted results. Data is a Kv line (escaped, SI units).
public class designRec : IHasID
{
    int IHasID.ID { get => ID; }
    public int ID;
    public string Type = "";
    public int Ref;
    public string Data = "";
}
