using System.Windows;
using System.Windows.Controls;
using Size = System.Windows.Size;

namespace MorpheX;

// Size the previews to the actual viewport, including any visible scrollbar.
public sealed class WallpaperPanel : WrapPanel
{
    protected override Size MeasureOverride(Size constraint)
    {
        const double gap = 16;
        if (double.IsFinite(constraint.Width))
        {
            int columns = Math.Max(1, (int)(constraint.Width / 264));
            ItemWidth = Math.Floor(constraint.Width / columns);
            ItemHeight = Math.Round(Math.Max(0, ItemWidth - gap) * 9 / 16) + 54 + gap;
        }
        return base.MeasureOverride(constraint);
    }
}
