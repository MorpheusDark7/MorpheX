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

Choose scaling in **Displays**. **Crop to fill** preserves proportions and trims edges. **Fit** keeps the whole image and may leave bars. **Stretch** fills the screen and can distort the image. With multiple playback targets, adjust individual screens below. **Mixed** means their settings differ. Choosing a mode at the top replaces individual choices.

## Set up your widgets

Open **Widgets**, select a preview and choose **Add to desktop**. Use **Duplicate** for a second clock in another time zone or a separate list of tasks. Each copy has its own settings. **All**, **On desktop** and **Off** filter the gallery and count copies separately. **Clear all** turns off every widget in the active profile after confirmation. Add a widget again to bring back its content, position and style.

| Group | Widgets |
| --- | --- |
| Time | Clock, weekday, calendar with a local agenda, countdown |
| Workspace | Notes, to-do list, focus timer, app launcher |
| Desktop | Weather, daily quote, slideshow, media player with audio visualizer |
| System | Battery, network speed, system monitor |

**Move one widget.** Drag the widget by its background or header. Right-click and choose **Move and resize** for handles. If locked, choose **Unlock to move and resize** to edit just that widget, even after **Lock all widgets**. Choose **Lock position** when you finish. **Customize** opens the editor for that exact copy. See the right-click menu in [light mode](docs/images/menu-light.png) and [dark mode](docs/images/menu-dark.png).

**Arrange the desktop.** Select **Size and position** for a single size percentage. Notes and the media player have separate width and height controls. Notes can also change text size independently. In **Edit desktop**, drag the center to move or an edge or corner to resize. Hold Alt to bypass snapping or Shift to preserve proportions. Double-click a resize handle to reset size. Give widgets the same group name to move them together. Finish from the tray or choose **Done**.

**Style a clock.** Try Classic, Stacked, Minimal, Editorial, Horizon, Flip, Ring or Digital. A stacked clock can use bright hours, softer minutes and a separate date face. For a spaced weekday, try Bruno Ace or Megrim. For a pixel clock, try Doto, VT323 or Silkscreen. The font picker includes bundled fonts, Windows fonts, favorites and local TTF or OTF imports. The picker checks Windows and imported fonts for A–Z, digits and a colon. An older profile that selected an icon font uses its last built-in typeface instead. Use trusted fonts with permission for your intended use.

**Switch layouts.** Choose **New profile** to start with the Windows background, no widgets and default desktop settings. Choose **Save as copy** to start from your current setup. MorpheX saves changes to the active profile automatically. You can switch from **Profiles** or the tray menu.

Each profile remembers its widgets and copies, positions, sizes, fonts, shapes, locks, notes, display assignments, scaling, effects, playback, audio and playlist settings. The library, app theme, startup preferences and shortcuts are shared. Former widgets-only profiles use their last saved wallpaper assignments when available. An unassigned display or missing file shows the Windows background. Switching profiles never deletes the underlying wallpaper files.

**Updating from 0.x.** Existing widget sizes, spacing, copies and locks carry over. The first upgrade saves a local copy of your old settings in `%APPDATA%\MorpheX\settings.json.v0.bak`. Keep that file private because it can include notes, file paths and location preferences.

## Screenshots

These 1920 × 1080 captures show the main features of MorpheX Live. Some details may vary by version. Open the [library](docs/images/library.png) or select an image below for the full resolution.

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
| **On desktop filter** | **Clear widgets** |
| [![Enabled widgets and copies](docs/images/widgets-on.png)](docs/images/widgets-on.png) | [![Clear widgets confirmation](docs/images/clear-widgets.png)](docs/images/clear-widgets.png) |
| **New profile** | **Saved profile** |
| [![Start an empty profile](docs/images/new-profile.png)](docs/images/new-profile.png) | [![Save confirmation in light mode](docs/images/profile-saved.png)](docs/images/profile-saved.png) |
| **Wallpaper details** | **Choose a display** |
| [![Wallpaper details](docs/images/wallpaper-details.png)](docs/images/wallpaper-details.png) | [![Choose a display](docs/images/choose-display.png)](docs/images/choose-display.png) |
| **Favorites** | **Performance** |
| [![Favorite wallpapers](docs/images/favorites.png)](docs/images/favorites.png) | [![Video and memory controls](docs/images/performance.png)](docs/images/performance.png) |

For the Microsoft Store, use the gallery files and the library image above. The two widget menu captures are separate interaction examples. Exclude the older font specimen. Display examples use sample monitor details.

The gallery is refreshed for major redesigns. See the [screenshot workflow](CONTRIBUTING.md#screenshots-and-readme).

## Everyday controls

- **Settings** controls startup, light and dark themes, hardware decoding, battery and fullscreen pause rules, and playlist rotation.
- Turn on **Auto-rotation** to choose the interval, source and order. Turning it off hides the controls and keeps your choices. **Start in the tray** appears when **Start with Windows** is on.
- **Settings → About → Reset app** restores first-run defaults after a three-second hold with the mouse or Space. Release early or press Escape to cancel. This permanently removes profiles, notes, settings, backups, library entries, imported copies, custom font copies, caches and logs. It disables Windows startup and restarts with the bundled wallpapers. Keep original files outside MorpheX data folders.
- **Effects** adjusts color, playback speed, sound and idle dimming. A display can override the global picture settings.
- **Keybinds** assigns shortcuts that work while the app is in the tray.

For lower resource use during games, select a fullscreen pause rule. **When completely covered** also recognizes windows snapped side by side. A still image avoids continuous video decoding. The system monitor and visualizer each do extra work while enabled.

With hardware acceleration enabled, MorpheX tries the Windows Media Engine for local MP4 wallpapers. If a video looks blurry, stutters or fails to display, turn off **Settings → Performance → Use Windows playback for MP4** to try VLC with the same hardware acceleration setting. Each desktop profile remembers its choice.

Other formats, software decoding, color adjustments and idle dimming use VLC. If Windows playback fails, MorpheX retries that video with VLC. Changing a color adjustment during playback can briefly reload the affected video. After resetting the adjustment, reapply the wallpaper to try Windows playback again.

New installations and new profiles default to **Never** under **Settings → Performance → Release paused video memory**. This keeps the paused wallpaper visible and ready to resume. Existing profiles keep their saved setting. If you choose a delay from 30 seconds to one hour, MorpheX frees video buffers after that delay. The Windows background then appears until playback resumes. Hardware acceleration controls which processor decodes video. Memory use also depends on the resolution, codec and number of players.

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
