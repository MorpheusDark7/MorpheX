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

## Everyday controls

- **Widgets** includes a clock, weekday, calendar, notes, quotes, weather, system monitor and audio visualizer. Drag to position and right-click for options. Lock positions when you finish.
- The clock, weekday and quote pickers preview bundled typefaces, including Inter, Poppins, Montserrat, Roboto Mono, Orbitron and Playfair Display. Right-click a widget to change its font directly. [Compare the 12 new clock fonts](docs/images/fonts.png).
- **Settings** controls startup, light and dark themes, hardware decoding, battery and fullscreen pause rules, and playlist rotation.
- **Effects** adjusts color, playback speed, sound and idle dimming. A display can override the global picture settings.
- **Keybinds** assigns shortcuts that work while the app is in the tray.

For lower resource use during games, select a fullscreen pause rule. A still image avoids continuous video decoding. The system monitor and visualizer each do extra work while enabled.

## Data and privacy

The app uses the Windows user profile at `%APPDATA%\MorpheX`. Back up that folder before testing a development build against an existing setup. The installer and source builds share the same settings.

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
| [Build](build) | Windows publish rules and upstream source checksums |

See [contributing and release checks](CONTRIBUTING.md) for local packaging, regression checks and reporting bugs.

## Licensing

The application code uses the [MIT license](LICENSE). See the [wallpaper manifest](src/MorpheX/Assets/DefaultWallpapers/credits.json), [third-party notices](THIRD-PARTY-NOTICES.txt) and [license texts](licenses) for assets and dependencies. Use media you have permission to display and share.

Forecasts use [Open-Meteo](https://open-meteo.com/) with city data from [GeoNames](https://www.geonames.org/). The app rounds and converts some values and adjusts condition descriptions. The data uses [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The hosted free API has [non-commercial use and request limits](https://open-meteo.com/en/terms).
