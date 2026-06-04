# Contributing

Thanks for improving C Drive Monitor.

## Development Rules

- Keep the app Windows-only unless there is a concrete cross-platform design.
- Keep cleanup behavior conservative. New cleanup targets must be opt-in, documented, and low risk.
- Do not add telemetry, analytics, remote logging, or network calls.
- Do not commit local scan files, logs, screenshots containing personal paths, API keys, or machine-specific data.
- Prefer small, readable changes over broad rewrites.

## Before Opening a Pull Request

Run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\check-personal-info.ps1
```

Then manually test:

- App starts.
- Cleanup page opens first.
- Estimate lists only low-risk cache targets.
- Clean selected requires checkbox selection and confirmation.
- Overview scan updates `latest.tsv`.
- Daily Growth and History render after at least two scans.
