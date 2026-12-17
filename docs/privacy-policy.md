# MorpheX Live privacy policy

Updated December 17, 2026 · Developer: MorpheusDark

## What stays on the device

MorpheX runs without an account. It reads local wallpapers, creates previews and saves your library, settings and desktop profiles under %APPDATA%\MorpheX. This folder can contain file paths, imported media, favorite selections, widget notes, shortcut assignments and saved weather locations. Windows may sync roaming profiles according to your device configuration.

Playback rules inspect window state, power status and idle time. Optional widgets read performance counters, media titles, artist names and output audio levels. The visualizer uses peak levels. MorpheX does not record audio or send media, notes, keystrokes or usage analytics to the developer.

## Weather and location

Weather is optional. When enabled with a saved location, MorpheX sends approximate latitude and longitude to Open-Meteo for the forecast at startup, on location changes, during manual refresh and every 30 minutes. Choosing a profile can restore that profile’s saved location. City searches send the text you submit to Open-Meteo’s geocoding service. A valid latitude and longitude pair entered with a comma skips city search.

“Use Windows location” asks for a one-time lookup through Windows location services. You can cancel or choose a city instead. The app rounds new coordinates to two decimal places before saving them. Clear location in Widgets to forget the current profile’s selection. Turn off Weather to stop forecast requests for that profile. Other saved profiles may have their own location. Windows location access can also be managed in Windows Settings.

Earlier builds through 0.1.74 could contact ipapi.co when enabling Weather with no saved location or requesting automatic detection. The service used the public IP address to estimate a city and coordinates. Earlier builds could save and send coordinates with greater precision.

Weather data by [Open-Meteo](https://open-meteo.com/), with city data from [GeoNames](https://www.geonames.org/). MorpheX rounds values, converts units and adjusts some condition labels. See the [CC BY 4.0 license](https://creativecommons.org/licenses/by/4.0/) and [Open-Meteo terms and privacy information](https://open-meteo.com/en/terms).

## Updates and external services

Automatic update checks are on by default. Turn them off in Settings. Checks send a request identifying the updater to GitHub’s releases API. If you choose to update, the app downloads the installer and checksum information from GitHub and its delivery servers. Downloaded updates can remain in %TEMP%\MorpheX\Updates.

An online service receives your public IP address, request details and standard network headers. Each provider manages its own logs and retention. See the [GitHub privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement), [Microsoft privacy statement](https://privacy.microsoft.com/privacystatement) and [ipapi privacy policy](https://ipapi.co/privacy/). Opening a link uses your default browser.

## Retention and deletion

Local diagnostic logs rotate with a limit of seven files. They may contain file paths, wallpaper and profile names, hardware details and errors. Copy diagnostics puts a summary on the Windows clipboard. Review any material you choose to share. MorpheX does not automatically submit reports.

Settings and library data can survive uninstall. To erase all local profiles, notes, previews and imported copies, quit MorpheX from the tray and remove %APPDATA%\MorpheX. Back up any files you need first. Earlier builds may have stored fonts under %LOCALAPPDATA%\MorpheX\Fonts.

## Contact

For general questions contact MorpheusDark through [the project issue tracker](https://github.com/MorpheusDark7/MorpheX/issues). Issues are public. Keep personal information, location data, logs and security reports out of public posts. This application is intended for a general audience. Updates to this policy will appear here.
