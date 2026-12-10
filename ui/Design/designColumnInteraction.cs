using System.Drawing.Drawing2D;
namespace CEF;

// P-M interaction diagrams of a design column: phiPn - phiMn about each local axis and the biaxial contour at a chosen axial load.
// Built only from the persisted data of the result.
public class designColumnInteraction : Form
{
    sealed class Plot : Panel
    {
        public Action<Graphics, Rectangle> DrawFn;
        public Plot() { DoubleBuffered = true; BackColor = Color.White; Dock = DockStyle.Fill; ResizeRedraw = true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (DrawFn != null) DrawFn(e.Graphics, new Rectangle(52, 28, Math.Max(40, Width - 52 - 14), Math.Max(40, Height - 28 - 40)));
        }
    }

    readonly RcInteractionData data;
    readonly TextBox tbP, tbInfo;
    readonly Plot pY, pZ, pC;
    double pCut;

    public designColumnInteraction(RcElementResult col)
    {
        data = RcInteractionData.Build(col);
        Text = I18n.T("Interaction diagram") + " - " + (col != null ? col.Label : "");
        dlgStyle.applyForm(this, true);
        FormBorderStyle = FormBorderStyle.Sizable;
        ClientSize = new Size(1100, 560);

        var bar = dlgStyle.actionBar();
        dlgStyle.label(bar, "P [kN]", 8, 12, 50);
        tbP = dlgStyle.editableTextBox(bar, 62, 10, 90);
        var bGov = dlgStyle.button(I18n.T("Governing demand"), 160, 6, 140);
        var bSet = dlgStyle.button(I18n.T("Apply"), 308, 6, 80, true);
        bGov.Click += (_, _) => { if (data != null && data.Governing != null) { tbP.Text = DsgUi.Str(data.Governing.P); Apply(); } };
        bSet.Click += (_, _) => Apply();
        bar.Controls.Add(bGov); bar.Controls.Add(bSet);
        tbInfo = new TextBox { Left = 400, Top = 4, Width = 680, Height = 70, Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Color.FromArgb(243, 243, 243), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
        bar.Controls.Add(tbInfo);

        var tl = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
        for (int i = 0; i < 3; i++) tl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        pY = new Plot(); pZ = new Plot(); pC = new Plot();
        tl.Controls.Add(pY, 0, 0); tl.Controls.Add(pZ, 1, 0); tl.Controls.Add(pC, 2, 0);
        Controls.Add(tl);
        Controls.Add(bar);

        if (data == null)
        {
            tbInfo.Text = I18n.T("This column has no stored interaction data.");
            return;
        }
        pY.DrawFn = (g, r) => DrawCurve(g, r, data.CY, true);
        pZ.DrawFn = (g, r) => DrawCurve(g, r, data.CZ, false);
        pC.DrawFn = DrawContour;
        pCut = data.Governing != null ? data.Governing.P : 0.0;
        tbP.Text = DsgUi.Str(pCut);
        Info();
    }

    void Apply()
    {
        if (data == null) return;
        pCut = DsgUi.Num(tbP, pCut);
        Info();
        pC.Invalidate();
    }

    void Info()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(data.CodeName + "   b = " + RcFmt.N(data.B, 0) + ", h = " + RcFmt.N(data.H, 0) + " mm   f'c = " + RcFmt.N(data.Fc, 1) + ", fy = " + RcFmt.N(data.Fy, 0) + " MPa   " + data.Nb + "x" + data.Nh + " " + RcBars.Name(data.Idx));
        sb.AppendLine("phiPn,max: " + RcFmt.N(data.CY.PhiPmax, 0) + " kN   " + I18n.T("load contour exponent ") + RcFmt.N(data.Alpha, 2));
        if (data.Governing != null)
            sb.AppendLine(I18n.T("Governing demand/capacity ratio: ") + RcFmt.N(Math.Min(data.Governing.Ratio, 99.99), 2) + "  [" + data.Governing.Combo + "]  P = " + RcFmt.N(data.Governing.P, 0) + " kN, My = " + RcFmt.N(data.Governing.My, 0) + ", Mz = " + RcFmt.N(data.Governing.Mz, 0) + " kN-m");
        double cy, cz; data.Contour(pCut, out cy, out cz);
        sb.Append(cy < 0 ? I18n.T("The axial load is outside the section capacity.") : "P = " + RcFmt.N(pCut, 0) + " kN: phiMn,y = " + RcFmt.N(cy, 0) + ", phiMn,z = " + RcFmt.N(cz, 0) + " kN-m");
        tbInfo.Text = sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n");
    }

    static Color RatioColor(double r) { return r <= 0.7 ? Color.SeaGreen : (r <= 1.0 ? Color.DarkOrange : Color.Firebrick); }

    static double Nice(double v)
    {
        if (v <= 0) return 1;
        double e = Math.Pow(10, Math.Floor(Math.Log10(v)));
        double f = v / e;
        double n = f <= 1 ? 1 : f <= 2 ? 2 : f <= 5 ? 5 : 10;
        return n * e;
    }

    // Axes with ticks; returns mapping through delegates
    static void Axes(Graphics g, Rectangle r, double x0, double x1, double y0, double y1, string xl, string yl, out Func<double, float> mx, out Func<double, float> my)
    {
        Func<double, float> fx = v => (float)(r.Left + (v - x0) / (x1 - x0) * r.Width);
        Func<double, float> fy = v => (float)(r.Bottom - (v - y0) / (y1 - y0) * r.Height);
        mx = fx; my = fy;
        using var pen = new Pen(Color.Gainsboro); using var ax = new Pen(Color.Gray); using var br = new SolidBrush(Color.DimGray);
        using var font = new Font("Segoe UI", 8f);
        double sx = Nice((x1 - x0) / 5.0), sy = Nice((y1 - y0) / 6.0);
        for (double v = Math.Ceiling(x0 / sx) * sx; v <= x1 + 1e-9; v += sx)
        {
            g.DrawLine(pen, fx(v), r.Top, fx(v), r.Bottom);
            g.DrawString(RcFmt.N(v, 0), font, br, fx(v) - 10, r.Bottom + 3);
        }
        for (double v = Math.Ceiling(y0 / sy) * sy; v <= y1 + 1e-9; v += sy)
        {
            g.DrawLine(pen, r.Left, fy(v), r.Right, fy(v));
            g.DrawString(RcFmt.N(v, 0), font, br, 2, fy(v) - 7);
        }
        g.DrawRectangle(ax, r);
        if (x0 < 0 && x1 > 0) g.DrawLine(ax, fx(0), r.Top, fx(0), r.Bottom);
        if (y0 < 0 && y1 > 0) g.DrawLine(ax, r.Left, fy(0), r.Right, fy(0));
        g.DrawString(xl, font, br, r.Left, r.Bottom + 20);
        g.DrawString(yl, font, br, r.Left, 6);
    }

    void DrawCurve(Graphics g, Rectangle r, RcPmCurve c, bool aboutY)
    {
        double mmax = 1, pmax = c.PhiPmax, pmin = c.PhiP[c.PhiP.Length - 1];
        foreach (double m in c.PhiM) mmax = Math.Max(mmax, m);
        foreach (var p in data.Points) { mmax = Math.Max(mmax, Math.Abs(aboutY ? p.My : p.Mz)); pmax = Math.Max(pmax, p.P); pmin = Math.Min(pmin, p.P); }
        mmax *= 1.08; pmax *= 1.05; pmin = Math.Min(pmin * 1.05, -pmax * 0.02);
        Func<double, float> mx, my;
        Axes(g, r, 0, mmax, pmin, pmax, aboutY ? "phiMn,y [kN-m]" : "phiMn,z [kN-m]", "phiPn [kN]", out mx, out my);
        var pts = new List<PointF>();
        for (int i = 0; i < c.PhiP.Length; i++) pts.Add(new PointF(mx(c.PhiM[i]), my(c.PhiP[i])));
        using (var pen = new Pen(Color.SteelBlue, 2f)) if (pts.Count > 1) g.DrawLines(pen, pts.ToArray());
        foreach (var p in data.Points)
        {
            using var b = new SolidBrush(RatioColor(p.Ratio));
            float x = mx(Math.Abs(aboutY ? p.My : p.Mz)), y = my(p.P);
            float s = p == data.Governing ? 9f : 5f;
            g.FillEllipse(b, x - s / 2, y - s / 2, s, s);
        }
    }

    void DrawContour(Graphics g, Rectangle r)
    {
        double cy, cz;
        var cont = data.Contour(pCut, out cy, out cz);
        double xm = Math.Max(cy, 1), ym = Math.Max(cz, 1);
        foreach (var p in data.Points) { xm = Math.Max(xm, Math.Abs(p.My)); ym = Math.Max(ym, Math.Abs(p.Mz)); }
        xm *= 1.08; ym *= 1.08;
        Func<double, float> mx, my;
        Axes(g, r, 0, xm, 0, ym, "|My| [kN-m]", "|Mz| [kN-m]", out mx, out my);
        if (cont.Count > 1)
        {
            var pts = new List<PointF>();
            foreach (var q in cont) pts.Add(new PointF(mx(q[0]), my(q[1])));
            using var pen = new Pen(Color.SteelBlue, 2f);
            g.DrawLines(pen, pts.ToArray());
        }
        foreach (var p in data.Points)
        {
            using var b = new SolidBrush(RatioColor(p.Ratio));
            float x = mx(Math.Abs(p.My)), y = my(Math.Abs(p.Mz));
            float s = p == data.Governing ? 9f : 5f;
            g.FillEllipse(b, x - s / 2, y - s / 2, s, s);
        }
    }
}
