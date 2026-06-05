# Privacy

C Drive Monitor is local-only.

## What the App Does

- Reads selected local folders to estimate size and file count.
- Detects local Chrome/Edge profile folders so browser cache estimates are not limited to one profile.
- Writes local scan snapshots next to the executable.
- Writes local cleanup and startup logs next to the executable.

## What the App Does Not Do

- No telemetry.
- No analytics.
- No network requests.
- No remote logging.
- No accounts or sign-in.
- No cloud sync.

## Local Files That May Contain Private Data

These files can contain local paths, usernames, installed application names, and drive usage numbers:

- `latest.tsv`
- `daily-snapshots.tsv`
- `snapshots.csv`
- `cleanup-log.txt`
- `startup-log.txt`

They are intentionally ignored by `.gitignore`. Do not publish them.

## Before Publishing

Run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\check-personal-info.ps1
```

Also manually check screenshots and release zips. Screenshots can reveal usernames and installed apps.

Do not publish the folder where you personally ran the executable unless you have removed local TSV and log files first.
