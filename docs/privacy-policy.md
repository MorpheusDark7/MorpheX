# MorpheX Live privacy policy

Updated December 18, 2026 · Developer: MorpheusDark

## What stays on the device

MorpheX runs without an account. It reads local wallpapers, creates previews and saves your library, settings and desktop profiles under %APPDATA%\MorpheX. This folder can contain file paths, imported media, favorite selections, widget notes, tasks, calendar entries, quotes, timers, photo and launcher paths, font preferences, shortcut assignments and weather locations. When upgrading older settings, the app can keep a one-time backup for each older settings version. Clearing a field in the app leaves those backups unchanged. Windows may sync roaming profiles according to your device configuration.

Playback rules inspect window state, power status, session lock and idle time. App exceptions save the selected executable name and compare it locally with the app in front. Automatic muting checks audio session process IDs and peak levels on the default output. Optimized video copies are created on the device and stored in the MorpheX library. Optional widgets read performance and network traffic counters, media titles, cover artwork, artist names and output audio levels. The visualizer uses peak levels. MorpheX does not record audio or send media, notes, keystrokes or usage analytics to the developer.

## Weather and location

Weather is optional. When enabled with a saved location, MorpheX sends approximate latitude and longitude to Open-Meteo for the forecast at startup, on location changes, during manual refresh and every 30 minutes. Each enabled weather widget can request its own forecast. Switching profiles can restore saved locations. City searches send the text you submit to Open-Meteo’s geocoding service. A valid latitude and longitude pair entered with a comma skips city search.

“Use Windows location” asks for a one-time lookup through Windows location services. You can cancel or choose a city instead. The app rounds new coordinates to two decimal places before saving them. Use Clear location for each weather widget to forget its selection. Disable all weather widgets to stop forecast requests for that profile. Review saved profiles and backups separately. Windows location access can also be managed in Windows Settings.

Earlier builds through 0.1.74 could contact ipapi.co when enabling Weather with no saved location or requesting automatic detection. The service used the public IP address to estimate a city and coordinates. Earlier builds could save and send coordinates with greater precision.

Weather data by [Open-Meteo](https://open-meteo.com/), with city data from [GeoNames](https://www.geonames.org/). MorpheX rounds values, converts units and adjusts some condition labels. See the [CC BY 4.0 license](https://creativecommons.org/licenses/by/4.0/) and [Open-Meteo terms and privacy information](https://open-meteo.com/en/terms).

## Updates and external services

Automatic update checks are on by default. Turn them off in Settings. Checks send a request identifying the updater to GitHub’s releases API. If you choose to update, the app downloads the installer and checksum information from GitHub and its delivery servers. Downloaded updates can remain in %TEMP%\MorpheX\Updates.

An online service receives your public IP address, request details and standard network headers. Each provider manages its own logs and retention. See the [GitHub privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement), [Microsoft privacy statement](https://privacy.microsoft.com/privacystatement) and [ipapi privacy policy](https://ipapi.co/privacy/). Opening a link uses your default browser.

## Retention and deletion

Local diagnostic logs rotate with a limit of seven files. They may contain file paths, wallpaper and profile names, hardware details and errors. Copy diagnostics puts a summary on the Windows clipboard. Review any material you choose to share. MorpheX does not automatically submit reports.

Before uninstalling, you can use Settings → About → Reset app. Hold the confirmation button for three seconds to erase profiles, notes, settings, backups, library entries, cached data, logs and imported copies. MorpheX disables startup with Windows and restarts with the bundled library. Original files outside the app’s data folders stay on your device.
Settings and library data can survive uninstall. To erase all local profiles, notes, previews and imported copies, quit MorpheX from the tray and remove %APPDATA%\MorpheX. Back up any files you need first. Font imports are copied to %LOCALAPPDATA%\MorpheX\Typefaces. Remove that folder to erase imported fonts. Earlier builds may have stored fonts under %LOCALAPPDATA%\MorpheX\Fonts.

## Contact

For general questions contact MorpheusDark through [the project issue tracker](https://github.com/MorpheusDark7/MorpheX/issues). Issues are public. Keep personal information, location data, logs and security reports out of public posts. This application is intended for a general audience. Updates to this policy will appear here.
