# MorpheX project rules

## Visible changes

- Refresh the Store screenshots and [README](README.md) gallery only for a major UI overhaul that prospective users should see before installing, or when explicitly requested. Skip new captures for routine fixes, wording, controls and startup polish.
- When refreshing the gallery, keep the existing filenames for replacement images in `docs/images/`. From the repository root on Windows, run `dotnet run --project tests/MorpheX.Smoke -c Release -- --screenshots`. Extend `tests/MorpheX.Smoke/StoreScreenshots.cs` when an important state is missing. For a desktop-only interaction, use an isolated test desktop with bundled wallpapers and fictional data.
- Use actual app captures. Inspect each PNG at 1920 × 1080 for clipping, stale controls, loading states, cursor artifacts and personal data. Never publish a real profile, file path, location, task list or media session. Keep the README gallery and Store file list in sync. The older font specimen is separate.
- Check light and dark themes, compact sizing, keyboard access and Windows reduced motion. See [CONTRIBUTING.md](CONTRIBUTING.md) for the release checks.

## Desktop behavior

- Preserve numeric font and preset IDs. Test a legacy profile, independent widget copies and a switch to an empty layout and back.
- Keep the tray-start clock transparent. Only the main shell receives a backdrop. Run the smoke checks after touching startup, theme, profiles or widgets.
- Keep inactive pages and hidden widgets idle. Stop timers, release counters and unsubscribe when a widget closes. Avoid permanent rendering callbacks for decorative motion.

## Public repository

- Keep local settings, profile backups, credentials, logs and build output out of Git. Verify bundled asset rights, preserve license texts and update third-party notices.
- Follow the release instructions only for an explicitly requested release. A version tag triggers public distribution.
