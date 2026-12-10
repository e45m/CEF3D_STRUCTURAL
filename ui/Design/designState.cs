namespace CEF;

// State shared by the design dialogs and menus: whether the model is analysed and the last design run.
// The results are persisted in the model file (designRecs): they are loaded on demand when the model changes (new or opened file).
public static class designState
{
    public static bool Calculated;                       // analysis results available
    static List<RcElementResult> results;                // last design run (null = none)
    public static RcCode Code;
    public static List<string> Msgs = new List<string>();
    public static bool Stale;                            // model or parameters changed after the last run
    public static string Date = "";                      // date of the last run

    static ModelDB loadedModel;
    static int loadedCount = -1;

    public static List<RcElementResult> Results { get { EnsureLoaded(); return results; } }
    public static bool HasDesign { get { return Results != null; } }

    // Loads the persisted configuration and results when the model in memory is not the one loaded last
    public static void EnsureLoaded()
    {
        var m = Engine.getModel();
        if (m == null || m.designRecs == null) return;
        if (ReferenceEquals(m, loadedModel) && m.designRecs.Count == loadedCount) return;
        loadedModel = m;
        DsgCfg.Load(m);
        bool stale; string date; RcCode code; List<string> msgs;
        results = DsgStore.LoadResults(m, out code, out msgs, out stale, out date);
        Code = code; Msgs = msgs; Stale = stale; Date = date;
        loadedCount = m.designRecs.Count;
    }

    // Stores a design run (in memory and in the model file)
    public static void Set(ModelDB m, List<RcElementResult> res, RcCode code, List<string> msgs)
    {
        DsgStore.SaveResults(m, res, code, msgs);
        results = res; Code = code; Msgs = new List<string>(msgs); Stale = false;
        Date = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        loadedModel = m; loadedCount = m.designRecs.Count;
        App.mainWindow?.refreshDesignMenus();
    }

    // The model goes back to edit mode: the results stay stored but may no longer match the model
    public static void Clear()
    {
        if (results != null) Stale = true;
    }

    // Design parameters can be edited before and after the analysis; the undo snapshot is taken only while the model is editable
    public static void Changed()
    {
        if (!Calculated) App.takeUndoSnapShot();
        if (results != null) Stale = true;
        App.mainWindow?.refreshDesignMenus();
    }
}
