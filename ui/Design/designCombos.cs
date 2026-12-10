namespace CEF;

// Explicit selection of the load cases / combinations used by the concrete design.
// Left list: strength design (beams, columns, footings). Right list: service checks of the footings.
public class designCombos : Form
{
    CheckedListBox lbU, lbS;
    readonly List<loadCase> cases = new List<loadCase>();
    Button btOk, btCancel;

    public designCombos()
    {
        Text = I18n.T("Design combinations");
        var m = Engine.getModel();
        foreach (var c in m.loadCases) cases.Add(c);

        var info = new Label { Left = 12, Top = 10, Width = 640, Height = 44, AutoSize = false };
        info.Text = cases.Count == 0
            ? I18n.T("There are no load cases or combinations in the model. Create the load cases and the combinations first, run the analysis, and then select here the ones used for the design.")
            : I18n.T("Mark the combinations (or load cases) used by the design. [C]: combination. Each one must have analysis results. Strength: beams, columns and footings. Service: soil pressure, overturning and sliding of footings (if none is marked, factored / 1.4 is used).");
        if (cases.Count == 0) info.ForeColor = Color.Firebrick;
        Controls.Add(info);

        dlgStyle.label(this, I18n.T("Strength design"), 12, 58, 300);
        dlgStyle.label(this, I18n.T("Service (footings)"), 332, 58, 300);
        lbU = new CheckedListBox { Left = 12, Top = 84, Width = 306, Height = 290, CheckOnClick = true };
        lbS = new CheckedListBox { Left = 332, Top = 84, Width = 306, Height = 290, CheckOnClick = true };
        var idsU = RcParams.GetIds(m, RcParams.CombosUlt);
        var idsS = RcParams.GetIds(m, RcParams.CombosServ);
        bool noneStored = idsU.Count == 0;
        foreach (var c in cases)
        {
            bool isCombo = c.Type == (int)LoadCaseType.Combination;
            string txt = (isCombo ? "[C] " : "      ") + c.Name;
            lbU.Items.Add(txt, noneStored ? isCombo : idsU.Contains(c.ID));
            lbS.Items.Add(txt, idsS.Contains(c.ID));
        }
        Controls.Add(lbU); Controls.Add(lbS);

        var bAllU = dlgStyle.button(I18n.T("All combinations"), 12, 382, 150);
        var bNoneU = dlgStyle.button(I18n.T("None"), 168, 382, 80);
        var bAllS = dlgStyle.button(I18n.T("All combinations"), 332, 382, 150);
        var bNoneS = dlgStyle.button(I18n.T("None"), 488, 382, 80);
        bAllU.Click += (_, _) => SetAll(lbU, true);
        bNoneU.Click += (_, _) => SetAll(lbU, false);
        bAllS.Click += (_, _) => SetAll(lbS, true);
        bNoneS.Click += (_, _) => SetAll(lbS, false);
        Controls.Add(bAllU); Controls.Add(bNoneU); Controls.Add(bAllS); Controls.Add(bNoneS);

        btOk = dlgStyle.button(I18n.T("OK"), 470, 424, 80, true);
        btCancel = dlgStyle.button(I18n.T("Cancel"), 558, 424, 80);
        btOk.Enabled = cases.Count > 0;
        btOk.Click += OnOk;
        btCancel.Click += (_, _) => Close();
        AcceptButton = btOk; CancelButton = btCancel;
        Controls.Add(btOk); Controls.Add(btCancel);
        ClientSize = new Size(654, 468);
        dlgStyle.applyForm(this);
        FormBorderStyle = FormBorderStyle.FixedDialog;
    }

    // "All combinations" marks the load cases of type Combination only
    void SetAll(CheckedListBox lb, bool on)
    {
        for (int i = 0; i < lb.Items.Count; i++)
            lb.SetItemChecked(i, on && cases[i].Type == (int)LoadCaseType.Combination);
    }

    void OnOk(object sender, EventArgs e)
    {
        var m = Engine.getModel();
        var u = new List<int>(); var s = new List<int>();
        for (int i = 0; i < cases.Count; i++)
        {
            if (lbU.GetItemChecked(i)) u.Add(cases[i].ID);
            if (lbS.GetItemChecked(i)) s.Add(cases[i].ID);
        }
        if (u.Count == 0)
        {
            MessageBox.Show(I18n.T("Mark at least one combination or load case for the strength design."));
            return;
        }
        designState.Changed();
        RcParams.SetIds(m, RcParams.CombosUlt, u);
        RcParams.SetIds(m, RcParams.CombosServ, s);
        Close();
    }
}
