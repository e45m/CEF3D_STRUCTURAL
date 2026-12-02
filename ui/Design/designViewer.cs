using System.Drawing.Drawing2D;
using System.Text;
namespace CEF;

// Reinforcement detail (despiece) viewer: pan with the left mouse button, zoom with the wheel, DXF and CSV export.
public class designViewer : Form
{
    sealed class Canvas : Panel
    {
        public RcDrawing Dwg;
        double scale = 1, ox, oy;
        bool drag; Point last;
        readonly Dictionary<int, Font> fonts = new Dictionary<int, Font>();

        public Canvas()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
            Dock = DockStyle.Fill;
            ResizeRedraw = true;
            MouseWheel += OnWheel;
            MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) { drag = true; last = e.Location; Focus(); } };
            MouseUp += (s, e) => { drag = false; };
            MouseMove += (s, e) =>
            {
                if (!drag) return;
                ox += e.X - last.X; oy += e.Y - last.Y; last = e.Location; Invalidate();
            };
            MouseDoubleClick += (s, e) => Fit();
            MouseEnter += (s, e) => Focus();
        }

        public void Fit()
        {
            double x0, y0, x1, y1;
            if (Dwg == null || !Dwg.Bounds(out x0, out y0, out x1, out y1)) return;
            double w = Math.Max(x1 - x0, 1e-6), h = Math.Max(y1 - y0, 1e-6);
            double sw = Math.Max(ClientSize.Width - 20, 50) / w, sh = Math.Max(ClientSize.Height - 20, 50) / h;
            scale = Math.Min(sw, sh);
            ox = (ClientSize.Width - w * scale) / 2.0 - x0 * scale;
            oy = (ClientSize.Height + h * scale) / 2.0 + y0 * scale;
            Invalidate();
        }

        void OnWheel(object sender, MouseEventArgs e)
        {
            double k = e.Delta > 0 ? 1.2 : 1.0 / 1.2;
            ox = e.X - (e.X - ox) * k;
            oy = e.Y - (e.Y - oy) * k;
            scale *= k;
            Invalidate();
        }

        PointF P(double x, double y) { return new PointF((float)(x * scale + ox), (float)(-y * scale + oy)); }

        Font FontFor(double hPx)
        {
            int k = Math.Max(4, (int)Math.Round(hPx / 0.72));
            Font f;
            if (!fonts.TryGetValue(k, out f)) { f = new Font("Arial", k, FontStyle.Regular, GraphicsUnit.Pixel); fonts[k] = f; }
            return f;
        }

        protected override void OnPaint(PaintEventArgs pe)
        {
            base.OnPaint(pe);
            if (Dwg == null) return;
            var g = pe.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var pens = new Pen[7]; var brushes = new Brush[7];
            for (int i = 0; i < 7; i++)
            {
                var c = RcLayers.ColorOf((RcLayer)i, false);
                pens[i] = new Pen(c, 1f);
                if (RcLayers.Dashed[i]) pens[i].DashStyle = DashStyle.Dash;
                brushes[i] = new SolidBrush(Color.FromArgb(70, c));
            }
            var sf = new StringFormat { LineAlignment = StringAlignment.Center };
            foreach (var e in Dwg.Ents)
            {
                int li = (int)e.Layer;
                if (e.K == 'l') g.DrawLine(pens[li], P(e.A.X, e.A.Y), P(e.B.X, e.B.Y));
                else if (e.K == 'c')
                {
                    float r = (float)(e.R * scale); var c0 = P(e.A.X, e.A.Y);
                    if (e.Fill) g.FillEllipse(new SolidBrush(pens[li].Color), c0.X - r, c0.Y - r, 2 * r, 2 * r);
                    else g.DrawEllipse(pens[li], c0.X - r, c0.Y - r, 2 * r, 2 * r);
                }
                else if (e.K == 'p')
                {
                    if (e.Pts == null || e.Pts.Count < 2) continue;
                    var pts = new PointF[e.Pts.Count];
                    for (int i = 0; i < pts.Length; i++) pts[i] = P(e.Pts[i].X, e.Pts[i].Y);
                    if (e.Closed)
                    {
                        if (e.Fill) g.FillPolygon(brushes[li], pts);
                        g.DrawPolygon(pens[li], pts);
                    }
                    else g.DrawLines(pens[li], pts);
                }
                else if (e.K == 't')
                {
                    double hp = e.R * scale;
                    if (hp < 4) continue;
                    sf.Alignment = e.Ha == 'l' ? StringAlignment.Near : (e.Ha == 'r' ? StringAlignment.Far : StringAlignment.Center);
                    var p = P(e.A.X, e.A.Y);
                    using (var b = new SolidBrush(pens[li].Color)) g.DrawString(e.S, FontFor(hp), b, p, sf);
                }
            }
            foreach (var p in pens) p.Dispose();
            foreach (var b in brushes) b.Dispose();
            sf.Dispose();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) foreach (var f in fonts.Values) f.Dispose();
            base.Dispose(disposing);
        }
    }

    readonly Canvas canvas = new Canvas();
    readonly RcDetailResult detail;
    readonly RcDrawing full;

    public designViewer(RcDetailResult d)
    {
        detail = d;
        full = RcDetail.WithSchedule(d);
        Text = DT.T("Reinforcement detail - ", "Despiece - ") + d.Title;
        dlgStyle.applyForm(this, true);
        FormBorderStyle = FormBorderStyle.Sizable;
        ClientSize = new Size(1000, 700);
        var bar = dlgStyle.actionBar();
        var bFit = dlgStyle.button(DT.T("Fit", "Ajustar"), 8, 6, 80);
        var bDxf = dlgStyle.button(DT.T("Export DXF", "Exportar DXF"), 96, 6, 110);
        var bCsv = dlgStyle.button(DT.T("Bar schedule CSV", "Cuadro de hierros CSV"), 214, 6, 150);
        var lb = new Label { Left = 376, Top = 11, Width = 600, Text = DT.T("Wheel: zoom - drag: pan - double click: fit", "Rueda: zoom - arrastrar: desplazar - doble clic: ajustar"), AutoEllipsis = true };
        bFit.Click += (_, _) => canvas.Fit();
        bDxf.Click += (_, _) => ExportDxf();
        bCsv.Click += (_, _) => ExportCsv();
        bar.Controls.Add(bFit); bar.Controls.Add(bDxf); bar.Controls.Add(bCsv); bar.Controls.Add(lb);
        canvas.Dwg = full;
        Controls.Add(canvas);
        Controls.Add(bar);
        Shown += (_, _) => canvas.Fit();
    }

    static string Safe(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '_');
    }

    void ExportDxf()
    {
        using var dlg = new SaveFileDialog { Filter = "DXF (*.dxf)|*.dxf", FileName = Safe(detail.Title) + ".dxf" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        File.WriteAllText(dlg.FileName, full.ToDxf(), Encoding.ASCII);
    }

    void ExportCsv()
    {
        using var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = Safe(detail.Title) + "_hierros.csv" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        File.WriteAllText(dlg.FileName, RcDetail.ScheduleCsv(detail), new UTF8Encoding(false));
    }
}
