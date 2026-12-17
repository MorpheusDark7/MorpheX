using System.Windows;
using System.Windows.Controls.Primitives;
using MorpheX.Core.Models;

namespace MorpheX;

public partial class WallpaperTile : System.Windows.Controls.UserControl
{
    public WallpaperTile() => InitializeComponent();

    private void Favorite_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (DataContext is WallpaperInfo wallpaper)
            ((App)System.Windows.Application.Current).LibraryService.SetFavorite(wallpaper.Id, !wallpaper.IsFavorite);
    }

    private void Menu_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (Parent is FrameworkElement { ContextMenu: { } menu })
        {
            // Both the card and this anchor carry the wallpaper in Tag.
            menu.PlacementTarget = (FrameworkElement)sender;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }
}
