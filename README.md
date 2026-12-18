<p align="center">
  <img src="src/MorpheX/Assets/Branding/morphex-icon.png" width="80" alt="">
</p>

<h1 align="center">MorpheX Live</h1>

<p align="center">Local video wallpapers, still images and desktop widgets for Windows 10 and 11.</p>

<p align="center">
  <a href="https://github.com/MorpheusDark7/MorpheX/releases/latest">Download for Windows x64</a> ·
  <a href="docs/privacy-policy.md">Privacy</a> ·
  <a href="SECURITY.md">Security</a> ·
  <a href="THIRD-PARTY-NOTICES.txt">Credits</a>
</p>

![MorpheX Live showing the wallpaper library with still and live previews](docs/images/library.png)

## Try a wallpaper

1. Download the setup executable from the latest release. The installer includes the .NET runtime and video player.
2. Open **Library** and choose a wallpaper. On a multi-monitor desktop, select the display you want to change.
3. Use **Displays** to mirror a wallpaper, span it across screens or assign one per display. Use **Profiles** to save the layout with your widgets.
4. Close the window to keep playback running in the system tray. Right-click the tray icon to switch profiles or quit.

The library shown here is from the current source tree. It includes six stills and two silent 1080p loops. **Golden Hour** animates light on a mountain lake. **Silk Current** follows moving ribbons of light. Both run for ten seconds at 24 fps. Removing a sample keeps it out of the library after a restart.

## Bring your own files

Drag files into **Library** or select **Import folder**. Keep the originals in place. MorpheX saves their paths and generates local previews. For videos, MP4 with H.264 is a good starting point.

| Media | File extensions |
| --- | --- |
| Images | JPG, JPEG, PNG, BMP, WebP, TIFF, TIF |
| Video | MP4, WebM, MKV, MOV, AVI |

Playback depends on the codecs available for a given file. The heart saves a favorite. The menu below each preview lets you rename an item, open its folder or remove it from the library.

## Set up multiple displays

Choose a placement in [Displays](docs/images/displays.png). Library and Favorites show the current placement beside the wallpaper count.

| Placement | What happens when you choose a wallpaper |
| --- | --- |
| Per display | Pick a screen or apply to all once. Each screen can use a different wallpaper. |
| Mirror | Show the same wallpaper on all connected displays. Clear all removes it from all screens. |
| Span | Use one continuous canvas with shared audio and effects. Different screen heights can leave parts of the canvas outside your visible desktop. |

**Crop to fill** preserves proportions and trims edges. **Fit** keeps the whole image and may leave bars. **Stretch** fills the screen and can distort the image. Set the default first, then adjust scaling under each display. Changing the global setting replaces individual scaling choices.

## Set up your widgets

Open **Widgets**, select a preview and choose **Add to desktop**. Use **Duplicate** for a second clock in another time zone or a separate list of tasks. Each copy has its own settings.

| Group | Widgets |
| --- | --- |
| Time | Clock, weekday, calendar with a local agenda, countdown |
| Workspace | Notes, to-do list, focus timer, app launcher |
| Desktop | Weather, daily quote, slideshow, media player with audio visualizer |
| System | Battery, network speed, system monitor |

**Move one widget.** Drag the widget by its background or header. Right-click and choose **Move and resize** for handles on that widget alone. Choose **Lock position** when you finish. **Unlock position** frees only that widget, even after **Lock all widgets**. **Customize** opens the editor for that exact copy. See the right-click menu in [light mode](docs/images/menu-light.png) and [dark mode](docs/images/menu-dark.png).

**Arrange the desktop.** Select **Size and position** for a single size percentage. Notes and the media player have separate width and height controls. Notes can also change text size independently. In **Edit desktop**, drag the center to move or an edge or corner to resize. Hold Alt to bypass snapping or Shift to preserve proportions. Double-click a resize handle to reset size. Give widgets the same group name to move them together. Finish from the tray or choose **Done**.

**Style a clock.** Try Classic, Stacked, Minimal, Editorial, Horizon, Flip, Ring or Digital. A stacked clock can use bright hours, softer minutes and a separate date face. For a spaced weekday, try Bruno Ace or Megrim. For a pixel clock, try Doto, VT323 or Silkscreen. The font picker includes bundled fonts, Windows fonts, favorites and local TTF or OTF imports. The picker checks Windows and imported fonts for A–Z, digits and a colon. An older profile that selected an icon font uses its last built-in typeface instead. Use trusted fonts with permission for your intended use.

**Switch layouts.** Profiles save the widgets, copies, positions, styles and content. A widgets-only profile leaves the current wallpaper in place. Lock a position to keep a widget interactive or enable click-through to reach the desktop underneath it. Return to **Edit desktop** to move a click-through widget.

**Updating from 0.x.** Existing widget sizes, spacing, copies and locks carry over. The first upgrade saves a local copy of your old settings in `%APPDATA%\MorpheX\settings.json.v0.bak`. Keep that file private because it can include notes, file paths and location preferences.

## Screenshots

These 1920 × 1080 captures show the current source tree. The latest downloadable release may have fewer features. Open the [library](docs/images/library.png) or select an image below for the full resolution.

| Widget gallery | Stacked clock |
| --- | --- |
| [![Widget gallery](docs/images/widgets.png)](docs/images/widgets.png) | [![Stacked clock editor](docs/images/clock.png)](docs/images/clock.png) |
| **Weekday typefaces** | **Profiles** |
| [![Weekday font picker](docs/images/typefaces.png)](docs/images/typefaces.png) | [![Desktop profiles](docs/images/profiles.png)](docs/images/profiles.png) |
| **Wallpaper effects** | **Settings** |
| [![Wallpaper effects](docs/images/effects.png)](docs/images/effects.png) | [![Settings in light mode](docs/images/settings.png)](docs/images/settings.png) |

| **Typeface and lettering** | **Size and position** |
| --- | --- |
| [![Typeface and lettering](docs/images/lettering.png)](docs/images/lettering.png) | [![Size and position controls](docs/images/placement.png)](docs/images/placement.png) |
| **Display placement and scaling** | **Keyboard shortcuts** |
| [![Display settings with sample hardware](docs/images/displays.png)](docs/images/displays.png) | [![Keyboard shortcuts](docs/images/keybinds.png)](docs/images/keybinds.png) |

The [Favorites page](docs/images/favorites.png) shows saved wallpapers and the active placement. Display examples use sample monitor details.

Every visible change includes fresh captures of the affected areas and a README update. See the [screenshot workflow](CONTRIBUTING.md#screenshots-and-readme).

## Everyday controls

- **Settings** controls startup, light and dark themes, hardware decoding, battery and fullscreen pause rules, and playlist rotation.
- **Effects** adjusts color, playback speed, sound and idle dimming. A display can override the global picture settings.
- **Keybinds** assigns shortcuts that work while the app is in the tray.

For lower resource use during games, select a fullscreen pause rule. A still image avoids continuous video decoding. The system monitor and visualizer each do extra work while enabled.

## Data and privacy

The app uses the Windows user profile at `%APPDATA%\MorpheX`. Back up that folder before testing a development build against an existing setup. The installer and source builds share the same settings. On migration, look for `settings.json.pre-layout.bak` in that folder. It can contain personal data. Imported fonts are copied to `%LOCALAPPDATA%\MorpheX\Typefaces`.

Update checks contact GitHub. Weather uses Open-Meteo for city search and forecasts. You can enter a city or request a one-time Windows location lookup. See [how data is stored and cleared](docs/privacy-policy.md).

## Build from source

Use a Windows x64 machine with the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and Windows desktop development tools. For the solution in `MorpheX.slnx`, use an SDK with SLNX support. The project commands below work directly with the app project.

```powershell
git clone https://github.com/MorpheusDark7/MorpheX.git
Set-Location MorpheX
dotnet build src/MorpheX/MorpheX.csproj -c Release
dotnet run --project src/MorpheX/MorpheX.csproj -c Release --no-build
```

Quit any running copy first. MorpheX uses a single-instance mutex and will otherwise bring the existing window forward. Add `-- --minimized` to the run command to exercise tray startup.

## Project map

| Path | Responsibility |
| --- | --- |
| [App and shell](src/MorpheX) | Startup, tray, navigation, shared styles and dialogs |
| [Views](src/MorpheX/Views) | Pages, wallpaper layout and shared preview controls |
| [Widgets](src/MorpheX/Widgets) and [services](src/MorpheX/Services) | Desktop windows, transparency recovery, themes, hotkeys, media and profiles |
| [Core services](src/MorpheX.Core/Services) | Library, settings, monitors, playback, playlists and updates |
| [Desktop](src/MorpheX.Core/Desktop), [detection](src/MorpheX.Core/Detection) and [providers](src/MorpheX.Core/Providers) | Explorer integration, pause decisions and rendering |
| [Widget layouts](src/MorpheX.Core/Configuration/WidgetLayout.cs) | Saved appearance, extra copies, grouping and widget-specific options |
| [Smoke checks](tests/MorpheX.Smoke) | Library, migration, fonts, clock transparency and screenshot capture |
| [Build](build) | Windows publish rules and upstream source checksums |

See [contributing and release checks](CONTRIBUTING.md) for local packaging, regression checks and reporting bugs.

## Licensing

The application code uses the [MIT license](LICENSE). See the [wallpaper manifest](src/MorpheX/Assets/DefaultWallpapers/credits.json), [third-party notices](THIRD-PARTY-NOTICES.txt) and [license texts](licenses) for assets and dependencies. Use media you have permission to display and share.

Forecasts use [Open-Meteo](https://open-meteo.com/) with city data from [GeoNames](https://www.geonames.org/). The app rounds and converts some values and adjusts condition descriptions. The data uses [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The hosted free API has [non-commercial use and request limits](https://open-meteo.com/en/terms).
