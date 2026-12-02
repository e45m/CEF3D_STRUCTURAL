namespace CEF;

// Design assignments stored in the model file (tables designBars / designFootings).
// Results are never stored: they are recomputed from the analysis results every time.

// Design parameters of one frame member (beam or column). Rectangular sections only.
public class designBar : IHasID
{
    int IHasID.ID { get => ID; }
    public int ID;
    public int BarID;
    public int Kind;          // 0 = beam, 1 = column
    public double Cover;      // clear cover to the stirrup [m]
    public double Fy;         // yield strength of the reinforcement [MPa]
    public int StirrupIdx;    // 0 = #3 ... 7 = #10
    public int LongIdx;       // longitudinal bar size, -1 = automatic
    public int Ductility;     // 0 = DMI, 1 = DMO, 2 = DES
    public double SupportW;   // beams: width of the supports used in the detail drawing [m]
    public double K;          // columns: effective length factor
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
    public double Fy;         // [MPa]
    public double ColX;       // column dimension along X [m]
    public double ColY;       // column dimension along Y [m]
    public string ServiceCombo; // name of the service combination (empty = factored envelope / 1.4)
    public int BarIdx;        // bar size, -1 = automatic
}
