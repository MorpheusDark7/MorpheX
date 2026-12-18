# Working on MorpheX Live

Start with the [build instructions](README.md#build-from-source). For a bug report, include the app version, Windows build, display count, scaling, media format and the shortest steps that reproduce it. Review screenshots and diagnostics for personal information. [Report security issues privately](SECURITY.md).

## Code boundaries

- Keep desktop and playback logic in MorpheX.Core. Register supported wallpaper types in App.xaml.cs and keep the import filter aligned with the providers.
- Library and Favorites share WallpaperTile and WallpaperPanel. Let the page own the context menu. Keep the wallpaper on both placement targets so right-click and the menu button resolve the same item.
- Keep widget settings compatible with existing profiles. Preserve numeric preset IDs. During profile changes, defer settings writes until the incoming desktop is ready.
- Keep additive settings optional and give them stable defaults. For an incompatible change, increment `AppSettings.CurrentSettingsVersion`, migrate older data in `SettingsService.LoadAsync` after the backup, and extend the profile round-trip tests. Check saved profiles and duplicate widgets as well as the live desktop.
- A widget may be the first WPF window at tray startup. ThemeService clears an implicit widget main window before applying a backdrop. Only the main shell should receive Mica. Keep transparent widget surfaces outside application window styling.
- For bundled media, record origin and rights in credits.json. Put matching video posters under Posters and record width, height and duration in seconds. Keep filenames stable because dismissals use them.

## Screenshots and README

Refresh [docs/images](docs/images) and the README gallery only for a major redesign that prospective users should see before installing, or when explicitly requested. Routine fixes and wording changes do not require new captures. When a refresh is needed, run the following command from the repository root on a Windows desktop.

```powershell
dotnet run --project tests/MorpheX.Smoke -c Release -- --screenshots
```

The capture command uses an isolated settings folder, the shipped library and a WPF window outside the visible desktop. It overwrites the 1920 × 1080 PNGs in the [gallery](README.md#screenshots). Inspect each image for legibility and sensitive data. Add a capture to [StoreScreenshots.cs](tests/MorpheX.Smoke/StoreScreenshots.cs) for a new important view and update the gallery. Use a clean test desktop for interactions that require the desktop itself. Exclude the earlier font specimen from Store uploads.

## Verify changes

Run `dotnet run --project tests/MorpheX.Smoke -c Release` from the repository root on a Windows desktop. This checks bundled files and sample removal in a temporary library, profile migration, bundled font rendering and two offscreen clocks across theme changes without starting the tray app.

1. Build Release and run the affected UI in light and dark modes at 720 × 560 and at a normal desktop size. Test keyboard focus and compact navigation.
2. On a separate Windows test profile, load the default library, filter to videos and play both samples through a loop. Test pause, resume, favorite, rename, removal and restart.
3. Start minimized with a transparent clock. Change Windows theme before opening the main window. Open the window, switch profiles, hide to tray and return. Check both the widget background and the corners around the text.
4. Resize with each edge, move grouped widgets, undo and redo, and test two displays with different scaling. Switch between a layout with two clocks and an empty one. Confirm the correct fonts, notes, positions and time zones return.
5. Check that Weather waits for a location, handles denied permission, and clears saved coordinates. Check the media visualizer through sound, silence and resumed playback.
6. Run `dotnet list src/MorpheX/MorpheX.csproj package --vulnerable --include-transitive` and `git diff --check`.

Use `dotnet run --project tests/MorpheX.Smoke -c Release -- --widget-check` on a Windows desktop to check both themes, the right-click menus and individual locks. Inspect the generated review sheets in `dist/widget-review/`. These use test data and local system readings. Keep them separate from the Store images.

## Package for Windows

For a tray memory comparison, publish the smoke project as a self-contained single file. Run from the repository root. Use the same build flags and displays before and after a change.

```powershell
dotnet publish tests/MorpheX.Smoke -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:PublishReadyToRun=false -o dist/memory
./dist/memory/MorpheX.Smoke.exe --memory-check --video
./dist/memory/MorpheX.Smoke.exe --memory-check --software
```

Run the two video checks separately so the previous renderer cannot affect the next measurement. The first requires Windows Media Engine and checks its rendered frame counters. The second disables hardware acceleration. Omit the video flag for stills only or use `--one-video` on a memory-constrained machine. The harness uses two offscreen 1080p hosts and an isolated shell. Compare private resident memory and private commit separately. The installed tray process also runs background services.

Run `dotnet run --project tests/MorpheX.Smoke -c Release -- --performance-check` to verify both themes, compact layouts, playback modes and local MP4 conversion. Review captures in `dist/performance-review` stay outside the Store gallery.

Before packaging playback changes, run `dotnet run --project tests/MorpheX.Smoke -c Release -- --playback-check`. This plays both bundled videos in isolated offscreen hosts with hardware decoding enabled and disabled. It checks looping, lock and display sleep, pause, resume and teardown. Compare private and resident memory within the same run. Absolute values depend on the driver and machine.

Use a clean checkout, .NET SDK 10.0.405, PowerShell 7 and Inno Setup 6. Run these commands from the repository root. The publish step checks for the native x64 VLC libraries and essential playback plugins after trimming the plugin list.

```powershell
dotnet publish src/MorpheX/MorpheX.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o ./publish
./build/Get-MediaSources.ps1
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer.iss
```

Check the installed privacy policy, notices, replaceable LibVLCSharp.dll, samples and playback. Keep the app, core and installer versions aligned. When updating VLC or its bindings, review the actual plugin inventory, third-party license terms, complete corresponding sources and archive checksums before distribution.

The [release workflow](.github/workflows/release.yml) builds an existing version tag, publishes the installer, checksum and upstream source archives, then updates the Pages installer on main. A tag push publicly releases the build. Use a fresh tag for each version and verify the checksum for both download locations.
