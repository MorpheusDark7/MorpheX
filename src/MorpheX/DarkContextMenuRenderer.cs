using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using MorpheX.Services;

namespace MorpheX;

// Draw both the main strip and nested menus with the same app theme.
internal sealed class TrayRenderer : ToolStripProfessionalRenderer, IDisposable
{
    private readonly Font _icons = new("Segoe MDL2 Assets", 11);
    private static Color Surface => SystemInformation.HighContrast ? SystemColors.Menu :
        ThemeService.IsLight ? Color.FromArgb(250, 250, 251) : Color.FromArgb(32, 32, 34);
    private static Color Ink => SystemInformation.HighContrast ? SystemColors.MenuText :
        ThemeService.IsLight ? Color.FromArgb(30, 30, 32) : Color.WhiteSmoke;
    private static Color Line => ThemeService.IsLight ? Color.Gainsboro : Color.FromArgb(65, 65, 68);
    private static Color Text(ToolStripItem item) => SystemInformation.HighContrast && item.Selected
        ? SystemColors.HighlightText : item.Enabled || item.Name == "Header" ? Ink : SystemColors.GrayText;

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Surface);
    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(Line);
        e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var item = e.Item;
        if (item.Selected && item.Enabled)
        {
            var color = SystemInformation.HighContrast ? SystemColors.Highlight :
                ThemeService.IsLight ? Color.FromArgb(228, 237, 244) : Color.FromArgb(55, 63, 70);
            using var brush = new SolidBrush(color);
            using var path = new GraphicsPath();
            int right = item.Width - 15, bottom = item.Height - 11;
            path.AddArc(5, 1, 10, 10, 180, 90);
            path.AddArc(right, 1, 10, 10, 270, 90);
            path.AddArc(right, bottom, 10, 10, 0, 90);
            path.AddArc(5, bottom, 10, 10, 90, 90);
            path.CloseFigure();
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.FillPath(brush, path);
        }
        if (item.Tag is string glyph)
        {
            int width = (int)(32 * e.Graphics.DpiX / 96);
            TextRenderer.DrawText(e.Graphics, glyph, _icons, new Rectangle(2, 0, width, item.Height), Text(item),
                TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        // Align labels with the icon column, including the non-interactive title.
        var bounds = new Rectangle(e.TextRectangle.X, 0, e.Item.Width - e.TextRectangle.X - 12, e.Item.Height);
        TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, bounds, Text(e.Item),
            TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
            TextFormatFlags.EndEllipsis | TextFormatFlags.HidePrefix);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using var pen = new Pen(Line);
        e.Graphics.DrawLine(pen, 14, e.Item.Height / 2, e.Item.Width - 14, e.Item.Height / 2);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Ink;
        base.OnRenderArrow(e);
    }

    public void Dispose() => _icons.Dispose();
}
