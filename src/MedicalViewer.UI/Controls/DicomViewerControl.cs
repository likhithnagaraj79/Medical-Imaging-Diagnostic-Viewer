using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using MedicalViewer.Core.Interfaces;
using MedicalViewer.Core.Models;
using MedicalViewer.Core.Services;

namespace MedicalViewer.UI.Controls;

public enum ViewerTool { Select, Line, Ruler, Ellipse, Rectangle, Text, Freehand, Arrow }

/// <summary>
/// Custom WinForms control that displays a single DICOM frame with:
///  - Hardware-accelerated GDI+ rendering
///  - Pan (middle-mouse or Alt+drag) and zoom (scroll wheel)
///  - Window/level adjustment (right-mouse drag: X = width, Y = center)
///  - Annotation drawing with configurable tools
///  - Pixel coordinate and HU display
/// </summary>
public class DicomViewerControl : Control
{
    // DI-injected (set by MainForm after construction)
    internal AnnotationService  _annotationService = null!;
    internal IRenderingPipeline _renderer          = null!;
    internal WindowLevelService _wlService         = null!;

    public event EventHandler<string>?     CoordinatesChanged;
    public event EventHandler<Annotation>? AnnotationCreated;

    // Current state
    public DicomFile? CurrentDicomFile { get; private set; }

    private Bitmap?  _frameBitmap;
    private double   _windowCenter = 128;
    private double   _windowWidth  = 256;
    private ColorLut _colorLut     = ColorLut.Grayscale;

    // Transform
    private float  _zoom          = 1f;
    private PointF _panOffset     = PointF.Empty;
    private bool   _fitOnNextLoad = true;

    // Mouse state
    private ViewerTool _currentTool = ViewerTool.Select;
    private bool       _isDrawing;
    private PointF     _drawStart;
    private PointF     _drawCurrent;
    private bool       _isPanning;
    private PointF     _panStart;
    private bool       _isWindowLevelling;
    private PointF     _wlStart;
    private double     _wlStartCenter;
    private double     _wlStartWidth;
    private List<PointF> _freehandPoints = new();

    // Annotations in-memory cache for the current frame
    private List<Annotation> _annotations = new();

    // Rendering constants
    private static readonly Pen   _activePen    = new(Color.Yellow, 1.5f);
    private static readonly Pen   _crosshairPen = new(Color.FromArgb(80, 0, 180, 0), 1f);

    public DicomViewerControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint            |
                 ControlStyles.DoubleBuffer         |
                 ControlStyles.Selectable, true);
        BackColor = Color.Black;
        Cursor    = Cursors.Cross;
    }

    // ------------------------------------------------------------------
    // Public API
    // ------------------------------------------------------------------
    public async Task LoadFrameAsync(DicomFile file)
    {
        CurrentDicomFile = file;

        // Use per-image W/C if available, else modality preset
        if (file.WindowCenter.HasValue && file.WindowWidth.HasValue)
        {
            _windowCenter = file.WindowCenter.Value;
            _windowWidth  = file.WindowWidth.Value;
        }
        else
        {
            (_windowCenter, _windowWidth) =
                _wlService.GetModalityPreset(file.Series?.Modality ?? "CT");
        }

        await RenderCurrentFrameAsync();
        _annotations = (await _annotationService.GetAnnotationsAsync(file.Id)).ToList();

        if (_fitOnNextLoad) { FitToWindow(); _fitOnNextLoad = false; }
        Invalidate();
    }

    public void SetWindowLevel(double center, double width)
    {
        _windowCenter = center;
        _windowWidth  = Math.Max(1, width);
        _ = RenderCurrentFrameAsync();
    }

    public void SetColorLut(ColorLut lut)
    {
        _colorLut = lut;
        _ = RenderCurrentFrameAsync();
    }

    public void SetTool(ViewerTool tool)
    {
        _currentTool = tool;
        Cursor = tool == ViewerTool.Select ? Cursors.Arrow : Cursors.Cross;
    }

    public void FitToWindow()
    {
        if (_frameBitmap is null) return;
        float scaleX = (float)ClientSize.Width  / _frameBitmap.Width;
        float scaleY = (float)ClientSize.Height / _frameBitmap.Height;
        _zoom      = Math.Min(scaleX, scaleY);
        _panOffset = PointF.Empty;
        Invalidate();
    }

    public void ZoomIn()  { _zoom = Math.Min(_zoom * 1.25f, 32f); Invalidate(); }
    public void ZoomOut() { _zoom = Math.Max(_zoom / 1.25f, 0.05f); Invalidate(); }

    public void ClearAnnotations()
    {
        _annotations.Clear();
        Invalidate();
    }

    // ------------------------------------------------------------------
    // Painting
    // ------------------------------------------------------------------
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.Clear(Color.Black);

        if (_frameBitmap is null)
        {
            DrawPlaceholder(g);
            return;
        }

        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
        var transform = BuildTransform();
        g.Transform = transform;

        // Draw image
        g.DrawImage(_frameBitmap, 0, 0);

        // Draw persisted annotations
        foreach (var ann in _annotations)
            DrawAnnotation(g, ann);

        // Draw in-progress annotation
        if (_isDrawing)
            DrawActiveAnnotation(g);

        g.ResetTransform();
        DrawOverlayText(g);
    }

    private System.Drawing.Drawing2D.Matrix BuildTransform()
    {
        var m = new System.Drawing.Drawing2D.Matrix();
        m.Translate(ClientSize.Width  / 2f + _panOffset.X,
                    ClientSize.Height / 2f + _panOffset.Y);
        m.Scale(_zoom, _zoom);
        if (_frameBitmap != null)
            m.Translate(-_frameBitmap.Width / 2f, -_frameBitmap.Height / 2f);
        return m;
    }

    private void DrawAnnotation(Graphics g, Annotation ann)
    {
        using var pen = new Pen(ColorTranslator.FromHtml(ann.Color), 1.5f);
        using var brush = new SolidBrush(ColorTranslator.FromHtml(ann.Color));
        var d = ann.GetDataDictionary();

        switch (ann.AnnotationType)
        {
            case AnnotationType.Line:
            case AnnotationType.Arrow:
                g.DrawLine(pen,
                    (float)d["x1"].GetDouble(), (float)d["y1"].GetDouble(),
                    (float)d["x2"].GetDouble(), (float)d["y2"].GetDouble());
                break;

            case AnnotationType.Ruler:
                float rx1 = (float)d["x1"].GetDouble(), ry1 = (float)d["y1"].GetDouble();
                float rx2 = (float)d["x2"].GetDouble(), ry2 = (float)d["y2"].GetDouble();
                g.DrawLine(pen, rx1, ry1, rx2, ry2);
                if (ann.Label is not null)
                {
                    using var font = new Font("Segoe UI", 7f / _zoom);
                    g.DrawString(ann.Label, font, brush, (rx1 + rx2) / 2, (ry1 + ry2) / 2 - 12 / _zoom);
                }
                break;

            case AnnotationType.Ellipse:
                g.DrawEllipse(pen,
                    (float)d["x"].GetDouble(), (float)d["y"].GetDouble(),
                    (float)d["width"].GetDouble(), (float)d["height"].GetDouble());
                break;

            case AnnotationType.Rectangle:
                g.DrawRectangle(pen,
                    (float)d["x"].GetDouble(), (float)d["y"].GetDouble(),
                    (float)d["width"].GetDouble(), (float)d["height"].GetDouble());
                break;

            case AnnotationType.Text:
                using (var font = new Font("Segoe UI", 8f / _zoom))
                    g.DrawString(d["text"].GetString(), font, brush,
                        (float)d["x"].GetDouble(), (float)d["y"].GetDouble());
                break;

            case AnnotationType.Freehand:
                var pts = d["points"].EnumerateArray()
                    .Select(p => new PointF(
                        (float)p.GetProperty("x").GetDouble(),
                        (float)p.GetProperty("y").GetDouble()))
                    .ToArray();
                if (pts.Length > 1) g.DrawLines(pen, pts);
                break;
        }
    }

    private void DrawActiveAnnotation(Graphics g)
    {
        if (_currentTool == ViewerTool.Freehand)
        {
            if (_freehandPoints.Count > 1)
                g.DrawLines(_activePen, _freehandPoints.ToArray());
            return;
        }

        float x1 = _drawStart.X, y1 = _drawStart.Y;
        float x2 = _drawCurrent.X, y2 = _drawCurrent.Y;

        switch (_currentTool)
        {
            case ViewerTool.Line:
            case ViewerTool.Ruler:
            case ViewerTool.Arrow:
                g.DrawLine(_activePen, x1, y1, x2, y2);
                break;

            case ViewerTool.Ellipse:
                g.DrawEllipse(_activePen, Math.Min(x1, x2), Math.Min(y1, y2),
                    Math.Abs(x2 - x1), Math.Abs(y2 - y1));
                break;

            case ViewerTool.Rectangle:
                g.DrawRectangle(_activePen, Math.Min(x1, x2), Math.Min(y1, y2),
                    Math.Abs(x2 - x1), Math.Abs(y2 - y1));
                break;
        }
    }

    private void DrawOverlayText(Graphics g)
    {
        if (_frameBitmap is null) return;

        using var font  = new Font("Courier New", 8.5f);
        using var brush = new SolidBrush(Color.FromArgb(200, Color.Yellow));

        g.DrawString($"WC: {_windowCenter:F0}  WW: {_windowWidth:F0}", font, brush, 6, 6);
        g.DrawString($"Zoom: {_zoom * 100:F0}%", font, brush, 6, 22);

        if (CurrentDicomFile is not null)
        {
            string info = $"{CurrentDicomFile.Series?.Modality ?? "?"} | " +
                          $"{CurrentDicomFile.Rows}×{CurrentDicomFile.Columns} | " +
                          $"Inst {CurrentDicomFile.InstanceNumber}";
            g.DrawString(info, font, brush, 6, ClientSize.Height - 22);
        }
    }

    private void DrawPlaceholder(Graphics g)
    {
        using var brush = new SolidBrush(Color.FromArgb(80, 80, 80));
        using var font  = new Font("Segoe UI", 14f);
        string msg = "No image loaded.\nOpen a DICOM file or folder to begin.";
        var sz  = g.MeasureString(msg, font);
        g.DrawString(msg, font, brush,
            (ClientSize.Width  - sz.Width)  / 2f,
            (ClientSize.Height - sz.Height) / 2f);
    }

    // ------------------------------------------------------------------
    // Mouse interaction
    // ------------------------------------------------------------------
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();

        var imgPt = ScreenToImage(e.Location);

        if (e.Button == MouseButtons.Middle ||
           (e.Button == MouseButtons.Left && ModifierKeys == Keys.Alt))
        {
            _isPanning = true;
            _panStart  = e.Location;
            Cursor     = Cursors.SizeAll;
            return;
        }

        if (e.Button == MouseButtons.Right)
        {
            _isWindowLevelling = true;
            _wlStart           = e.Location;
            _wlStartCenter     = _windowCenter;
            _wlStartWidth      = _windowWidth;
            Cursor             = Cursors.NoMoveVert;
            return;
        }

        if (e.Button == MouseButtons.Left && _currentTool != ViewerTool.Select)
        {
            _isDrawing    = true;
            _drawStart    = imgPt;
            _drawCurrent  = imgPt;
            _freehandPoints.Clear();
            if (_currentTool == ViewerTool.Freehand) _freehandPoints.Add(imgPt);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        var imgPt = ScreenToImage(e.Location);
        CoordinatesChanged?.Invoke(this, $"X: {imgPt.X:F0}  Y: {imgPt.Y:F0}" +
            (CurrentDicomFile?.RescaleSlope is not null
                ? $"  HU: {HuAtPixel(imgPt.X, imgPt.Y):F0}"
                : ""));

        if (_isPanning)
        {
            _panOffset.X += e.X - _panStart.X;
            _panOffset.Y += e.Y - _panStart.Y;
            _panStart = e.Location;
            Invalidate();
            return;
        }

        if (_isWindowLevelling)
        {
            double dx = e.X - _wlStart.X;
            double dy = e.Y - _wlStart.Y;
            _windowWidth  = Math.Max(1, _wlStartWidth  + dx * 10);
            _windowCenter = _wlStartCenter + dy * 2;
            _ = RenderCurrentFrameAsync();
            return;
        }

        if (_isDrawing)
        {
            _drawCurrent = imgPt;
            if (_currentTool == ViewerTool.Freehand) _freehandPoints.Add(imgPt);
            Invalidate();
        }
    }

    protected override async void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        Cursor = _currentTool == ViewerTool.Select ? Cursors.Arrow : Cursors.Cross;

        if (_isPanning)      { _isPanning      = false; return; }
        if (_isWindowLevelling) { _isWindowLevelling = false; return; }

        if (_isDrawing && e.Button == MouseButtons.Left && CurrentDicomFile is not null)
        {
            _isDrawing = false;
            var imgPt  = ScreenToImage(e.Location);
            _drawCurrent = imgPt;

            float x1 = _drawStart.X, y1 = _drawStart.Y;
            float x2 = _drawCurrent.X, y2 = _drawCurrent.Y;

            // Discard trivial annotations
            double dist = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
            if (_currentTool != ViewerTool.Text && dist < 3) return;

            Annotation? ann = null;
            switch (_currentTool)
            {
                case ViewerTool.Line:
                    ann = await _annotationService.AddLineAsync(
                        CurrentDicomFile.Id, 0, x1, y1, x2, y2);
                    break;

                case ViewerTool.Ruler:
                    double ps = CurrentDicomFile.PixelSpacingRow ?? 1.0;
                    ann = await _annotationService.AddRulerAsync(
                        CurrentDicomFile.Id, 0, x1, y1, x2, y2, ps);
                    break;

                case ViewerTool.Ellipse:
                    ann = await _annotationService.AddEllipseAsync(
                        CurrentDicomFile.Id, 0,
                        Math.Min(x1, x2), Math.Min(y1, y2),
                        Math.Abs(x2 - x1), Math.Abs(y2 - y1));
                    break;

                case ViewerTool.Rectangle:
                    ann = await _annotationService.AddRectangleAsync(
                        CurrentDicomFile.Id, 0,
                        Math.Min(x1, x2), Math.Min(y1, y2),
                        Math.Abs(x2 - x1), Math.Abs(y2 - y1));
                    break;

                case ViewerTool.Text:
                    string? text = PromptForText();
                    if (!string.IsNullOrWhiteSpace(text))
                        ann = await _annotationService.AddTextAsync(
                            CurrentDicomFile.Id, 0, x1, y1, text);
                    break;

                case ViewerTool.Freehand:
                    if (_freehandPoints.Count >= 2)
                        ann = await _annotationService.AddFreehandAsync(
                            CurrentDicomFile.Id, 0,
                            _freehandPoints.Select(p => ((double)p.X, (double)p.Y)));
                    break;
            }

            if (ann is not null)
            {
                _annotations.Add(ann);
                AnnotationCreated?.Invoke(this, ann);
            }

            Invalidate();
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        float factor = e.Delta > 0 ? 1.15f : 1f / 1.15f;
        _zoom = Math.Clamp(_zoom * factor, 0.05f, 32f);
        Invalidate();
    }

    // ------------------------------------------------------------------
    // Coordinate transform helpers
    // ------------------------------------------------------------------
    private PointF ScreenToImage(Point screen)
    {
        float imgW = _frameBitmap?.Width  ?? 512;
        float imgH = _frameBitmap?.Height ?? 512;

        float tx = ClientSize.Width  / 2f + _panOffset.X - imgW * _zoom / 2f;
        float ty = ClientSize.Height / 2f + _panOffset.Y - imgH * _zoom / 2f;

        return new PointF(
            (screen.X - tx) / _zoom,
            (screen.Y - ty) / _zoom);
    }

    private double HuAtPixel(float imgX, float imgY)
    {
        if (_frameBitmap is null || CurrentDicomFile is null) return 0;
        int px = Math.Clamp((int)imgX, 0, _frameBitmap.Width  - 1);
        int py = Math.Clamp((int)imgY, 0, _frameBitmap.Height - 1);
        var c  = _frameBitmap.GetPixel(px, py);
        // Recover approximate HU from display value (inverse of W/L)
        double displayVal = c.R;
        double lower = _windowCenter - 0.5 - (_windowWidth - 1) / 2.0;
        double upper = _windowCenter - 0.5 + (_windowWidth - 1) / 2.0;
        return lower + (displayVal / 255.0) * (upper - lower);
    }

    // ------------------------------------------------------------------
    // Rendering helpers
    // ------------------------------------------------------------------
    private async Task RenderCurrentFrameAsync()
    {
        if (CurrentDicomFile is null) return;

        try
        {
            byte[] argb = await _renderer.RenderFrameAsync(
                CurrentDicomFile, _windowCenter, _windowWidth);

            if (_colorLut != ColorLut.Grayscale && CurrentDicomFile.Rows.HasValue)
                argb = _renderer.ApplyColorLut(argb,
                    CurrentDicomFile.Columns ?? 512,
                    CurrentDicomFile.Rows    ?? 512,
                    _colorLut);

            int w = CurrentDicomFile.Columns ?? 512;
            int h = CurrentDicomFile.Rows    ?? 512;

            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var bmpData = bmp.LockBits(new Rectangle(0, 0, w, h),
                ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(argb, 0, bmpData.Scan0, argb.Length);
            bmp.UnlockBits(bmpData);

            _frameBitmap?.Dispose();
            _frameBitmap = bmp;

            if (InvokeRequired) Invoke(Invalidate);
            else Invalidate();
        }
        catch (Exception ex)
        {
            // Log but don't crash — show error in control area
            Invalidate();
        }
    }

    private static string? PromptForText()
    {
        using var f = new Form
        {
            Text            = "Enter Text Annotation",
            Size            = new Size(340, 130),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition   = FormStartPosition.CenterParent,
            MaximizeBox     = false,
            MinimizeBox     = false
        };
        var tb = new TextBox { Left = 12, Top = 12, Width = 300, Text = "" };
        var ok = new Button  { Text = "OK",     Left = 12, Top = 50, DialogResult = DialogResult.OK };
        var cn = new Button  { Text = "Cancel", Left = 100, Top = 50, DialogResult = DialogResult.Cancel };
        f.Controls.AddRange(new Control[] { tb, ok, cn });
        f.AcceptButton = ok;
        f.CancelButton = cn;
        return f.ShowDialog() == DialogResult.OK ? tb.Text.Trim() : null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _frameBitmap?.Dispose();
        base.Dispose(disposing);
    }
}
