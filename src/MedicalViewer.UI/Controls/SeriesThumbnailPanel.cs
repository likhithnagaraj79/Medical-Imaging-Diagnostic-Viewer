using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using MedicalViewer.Core.Interfaces;
using MedicalViewer.Core.Models;

namespace MedicalViewer.UI.Controls;

/// <summary>
/// Left sidebar that renders a scrollable column of DICOM frame thumbnails.
/// Clicking a thumbnail raises <see cref="ThumbnailClicked"/> with the 0-based index.
/// Thumbnails are generated asynchronously to keep the UI responsive.
/// </summary>
public class SeriesThumbnailPanel : ScrollableControl
{
    public event EventHandler<int>? ThumbnailClicked;

    private const int ThumbSize    = 120;
    private const int ThumbPadding = 6;
    private const int ItemHeight   = ThumbSize + ThumbPadding * 2 + 16;

    private List<ThumbnailItem> _items = new();
    private int _selectedIndex = -1;

    public SeriesThumbnailPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint            |
                 ControlStyles.DoubleBuffer, true);
        BackColor  = Color.FromArgb(30, 30, 30);
        AutoScroll = true;
    }

    public async Task LoadSeriesAsync(IReadOnlyList<DicomFile> frames, IRenderingPipeline renderer)
    {
        _items.Clear();
        _selectedIndex = -1;

        // Pre-populate with placeholders so the list appears immediately
        foreach (var f in frames)
            _items.Add(new ThumbnailItem { DicomFile = f, Bitmap = null });

        AutoScrollMinSize = new Size(0, _items.Count * ItemHeight);
        Invalidate();

        // Generate thumbnails in background, one at a time (avoids flooding memory)
        for (int i = 0; i < frames.Count; i++)
        {
            int idx = i;
            try
            {
                byte[] thumbBytes = await renderer.RenderThumbnailAsync(frames[idx], ThumbSize);
                var bmp = ArgbToBitmap(thumbBytes, ThumbSize, ThumbSize);
                _items[idx] = new ThumbnailItem { DicomFile = frames[idx], Bitmap = bmp };
                if (InvokeRequired) Invoke(Invalidate);
                else Invalidate();
            }
            catch { /* leave placeholder */ }
        }
    }

    public void SelectThumbnail(int index)
    {
        _selectedIndex = index;
        EnsureVisible(index);
        Invalidate();
    }

    // ------------------------------------------------------------------
    // Painting
    // ------------------------------------------------------------------
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;

        int scrollY = AutoScrollPosition.Y;
        int startIndex = Math.Max(0, (-scrollY) / ItemHeight);
        int endIndex   = Math.Min(_items.Count - 1, startIndex + ClientSize.Height / ItemHeight + 2);

        for (int i = startIndex; i <= endIndex; i++)
        {
            int y = i * ItemHeight + scrollY;
            DrawThumbnail(g, _items[i], i, y);
        }
    }

    private void DrawThumbnail(Graphics g, ThumbnailItem item, int index, int yTop)
    {
        bool selected = index == _selectedIndex;

        // Background
        var bgColor = selected ? Color.FromArgb(0, 122, 204) : Color.FromArgb(45, 45, 48);
        using var bgBrush = new SolidBrush(bgColor);
        g.FillRectangle(bgBrush, 0, yTop, ClientSize.Width, ItemHeight);

        int imgX = (ClientSize.Width - ThumbSize) / 2;
        int imgY = yTop + ThumbPadding;

        if (item.Bitmap is not null)
            g.DrawImage(item.Bitmap, imgX, imgY, ThumbSize, ThumbSize);
        else
        {
            // Placeholder
            using var placeholderBrush = new SolidBrush(Color.FromArgb(60, 60, 60));
            g.FillRectangle(placeholderBrush, imgX, imgY, ThumbSize, ThumbSize);
            using var font = new Font("Segoe UI", 7f);
            g.DrawString("Loading…", font, Brushes.Gray, imgX + 2, imgY + ThumbSize / 2 - 6);
        }

        // Instance number label
        string label = $"#{item.DicomFile.InstanceNumber ?? (index + 1)}";
        using var labelFont  = new Font("Segoe UI", 7.5f);
        using var labelBrush = new SolidBrush(selected ? Color.White : Color.FromArgb(180, 180, 180));
        var labelSize = g.MeasureString(label, labelFont);
        g.DrawString(label, labelFont, labelBrush,
            (ClientSize.Width - labelSize.Width) / 2,
            imgY + ThumbSize + 2);
    }

    // ------------------------------------------------------------------
    // Mouse
    // ------------------------------------------------------------------
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int y = e.Y - AutoScrollPosition.Y;
        int index = y / ItemHeight;
        if (index >= 0 && index < _items.Count)
        {
            _selectedIndex = index;
            Invalidate();
            ThumbnailClicked?.Invoke(this, index);
        }
    }

    private void EnsureVisible(int index)
    {
        int itemTop    = index * ItemHeight;
        int itemBottom = itemTop + ItemHeight;
        int scrollY    = -AutoScrollPosition.Y;

        if (itemTop < scrollY)
            AutoScrollPosition = new Point(0, itemTop);
        else if (itemBottom > scrollY + ClientSize.Height)
            AutoScrollPosition = new Point(0, itemBottom - ClientSize.Height);
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------
    private static Bitmap ArgbToBitmap(byte[] argb, int w, int h)
    {
        var bmp     = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var bmpData = bmp.LockBits(new Rectangle(0, 0, w, h),
            ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(argb, 0, bmpData.Scan0, Math.Min(argb.Length, bmpData.Stride * h));
        bmp.UnlockBits(bmpData);
        return bmp;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            foreach (var item in _items)
                item.Bitmap?.Dispose();
        base.Dispose(disposing);
    }

    private class ThumbnailItem
    {
        public required DicomFile DicomFile { get; init; }
        public Bitmap?   Bitmap   { get; set; }
    }
}
