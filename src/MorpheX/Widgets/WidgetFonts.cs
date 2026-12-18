using System.Windows;
using FontFamily = System.Windows.Media.FontFamily;
using MenuItem = System.Windows.Controls.MenuItem;

namespace MorpheX.Widgets;

internal sealed record WidgetFont(int Id, string Name, FontFamily Family);

internal static partial class WidgetFonts
{
    private static readonly Uri FontBase = new("pack://application:,,,/");
    private static readonly FontFamily Bahnschrift = new("Bahnschrift Light, Segoe UI Light, Segoe UI");
    private static readonly FontFamily Segoe = new("Segoe UI Light, Segoe UI");
    private static readonly FontFamily Consolas = new("Consolas, Courier New");

    // IDs are persisted in settings and profile snapshots. Legacy IDs 0–4
    // have different meanings for each widget. Append new IDs without renumbering.
    private static readonly WidgetFont[] Shared =
    [
        new(5, "Inter", Bundled("Inter")),
        new(6, "Montserrat", Bundled("Montserrat")),
        new(7, "Poppins", Bundled("Poppins")),
        new(8, "Roboto", Bundled("Roboto")),
        new(9, "Roboto Mono", Bundled("Roboto Mono")),
        new(10, "Orbitron", Bundled("Orbitron")),
        new(11, "Playfair Display", Bundled("Playfair Display")),
        new(12, "Bebas Neue", Bundled("Bebas Neue")),
        new(13, "Space Grotesk", Bundled("Space Grotesk")),
        new(14, "Nunito", Bundled("Nunito")),
        new(15, "Oswald", Bundled("Oswald")),
        new(16, "Dancing Script", Bundled("Dancing Script")),
        new(17, "Megrim", Bundled("Megrim")),
        new(18, "Bruno Ace", Bundled("Bruno Ace")),
        new(19, "Tektur", Bundled("Tektur")),
        new(20, "Rajdhani", Bundled("Rajdhani")),
        new(21, "Doto", Bundled("Doto")),
        new(22, "Oxanium", Bundled("Oxanium")),
        new(23, "Iceland", Bundled("Iceland")),
        new(24, "Zen Dots", Bundled("Zen Dots")),
        new(25, "Major Mono Display", Bundled("Major Mono Display")),
        new(26, "Poiret One", Bundled("Poiret One")),
        new(27, "Raleway", Bundled("Raleway")),
        new(28, "Chakra Petch", Bundled("Chakra Petch")),
        new(29, "Press Start 2P", Bundled("Press Start 2P")),
        new(30, "VT323", Bundled("VT323")),
        new(31, "Black Ops One", Bundled("Black Ops One")),
        new(32, "Bungee", Bundled("Bungee")),
        new(33, "Silkscreen", Bundled("Silkscreen")),
    ];

    public static readonly WidgetFont[] Clock =
    [
        new(0, "Bahnschrift Light", Bahnschrift),
        new(1, "Segoe UI Light", Segoe),
        new(2, "Geometric", Bundled("Audiowide", "Anurati")),
        new(3, "Consolas", Consolas),
        new(4, "Quicksand", Bundled("Quicksand")),
        .. Shared
    ];

    public static readonly WidgetFont[] Day =
    [
        new(0, "Geometric", Clock[2].Family),
        new(1, "Bahnschrift Light", Bahnschrift),
        new(2, "Segoe UI Light", Segoe),
        new(3, "Consolas", Consolas),
        new(4, "Wide geometric", Bundled("Michroma", "Aquatico")),
        .. Shared
    ];

    public static readonly WidgetFont[] Quote =
    [
        new(0, "Georgia", new FontFamily("Georgia, Times New Roman")),
        new(1, "Segoe UI Light", Segoe),
        new(2, "Bahnschrift Light", Bahnschrift),
        .. Shared
    ];

    private static FontFamily Bundled(string face, string? installed = null)
    {
        string preferred = installed == null ? "" : installed + ", ";
        return new FontFamily(FontBase, $"{preferred}/MorpheX;component/Assets/Fonts/#{face}, Segoe UI");
    }

    public static FontFamily Resolve(WidgetFont[] choices, int id)
    {
        foreach (var choice in choices)
            if (choice.Id == id) return choice.Family;
        return choices[0].Family;
    }

    public static void PopulateMenu(MenuItem menu, WidgetFont[] choices, RoutedEventHandler onClick)
    {
        // The desktop need not create or measure a menu of typefaces at login.
        menu.Items.Add(new MenuItem { Header = "Fonts", IsEnabled = false });
        menu.SubmenuOpened += Populate;
        void Populate(object sender, RoutedEventArgs args)
        {
            menu.SubmenuOpened -= Populate;
            menu.Items.Clear();
            foreach (var choice in choices)
            {
                var item = new MenuItem { Header = choice.Name, Tag = choice.Id, FontFamily = choice.Family };
                item.Click += onClick;
                menu.Items.Add(item);
            }
        }
    }
}
