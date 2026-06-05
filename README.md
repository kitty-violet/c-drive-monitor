# C Drive Monitor

A small Windows desktop utility for understanding where C: drive space is going and cleaning only conservative, low-risk cache folders.

The app is designed around a simple rule: it should help you see and decide, not silently delete important data.

## Features

- Dashboard with C: usage, cleanup estimate, daily trend, and largest watched locations.
- Stable WinForms UI with left-side navigation and responsive action rows.
- `Cleanup` estimates low-risk cache folders with selection summary, select-all, clear, open-folder, and log actions.
- Manual checkbox selection plus confirmation before anything is deleted.
- `Overview` scans common space-heavy locations on C:, including browser profiles, user folders, developer caches, chat/app data, and installer caches.
- `Daily Growth` compares the latest scan with the previous scan and highlights growth/shrinkage over 5 MB.
- `History` keeps local scan snapshots next to the executable and shows used percentage.
- `Open Data Folder` opens the app data folder so logs and snapshots are easy to inspect.
- Local-only: no network calls, no telemetry, no account, no cloud sync.

## Cleanup Safety

The cleanup page only targets these low-risk cache locations:

- User temp folder.
- Chrome cache, code cache, and GPU cache.
- Edge cache, code cache, and GPU cache.
- Browser service-worker cache storage for detected Chrome/Edge profiles.
- pip cache.
- npm cache.
- VS Code cached extension installers.

The app does not clean Windows system folders, Program Files, WPS/Kingsoft data, QQ/Tencent data, Autodesk, JetBrains, MathWorks, or other major application data folders.

Many locations are scan-only. User folders such as Desktop, Downloads, Documents, Pictures, and Videos are shown to help you understand space usage, but the app never deletes from them.

See [docs/CLEANUP_POLICY.md](docs/CLEANUP_POLICY.md) for the exact rules.

## Privacy

Scan files can contain local paths and installed application names. They are created next to the executable and are ignored by Git:

- `latest.tsv`
- `daily-snapshots.tsv`
- `snapshots.csv`
- `cleanup-log.txt`
- `startup-log.txt`

Do not publish those files. See [docs/PRIVACY.md](docs/PRIVACY.md).

## Build

Requirements:

- Windows.
- Windows PowerShell 5.1 or later.
- .NET Framework compiler at `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` or `Framework\v4.0.30319\csc.exe`.

Build:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1
```

Run:

```powershell
.\artifacts\bin\CDriveMonitor.exe
```

Package a zip:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\package.ps1
```

The package is written under `artifacts\dist` inside this repository.

Check for accidental secrets or local personal data before publishing:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\check-personal-info.ps1
```

## Repository Layout

```text
src/CDriveMonitor/       WinForms source
scripts/                 Build, package, and hygiene scripts
docs/                    Privacy and cleanup policy docs
.github/workflows/       GitHub Actions build check
```

## License

MIT. See [LICENSE](LICENSE).
